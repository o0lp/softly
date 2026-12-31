package com.o0lp.softly;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.google.gson.Gson;
import com.google.gson.GsonBuilder;
import com.google.gson.ToNumberPolicy;
import java.io.IOException;
import java.lang.reflect.Modifier;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import java.util.Map;
import java.util.TreeSet;
import java.util.function.Consumer;
import java.util.stream.Stream;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.DynamicTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestFactory;
import org.junit.jupiter.api.parallel.Isolated;

/** Runs the cases of the spec folder, which the Softly of every language must pass. */
@Isolated
class SpecTest {
    private static final Gson GSON = new GsonBuilder()
            .setObjectToNumberStrategy(ToNumberPolicy.LONG_OR_DOUBLE)
            .create();
    private static final Map<String, String> BUILD = Map.of(
            "GITHUB_ACTIONS", "true",
            "GITHUB_SERVER_URL", "https://github.com",
            "GITHUB_REPOSITORY", "acme/shop",
            "GITHUB_REF_NAME", "main",
            "GITHUB_SHA", "0123456",
            "GITHUB_RUN_ID", "42");

    /** An error with a name as in the cases. */
    private static final class KeyError extends Exception {
        private static final long serialVersionUID = 1;

        KeyError(String message) {
            super(message, null, false, false);
        }
    }

    @SuppressWarnings("unchecked")
    private static <T> T read(String name) {
        try {
            return (T) GSON.fromJson(Files.readString(Path.of("../spec", name + ".json")), Object.class);
        } catch (IOException error) {
            throw new java.io.UncheckedIOException(error);
        }
    }

    @SuppressWarnings("unchecked")
    private static <T> T get(Map<String, Object> map, String name, T otherwise) {
        return (T) map.getOrDefault(name, otherwise);
    }

    private static Map<String, Object> java() {
        return SpecTest.<Map<String, Map<String, Object>>>read("checks").get("java");
    }

    @TestFactory
    Stream<DynamicTest> checks() {
        Map<String, String> names = get(java(), "names", Map.of());
        Map<String, String> instead = get(java(), "instead", Map.of());
        return SpecTest.<List<Map<String, Object>>>read("assertions").stream().map(item -> {
            var check = (String) item.get("check");
            var args = (List<?>) item.get("args");
            return DynamicTest.dynamicTest("%s of %s with %s".formatted(check, item.get("actual"), args), () -> {
                Assumptions.assumeTrue(names.containsKey(check), () -> instead.getOrDefault(check, "not yet"));
                var log = new TestLog[1];
                try {
                    Softly.softScope(() -> {
                        log[0] = Softly.currentLog().orElseThrow();
                        call(Softly.verify(item.get("actual"), "value"), names.get(check), args);
                    });
                } catch (SoftlyError error) {
                    // Counted below.
                }
                var counts = List.of(log[0].passed().size(), log[0].failures().size());
                assertEquals(item.get("pass").equals(true) ? List.of(1, 0) : List.of(0, 1), counts);
            });
        });
    }

    private static void call(Check<?> check, String name, List<?> args) throws ReflectiveOperationException {
        for (var method : Check.class.getMethods()) {
            if (!method.getName().equals(name)) continue;
            var types = method.getParameterTypes();
            var values = new ArrayList<Object>(args);
            if (method.isVarArgs()) {
                var rest = args.size() < types.length ? List.of() : (Collection<?>) values.remove(types.length - 1);
                values.add(rest == null ? new String[0] : rest.toArray(String[]::new));
            }
            for (var index = 0; index < types.length; index++)
                if (types[index] == int.class) values.set(index, ((Number) values.get(index)).intValue());
            method.invoke(check, values.toArray());
            return;
        }
        throw new NoSuchMethodException(name);
    }

    @TestFactory
    Stream<DynamicTest> exactRedaction() {
        Map<String, Object> cases = read("redaction");
        return SpecTest.<List<Map<String, String>>>get(cases, "exact", List.of()).stream()
                .map(item -> DynamicTest.dynamicTest("masked exactly: " + item.get("text"), () -> {
                    var log = new TestLog();
                    log.addReportSection("Command", () -> item.get("text"));
                    var report = log.bugReport("", "", null).replace("\r\n", "\n");
                    var result = item.get("result").replace("\r\n", "\n");
                    assertTrue(report.contains("\n" + result + "\n"), report);
                }));
    }

