package com.o0lp.softly;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.time.Instant;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Locale;
import java.util.function.UnaryOperator;
import java.util.regex.Pattern;
import java.util.stream.Collectors;

/**
 * Turns a failed test into a bug report that can be pasted into a work item without editing.
 *
 * <p>The report is the same in every language, see spec/reports.json.
 */
final class BugReport {
    static final String START = "===== BUG REPORT: copy everything below this line =====";
    static final String END = "===== END OF BUG REPORT =====";

    private static final int MAX_FAILURES = 20;
    private static final int MAX_STEPS_AT_EACH_END = 15;
    private static final int MAX_INLINE_LENGTH = 100;
    private static final int MAX_TITLE_LENGTH = 150;
    private static final int MAX_CAUSES = 5;
    /** Below these, a test has no calls of its own. The one that started the test framework is of no use. */
    private static final Pattern RUNNER =
            Pattern.compile("org\\.(?:junit\\.(?:platform|jupiter\\.engine)|testng\\.internal)\\.");

    private static final DateTimeFormatter TIME =
            DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss", Locale.ROOT).withZone(ZoneOffset.UTC);

    /** One failure in a report. The calls are null for a check. */
    record Problem(String summary, String expected, String actual, Source source, String calls) {}

    record Section(String title, String content) {}

    private final Build build = new Build();
    private final List<String> parts = new ArrayList<>();

    /** Writes the report. All texts are masked already, except the ones about the build. */
    static String write(
            List<Problem> problems,
            String test,
            String command,
            List<String> steps,
            List<Section> sections,
            UnaryOperator<String> clean) {
        var report = new BugReport();
        var parts = report.parts;
        parts.add("# " + writeTitle(shortName(test), problems));
        var failed = "- **Failed:** %s UTC".formatted(TIME.format(Instant.now()));
        parts.add(test.isEmpty() ? failed : "- **Test:** %s\n%s".formatted(Markdown.code(test), failed));
        report.addSteps(steps, command);
        report.addProblems(problems);
        for (var section : sections) {
            if (section.content.isEmpty()) continue;
            parts.add("## " + Markdown.singleLine(section.title));
            parts.add(Markdown.block(section.content));
        }
        parts.add("## Environment");
        parts.add(String.join("\n", report.build.describe(clean)));
        return String.join("\n\n", parts);
    }

    /** Describes what ended a test. The calls of the test framework say nothing about the bug. */
    static Problem describeError(Throwable error, UnaryOperator<String> clean) {
        var build = new Build();
        var frames = Arrays.asList(error.getStackTrace());
        var last = -1;
        Source source = null;
        for (var index = 0; index < frames.size(); index++) {
            if (last >= 0 && RUNNER.matcher(frames.get(index).getClassName()).lookingAt()) break;
            if (!Sources.isOwn(frames.get(index))) continue;
            last = index;
            if (source == null) source = Sources.toSource(frames.get(index));
        }
        var calls = frames.subList(0, last < 0 ? frames.size() : last + 1).stream()
                .map(it -> {
                    var place = Sources.toSource(it);
                    var line = place.line() < 1 ? "" : ":" + place.line();
                    return "at %s.%s (%s%s)"
                            .formatted(it.getClassName(), it.getMethodName(), build.shorten(place.file()), line);
                })
                .collect(Collectors.joining("\n"));
        var message = clean.apply(messageOf(error)).strip();
        return new Problem(
                "The test stopped with an error",
                "The test finishes without an error.",
                message.isEmpty() ? "(no message)" : message,
                source,
                clean.apply(calls));
    }

    private static String messageOf(Throwable error) {
        var text = new StringBuilder();
        var count = 0;
        for (var cause = error; cause != null && count <= MAX_CAUSES; cause = cause.getCause(), count++) {
            if (count > 0) text.append("\nCaused by: ");
            text.append(Values.typeName(cause));
            var message = cause.getMessage();
            if (message != null && !message.isBlank()) text.append(": ").append(message);
        }
        return text.toString();
    }

    /** Adds a report to a file, such as the job summary of GitHub, which gives each a copy button. */
    static void addToFile(Path file, String report) throws IOException {
        var fence = Markdown.fenceFor(report);
        var title = report.lines().findFirst().orElse("").replaceFirst("^[# ]+", "");
        var text = "### %s\n\n%smarkdown\n%s\n%s\n\n".formatted(title, fence, report, fence);
        // One write at the end of the file, so that the processes of a test run can share it.
        Files.writeString(file, text, StandardOpenOption.CREATE, StandardOpenOption.APPEND);
    }

