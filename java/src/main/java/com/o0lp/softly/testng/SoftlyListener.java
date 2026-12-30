package com.o0lp.softly.testng;

import com.o0lp.softly.RunningTest;
import com.o0lp.softly.Softly;
import com.o0lp.softly.SoftlyError;
import com.o0lp.softly.TestCommand;
import java.util.Arrays;
import java.util.stream.Collectors;
import org.testng.IInvokedMethod;
import org.testng.IInvokedMethodListener;
import org.testng.ITestNGMethod;
import org.testng.ITestResult;

/**
 * Makes every TestNG test soft. TestNG finds it by itself, so there is nothing to set up.
 *
 * <p>Checks in {@code @BeforeMethod} belong to the test that follows. Each other method for the setup or the cleanup has
 * its own checks, because TestNG ends the test before it calls {@code @AfterMethod}.
 */
public final class SoftlyListener implements IInvokedMethodListener {
    private static final ThreadLocal<RunningTest> RUNNING = new ThreadLocal<>();

    /** Made by TestNG. */
    public SoftlyListener() {}

    @Override
    public void beforeInvocation(IInvokedMethod method, ITestResult result) {
        if (RUNNING.get() == null) RUNNING.set(Softly.startTest());
    }

    @Override
    public void afterInvocation(IInvokedMethod method, ITestResult result) {
        var test = RUNNING.get();
        if (test == null) return;
        // An error that the test expects isn't one, and a test that asks to be skipped has none.
        var hasError = result.getStatus() == ITestResult.FAILURE;
        var called = method.getTestMethod();
        if (called.isBeforeMethodConfiguration() && !hasError) return;
        RUNNING.remove();
        var error = hasError ? result.getThrowable() : null;
        var command = called.isTest() ? TestCommand.of(called.getRealClass(), called.getMethodName()) : "";
        try {
            test.end(nameOf(called, result), command, error);
        } catch (SoftlyError failed) {
            if (error == null) {
                result.setThrowable(failed);
                result.setStatus(ITestResult.FAILURE);
            } else error.addSuppressed(failed);
        }
    }

    private static String nameOf(ITestNGMethod method, ITestResult result) {
        var name = method.getRealClass().getName() + "." + method.getMethodName();
        var values = result.getParameters();
        if (!method.isTest() || values == null || values.length == 0) return name;
        return name + Arrays.stream(values).map(String::valueOf).collect(Collectors.joining(", ", "(", ")"));
    }
}