    @TestFactory
    Stream<DynamicTest> redaction() {
        Map<String, Object> cases = read("redaction");
        List<String> masked = get(cases, "masked", List.of());
        List<String> readable = get(cases, "readable", List.of());
        var secret = (String) cases.get("secret");
        return Stream.concat(
                masked.stream()
                        .map(text -> DynamicTest.dynamicTest("masked: " + text, () -> {
                            for (var value : List.of(text, Map.of("text", text), List.of(text), new Holder(text))) {
                                var message = failuresOf(
                                                () -> Softly.verify(value).isEqualTo("something else"))
                                        .getMessage();
                                assertFalse(message.contains(secret), message);
                                assertTrue(message.contains("***"), message);
                            }
                        })),
                readable.stream()
                        .map(text -> DynamicTest.dynamicTest("readable: " + text, () -> {
                            var message = failuresOf(() -> Softly.verify(text).isEqualTo("something else"))
                                    .getMessage();
                            assertTrue(message.contains(text), message);
                        })));
    }

    @TestFactory
    Stream<DynamicTest> differences() {
        return SpecTest.<List<Map<String, Object>>>read("differences").stream()
                .map(item -> DynamicTest.dynamicTest((String) item.get("name"), () -> {
                    List<String> ignored = get(item, "ignore", List.of());
                    List<String> lines = get(item, "differences", List.of());
                    var error = failuresOf(() -> Softly.verify(item.get("actual"))
                            .isEquivalentTo(item.get("expected"), ignored.toArray(String[]::new)));
                    assertTrue(
                            error.getMessage().contains("\nDifferences: " + String.join("\n", lines) + "\n"),
                            error::getMessage);
                }));
    }

    private record Holder(String text) {}

    private static SoftlyError failuresOf(Runnable run) {
        return assertThrows(SoftlyError.class, () -> Softly.softScope(run::run));
    }

    @Test
    void everyCheckOfCSharpHasAnAnswerAndEveryNameExists() {
        Map<String, String> names = get(java(), "names", Map.of());
        Map<String, String> instead = get(java(), "instead", Map.of());
        List<String> notYet = get(java(), "notYet", List.of());
        List<String> own = get(java(), "own", List.of());
        var answers = new ArrayList<>(names.keySet());
        answers.addAll(instead.keySet());
        answers.addAll(notYet);
        List<String> wanted = SpecTest.<Map<String, List<String>>>read("checks").get("csharp");
        assertEquals(
                wanted.stream().sorted().toList(), answers.stream().sorted().toList());

        var all = new TreeSet<String>(List.of("verifyThrows"));
        for (var method : Check.class.getDeclaredMethods())
            if (Modifier.isPublic(method.getModifiers())) all.add(method.getName());
        var listed = new TreeSet<>(names.values());
        listed.addAll(own);
        assertEquals(listed, all);
    }

    @TestFactory
    Stream<DynamicTest> reports() {
        return SpecTest.<List<Map<String, Object>>>read("reports").stream()
                .map(item -> DynamicTest.dynamicTest((String) item.get("name"), () -> {
                    var before = Build.variables;
                    Build.variables = BUILD::get;
                    try {
                        checkReport(item);
                    } finally {
                        Build.variables = before;
                    }
                }));
    }

    private static void checkReport(Map<String, Object> item) {
        var log = new TestLog();
        SpecTest.<List<String>>get(item, "steps", List.of()).forEach(log::step);
        SpecTest.<Map<String, String>>get(item, "sections", Map.of())
                .forEach((title, text) -> log.addReportSection(title, () -> text));
        var steps = SpecTest.<List<Map<String, Object>>>get(item, "failures", List.of());
        Consumer<Map<String, Object>> fail = it -> {
            var failure = failuresOf(() -> Softly.verify(it.get("actual"), (String) it.get("message"))
                            .isEqualTo(it.get("expected")))
                    .failures()
                    .get(0);
            log.record(false, failure.assertion(), failure.details(), failure.message(), failure.source());
        };
        steps.forEach(fail);
        String error = get(item, "error", null);
        var report = log.bugReport(
                        get(item, "test", ""),
                        get(item, "command", ""),
                        error == null ? null : new KeyError(error.replaceFirst("^KeyError: ", "")))
                .replaceAll("[\\d-]{10} [\\d:]{8} UTC", "{date} UTC")
                .replaceAll("(?m)^Checked at .*\\.$", "Checked at {place}.")
                .replaceAll("(?m)^(- \\*\\*(?:System|Runtime|Culture):\\*\\*) .+$", "$1 {system}");
        assertEquals(String.join("\n", SpecTest.<List<String>>get(item, "report", List.of())), report);
    }
}
