import { relative } from "node:path";

/** Writes a command that runs one test, from the current folder. */
export function writeCommand(runner: string, file: string, ...rest: string[]): string {
    return [runner, quote(relativePath(file)), ...rest].join(" ");
}

/**
 * The option of a test runner that takes a pattern for the name of a test.
 *
 * A dot takes the place of a character that means something in a pattern or a shell, so that it works in all of them.
 */
export function nameOption(option: string, name: string): string {
    return `${option} "${name.replace(/[$()*+?[\\\]^{|}"`%!\r\n]/g, ".")}"`;
}

export function relativePath(file: string): string {
    return relative(process.cwd(), file).replaceAll("\\", "/");
}

function quote(text: string): string {
    return /^[\w./:-]+$/.test(text) ? text : `"${text.replace(/["`$]/g, "\\$&")}"`;
}
