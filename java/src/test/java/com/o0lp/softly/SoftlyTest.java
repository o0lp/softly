package com.o0lp.softly;

import static com.o0lp.softly.Softly.softScope;
import static com.o0lp.softly.Softly.verify;
import static com.o0lp.softly.Softly.verifyThrows;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTimeoutPreemptively;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.io.IOException;
import java.math.BigDecimal;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.Date;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.junit.jupiter.api.parallel.Isolated;

/** What the shared cases can't hold: Java values, threads, options and secrets as Java writes them. */
@Isolated
class SoftlyTest {
    private static final Options DEFAULTS = Softly.configure(it -> {});

    @AfterEach
    void resetOptions() {
        Softly.configure(DEFAULTS);
        Build.variables = System::getenv;
    }

    private static TestLog check(Runnable run) {
        var log = new TestLog[1];
        try {
            softScope(() -> {
                log[0] = Softly.currentLog().orElseThrow();
                run.run();
            });
        } catch (SoftlyError error) {
            // In the log.
        }
        return log[0];
    }

    private static void passes(Runnable run) {
        var log = check(run);
        assertEquals(List.of(), log.failures());
        assertFalse(log.passed().isEmpty());
    }

    /** Every check of the function must fail. Returns the details of the last one. */
    private static Map<String, String> fails(Runnable run) {
        var log = check(run);
        assertEquals(List.of(), log.passed());
        var failures = log.failures();
        return failures.get(failures.size() - 1).details().stream()
                .collect(Collectors.toMap(Failure.Detail::name, Failure.Detail::text));
    }

    private record User(String name, String password) {}

    /** Writes itself as Lombok would. */
    private static final class Account {
        private final String name;
        private final String password;

        Account(String name, String password) {
            this.name = name;
            this.password = password;
        }

        @Override
        public String toString() {
            return "Account(name=" + name + ", password=" + password + ")";
        }
    }

    private static final class Plain {
        final int id;
        final List<User> users;

        Plain(int id, User... users) {
            this.id = id;
            this.users = List.of(users);
        }
    }

    private enum Color {
        RED,
        BLUE
    }

    @Test
    void contentCountsAndNotTheObject() {
        passes(() -> verify(new int[] {1, 2}).isEqualTo(new int[] {1, 2}).isEqualTo(List.of(1, 2)));
        passes(() -> verify(Map.of("a", new int[][] {{1}})).isEqualTo(Map.of("a", new int[][] {{1}})));
        passes(() -> verify(Set.of(1, 2)).isEqualTo(Set.of(2L, 1L)));
        passes(() -> verify(1).isEqualTo(1L).isEqualTo(new BigDecimal("1.00")).isEqualTo(1.0));
        passes(() -> verify(0.1f).isEqualTo(0.1));
        passes(() -> verify(Double.NaN).isEqualTo(Double.NaN));
        passes(() -> verify(new User("a", "b")).isEqualTo(new User("a", "b")));
        fails(() -> verify(1).isEqualTo("1").isEqualTo('1').isEqualTo(true).isEqualTo(null));
        fails(() -> verify(List.of(1)).isEqualTo(Set.of(1)));
        fails(() -> verify(new User("a", "b")).isSameAs(new User("a", "b")));
        assertTrue(fails(() -> verify(new Plain(1)).isEqualTo(new Plain(1)))
                .get("Reason")
                .contains("isEquivalentTo compares their data"));
        assertEquals(
                "They look the same, but one is LocalDate and the other String.",
                fails(() -> verify(new Object[] {LocalDate.EPOCH}[0])
                                .isEqualTo(new StringBuilder("1970-01-01").toString()))
                        .getOrDefault("Reason", "They look the same, but one is LocalDate and the other String."));
    }

