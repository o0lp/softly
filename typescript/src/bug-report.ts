/**
 * Turns a failed test into a bug report that can be pasted into a work item without editing.
 *
 * The report is Markdown that also reads well as plain text. It is the same in every language, see
 * spec/reports.json.
 */

import { appendFileSync } from "node:fs";
import { stripVTControlCharacters } from "node:util";
import { BuildEnvironment } from "./environment.ts";
import { isRealFile, readStack, type Source } from "./source.ts";

export const HEADING = "soft assertion(s) failed.";
export const START = "===== BUG REPORT: copy everything below this line =====";
export const END = "===== END OF BUG REPORT =====";

const MAX_FAILURES = 20;
const MAX_STEPS_AT_EACH_END = 15;
const MAX_BLOCK_LENGTH = 8000;
const MAX_INLINE_LENGTH = 100;
const MAX_TITLE_LENGTH = 150;

/** One failure in a report. `trace` is undefined for a check, and the calls for an error. */
export interface Problem {
    summary: string;
    expected: string | undefined;
    actual: string;
    source: Source | undefined;
    trace?: string;
}

/** Writes the report. All texts are masked already, except the ones about the build. */
export function createReport(
    problems: readonly Problem[],
    about: {
        test: string;
        command: string;
        steps: readonly string[];
        sections: readonly (readonly [string, string])[];
        clean: (text: string) => string;
    },
): string {
    const environment = new BuildEnvironment();
    const { test, command, steps, sections, clean } = about;
    const failed = `- **Failed:** ${new Date().toISOString().slice(0, 19).replace("T", " ")} UTC`;
    return [
        `# ${writeTitle(shortName(test), problems)}`,
        test ? `- **Test:** ${code(test)}\n${failed}` : failed,
        ...describeSteps(steps, command),
        ...describeProblems(problems, environment),
        ...sections.flatMap(([title, content]) =>
            content ? [`## ${singleLine(title)}`, block(content)] : [],
        ),
        "## Environment",
        environment
            .describe()
            .map(([name, value]) => `- **${name}:** ${clean(value)}`)
            .join("\n"),
    ].join("\n\n");
}

/** What a report says about an error. A test runner can give a plain object in place of an error. */
export interface ErrorLike {
    name?: string | undefined;
    message?: string | undefined;
    stack?: string | undefined;
    cause?: unknown;
}

/**
 * Writes the message and the calls of an error, and finds the line that threw it.
 *
 * The calls of the test framework say nothing about the bug, and a full path can name a person.
 */
export function describeError(error: unknown): {
    message: string;
    trace: string;
    source: Source | undefined;
} {
    if (typeof error !== "object" || error === null)
        return { message: String(error), trace: "", source: undefined };
    const environment = new BuildEnvironment();
    const { stack } = error as ErrorLike;
    const all = readStack(stack && stripVTControlCharacters(stack)).filter(isRealFile);
    const own = all.filter(({ file }) => environment.isOwn(file));
    const last = all.findLastIndex(({ file }) => environment.isOwn(file));
    const frames = last < 0 ? all : all.slice(0, last + 1);
    const trace = frames.map(({ name, file, line, column }) => {
        const place = `${environment.shorten(file)}:${line}:${column}`;
        return name ? `at ${name} (${place})` : `at ${place}`;
    });
    return { message: messageOf(error), trace: trace.join("\n"), source: own[0] ?? all[0] };
}

function messageOf(error: ErrorLike, depth = 0): string {
    // Playwright gives a plain object, whose message starts with the name.
    const type = error.constructor?.name;
    const name = error.name || (type === "Object" ? "" : type) || "";
    const message = stripVTControlCharacters(String(error.message ?? ""));
    const isComplete = !name || !message || message.startsWith(`${name}: `);
    const text = isComplete ? message || name : `${name}: ${message}`;
    const { cause } = error;
    if (cause === undefined || cause === null || depth === 5) return text;
    const reason = typeof cause === "object" ? messageOf(cause, depth + 1) : String(cause);
    return `${text}\nCaused by: ${reason}`;
}

