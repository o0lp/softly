/** Finds the line of a test that made a check, and the code of the value in it. */

import { readFileSync } from "node:fs";
import { dirname, sep } from "node:path";
import { fileURLToPath } from "node:url";

/** A place in a file. */
export interface Source {
    readonly file: string;
    readonly line: number;
    readonly column: number;
}

export interface Frame extends Source {
    readonly name: string;
}

/** Reads the calls of an error. A test runner has already put the lines of the TypeScript file in them. */
export function readStack(stack: string | undefined): Frame[] {
    return [...(stack ?? "").matchAll(/^\s*at (?:(.*?) \()?(?:async )?(.*?):(\d+):(\d+)\)?$/gm)].map(
        ([, name = "", file = "", line, column]) => ({
            name,
            file: toPath(file),
            line: Number(line),
            column: Number(column),
        }),
    );
}

function toPath(file: string): string {
    file = file.replace(/\?.*$/, "");
    try {
        return file.startsWith("file:") ? fileURLToPath(file) : file;
    } catch {
        return file;
    }
}

const own = readStack(new Error().stack)[0]?.file ?? "";
const ownFolder = dirname(own) + sep;

export function isRealFile({ file }: Source): boolean {
    return !file.startsWith("node:") && file !== "<anonymous>" && /[\\/]/.test(file);
}

/** Remembers the calls until somebody wants to know them, because most checks pass. */
export function capture(): Error {
    const before = Error.stackTraceLimit;
    Error.stackTraceLimit = 30;
    try {
        return new Error();
    } finally {
        Error.stackTraceLimit = before;
    }
}

/** The first line outside Softly. */
export function findSource(captured: Error): Source | undefined {
    return readStack(captured.stack).find((frame) => isRealFile(frame) && !frame.file.startsWith(ownFolder));
}

const files = new Map<string, string[]>();

/** The code of the first argument of a call, or undefined when the file can't be read. */
export function codeOfArgument(source: Source, name: string): string | undefined {
    let lines = files.get(source.file);
    if (!lines) {
        try {
            lines = readFileSync(source.file, "utf8").split(/\r?\n/);
        } catch {
            lines = [];
        }
        files.set(source.file, lines);
    }
    const line = lines[source.line - 1] ?? "";
    // The column is where the name starts, also behind an object such as softly.verify.
    const calls = [...line.matchAll(new RegExp(String.raw`\b${name}\s*\(`, "g"))];
    const call = calls.find(({ index }) => index === source.column - 1) ?? (calls.length === 1 && calls[0]);
    if (!call) return undefined;
    const code = [line.slice(call.index + call[0].length), ...lines.slice(source.line, source.line + 20)];
    return firstArgument(code.join("\n"));
}

function firstArgument(code: string): string | undefined {
    const open: string[] = [];
    const parts: string[] = [];
    let position = 0;
    const tokens =
        /\/\/.*|\/\*[^]*?\*\/|"(?:[^"\\\n]|\\[^])*"|'(?:[^'\\\n]|\\[^])*'|`(?:[^`\\]|\\[^])*`|[()[\]{},]/g;
    for (const { 0: token, index } of code.matchAll(tokens)) {
        if (/^\/[/*]/.test(token)) {
            parts.push(code.slice(position, index));
            position = index + token.length;
        } else if ("([{".includes(token)) open.push(token);
        else if ((token === ")" || token === ",") && !open.length)
            return [...parts, code.slice(position, index)].join(" ").trim().replace(/\s+/g, " ") || undefined;
        else if (")]}".includes(token)) open.pop();
    }
    return undefined;
}
