/** Makes every Jest test soft. Add "@o0lp/softly/jest" to `setupFilesAfterEnv`. */

import { nameOption, relativePath, writeCommand } from "./command.ts";
import { type RunningTest, startTest } from "./log.ts";

interface JestGlobals {
    beforeEach?: (hook: () => void) => void;
    afterEach?: (hook: () => void) => void;
    expect?: { getState(): { currentTestName?: string; testPath?: string } };
}

const { beforeEach, afterEach, expect } = globalThis as JestGlobals;
if (!beforeEach || !afterEach || !expect)
    throw new Error("@o0lp/softly/jest belongs in setupFilesAfterEnv of the configuration of Jest.");

let running: RunningTest | undefined;
let command = "";

beforeEach(() => {
    const { currentTestName = "", testPath = "" } = expect.getState();
    command = writeCommand("npx jest", testPath, nameOption("-t", currentTestName));
    running = startTest(`${relativePath(testPath)} > ${currentTestName}`);
});

afterEach(() => {
    const test = running;
    running = undefined;
    // Jest doesn't say here whether the test itself threw an error, and shows that one beside the report.
    test?.end({ command });
});