/** Adds a report to a file, such as the job summary of GitHub, which gives each a copy button. */
export function addToFile(path: string, report: string): void {
    const fence = fenceFor(report);
    const title = report.split("\n")[0]?.replace(/^[# ]+/, "");
    // One write at the end of the file, so that the workers of a test run can share it.
    appendFileSync(path, `### ${title}\n\n${fence}markdown\n${report}\n${fence}\n\n`);
}

/** Whether a failed test ends in a report. It does, unless somebody turned that off. */
export function isEnabled(setting: boolean | undefined): boolean {
    return setting ?? !["false", "0"].includes(variable());
}

/** Whether somebody asked for reports, also where the short list is usual. */
export function isRequested(setting: boolean | undefined): boolean {
    return setting ?? ["true", "1"].includes(variable());
}

function variable(): string {
    return process.env.SOFTLY_BUG_REPORTS?.toLowerCase() ?? "";
}

function writeTitle(test: string, problems: readonly Problem[]): string {
    const [first] = problems;
    if (!first) return test || "Test report";
    let title = first.trace === undefined ? singleLine(first.summary) : (first.actual.split("\n")[0] ?? "");
    if (first.trace === undefined && isShort(first.expected) && isShort(first.actual))
        title += ` (expected ${first.expected}, but was ${first.actual})`;
    title = shorten(test ? `${test}: ${title}` : title, MAX_TITLE_LENGTH);
    return problems.length === 1 ? title : `${title} and ${problems.length - 1} more`;
}

function isShort(value: string | undefined): boolean {
    return !!value && value.length <= 40 && !value.includes("\n");
}

/** Keeps the last two parts of "test/cart.test.ts > cart > adds tax" or "Shop.CartTests.Tax". */
function shortName(test: string): string {
    if (test.includes(" > ")) {
        const [file = "", ...names] = test.split(" > ");
        return [file.replace(/^.*[\\/]|(\.(test|spec))?\.\w+$/g, ""), ...names].slice(-2).join(" > ");
    }
    const [, name = "", rest = ""] = /^([^[(]*)([^]*)$/.exec(test) ?? [];
    return name.split(".").slice(-2).join(".") + rest;
}

function describeSteps(steps: readonly string[], command: string): string[] {
    // A test that polls would otherwise fill the report with the same step.
    const groups: { step: string; count: number }[] = [];
    for (const step of steps) {
        const last = groups.at(-1);
        if (last?.step === step) last.count++;
        else groups.push({ step, count: 1 });
    }
    const lines = groups.map(({ step, count }) => (count === 1 ? step : `${step} (${count} times in a row)`));
    if (command) {
        const run = lines.length ? "To do all of this automatically, run the test" : "Run the automated test";
        lines.push(`${run}: ${code(command)}`);
    }
    if (!lines.length) return [];
    let numbered = lines.map((line, index) => `${index + 1}. ${line}`);
    const skipped = lines.length - 2 * MAX_STEPS_AT_EACH_END;
    if (skipped > 1)
        numbered = [
            ...numbered.slice(0, MAX_STEPS_AT_EACH_END),
            `${MAX_STEPS_AT_EACH_END + 1}. (${skipped} more steps, which are in the log of the test)`,
            ...numbered.slice(-MAX_STEPS_AT_EACH_END),
        ];
    return ["## Steps to reproduce", numbered.join("\n")];
}

function describeProblems(problems: readonly Problem[], environment: BuildEnvironment): string[] {
    const [first] = problems;
    if (first && problems.length === 1) {
        const label = first.trace === undefined ? `${singleLine(first.summary)}:` : undefined;
        const expected =
            first.expected === undefined ? [] : ["## Expected result", ...value(label, first.expected)];
        return [...expected, "## Actual result", ...value(label, first.actual), ...where(first, environment)];
    }
    const parts = problems
        .slice(0, MAX_FAILURES)
        .flatMap((problem, index) => [
            `## Failure ${index + 1} of ${problems.length}: ${shorten(singleLine(problem.summary), MAX_TITLE_LENGTH)}`,
            ...(problem.expected === undefined ? [] : value("**Expected:**", problem.expected)),
            ...value("**Actual:**", problem.actual),
            ...where(problem, environment),
        ]);
    if (problems.length > MAX_FAILURES)
        parts.push(`${problems.length - MAX_FAILURES} more failures are in the log of the test.`);
    return parts;
}

function where({ source, trace }: Problem, environment: BuildEnvironment): string[] {
    const verb = trace === undefined ? "Checked" : "Thrown";
    return [
        ...(source ? [`${verb} at ${environment.link(source, code)}.`] : []),
        ...(trace ? [block(trace)] : []),
    ];
}

function value(label: string | undefined, text: string): string[] {
    if (text.length <= MAX_INLINE_LENGTH && !text.includes("\n"))
        return [label === undefined ? text : `${label} ${code(text)}`];
    return label === undefined ? [block(text)] : [label, block(text)];
}

function block(content: string): string {
    if (content.length > MAX_BLOCK_LENGTH)
        content = `${content.slice(0, MAX_BLOCK_LENGTH)}\n... (${content.length - MAX_BLOCK_LENGTH} more characters)`;
    const fence = fenceFor(content);
    return `${fence}text\n${content}\n${fence}`;
}

/** A fence has to be longer than any row of backticks in its content. */
function fenceFor(content: string): string {
    return "`".repeat(Math.max(3, longestRun(content) + 1));
}

function code(text: string): string {
    if (!text) return "(empty)";
    const quotes = "`".repeat(longestRun(text) + 1);
    return quotes === "`" ? `${quotes}${text}${quotes}` : `${quotes} ${text} ${quotes}`;
}

function longestRun(text: string): number {
    return Math.max(0, ...(text.match(/`+/g) ?? []).map((run) => run.length));
}

function singleLine(text: string): string {
    return text
        .split(/[\r\n]+/)
        .filter(Boolean)
        .join(" ")
        .trim();
}

function shorten(text: string, length: number): string {
    return text.length > length ? `${text.slice(0, length).trimEnd()}...` : text;
}