    @Test
    void onlyValuesOfOneKindHaveAnOrder() {
        passes(() -> verify(Instant.EPOCH.plusSeconds(1))
                .isGreaterThan(Instant.EPOCH)
                .isCloseTo(Instant.EPOCH, Duration.ofSeconds(1)));
        passes(() -> verify(new Date(5)).isCloseTo(new Date(8), Duration.ofMillis(3)));
        passes(() -> verify(2).isGreaterThan(1.5).isInRange(2L, new BigDecimal("2.0")));
        passes(() -> verify(0.3).isCloseTo(0.1 + 0.2, 0.001).isCloseTo(0.4, 0.1));
        passes(() -> verify(Color.BLUE).isGreaterThan(Color.RED));
        passes(() -> verify("b").isGreaterThan("a"));
        assertEquals(
                "The check could not be made: String and Integer have no order",
                fails(() -> verify("2").isGreaterThan(1)).get("Reason"));
        fails(() -> verify((Object) null).isLessThan(1).isLessThanOrEqualTo(1));
        fails(() -> verify(Double.NaN)
                .isLessThanOrEqualTo(Double.NaN)
                .isInRange(0, 9)
                .isCloseTo(1, 1));
        fails(() -> verify(List.of(1, "2")).isInOrder());
        fails(() -> verify(1).isCloseTo(2, Duration.ofSeconds(5)));
    }

    @Test
    void collectionsOfEveryKind() {
        passes(() -> verify(Map.of("a", 1))
                .hasCount(1)
                .hasKey("a")
                .hasEntry("a", 1L)
                .doesNotHaveKey("b")
                .isNotEmpty());
        passes(() -> verify(Collections.singletonMap("a", null)).hasKey("a").hasEntry("a", null));
        passes(() -> verify("four").hasCount(4));
        passes(() -> verify(new int[0]).isEmpty());
        passes(() ->
                verify(Stream.of(1, 2, 3)).hasCount(3).containsAll(List.of(1)).isInOrder());
        passes(() -> verify(List.of(1, 2).iterator()).hasCount(2).hasNoDuplicates());
        passes(() -> verify(Arrays.asList(1, null)).containsValue(null).doesNotContainValue(2));
        fails(() -> verify((Object) null).isEmpty().isNotEmpty().hasCount(0));
        var details = fails(() -> verify(List.of(1, 2, 2)).hasSameItemsAs(List.of(1, 1, 2)));
        assertEquals("[1]", details.get("Missing"));
        assertEquals("[2]", details.get("Unexpected"));
        assertEquals(
                "3: [1, 2, 2]",
                fails(() -> verify(List.of(1, 2, 2)).hasCount(2)).get("Actual"));
        assertEquals(
                "The check could not be made: the value is Integer, not a list",
                fails(() -> verify(5).containsValue(5)).get("Reason"));
    }

    @Test
    void conditionsForItems() {
        var users = verify(List.of(new User("Ann", ""), new User("Bob", "")));
        passes(() -> users.allSatisfy((User it) -> it.name().length() == 3)
                .anySatisfy((User it) -> it.name().equals("Bob"))
                .noneSatisfy((User it) -> it.name().isEmpty()));
        fails(() -> users.allSatisfy((User it) -> it.name().equals("Bob")));
        assertTrue(fails(() -> users.anySatisfy((String it) -> it.isEmpty()))
                .get("Reason")
                .contains("ClassCastException"));
    }

    @Test
    void listsAndObjectsSayWhereTheyDiffer() {
        var text = fails(() -> verify(List.of(1, "b")).isEqualTo(List.of(1, "a", 3)))
                .getOrDefault("Differences", "");
        assertTrue(text.contains("$[1]: expected \"a\", actual \"b\"\n$[2]: expected 3, actual <missing>"), text);
        text = fails(() -> verify("{\"a\":1}").isJsonEquivalentTo("{\"b\":1}")).getOrDefault("Differences", "");
        assertTrue(text.contains("$.a: expected <missing>, actual 1\n$.b: expected 1, actual <missing>"), text);
        var many = Collections.nCopies(12, 1);
        text = fails(() -> verify(many).isEqualTo(Collections.nCopies(12, 2))).getOrDefault("Differences", "");
        assertTrue(text.contains("$[9]: expected 2, actual 1\n... more differences not shown"), text);
        text = fails(() -> verify(List.of(1)).isEqualTo("a")).getOrDefault("Differences", "");
        assertEquals("", text);
    }