    private static String writeTitle(String test, List<Problem> problems) {
        if (problems.isEmpty()) return test.isEmpty() ? "Test report" : test;
        var first = problems.get(0);
        var title = first.calls == null
                ? Markdown.singleLine(first.summary)
                : first.actual.lines().findFirst().orElse("");
        if (first.calls == null && isShort(first.expected) && isShort(first.actual))
            title += " (expected %s, but was %s)".formatted(first.expected, first.actual);
        title = Markdown.shorten(test.isEmpty() ? title : test + ": " + title, MAX_TITLE_LENGTH);
        return problems.size() == 1 ? title : "%s and %d more".formatted(title, problems.size() - 1);
    }

    private static boolean isShort(String value) {
        return value != null && !value.isEmpty() && value.length() <= 40 && !value.contains("\n");
    }

    /** Keeps the class and the method of "com.shop.CartTest.adds(1.5)". */
    private static String shortName(String test) {
        var rest = test.replaceFirst("(?s)^[^\\[(]*", "");
        var names = test.substring(0, test.length() - rest.length()).split("\\.", -1);
        var end = names.length;
        return String.join(".", Arrays.asList(names).subList(Math.max(0, end - 2), end)) + rest;
    }

    private void addSteps(List<String> steps, String command) {
        // A test that polls would otherwise fill the report with the same step.
        var lines = new ArrayList<String>();
        for (var index = 0; index < steps.size(); index++) {
            var start = index;
            while (index + 1 < steps.size() && steps.get(index + 1).equals(steps.get(start))) index++;
            var count = index - start + 1;
            lines.add(count == 1 ? steps.get(start) : "%s (%d times in a row)".formatted(steps.get(start), count));
        }
        if (!command.isEmpty())
            lines.add((lines.isEmpty() ? "Run the automated test: " : "To do all of this automatically, run the test: ")
                    + Markdown.code(command));
        if (lines.isEmpty()) return;
        var skipped = lines.size() - 2 * MAX_STEPS_AT_EACH_END;
        var numbered = new ArrayList<String>();
        for (var index = 0; index < lines.size(); index++) {
            if (skipped > 1 && index == MAX_STEPS_AT_EACH_END) {
                numbered.add("%d. (%d more steps, which are in the log of the test)".formatted(index + 1, skipped));
                index += skipped;
            }
            numbered.add("%d. %s".formatted(index + 1, lines.get(index)));
        }
        parts.add("## Steps to reproduce");
        parts.add(String.join("\n", numbered));
    }

    private void addProblems(List<Problem> problems) {
        if (problems.size() == 1) {
            var problem = problems.get(0);
            var label = problem.calls == null ? Markdown.singleLine(problem.summary) + ":" : null;
            if (problem.expected != null) {
                parts.add("## Expected result");
                addValue(label, problem.expected);
            }
            parts.add("## Actual result");
            addValue(label, problem.actual);
            addPlace(problem);
            return;
        }
        for (var index = 0; index < Math.min(problems.size(), MAX_FAILURES); index++) {
            var problem = problems.get(index);
            var summary = Markdown.shorten(Markdown.singleLine(problem.summary), MAX_TITLE_LENGTH);
            parts.add("## Failure %d of %d: %s".formatted(index + 1, problems.size(), summary));
            if (problem.expected != null) addValue("**Expected:**", problem.expected);
            addValue("**Actual:**", problem.actual);
            addPlace(problem);
        }
        if (problems.size() > MAX_FAILURES)
            parts.add("%d more failures are in the log of the test.".formatted(problems.size() - MAX_FAILURES));
    }

    private void addPlace(Problem problem) {
        var verb = problem.calls == null ? "Checked" : "Thrown";
        if (problem.source != null) parts.add("%s at %s.".formatted(verb, build.link(problem.source)));
        if (problem.calls != null && !problem.calls.isEmpty()) parts.add(Markdown.block(problem.calls));
    }

    private void addValue(String label, String text) {
        if (text.length() <= MAX_INLINE_LENGTH && !text.contains("\n")) {
            parts.add(label == null ? text : label + " " + Markdown.code(text));
            return;
        }
        if (label != null) parts.add(label);
        parts.add(Markdown.block(text));
    }
}
