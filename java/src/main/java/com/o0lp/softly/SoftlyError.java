package com.o0lp.softly;

import java.util.List;
import java.util.stream.Collectors;

/** The failed checks of a test. */
public final class SoftlyError extends AssertionError {
    static final String HEADING = "soft assertion(s) failed.";
    private static final long serialVersionUID = 1;

    private final transient List<Failure> failures;

    SoftlyError(List<Failure> failures, String report) {
        super(write(failures, report));
        this.failures = List.copyOf(failures);
        // The way through the test framework says nothing about the bug, and hides the line that does.
        setStackTrace(failures.stream()
                .flatMap(it -> it.source().stream())
                .limit(1)
                .map(Source::frame)
                .toArray(StackTraceElement[]::new));
    }

    private static String write(List<Failure> failures, String report) {
        // Something else ended the test, and the test framework shows that itself.
        if (failures.isEmpty()) return "The bug report of this test.\n\n" + report;
        var list = failures.stream().map(Failure::toString).collect(Collectors.joining("\n"));
        return failures.size() + " " + HEADING + "\n\n" + (report == null ? list : report);
    }

    /**
     * The checks that failed.
     *
     * @return the failures in their order, or nothing when only something else ended the test
     */
    public List<Failure> failures() {
        return failures == null ? List.of() : failures;
    }
}