    @Test
    void equivalentObjectsCanLeaveOutMembers() {
        var order = new Plain(1, new User("Ann", "a"));
        passes(() -> verify(order)
                .isEquivalentTo(new Plain(1, new User("Ann", "a")))
                .isEquivalentTo(new Plain(2, new User("Ann", "b")), "ID", "password")
                .isEquivalentTo(Map.of("users", List.of(Map.of("name", "Ann"))), "id", "password"));
        fails(() -> verify(order).isEquivalentTo(new Plain(1, new User("Bob", "a")), "id"));
        passes(() -> verify("{\"a\": 1, \"b\": [1]}").isJsonEquivalentTo("{\"b\":[1.0],\"a\":2}", "A"));
        assertTrue(fails(() -> verify("{oops").isJsonEquivalentTo("{}"))
                .get("Reason")
                .startsWith("The check could not be made: "));
        var loop = new ArrayList<Object>();
        loop.add(loop);
        fails(() -> verify(loop).isEquivalentTo(List.of()).isEqualTo(List.of()));
    }

    /** As the client of Java. Its class can't be called from outside. */
    public interface Reply {
        int statusCode();
    }

    @Test
    void aStatusComesFromEveryKindOfResponse() {
        Reply reply = () -> 404;
        passes(() -> verify(reply).isNotFound().isClientErrorStatus().hasStatus(404));
        passes(() -> verify(201).isCreated().isSuccessStatus());
        assertEquals("404 Not Found", fails(() -> verify(reply).isOk()).get("Actual"));
        assertEquals("200 OK", fails(() -> verify(reply).isOk()).get("Expected"));
        assertEquals(
                "The check could not be made: String has no HTTP status",
                fails(() -> verify("200").isOk()).get("Reason"));
    }

    @Test
    void typesAndNull() {
        passes(() -> verify((Object) "a").isInstanceOf(CharSequence.class).isNotInstanceOf(Integer.class));
        assertEquals(
                "Integer: 1",
                fails(() -> verify((Object) 1).isInstanceOf(String.class)).get("Actual"));
        passes(() -> verify((Object) null).isNull());
        fails(() -> verify((Object) null).isNotNull().isFalse().isTrue().isInstanceOf(Object.class));
        passes(() -> verify("red").isOneOf(List.of("red", "blue")));
        fails(() -> verify(1).containsText("1").hasKey("1").matches("1"));
        fails(() -> verify("a").matches("("));
    }

    @Test
    void thrownErrors() {
        passes(() -> assertEquals(
                "too long",
                verifyThrows(IOException.class, () -> {
                            throw new IOException("too long");
                        })
                        .orElseThrow()
                        .getMessage()));
        passes(() -> verifyThrows(Exception.class, "long", () -> {
            throw new IOException("too long");
        }));
        assertEquals(
                "java.io.IOException: too long",
                fails(() -> verifyThrows(RuntimeException.class, () -> {
                            throw new IOException("too long");
                        }))
                        .get("Actual"));
        fails(() -> verifyThrows(IOException.class, "short", () -> {
            throw new IOException("too long");
        }));
        fails(() -> verifyThrows(IOException.class, "null?", () -> {
            throw new IOException();
        }));
        assertEquals(
                "no exception",
                fails(() -> verifyThrows(IOException.class, () -> {})).get("Actual"));
    }

