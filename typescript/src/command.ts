import { relative } from "node:path";

/** Writes a command that runs one test, from the current folder. */
export function writeCommand(runner: string, file: string, ...rest: string[]): string {
    return [runner, quote(relativePath(file)), ...rest].join(" ");
}

/**
 * The option of a test runner that takes a pattern for the name of a test.
 *
 * A dot takes the place of a character that means something in a pattern or a shell, so that it works in all of them.
 * What is between the groups and the name isn't said, because Vitest 5 has something else there than Vitest 4.
 */
export function nameOption(option: string, ...names: string[]): string {
    const pattern = names.map((name) => name.replace(/[$()*+?[\\\]^{|}"`%!\r\n]/g, ".")).join(".*");
    return `${option} "${pattern}"`;
}

export function relativePath(file: string): string {
    return relative(process.cwd(), file).replaceAll("\\", "/");
}

function quote(text: string): string {
    return /^[\w./:-]+$/.test(text) ? text : `"${text.replace(/["`$]/g, "\\$&")}"`;
}
