package com.o0lp.softly;

import java.io.IOException;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Optional;
import java.util.concurrent.Callable;

/** The checks of one test, in order. Threads of the test can share it. */
public final class TestLog {
    private record Section(String title, Callable<String> read) {}

    private final List<Failure> failures = new ArrayList<>();
    private final List<String> passed = new ArrayList<>();
    private final List<String> warnings = new ArrayList<>();
    private final List<String> steps = new ArrayList<>();
    private final List<Section> sections = new ArrayList<>();
    volatile boolean hasEnded;

    /** Makes a log of your own. Checks don't write to it by themselves. */
    public TestLog() {}

    /**
     * The checks that failed.
     *
     * @return a copy of the list
     */
    public synchronized List<Failure> failures() {
        return List.copyOf(failures);
    }

    /**
     * One line for each check that passed.
     *
     * @return a copy of the list
     */
    public synchronized List<String> passed() {
        return List.copyOf(passed);
    }

    /**
     * What went wrong in a function of the options, or with the file of the reports.
     *
     * @return a copy of the list
     */
    public synchronized List<String> warnings() {
        return List.copyOf(warnings);
    }

    /**
     * The steps so far.
     *
     * @return a copy of the list
     */
    public synchronized List<String> steps() {
        return List.copyOf(steps);
    }

    /**
     * Says what the test does next, so that somebody else can follow it. The bug report has the steps.
     *
     * @param description such as {@code Put two chairs in the cart}
     */
    public synchronized void step(String description) {
        steps.add(clean(description.strip().replaceAll("\\s+", " ")));
    }

    /**
     * Adds evidence to the bug report, such as the last response.
     *
     * @param title the heading
     * @param read gives the text. It is only called when the test fails.
     */
    public synchronized void addReportSection(String title, Callable<String> read) {
        sections.add(new Section(title, read));
    }

    /**
     * Throws one error with every failure so far.
     *
     * <p>Its message is a short list, or a bug report when somebody asked for those with
     * {@link Options#bugReports(boolean)} or SOFTLY_BUG_REPORTS=true.
     *
     * @throws SoftlyError when a check failed
     */
    public synchronized void throwIfFailed() {
        if (!failures.isEmpty())
            throw new SoftlyError(failures, Softly.reportsRequested() ? publishReport("", "", null) : null);
    }

    /**
     * Writes the bug report of this test, for a test framework of your own.
     *
     * @param test the name of the test, such as {@code com.shop.CartTest.addsTax}, or an empty text
     * @param command runs only that test, or an empty text
     * @param error what ended the test, if that was not a check, or null
     * @return the report in Markdown
     */
    public synchronized String bugReport(String test, String command, Throwable error) {
        var problems = new ArrayList<BugReport.Problem>();
        for (var failure : failures) problems.add(toProblem(failure));
        if (error != null) {
            // Failures of a scope in the test, and those that were there when something else ended it.
            if (!addFailures(error, problems)) problems.add(BugReport.describeError(error, this::clean));
            for (var other : error.getSuppressed()) addFailures(other, problems);
        }
        var texts = new ArrayList<BugReport.Section>();
        for (var section : sections) texts.add(new BugReport.Section(section.title, read(section.read)));
        return BugReport.write(problems, clean(test), clean(command), steps, texts, this::clean);
    }

    /**
     * Writes the report between its lines, and adds it to the file of the build.
     *
     * @param test the name of the test, or an empty text
     * @param command runs only that test, or an empty text
     * @param error what ended the test, if that was not a check, or null
     * @return the report with the lines that say what to copy
     */
    public synchronized String publishReport(String test, String command, Throwable error) {
        var report = bugReport(test, command, error);
        var path = Softly.options().bugReportFile;
        var variable = Build.get("SOFTLY_BUG_REPORT_FILE");
        try {
            if (path != null || !variable.isEmpty())
                BugReport.addToFile(path == null ? Path.of(variable) : path, report);
        } catch (IOException | RuntimeException problem) {
            // A failed check matters more than its file.
            warnings.add("The bug report could not be added to its file (%s).".formatted(Values.typeName(problem)));
        }
        return "%s\n\n%s\n\n%s".formatted(BugReport.START, report, BugReport.END);
    }

    private String read(Callable<String> read) {
        try {
            var text = read.call();
            return text == null ? "" : clean(text).strip();
        } catch (Exception error) {
            return "This part could not be read (%s).".formatted(Values.typeName(error));
        }
    }

    private static boolean addFailures(Throwable error, List<BugReport.Problem> problems) {
        if (!(error instanceof SoftlyError softly) || softly.failures().isEmpty()) return false;
        for (var failure : softly.failures()) problems.add(toProblem(failure));
        return true;
    }

    private static BugReport.Problem toProblem(Failure failure) {
        String expected = null;
        var actual = new ArrayList<String>();
        for (var detail : failure.details()) {
            if (detail.name().equals("Expected")) expected = detail.text();
            else actual.add(detail.name().equals("Actual") ? detail.text() : detail.name() + ": " + detail.text());
        }
        var summary = failure.message().isEmpty() ? failure.assertion() : failure.message();
        return new BugReport.Problem(
                summary, expected, String.join("\n", actual), failure.source().orElse(null), null);
    }

    void record(
            boolean hasPassed,
            String assertion,
            List<Failure.Detail> details,
            String message,
            Optional<Source> source) {
        Failure failure;
        synchronized (this) {
            message = clean(message.strip().replaceAll("\\s+", " "));
            var number = passed.size() + failures.size() + 1;
            if (hasPassed) {
                passed.add("[PASS] Assertion #%d: %s - %s".formatted(number, assertion, message));
                return;
            }
            var location = source.map(it -> shortenPath(it.file()) + ":" + it.line());
            var cleaned = details.stream()
                    .map(it -> new Failure.Detail(it.name(), clean(it.text())))
                    .toList();
            failure = new Failure(number, assertion, cleaned, message, location, source);
            failures.add(failure);
        }
        var onFailure = Softly.options().onFailure;
        if (onFailure == null) return;
        try {
            onFailure.accept(failure);
        } catch (RuntimeException error) {
            synchronized (this) {
                warnings.add("The onFailure function threw %s.".formatted(Values.typeName(error)));
            }
        }
    }

    /** A path from the current folder is shorter, and leaves out the name of the user. */
    private static String shortenPath(String file) {
        try {
            var path = Path.of(file);
            var folder = Path.of("").toAbsolutePath();
            return path.startsWith(folder) ? folder.relativize(path).toString() : file;
        } catch (RuntimeException error) {
            return file;
        }
    }

    private String clean(String text) {
        var options = Softly.options();
        if (options.redactSensitiveValues) text = Redaction.mask(text);
        if (options.redact != null) {
            try {
                text = options.redact.apply(text);
                if (text == null) throw new NullPointerException();
            } catch (RuntimeException error) {
                warnings.add(
                        "The redact function failed (%s), so the text was masked.".formatted(Values.typeName(error)));
                text = Redaction.MASK;
            }
        }
        var more = text.length() - options.maxDetailLength;
        return more > 0
                ? "%s... [truncated %d characters]".formatted(text.substring(0, options.maxDetailLength), more)
                : text;
    }
}