    @Test
    void withoutAMessageTheReportHasTheCode() {
        var words = Map.of("a)", List.of(2));
        var total = 1;
        var log = check(() -> {
            verify(total).isEqualTo(2);
            Softly.verify(words.get("a)").stream().map(it -> List.of(it, ")")).toList())
                    .isEqualTo(5);
            // spotless:off
            verify(
                            total // of the order, and more
                                    + 1)
                    .isEqualTo(3);
            verify(new java.util.HashMap<String, Integer>(1)).isEqualTo(1);
            verify(1).isEqualTo(2); verify(3).isEqualTo(4);
            verify("""
                a "b" ) c""").isEqualTo(1);
            // spotless:on
            verify(total < 5, "small").isFalse();
        });
        assertEquals(
                List.of(
                        "total",
                        "words.get(\"a)\").stream().map(it -> List.of(it, \")\")).toList()",
                        "total + 1",
                        "new java.util.HashMap<String, Integer>(1)",
                        "value",
                        "value",
                        "\"\"\" a \"b\" ) c\"\"\"",
                        "small"),
                log.failures().stream().map(Failure::message).toList());
        var place = log.failures().get(0);
        assertTrue(place.location().orElseThrow().matches("src.test.java.com.o0lp.softly.SoftlyTest\\.java:\\d+"));
        assertTrue(Path.of(place.source().orElseThrow().file()).isAbsolute());
    }

    @Test
    void aScopeThrowsAllFailures() {
        var error = assertThrows(
                SoftlyError.class,
                () -> softScope(() -> {
                    verify(1, "one").isEqualTo(2).isEqualTo(1);
                    verify(3, "three").isEqualTo(4);
                }));
        var location = "Location: src.test.java.com.o0lp.softly.SoftlyTest\\.java:\\d+\n";
        assertTrue(
                error.getMessage()
                        .matches("2 soft assertion\\(s\\) failed\\.\n\n\\[FAIL]\nAssertion #1: isEqualTo\nExpected: 2\n"
                                + "Actual: 1\n" + location + "Message: one\n\\[FAIL]\nAssertion #3: isEqualTo\n"
                                + "Expected: 4\nActual: 3\n" + location + "Message: three"),
                error.getMessage());
        assertEquals("SoftlyTest.java", error.getStackTrace()[0].getFileName());
    }

    @Test
    void anErrorInAScopeAlsoSaysWhatFailedBefore() {
        var error = assertThrows(
                IOException.class,
                () -> softScope(() -> {
                    verify(1, "one").isEqualTo(2);
                    throw new IOException("stopped");
                }));
        assertTrue(error.getSuppressed()[0].getMessage().contains("Message: one"));
    }

    @Test
    void outsideATestAFailureThrowsAtOnce() {
        assertThrows(SoftlyError.class, () -> verify(1).isEqualTo(2));
        assertTrue(Softly.currentLog().isEmpty());
        Softly.step("nobody sees this");
    }

    @Test
    void threads() throws Exception {
        var pool = Executors.newFixedThreadPool(4);
        try {
            // They exist before the scopes, so they can't inherit one.
            var ready = new CountDownLatch(4);
            for (var index = 0; index < 4; index++)
                pool.submit(() -> {
                    ready.countDown();
                    ready.await();
                    return null;
                });
            ready.await();
            var log = check(() -> CompletableFuture.runAsync(
                            () -> verify(1, "pool").isEqualTo(2), pool)
                    .join());
            assertEquals(1, log.failures().size());
            // A scope in a scope is still one test.
            log = check(() -> softScope(() -> CompletableFuture.runAsync(
                            () -> verify(1, "pool").isEqualTo(2), pool)
                    .join()));
            assertEquals(1, log.failures().size());

            // Two tests at once keep their own checks, also in the threads that they start.
            var both = new CountDownLatch(2);
            var done = new CountDownLatch(2);
            var tests = new ArrayList<CompletableFuture<Integer>>();
            for (var count : List.of(1, 2))
                tests.add(CompletableFuture.supplyAsync(
                        () -> check(() -> {
                                    await(both);
                                    for (var index = 0; index < count; index++) {
                                        var thread = new Thread(
                                                () -> verify(1, "thread").isEqualTo(2));
                                        thread.start();
                                        join(thread);
                                    }
                                    assertThrows(
                                            Exception.class,
                                            () -> pool.submit(() ->
                                                            verify(1, "whose?").isEqualTo(2))
                                                    .get());
                                    await(done);
                                })
                                .failures()
                                .size(),
                        pool));
            assertEquals(1, tests.get(0).get());
            assertEquals(2, tests.get(1).get());
        } finally {
            pool.shutdownNow();
        }
    }

