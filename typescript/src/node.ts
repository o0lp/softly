/** Makes every test of node:test soft. Run `node --import @o0lp/softly/node --test`, or import it in a test file. */

import { beforeEach, type TestContext } from "node:test";
import { nameOption, relativePath, writeCommand } from "./command.ts";
import { startTest } from "./log.ts";

beforeEach((context) => {
    const test = context as TestContext;
    const { fullName, filePath = "", name } = test;
    const running = startTest(`${relativePath(filePath)} > ${fullName}`);
    // Not with afterEach, which the runner leaves out when an afterEach of the test itself throws an error.
    test.after(() => {
        const { error } = test;
        const options = `--import @o0lp/softly/node --test ${nameOption("--test-name-pattern", name)}`;
        const command = writeCommand(`node ${options}`, filePath);
        try {
            // The runner packs the error of a test into one of its own.
            const cause = (error as { cause?: unknown } | null | undefined)?.cause ?? error ?? undefined;
            const report = running.end({ command, error: cause });
            // The runner shows the error itself, and has no other place for the report.
            if (report) console.error(report);
        } catch (failed) {
            if (!error) throw failed;
            // The runner says nothing about a second error.
            console.error((failed as Error).message);
        }
    });
});
