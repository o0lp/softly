package com.o0lp.softly;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.junit.platform.engine.discovery.DiscoverySelectors.selectClass;

import com.o0lp.softly.examples.JupiterExample;
import com.o0lp.softly.examples.TestNgExample;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.parallel.Isolated;
import org.junit.platform.testkit.engine.EngineTestKit;
import org.junit.platform.testkit.engine.EventType;
import org.testng.ITestListener;
import org.testng.ITestResult;
import org.testng.TestNG;

/** Runs the examples with JUnit and TestNG, and reads what a person would see. */
@Isolated
class RunnersTest {
    private static final String COMMAND = "`mvn test -Dtest=com.o0lp.softly.examples.";

    private final List<EndedTest> ended = new ArrayList<>();
    private Runnable stop;
    private Options before;

    @BeforeEach
    void start() {
        // On GitHub, the places in a report would be links.
        Build.variables = name -> null;
        stop = Softly.onTestEnd(ended::add);
        before = Softly.configure(it -> it.bugReports(true));
    }

    @AfterEach
    void stop() {
        Build.variables = System::getenv;
        stop.run();
        Softly.configure(before);
    }

    private static Map<String, Throwable> runJupiter() {
        var results = EngineTestKit.engine("junit-jupiter")
                .configurationParameter("junit.jupiter.execution.parallel.enabled", "false")
                .selectors(selectClass(JupiterExample.class))
                .execute();
        var errors = new TreeMap<String, Throwable>();
        results.testEvents()
                .filter(it -> it.getType() == EventType.FINISHED)
                .forEach(it -> errors.put(
                        it.getTestDescriptor().getUniqueId().getLastSegment().getValue(),
                        it.getRequiredPayload(org.junit.platform.engine.TestExecutionResult.class)
                                .getThrowable()
                                .orElse(null)));
        return errors;
    }

    private static List<ITestResult> runTestNg(Class<?>... types) {
        var results = new ArrayList<ITestResult>();
        var runner = new TestNG(false);
        runner.setVerbose(0);
        runner.setTestClasses(types);
        // TestNG finds the listener itself, as in a project.
        runner.addListener(new ITestListener() {
            @Override
            public void onTestSuccess(ITestResult result) {
                results.add(result);
            }

            @Override
            public void onTestFailure(ITestResult result) {
                results.add(result);
            }

            @Override
            public void onTestSkipped(ITestResult result) {
                results.add(result);
            }
        });
        runner.addListener(new org.testng.IConfigurationListener() {
            @Override
            public void onConfigurationFailure(ITestResult result) {
                results.add(result);
            }
        });
        runner.run();
        return results;
    }

    private static void assertContains(String text, String... parts) {
        for (var part : parts) assertTrue(text.contains(part), () -> part + " is not in\n" + text);
    }

    @Test
    void jupiter() {
        var errors = runJupiter();
        assertEquals(null, errors.get("passes()"));
        var twice = errors.get("failsTwice()").getMessage();
        assertContains(
                twice,
                "3 soft assertion(s) failed.\n\n===== BUG REPORT",
                "# JupiterExample.failsTwice: total (expected 108, but was 100) and 2 more",
                "1. Open the shop\n2. To do all of this automatically, run the test: ",
                COMMAND + "JupiterExample#failsTwice`",
                "## Failure 2 of 3: total + 1",
                "Checked at `java/src/test/java/com/o0lp/softly/examples/JupiterExample.java:",
                "## Failure 3 of 3: door",
                "{\"token\":\"***\"}");
        assertEquals(
                "JupiterExample.java",
                errors.get("failsTwice()").getStackTrace()[0].getFileName());

        var stopped = errors.get("stops()");
        assertEquals(IllegalStateException.class, stopped.getClass());
        var report = stopped.getSuppressed()[0].getMessage();
        assertContains(
                report,
                "Failure 1 of 2: before",
                "IllegalStateException: password=***\nCaused by: RuntimeException: no cart",
                "at com.o0lp.softly.examples.JupiterExample.stops (java/src/test/java/com/");
        assertFalse(report.contains("org.junit"), report);

        report = errors.get("onlyStops()").getSuppressed()[0].getMessage();
        assertContains(
                report, "The bug report of this test.", "# JupiterExample.onlyStops: IllegalStateException: no cart");

        var scoped = errors.get("stopsInAScope()");
        report = scoped.getSuppressed()[0].getMessage();
        assertContains(report, "# JupiterExample.stopsInAScope: signed in (expected 2, but was 1)\n");

        assertEquals(0, errors.get("checksInAPool()").getSuppressed().length);
        assertContains(errors.get("checksInAPool()").getMessage(), "in a pool");
        assertContains(
                errors.get("isFull()").getMessage(),
                "`mvn test \"-Dtest=com.o0lp.softly.examples.JupiterExample?Cart#isFull\"`");
        var names = ended.stream().map(EndedTest::name).toList();
        assertEquals(errors.size(), names.size());
        assertTrue(
                names.contains("com.o0lp.softly.examples.JupiterExample.adds [1] 1.5")
                        || names.toString().contains("adds [1] price"),
                names::toString);
        var skipped = ended.stream()
                .filter(it -> it.name().endsWith("skips"))
                .findFirst()
                .orElseThrow();
        assertTrue(skipped.report().isEmpty());
        assertTrue(Softly.currentLog().isEmpty());
    }