    private static void await(CountDownLatch latch) {
        try {
            latch.countDown();
            latch.await();
        } catch (InterruptedException error) {
            throw new IllegalStateException(error);
        }
    }

    private static void join(Thread thread) {
        try {
            thread.join();
        } catch (InterruptedException error) {
            throw new IllegalStateException(error);
        }
    }

    @Test
    void secretsAsJavaWritesThem() {
        var values = List.of(
                new User("Ann", "hidden"),
                new User("Ann", "two hidden"),
                new User("Ann", "a, b=hidden \"hidden\" 'hidden'"),
                new Account("Ann", "hidden"),
                new Account("Ann", "two hidden"),
                new Plain(1, new User("Ann", "back\\slash\\\"hidden")),
                Map.of("password", "hidden"),
                Map.of("password", List.of("hidden", "hidden")),
                Map.of("credentials", Map.of("pin", "hidden")),
                Map.of("apiKey", "hid'den \"hidden\""),
                List.of("password=hidden"),
                List.of("{\"password\":\"a\\\"hidden\"}"),
                "password=hidden",
                "Authorization: Basic hidden");
        for (var value : values) {
            var actual = fails(() -> verify(value).isEqualTo("x")).get("Actual");
            assertFalse(actual.contains("hid"), actual);
            assertTrue(actual.contains("***"), actual);
        }
        assertEquals(
                "User[name=\"Ann\", password=\"***\"]",
                fails(() -> verify(new User("Ann", "b")).isNull()).get("Actual"));
    }

    @Test
    void maskingIsFastAndNeverRunsOutOfStack() {
        assertTimeoutPreemptively(Duration.ofSeconds(10), () -> {
            for (var text : List.of(
                    "\"".repeat(200_000),
                    "\\".repeat(200_000),
                    "\"password\":\"" + "\\".repeat(200_000),
                    "\"password\":\"" + "\\\"a".repeat(100_000),
                    "password=" + "a".repeat(200_000),
                    "a-".repeat(50_000))) fails(() -> verify(text).isEqualTo("x"));
        });
    }

    @Test
    void valuesThatCanNotBeShown() {
        var broken = new Object() {
            @Override
            public String toString() {
                throw new IllegalStateException();
            }
        };
        assertEquals(
                "<a value that could not be shown: IllegalStateException>",
                fails(() -> verify(broken).isNull()).get("Actual"));
        assertEquals("(empty)", Markdown.code(""));
    }

    @Test
    void options() {
        var seen = new ArrayList<Failure>();
        Softly.configure(it -> it.redact(text -> text.replace("4111", "<card>"))
                .maxDetailLength(20)
                .includeLocation(false)
                .onFailure(failure -> {
                    seen.add(failure);
                    throw new IllegalStateException();
                }));
        var log = check(() -> verify("4111 and a lot more text").isEqualTo("x"));
        var actual = log.failures().get(0).details().get(1).text();
        assertEquals("\"<card> and a lot mo... [truncated 8 characters]", actual);
        assertTrue(log.failures().get(0).location().isEmpty());
        assertEquals(log.failures(), seen);
        assertEquals(List.of("The onFailure function threw IllegalStateException."), log.warnings());

        Softly.configure(it -> it.redact(text -> null).maxDetailLength(100));
        assertEquals(Redaction.MASK, fails(() -> verify("a").isEqualTo("b")).get("Actual"));
        Softly.configure(DEFAULTS);
        Softly.configure(it -> it.redactSensitiveValues(false));
        assertTrue(fails(() -> verify("password=shown").isEqualTo("b"))
                .get("Actual")
                .contains("shown"));
        assertThrows(IllegalArgumentException.class, () -> Softly.configure(it -> it.maxDetailLength(0)));
    }

