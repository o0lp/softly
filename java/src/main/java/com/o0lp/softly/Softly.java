package com.o0lp.softly;

import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.Optional;
import java.util.Set;
import java.util.concurrent.Callable;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.function.Consumer;

/**
 * Where checks start.
 *
 * <pre>{@code
 * import static com.o0lp.softly.Softly.verify;
 *
 * verify(response.status()).isEqualTo(201);
 * verify(cart.total(), "total").isGreaterThan(0);
 * }</pre>
 */
public final class Softly {
    private static final InheritableThreadLocal<TestLog> CURRENT = new InheritableThreadLocal<>();
    private static final Set<TestLog> RUNNING = ConcurrentHashMap.newKeySet();
    private static final List<Consumer<EndedTest>> END_HOOKS = new CopyOnWriteArrayList<>();
    private static volatile Options options = new Options();

    private Softly() {}

    /**
     * Starts checks on a value. The report shows the code of the value, such as {@code cart.total()}.
     *
     * @param <T> the type of the value
     * @param actual the value
     * @return the checks
     */
    public static <T> Check<T> verify(T actual) {
        var message = Sources.findCaller().flatMap(it -> Sources.codeOfArgument(it, "verify"));
        return new Check<>(actual, message.orElse("value"));
    }

    /**
     * Starts checks on a value, with words for the report.
     *
     * @param <T> the type of the value
     * @param actual the value
     * @param message what the value is, such as {@code total of the cart}
     * @return the checks
     */
    public static <T> Check<T> verify(T actual, String message) {
        return new Check<>(actual, message);
    }

    /**
     * Checks that code throws an exception, and returns it.
     *
     * @param <E> the type of the exception
     * @param expected the class of the exception, or one that it extends
     * @param run the code
     * @return the exception, or nothing when the check failed
     */
    public static <E extends Throwable> Optional<E> verifyThrows(Class<E> expected, Action<?> run) {
        return verifyThrows(expected, "", run);
    }

    /**
     * Checks that code throws an exception with a text in its message, and returns it.
     *
     * @param <E> the type of the exception
     * @param expected the class of the exception, or one that it extends
     * @param contains a part of the message
     * @param run the code
     * @return the exception, or nothing when it was another one or none
     */
    public static <E extends Throwable> Optional<E> verifyThrows(Class<E> expected, String contains, Action<?> run) {
        Throwable error = null;
        try {
            run.run();
        } catch (Throwable thrown) {
            error = thrown;
        }
        var wanted = expected.getSimpleName() + (contains.isEmpty() ? "" : " with " + Values.show(contains));
        var isExpected = expected.isInstance(error);
        if (error instanceof InterruptedException && !isExpected)
            Thread.currentThread().interrupt();
        var hasPassed = isExpected && String.valueOf(error.getMessage()).contains(contains);
        record(
                hasPassed,
                "verifyThrows",
                List.of(
                        new Failure.Detail("Expected", wanted),
                        new Failure.Detail("Actual", error == null ? "no exception" : error.toString())),
                "throws " + wanted);
        return isExpected ? Optional.of(expected.cast(error)) : Optional.empty();
    }

    /**
     * Collects the checks of a piece of code, and throws one error at its end when any failed.
     *
     * <p>Use it for a step whose failures must stop the test, or with a test framework that Softly has no setup for.
     *
     * @param <X> what the code throws
     * @param run the code
     * @throws X when the code throws it. The failed checks are then in its suppressed exceptions.
     * @throws SoftlyError when a check failed
     */
    public static <X extends Exception> void softScope(Action<X> run) throws X {
        var scope = startTest();
        try {
            run.run();
        } catch (Throwable error) {
            // Both have to be seen: what failed softly, and what ended the code.
            var failures = scope.log().failures();
            if (!failures.isEmpty()) error.addSuppressed(new SoftlyError(failures, null));
            throw error;
        } finally {
            leave(scope);
        }
        scope.log().throwIfFailed();
    }

    /**
     * Says what the test does next, so that somebody else can follow it. The bug report has the steps.
     *
     * @param description such as {@code Put two chairs in the cart}
     */
    public static void step(String description) {
        currentLog().ifPresent(it -> it.step(description));
    }

