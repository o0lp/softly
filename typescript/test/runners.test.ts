import assert from "node:assert/strict";
import { execFile } from "node:child_process";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";
import { describe, test } from "node:test";
import { fileURLToPath } from "node:url";

/** Runs a few tests that fail on purpose, with each test runner that has a setup. */

const root = fileURLToPath(new URL("..", import.meta.url));
const { resolve } = createRequire(import.meta.url);
const bin = (name: string, file: string) => join(dirname(resolve(`${name}/package.json`)), file);

function run(...args: string[]): Promise<string> {
    // The variables of node:test would tell the inner run that it is a part of this one.
    const { NODE_TEST_CONTEXT: _, GITHUB_ACTIONS: __, FORCE_COLOR: ___, ...env } = process.env;
    const options = { cwd: root, env: { ...env, NO_COLOR: "1", CI: "1" } };
    return new Promise((done) =>
        execFile(process.execPath, args, options, (error, output, errors) => {
            done(`${output}\n${errors}\nexit code ${error?.code ?? 0}`.replace(/^ {2,4}/gm, ""));
        }),
    );
}

/** The report of one test. */
function reportOf(output: string, title: string): string {
    const start = output.indexOf(`# ${title}`);
    assert(start >= 0, `There is no report of '${title}' in this output:\n${output}`);
    return output.slice(start, output.indexOf("===== END", start));
}

function has(text: string, ...parts: string[]): void {
    for (const part of parts) assert(text.includes(part), `'${part}' is not in this text:\n${text}`);
}

describe("runners", { concurrency: true }, () => {
    test("Vitest", async () => {
        const output = await run(bin("vitest", "vitest.mjs"), "run", "-c", "test/runners/vitest.config.ts");
        has(output, "5 failed | 2 passed", "exit code 1");
        const report = reportOf(
            output,
            "cart (new) > adds $tax: order total (expected 108, but was 100) and 2 more",
        );
        has(
            report,
            "- **Test:** `test/runners/cart.vitest.ts > cart (new) > adds $tax`",
            '1. Open order 42\n2. To do all of this automatically, run the test: `npx vitest run test/runners/cart.vitest.ts -t "cart .new..*adds .tax"`',
            "test/runners/cart.vitest.ts:17`",
            "## Failure 2 of 3: throws RangeError",
            "**Actual:** `TypeError: no cart`",
            "## Failure 3 of 3: order.items.map((item) => item.length)",
            "**Actual:** `2: [ 3, 5 ]`",
            '## Order\n\n```text\n{"total":100,"items":["pen","paper"],"password":"***"}\n```',
        );
        has(
            reportOf(output, "cart (new) > stops with an error: order.total"),
            "## Failure 2 of 2: The test stopped with an error",
            "**Actual:** `AssertionError: expected 100 to be 2",
        );
        has(reportOf(output, "cart (new) > only an error"), "AssertionError: expected 100 to be 3");
        has(reportOf(output, "a check in a hook > counts"), "order.total: `4`");
        // Vitest leaves out the hooks behind one that fails.
        has(
            reportOf(output, "a hook that fails > still reports: order.total"),
            "**Expected:** `5`",
            "RangeError: no browser",
        );
        // The command in the report runs that test, and no other one.
        const command = /`npx vitest (run [^`]*-t )"([^`"]*)"`/.exec(report);
        assert(command);
        const args = [...command[1]!.trim().split(" "), command[2]!, "-c", "test/runners/vitest.config.ts"];
        has(await run(bin("vitest", "vitest.mjs"), ...args), "1 failed | 6 skipped");
    });

    test("Vitest without isolation", async () => {
        // Then all files share the modules of a package, and each still needs its hooks.
        const args = ["run", "-c", "test/runners/shared/vitest.config.ts", "--no-isolate", "--maxWorkers=1"];
        const output = await run(bin("vitest", "vitest.mjs"), ...args);
        has(output, "2 failed (2)");
        has(reportOf(output, "one > is soft"), "## Failure 2 of 2");
        has(reportOf(output, "two > is soft"), "## Failure 2 of 2");
    });

    test("Jest", async () => {
        const output = await run(bin("jest", "bin/jest.js"), "-c", "test/runners/jest.config.cjs");
        has(output, "3 failed, 2 passed", "exit code 1");
        has(
            reportOf(
                output,
                "cart.jest > cart (new) adds $tax: order total (expected 108, but was 100) and 1 more",
            ),
            'npx jest test/runners/cart.jest.cjs -t "cart .new. adds .tax"',
            "1. Open order 42",
            "test/runners/cart.jest.cjs:15`",
            "## Failure 2 of 2: order.items",
        );
        has(output, "Expected: 2");
        reportOf(output, "cart.jest > cart (new) stops with an error: order.total (expected 1, but was 100)");
        reportOf(
            output,
            "cart.jest > a hook that fails still reports: order.total (expected 5, but was 100)",
        );
    });

    test("Playwright", async () => {
        const output = await run(bin("@playwright/test", "cli.js"), "test", "-c", "test/runners");
        has(output, "3 failed", "1 passed", "exit code 1");
        has(
            reportOf(output, "cart (new) > adds $tax: order total (expected 108, but was 100) and 1 more"),
            'npx playwright test test/runners/cart.playwright.ts:10 --project="api"',
            "1. Open order 42",
            "test/runners/cart.playwright.ts:12`",
        );
        has(
            reportOf(output, "cart (new) > stops with an error: order.total"),
            "\nError: expect(received).toBe(expected)",
        );
        has(output, "attachment #1: bug-report.md", "# cart (new) > only an error: Error: expect(received)");
    });

    test("node:test", async () => {
        const setup = ["--import", "@o0lp/softly/node", "--test", "--test-reporter=spec"];
        const output = await run(...setup, "test/runners/cart.node.ts");
        has(output, "pass 2\n", "fail 7\n", "exit code 1");
        has(
            reportOf(output, "cart (new) > adds $tax: order total (expected 108, but was 100) and 1 more"),
            'node --import @o0lp/softly/node --test --test-name-pattern "adds .tax" test/runners/cart.node.ts',
            "1. Open order 42",
            "test/runners/cart.node.ts:14`",
        );
        has(reportOf(output, "cart (new) > only an error"), "100 !== 2");
        // A test inside another one has its own checks.
        has(reportOf(output, "outer > inner: order.total"), "order.total: `5`");
        has(reportOf(output, "cart (new) > outer: order.total"), "order.total: `6`");
        // The runner says nothing about the second error of a test, and leaves out the hooks behind one that fails.
        has(
            reportOf(output, "a hook that fails > still reports"),
            "**Expected:** `5`",
            "RangeError: no browser",
        );
        has(output, "Several tests run at the same time");
    });
});
