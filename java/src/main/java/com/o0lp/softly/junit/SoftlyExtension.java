package com.o0lp.softly.junit;

import com.o0lp.softly.RunningTest;
import com.o0lp.softly.Softly;
import com.o0lp.softly.TestCommand;
import org.junit.jupiter.api.extension.AfterEachCallback;
import org.junit.jupiter.api.extension.BeforeEachCallback;
import org.junit.jupiter.api.extension.ExtensionContext;
import org.junit.jupiter.api.extension.ExtensionContext.Namespace;
import org.opentest4j.TestAbortedException;

/**
 * Makes the tests of a class soft, with {@code @ExtendWith(SoftlyExtension.class)}.
 *
 * <p>For all tests, set {@code junit.jupiter.extensions.autodetection.enabled=true} in {@code junit-platform.properties}.
 * Checks in {@code @BeforeEach} and {@code @AfterEach} belong to the test.
 */
public final class SoftlyExtension implements BeforeEachCallback, AfterEachCallback {
    private static final Namespace NAMESPACE = Namespace.create(SoftlyExtension.class);

    /** Made by JUnit. */
    public SoftlyExtension() {}

    @Override
    public void beforeEach(ExtensionContext context) {
        context.getStore(NAMESPACE).put(context.getUniqueId(), Softly.startTest());
    }

    @Override
    public void afterEach(ExtensionContext context) {
        var test = context.getStore(NAMESPACE).remove(context.getUniqueId(), RunningTest.class);
        if (test == null) return;
        // A test that asks to be skipped has no error.
        var error = context.getExecutionException()
                .filter(it -> !(it instanceof TestAbortedException))
                .orElse(null);
        var type = context.getRequiredTestClass();
        var method = context.getRequiredTestMethod().getName();
        test.end(type.getName() + "." + method + round(context), TestCommand.of(type, method), error);
    }

    /** Which one it is of a test with parameters or repetitions. */
    private static String round(ExtensionContext context) {
        if (!context.getUniqueId().contains("[test-template-invocation:")) return "";
        var name = context.getDisplayName();
        return name.startsWith("[") ? " " + name : " (" + name + ")";
    }
}
