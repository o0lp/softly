import { AsyncLocalStorage } from "node:async_hooks";
import { relative } from "node:path";
import {
    addToFile,
    createReport,
    describeError,
    END,
    HEADING,
    isEnabled,
    isRequested,
    type Problem,
    START,
} from "./bug-report.ts";
import { MASK, maskSecrets } from "./redaction.ts";
import { capture, findSource, type Source } from "./source.ts";

/** One failed check. Its texts are already masked. */
export interface Failure {
    readonly number: number;
    readonly assertion: string;
    readonly details: readonly (readonly [string, string])[];
    readonly message: string;
    /** The file and line, from the current folder. */
    readonly location: string | undefined;
    /** The whole path and the line. */
    readonly source: Source | undefined;
}

/** How checks are recorded. Set them for a whole run with `configure`. */
export interface Options {
    /** Mask common secrets, such as passwords, tokens and Authorization headers. The default is true. */
    readonly redactSensitiveValues?: boolean | undefined;
    /** Your own masking, after the built-in one. */
    readonly redact?: ((text: string) => string) | undefined;
    /** Cut longer messages and values. The report says how much was cut. */
    readonly maxDetailLength?: number | undefined;
    /** Add the file and line to a failure. The default is true. */
    readonly includeLocation?: boolean | undefined;
    /** Called after each failure. */
    readonly onFailure?: ((failure: Failure) => void) | undefined;
    /** Whether a failed test ends in a bug report. It does by default, unless SOFTLY_BUG_REPORTS is false. */
    readonly bugReports?: boolean | undefined;
    /** A file to add every report to. By default the one in SOFTLY_BUG_REPORT_FILE, if there is one. */
    readonly bugReportFile?: string | undefined;
}

/** What a report says about its test. */
export interface About {
    /** The name of the test, with ` > ` between its file, groups and name. */
    test?: string;
    /** Runs only that test. */
    command?: string;
    /** What ended the test, if that was not a check. */
    error?: unknown;
}

/** The failed checks of a test. */
export class SoftlyError extends Error {
    static {
        this.prototype.name = "SoftlyError";
    }
    declare readonly failures: readonly Failure[];

    constructor(failures: readonly Failure[], report?: string) {
        super(report ? `${failures.length} ${HEADING}\n\n${report}` : formatFailures(failures));
        // Hidden from the output of a test runner, which would repeat what the message says.
        Object.defineProperty(this, "failures", { value: failures });
        // Test runners show the code around this line, and the rest of the calls would only lead into Softly.
        const source = failures[0]?.source;
        const place = source ? `\n    at ${source.file}:${source.line}:${source.column}` : "";
        this.stack = `${this.name}: ${this.message}${place}`;
    }
}

export function formatFailure({ number, assertion, details, location, message }: Failure): string {
    const lines = [
        "[FAIL]",
        `Assertion #${number}: ${assertion}`,
        ...details.map(([name, text]) => `${name}: ${text}`),
    ];
    if (location) lines.push(`Location: ${location}`);
    return [...lines, `Message: ${message}`].join("\n");
}

export function formatFailures(failures: readonly Failure[]): string {
    return [`${failures.length} ${HEADING}`, "", ...failures.map(formatFailure)].join("\n");
}

type ReadSection = () => string | null | undefined;

/** The checks of one test, in order. */
export class TestLog {
    readonly failures: Failure[] = [];
    /** One line for each check that passed. */
    readonly passed: string[] = [];
    /** What went wrong in a callback of the options. */
    readonly warnings: string[] = [];
    readonly steps: string[] = [];
    readonly #sections: [string, ReadSection][] = [];

