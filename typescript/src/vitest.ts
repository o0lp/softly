/** Makes every Vitest test soft. Add "@o0lp/softly/vitest" to `setupFiles`. */

// Vitest can't be used from CommonJS, so this file is an ES module. It has to share the rest of the package.
import { startTest, type RunningTest } from "@o0lp/softly";
import { nameOption, relativePath, writeCommand } from "@o0lp/softly/command";
import { afterEach, beforeEach, type TestContext } from "vitest";

const tests = new Map<string, RunningTest>();

/** The names of the groups and of the test, from the outside in. */
function namesOf({ name, suite }: Pick<TestContext["task"], "name" | "suite">): string[] {
    return [...(suite ? namesOf(suite) : []), name];
}

beforeEach(({ task }) => {
    tests.set(task.id, startTest([relativePath(task.file.filepath), ...namesOf(task)].join(" > ")));
});

afterEach(({ task }) => {
    const test = tests.get(task.id);
    tests.delete(task.id);
    const name = namesOf(task).join(" ");
    const command = writeCommand("npx vitest run", task.file.filepath, nameOption("-t", name));
    const report = test?.end({ command, error: task.result?.errors?.[0] });
    // Vitest shows the error itself, and has no other place for the report.
    if (report) console.error(report);
});