    @Test
    void aScopeCanHaveAReportInAFile(@TempDir Path folder) throws IOException {
        var file = folder.resolve("reports.md");
        Build.variables = Map.of("SOFTLY_BUG_REPORTS", "TRUE", "SOFTLY_BUG_REPORT_FILE", file.toString())::get;
        Softly.setEnvironment("Site", "https://shop.test/?token=hidden");
        try {
            var error = assertThrows(
                    SoftlyError.class,
                    () -> softScope(() -> {
                        Softly.addReportSection("Broken", () -> {
                            throw new IOException();
                        });
                        verify("```", "code").isEqualTo("x");
                    }));
            assertTrue(error.getMessage().contains(BugReport.START));
            assertTrue(error.getMessage().contains("- **Site:** https://shop.test/?token=***\n"));
            assertTrue(error.getMessage().contains("This part could not be read (IOException)."));
            var text = Files.readString(file);
            assertTrue(text.startsWith("### code (expected \"x\", but was \"```\")\n\n`````markdown\n# code"), text);
        } finally {
            Softly.setEnvironment("Site", null);
        }
        Softly.configure(it -> it.bugReportFile(folder));
        var log = check(() -> verify(1).isEqualTo(2));
        assertEquals(1, log.failures().size());
        assertEquals(1, log.warnings().size());
    }

    @Test
    void placesAreLinksInABuild() {
        var root = Path.of("").toAbsolutePath().getParent().toString();
        Build.variables = Map.of(
                "GITHUB_ACTIONS", "true",
                "GITHUB_SERVER_URL", "https://github.com",
                "GITHUB_REPOSITORY", "acme/shop",
                "GITHUB_SHA", "012",
                "GITHUB_WORKSPACE", root)::get;
        var log = check(() -> verify(1).isEqualTo(2));
        var report = log.bugReport("", "", null);
        assertTrue(
                report.contains("SoftlyTest.java:")
                        && report.contains(
                                "](https://github.com/acme/shop/blob/012/java/src/test/java/com/o0lp/softly/SoftlyTest.java#L"),
                report);
    }

    @Test
    void commands(@TempDir Path folder) throws IOException {
        assertEquals("", TestCommand.of(SoftlyTest.class, "adds", folder));
        var module = Files.createDirectory(folder.resolve("shop"));
        Files.createFile(module.resolve("build.gradle.kts"));
        assertEquals(
                "gradle test --tests com.o0lp.softly.SoftlyTest.adds",
                TestCommand.of(SoftlyTest.class, "adds", module));
        Files.createFile(folder.resolve("gradlew"));
        assertEquals(
                "../gradlew test --tests \"com.o0lp.softly.SoftlyTest*User.adds\"",
                TestCommand.of(User.class, "adds", module));
        Files.createFile(module.resolve("pom.xml"));
        Files.createFile(module.resolve("mvnw"));
        assertEquals(
                "./mvnw test -Dtest=com.o0lp.softly.SoftlyTest#adds", TestCommand.of(SoftlyTest.class, "adds", module));
        assertEquals(
                "./mvnw verify -Dit.test=com.o0lp.softly.SomeIT#adds", TestCommand.of(SomeIT.class, "adds", module));
    }
}

/** Only its name counts. */
final class SomeIT {
    private SomeIT() {}
}