    /** Says what the test does next, so that somebody else can follow it. The bug report has the steps. */
    step(description: string): void {
        this.steps.push(this.#clean(description.trim().replace(/\s+/g, " ")));
    }

    /** Adds evidence to the bug report, such as the last response. It is only read when the test fails. */
    addReportSection(title: string, read: ReadSection): void {
        this.#sections.push([title, read]);
    }

    /**
     * Throws one error with every failure so far.
     *
     * Its message is a short list, or a bug report when somebody asked for those with
     * `configure({ bugReports: true })` or SOFTLY_BUG_REPORTS=true.
     */
    throwIfFailed(): void {
        if (this.failures.length)
            throw new SoftlyError(
                [...this.failures],
                isRequested(options.bugReports) ? this.publishReport() : undefined,
            );
    }

    /** Writes the bug report of this test, for a test runner of your own. */
    bugReport({ test = "", command = "", error }: About = {}): string {
        const clean = (text: string) => this.#clean(text);
        const problems: Problem[] = this.failures.map(toProblem);
        if (error !== undefined) {
            const { message, trace, source } = describeError(error);
            problems.push({
                summary: "The test stopped with an error",
                expected: "The test finishes without an error.",
                actual: clean(message).trim() || "(no message)",
                source,
                trace: clean(trace),
            });
        }
        return createReport(problems, {
            test: clean(test),
            command: clean(command),
            steps: this.steps,
            sections: this.#sections.map(([title, read]) => [title, this.#read(read)]),
            clean,
        });
    }

    /** Writes the report between its lines, and adds it to the file of the build. */
    publishReport(about?: About): string {
        const report = this.bugReport(about);
        const path = options.bugReportFile || process.env.SOFTLY_BUG_REPORT_FILE?.trim();
        if (path)
            try {
                addToFile(path, report);
            } catch (error) {
                // A failed check matters more than its file.
                this.warnings.push(`The bug report could not be added to its file (${nameOf(error)}).`);
            }
        return `${START}\n\n${report}\n\n${END}`;
    }

    #read(read: ReadSection): string {
        try {
            const text: unknown = read();
            if (isPromise(text)) {
                text.then(undefined, () => {});
                return "This part could not be read, because it is a promise.";
            }
            return this.#clean(String(text ?? "")).trim();
        } catch (error) {
            return `This part could not be read (${nameOf(error)}).`;
        }
    }

