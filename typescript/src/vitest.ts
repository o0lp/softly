/** Makes every Vitest test soft. Add "@o0lp/softly/vitest" to `setupFiles`. */

// Vitest can't be used from CommonJS, so this file is an ES module. It has to share the rest of the package.
import { startTest } from "@o0lp/softly";
import { nameOption, relativePath, writeCommand } from "@o0lp/softly/command";
import { beforeEach, type TestContext } from "vitest";

/** The names of the groups and of the test, from the outside in. */
function namesOf({ name, suite }: Pick<TestContext["task"], "name" | "suite">): string[] {
    return [...(suite ? namesOf(suite) : []), name];
}

beforeEach(({ task, onTestFinished }) => {
    const test = startTest([relativePath(task.file.filepath), ...namesOf(task)].join(" > "));
    // Not with afterEach, which Vitest leaves out when an afterEach of the test itself throws an error.
    onTestFinished(() => {
        const command = writeCommand(
            "npx vitest run",
            task.file.filepath,
            nameOption("-t", ...namesOf(task)),
        );
        const report = test.end({ command, error: task.result?.errors?.[0] });
        // Vitest shows the error itself, and has no other place for the report.
        if (report) console.error(report);
    });
});