    /**
     * Adds evidence to the bug report, such as the last response.
     *
     * @param title the heading
     * @param read gives the text. It is only called when the test fails.
     */
    public static void addReportSection(String title, Callable<String> read) {
        currentLog().ifPresent(it -> it.addReportSection(title, read));
    }

    /**
     * Adds a line about the tested system to every bug report, such as its address or version.
     *
     * <p>Call it once before the tests run. The value is masked as all other text, but don't put secrets in it.
     *
     * @param name such as {@code Site}
     * @param value the value, or null to remove the line
     */
    public static void setEnvironment(String name, String value) {
        Build.setEnvironment(name, value);
    }

    /**
     * Changes the options for all following checks.
     *
     * @param change sets what is different, such as {@code it -> it.maxDetailLength(500)}
     * @return the options from before, for {@link #configure(Options)}
     */
    public static synchronized Options configure(Consumer<Options> change) {
        var before = options;
        var changed = new Options(before);
        change.accept(changed);
        options = changed;
        return before;
    }

    /**
     * Puts back options from before.
     *
     * @param before what {@link #configure(Consumer)} returned
     */
    public static synchronized void configure(Options before) {
        options = before;
    }

    static Options options() {
        return options;
    }

    /**
     * Whether a failed test gets a bug report. A tool can then skip collecting evidence for one.
     *
     * @return true, unless somebody turned the reports off
     */
    public static boolean reportsEnabled() {
        var setting = options.bugReports;
        return setting == null ? !Set.of("false", "0").contains(variable()) : setting;
    }

    /** Whether somebody asked for reports, also where the short list is usual. */
    static boolean reportsRequested() {
        var setting = options.bugReports;
        return setting == null ? Set.of("true", "1").contains(variable()) : setting;
    }

    private static String variable() {
        return Build.get("SOFTLY_BUG_REPORTS").toLowerCase(Locale.ROOT);
    }

    /**
     * The log that a check goes to now.
     *
     * @return the log, or nothing outside a test and a scope
     */
    public static Optional<TestLog> currentLog() {
        var log = CURRENT.get();
        if (log != null && !log.hasEnded) return Optional.of(log);
        // A thread of a pool that was there before the test. With one test at a time, there is no doubt.
        var running = new ArrayList<>(RUNNING);
        if (running.size() > 1)
            throw new IllegalStateException("Several tests run at the same time, so Softly can't tell to which one this"
                    + " thread belongs. Make the check in the thread of the test, or put softScope around it.");
        return running.stream().findFirst();
    }

    static void record(boolean hasPassed, String assertion, List<Failure.Detail> details, String message) {
        Optional<Source> source = hasPassed || !options.includeLocation ? Optional.empty() : Sources.findCaller();
        var log = currentLog();
        if (log.isPresent()) {
            log.get().record(hasPassed, assertion, details, message, source);
            return;
        }
        // Nobody would ever look at this log, so a failure stops here instead of getting lost.
        var own = new TestLog();
        own.record(hasPassed, assertion, details, message, source);
        own.throwIfFailed();
    }

    /**
     * Calls a function at the end of every test, for a tool that builds on Softly.
     *
     * @param hook gets the test
     * @return stops it
     */
    public static Runnable onTestEnd(Consumer<EndedTest> hook) {
        END_HOOKS.add(hook);
        return () -> END_HOOKS.remove(hook);
    }

    static void tell(EndedTest test) {
        END_HOOKS.forEach(it -> it.accept(test));
    }

    /**
     * Starts to collect the checks of a test, for the setup of a test framework of your own.
     *
     * @return the test, to end in the same thread
     */
    public static RunningTest startTest() {
        var test = new RunningTest(CURRENT.get());
        CURRENT.set(test.log());
        // A scope in a test isn't a second test for the threads that don't know theirs.
        if (test.outer == null || test.outer.hasEnded) RUNNING.add(test.log());
        return test;
    }

    static void leave(RunningTest test) {
        test.log().hasEnded = true;
        RUNNING.remove(test.log());
        if (CURRENT.get() != test.log()) return;
        if (test.outer == null) CURRENT.remove();
        else CURRENT.set(test.outer);
    }
}
