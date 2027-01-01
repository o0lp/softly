import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { Check, SoftlyError, softScope, TestLog, verify } from "../src/index.ts";

/** Runs the cases of the spec folder, which the Softly of every language must pass. */
function read(name: string): any {
    return JSON.parse(readFileSync(new URL(`../../spec/${name}.json`, import.meta.url), "utf8"));
}

const checks = read("checks");
const { names, instead, notYet, own } = checks.typescript;

function failuresOf(run: () => unknown): SoftlyError {
    try {
        softScope(run);
    } catch (error) {
        assert(error instanceof SoftlyError);
        return error;
    }
    throw new Error("The check passed.");
}

for (const { check, actual, args, pass } of read("assertions"))
    test(`${check} of ${JSON.stringify(actual)} with ${JSON.stringify(args)}`, (context) => {
        if (!names[check]) return context.skip(instead[check] ?? "not yet");
        const all = check === "IsJsonEquivalentTo" && args[1] ? [args[0], { ignoreMembers: args[1] }] : args;
        let log = new TestLog();
        try {
            softScope((own) => {
                log = own;
                (verify(actual) as any)[names[check]](...all);
            });
        } catch (error) {
            assert(error instanceof SoftlyError);
        }
        assert.deepEqual([log.passed.length, log.failures.length], pass ? [1, 0] : [0, 1]);
    });

const { secret, masked, readable, exact } = read("redaction");
for (const text of masked)
    test(`masked: ${text}`, () => {
        for (const value of [text, { text }, [text], new Map([["text", text]])]) {
            const { message } = failuresOf(() => verify(value as unknown).isEqualTo("something else"));
            assert(!message.includes(secret), message);
            assert(message.includes("***"));
        }
    });

for (const text of readable)
    test(`readable: ${text}`, () => {
        assert(failuresOf(() => verify(text).isEqualTo("something else")).message.includes(text));
    });

for (const { text, result } of exact)
    test(`masked exactly: ${text}`, () => {
        const log = new TestLog();
        log.addReportSection("Command", () => text);
        const report = log.bugReport().replaceAll("\r\n", "\n");
        assert(report.includes(`\n${result.replaceAll("\r\n", "\n")}\n`), report);
    });

for (const { name, actual, expected, ignore = [], differences } of read("differences"))
    test(`differences: ${name}`, () => {
        const { message } = failuresOf(() =>
            verify(actual).isEquivalentTo(expected, { ignoreMembers: ignore }),
        );
        assert(message.includes(`\nDifferences: ${differences.join("\n")}\n`), message);
    });

test("every check of C# has an answer, and every name exists", () => {
    assert.deepEqual(
        [...Object.keys(names), ...Object.keys(instead), ...notYet].sort(),
        checks.csharp.toSorted(),
    );
    const all = Object.getOwnPropertyNames(Check.prototype).filter((name) => name !== "constructor");
    const listed = new Set([...Object.values<string>(names), ...own]);
    assert.deepEqual([...all, "verifyRejects", "verifyThrows"].sort(), [...listed].sort());
});

const build = {
    GITHUB_ACTIONS: "true",
    GITHUB_SERVER_URL: "https://github.com",
    GITHUB_REPOSITORY: "acme/shop",
    GITHUB_REF_NAME: "main",
    GITHUB_HEAD_REF: "",
    GITHUB_SHA: "0123456",
    GITHUB_RUN_ID: "42",
};

for (const item of read("reports"))
    test(`report: ${item.name}`, () => {
        const before = { ...process.env };
        Object.assign(process.env, build);
        try {
            const log = new TestLog();
            for (const step of item.steps ?? []) log.step(step);
            for (const [title, text] of Object.entries<string>(item.sections ?? {}))
                log.addReportSection(title, () => text);
            for (const { actual, message, expected } of item.failures ?? [])
                log.failures.push(...failuresOf(() => verify(actual, message).isEqualTo(expected)).failures);
            const report = log
                .bugReport({ test: item.test, command: item.command, error: item.error })
                .replace(/[\d-]{10} [\d:]{8} UTC/g, "{date} UTC")
                .replace(/^Checked at .*\.$/gm, "Checked at {place}.")
                .replace(/^(- \*\*(?:System|Runtime|Culture):\*\*) .+$/gm, "$1 {system}");
            assert.deepEqual(report.split("\n"), item.report);
        } finally {
            process.env = before;
        }
    });
