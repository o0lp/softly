package com.o0lp.softly;

import java.util.List;
import java.util.Optional;

/** One test of a test framework, for a setup of your own. See {@link Softly#startTest}. */
public final class RunningTest {
    private final TestLog log = new TestLog();
    final TestLog outer;

    RunningTest(TestLog outer) {
        this.outer = outer;
    }

    /**
     * The checks of the test.
     *
     * @return the log
     */
    public TestLog log() {
        return log;
    }

    /**
     * Ends the test in the thread that started it, and throws one error when a check failed.
     *
     * <p>When only something else failed, that is thrown too, with nothing but the bug report. The test framework shows
     * it beside the error that ended the test. Without bug reports, nothing is thrown then.
     *
     * @param name the class and the method, such as {@code com.shop.CartTest.addsTax}
     * @param command runs only that test, or an empty text
     * @param error what ended the test, if that was not a check, or null
     * @throws SoftlyError when the test failed
     */
    public void end(String name, String command, Throwable error) {
        Softly.leave(this);
        List<Failure> failures = log.failures();
        var hasFailed = !failures.isEmpty() || error != null;
        var report = hasFailed && Softly.reportsEnabled() ? log.publishReport(name, command, error) : null;
        Softly.tell(new EndedTest(name, log, Optional.ofNullable(report)));
        if (!failures.isEmpty() || report != null) throw new SoftlyError(failures, report);
    }
}