    @Test
    void jupiterWithoutReports() {
        Softly.configure(it -> it.bugReports(false));
        var errors = runJupiter();
        assertContains(
                errors.get("failsTwice()").getMessage().replace('\\', '/'),
                "[FAIL]\nAssertion #2: isEqualTo\nExpected: 108\nActual: 100\nLocation: src/test/java/");
        assertEquals(0, errors.get("onlyStops()").getSuppressed().length);
        assertContains(errors.get("stops()").getSuppressed()[0].getMessage(), "[FAIL]");
    }

    @Test
    void testNg() {
        var results = new TreeMap<String, ITestResult>();
        for (var result : runTestNg(TestNgExample.class))
            results.put(result.getName() + List.of(result.getParameters()), result);
        assertEquals(ITestResult.SUCCESS, results.get("passes[]").getStatus());
        assertEquals(ITestResult.SUCCESS, results.get("expectsAnError[]").getStatus());
        assertEquals(ITestResult.SUCCESS, results.get("adds[2.0]").getStatus());
        assertEquals(ITestResult.SKIP, results.get("skips[]").getStatus());
        for (var name : List.of("failsTwice[]", "expectsAnErrorAndFails[]", "adds[1.5]", "hasALimit[]")) {
            assertEquals(ITestResult.FAILURE, results.get(name).getStatus(), name);
            assertEquals(SoftlyError.class, results.get(name).getThrowable().getClass(), name);
        }
        assertContains(
                results.get("failsTwice[]").getThrowable().getMessage(),
                "# TestNgExample.failsTwice: total (expected 108, but was 100) and 1 more",
                "1. Open the shop\n",
                COMMAND + "TestNgExample#failsTwice`");
        assertContains(results.get("adds[1.5]").getThrowable().getMessage(), "# TestNgExample.adds(1.5): price");
        var stopped = results.get("stops[]").getThrowable();
        assertEquals(IllegalStateException.class, stopped.getClass());
        assertContains(
                stopped.getSuppressed()[0].getMessage(), "Failure 1 of 2: before", "Failure 2 of 2: The test stopped");
        assertTrue(Softly.currentLog().isEmpty());
    }

    @Test
    void testNgSetups() {
        var broken = runTestNg(TestNgExample.Broken.class);
        assertEquals(
                List.of("open", "neverRuns"),
                broken.stream().map(ITestResult::getName).toList());
        assertContains(broken.get(0).getThrowable().getSuppressed()[0].getMessage(), "ready", "no shop");
        assertTrue(Softly.currentLog().isEmpty());

        var cleanup = runTestNg(TestNgExample.Cleanup.class);
        assertEquals(
                List.of("passes", "close"),
                cleanup.stream().map(ITestResult::getName).toList());
        assertContains(cleanup.get(1).getThrowable().getMessage(), "2 soft assertion(s) failed.");
    }
}
