/** Makes every test of node:test soft. Run `node --import @o0lp/softly/node --test`, or import it in a test file. */

import { afterEach, beforeEach, type TestContext } from "node:test";
import { nameOption, relativePath, writeCommand } from "./command.ts";
import { type RunningTest, startTest } from "./log.ts";

const tests = new Map<string, RunningTest>();

beforeEach((context) => {
    const { fullName, filePath = "" } = context as TestContext;
    tests.set(fullName, startTest(`${relativePath(filePath)} > ${fullName}`));
});

afterEach((context) => {
    const { fullName, filePath = "", name, error } = context as TestContext;
    const test = tests.get(fullName);
    tests.delete(fullName);
    const options = `--import @o0lp/softly/node --test ${nameOption("--test-name-pattern", name)}`;
    const report = test?.end({
        command: writeCommand(`node ${options}`, filePath),
        // The runner packs the error of a test into one of its own.
        error: (error as { cause?: unknown } | null | undefined)?.cause ?? error ?? undefined,
    });
    // The runner shows the error itself, and has no other place for the report.
    if (report) console.error(report);
});