    /** @internal */
    record(
        passed: boolean,
        assertion: string,
        details: readonly (readonly [string, string])[],
        message: string,
        captured: Error,
    ): void {
        message = this.#clean(message.trim().replace(/\s+/g, " "));
        const number = this.passed.length + this.failures.length + 1;
        if (passed) {
            this.passed.push(`[PASS] Assertion #${number}: ${assertion} - ${message}`);
            return;
        }
        const source = options.includeLocation === false ? undefined : findSource(captured);
        const location = source && `${shortenPath(source.file)}:${source.line}`;
        const cleaned = details.map(([name, text]) => [name, this.#clean(text)] as const);
        const failure = { number, assertion, details: cleaned, message, location, source };
        this.failures.push(failure);
        try {
            options.onFailure?.(failure);
        } catch (error) {
            this.warnings.push(`The onFailure callback threw ${nameOf(error)}.`);
        }
    }

    #clean(text: string): string {
        const { redactSensitiveValues = true, redact, maxDetailLength = Infinity } = options;
        if (redactSensitiveValues) text = maskSecrets(text);
        if (redact)
            try {
                text = redact(text);
                if (typeof text !== "string") throw new TypeError();
            } catch (error) {
                this.warnings.push(`The redact callback failed (${nameOf(error)}), so the text was masked.`);
                text = MASK;
            }
        const more = text.length - maxDetailLength;
        return more > 0 ? `${text.slice(0, maxDetailLength)}... [truncated ${more} characters]` : text;
    }
}

/** Not with instanceof, because Jest has another Promise for the code of a test. */
export function isPromise(value: unknown): value is Promise<unknown> {
    return typeof (value as { then?: unknown } | null | undefined)?.then === "function";
}

function nameOf(error: unknown): string {
    return error instanceof Error ? error.name : typeof error;
}

function toProblem({ assertion, details, message, source }: Failure): Problem {
    const find = (wanted: string) => details.find(([name]) => name === wanted)?.[1];
    const rest = details.filter(([name]) => name !== "Expected" && name !== "Actual");
    return {
        summary: message || assertion,
        expected: find("Expected"),
        actual: [find("Actual"), ...rest.map(([name, text]) => `${name}: ${text}`)]
            .filter(Boolean)
            .join("\n"),
        source,
    };
}

/** A path from the current folder is shorter, and leaves out the name of the user. */
function shortenPath(file: string): string {
    const path = relative(process.cwd(), file);
    return path.startsWith("..") ? file : path;
}

let options: Options = {};
const scope = new AsyncLocalStorage<TestLog>();
// The tests that run now. Not in the storage, because the hooks of a test runner can't put something there.
const running = new Map<TestLog, string>();

/** Changes the options for all following checks, and returns the ones from before. */
export function configure(changes: Options): Options {
    const before = options;
    options = { ...options, ...changes };
    return before;
}

/** Whether a failed test gets a bug report. A tool can then skip collecting evidence for one. */
export function reportsEnabled(): boolean {
    return isEnabled(options.bugReports);
}

/** The log that a check goes to now, or undefined outside a test and a scope. */
export function currentLog(): TestLog | undefined {
    const log = scope.getStore();
    if (log || running.size <= 1) return log ?? running.keys().next().value;
    // A test inside another one belongs to that one. Anything else runs at the same time.
    const tests = [...running].sort(([, one], [, other]) => other.length - one.length);
    const [[innermost, name]] = tests as [[TestLog, string]];
    if (tests.every(([, outer]) => name === outer || name.startsWith(`${outer} > `))) return innermost;
    throw new Error(
        "Several tests run at the same time, so Softly can't tell them apart. Put softScope in each.",
    );
}

/** Says what the test does next, so that somebody else can follow it. The bug report has the steps. */
export function step(description: string): void {
    currentLog()?.step(description);
}

/** Adds evidence to the bug report, such as the last response. It is only read when the test fails. */
export function addReportSection(title: string, read: ReadSection): void {
    currentLog()?.addReportSection(title, read);
}

/**
 * Collects the checks of a function, and throws one error at its end when any failed.
 *
 * Use it with a test runner that Softly has no setup for, in tests that run at the same time, or for a step whose
 * failures must stop the test. It returns what the function returns, so await it when that is a promise.
 */
export function softScope<T>(run: (log: TestLog) => T): T {
    const log = new TestLog();
    const fail = (error: unknown): never => {
        // Both have to be seen: what failed softly, and what ended the function.
        if (log.failures.length && error instanceof Error) {
            const more = `\n\n${formatFailures(log.failures)}`;
            const { stack, message } = error;
            error.message += more;
            if (stack) error.stack = stack.replace(message, () => message + more);
        }
        throw error;
    };
    let result: T;
    try {
        result = scope.run(log, run, log);
    } catch (error) {
        return fail(error);
    }
    if (isPromise(result))
        return result.then((value) => {
            log.throwIfFailed();
            return value;
        }, fail) as T;
    log.throwIfFailed();
    return result;
}

export function record(
    passed: boolean,
    assertion: string,
    details: readonly (readonly [string, string])[],
    message: string,
    captured: Error = capture(),
): void {
    const log = currentLog();
    if (log) return log.record(passed, assertion, details, message, captured);
    // Nobody would ever look at this log, so a failure stops here instead of getting lost.
    const own = new TestLog();
    own.record(passed, assertion, details, message, captured);
    own.throwIfFailed();
}

/** What a test runner knows about a test that ended. */
export interface EndedTest {
    /** Its file, groups and name, with ` > ` between them. */
    readonly name: string;
    readonly log: TestLog;
    /** The bug report between its lines, or undefined for a test that passed. */
    readonly report: string | undefined;
}

const endHooks = new Set<(test: EndedTest) => void>();

/** Calls `hook` at the end of every test, for a tool that builds on Softly. Returns a function that stops it. */
export function onTestEnd(hook: (test: EndedTest) => void): () => void {
    endHooks.add(hook);
    return () => void endHooks.delete(hook);
}

/** One test of a test runner. */
export interface RunningTest {
    readonly log: TestLog;
    /**
     * Ends the test, and throws one error with a bug report when a check failed.
     *
     * When only something else failed, it returns the report, because the test runner shows that error itself.
     */
    end(about: { command: string; error?: unknown }): string | undefined;
}

/** Starts to collect the checks of a test, for the setup of a test runner. `name` has its file and groups. */
export function startTest(name: string): RunningTest {
    const log = new TestLog();
    running.set(log, name);
    return {
        log,
        end({ command, error }) {
            running.delete(log);
            const { failures } = log;
            const hasFailed = failures.length > 0 || error !== undefined;
            const report =
                hasFailed && reportsEnabled() ? log.publishReport({ test: name, command, error }) : undefined;
            for (const hook of endHooks) hook({ name, log, report });
            if (failures.length) throw new SoftlyError([...failures], report);
            return report;
        },
    };
}
