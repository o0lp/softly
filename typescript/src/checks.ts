import { STATUS_CODES } from "node:http";
import { inspect, isDeepStrictEqual } from "node:util";
import { isPromise, record } from "./log.ts";
import { capture, codeOfArgument, findSource } from "./source.ts";

type ErrorClass<E> = abstract new (...args: any[]) => E;
interface IgnoreCase {
    ignoreCase?: boolean;
}
interface IgnoreMembers {
    ignoreMembers?: Iterable<string>;
}

/** Checks on one value. Each records its result and returns this object, so they can be chained. */
export class Check<T = unknown> {
    readonly #actual: T;
    readonly #message: string;
    #kept: unknown[] | undefined;

    /** @internal */
    constructor(actual: T, message: string) {
        this.#actual = actual;
        this.#message = message;
    }

    /** Runs one comparison. One that can't be made, such as 1 < "a", is a failure and not an error. */
    #test(
        name: string,
        expected: string,
        test: () => boolean,
        more: {
            actual?: string | undefined;
            missing?: () => unknown[];
            unexpected?: () => unknown[];
            differences?: () => string[];
        } = {},
    ): this {
        let passed = false;
        const details: [string, string][] = [];
        try {
            passed = test();
            if (!passed) {
                for (const [label, items] of [
                    ["Missing", more.missing?.()],
                    ["Unexpected", more.unexpected?.()],
                ] as const)
                    if (items?.length) details.push([label, show(items)]);
                const differences = more.differences?.();
                if (differences?.length) details.push(["Differences", differences.join("\n")]);
            }
        } catch (error) {
            details.push(["Reason", `The check could not be made: ${error}`]);
        }
        const values: [string, string][] = passed
            ? []
            : [
                  ["Expected", expected],
                  ["Actual", more.actual ?? show(this.#actual)],
              ];
        record(passed, name, [...values, ...details], this.#message, passed ? undefined : capture());
        return this;
    }

    /** The items. An iterator is read once and kept, so that chained checks see the same items. */
    #items(): unknown[] {
        const actual: unknown = this.#actual;
        if (typeof actual === "object" && actual !== null && Symbol.iterator in actual)
            return (this.#kept ??= [...(actual as Iterable<unknown>)]);
        throw new TypeError(`the value is ${typeName(actual)}, not a list`);
    }

    #count(): number {
        const actual: unknown = this.#actual;
        if (typeof actual === "string") return actual.length;
        return isPlain(actual) ? Object.keys(actual).length : this.#items().length;
    }

    #text(): string {
        const actual: unknown = this.#actual;
        if (typeof actual !== "string") throw new TypeError(`the value is ${typeName(actual)}, not a string`);
        return actual;
    }

    #get(key: unknown): { value: unknown } | undefined {
        const actual: unknown = this.#actual;
        if (actual instanceof Map) return actual.has(key) ? { value: actual.get(key) } : undefined;
        if (typeof actual !== "object" || actual === null)
            throw new TypeError(`the value is ${typeName(actual)}, not an object`);
        const name = key as keyof typeof actual;
        return Object.hasOwn(actual, name) ? { value: actual[name] } : undefined;
    }

    // Any value

    /** Compares the content of lists and objects, also of nested ones. */
    isEqualTo(expected: unknown): this {
        return this.#test("isEqualTo", show(expected), () => isEqual(this.#actual, expected), {
            differences: () => listDifferences(this.#actual, expected),
        });
    }

    isNotEqualTo(expected: unknown): this {
        return this.#test("isNotEqualTo", `not ${show(expected)}`, () => !isEqual(this.#actual, expected));
    }

    /** Passes only for true. A list with items, for example, is not true. */
    isTrue(): this {
        return this.#test("isTrue", "true", () => this.#actual === true);
    }

    /** Passes only for false. */
    isFalse(): this {
        return this.#test("isFalse", "false", () => this.#actual === false);
    }

    /** Passes only for null. A property that isn't there is undefined. */
    isNull(): this {
        return this.#test("isNull", "null", () => this.#actual === null);
    }

    /** Fails for null and for undefined. */
    isNotNull(): this {
        return this.#test("isNotNull", "a value", () => this.#actual !== null && this.#actual !== undefined);
    }

    isUndefined(): this {
        return this.#test("isUndefined", "undefined", () => this.#actual === undefined);
    }

    isSameAs(expected: unknown): this {
        return this.#test("isSameAs", `the same object as ${show(expected)}`, () =>
            Object.is(this.#actual, expected),
        );
    }

    isNotSameAs(expected: unknown): this {
        return this.#test("isNotSameAs", "another object", () => !Object.is(this.#actual, expected));
    }

    /** Takes a class. A text is an instance of String, and a number one of Number. */
    isInstanceOf(expected: ErrorClass<unknown>): this {
        return this.#test("isInstanceOf", expected.name, () => isInstance(this.#actual, expected), {
            actual: `${typeName(this.#actual)}: ${show(this.#actual)}`,
        });
    }

    isNotInstanceOf(expected: ErrorClass<unknown>): this {
        return this.#test(
            "isNotInstanceOf",
            `not ${expected.name}`,
            () => !isInstance(this.#actual, expected),
        );
    }

    isOneOf(expected: Iterable<unknown>): this {
        const options = [...expected];
        return this.#test("isOneOf", `one of ${show(options)}`, () => includes(options, this.#actual));
    }

    // Numbers, dates and texts. Two different types have no order.

    isGreaterThan(expected: T): this {
        return this.#test("isGreaterThan", `> ${show(expected)}`, () => compare(this.#actual, expected) > 0);
    }

    isGreaterThanOrEqualTo(expected: T): this {
        return this.#test(
            "isGreaterThanOrEqualTo",
            `>= ${show(expected)}`,
            () => compare(this.#actual, expected) >= 0,
        );
    }

    isLessThan(expected: T): this {
        return this.#test("isLessThan", `< ${show(expected)}`, () => compare(this.#actual, expected) < 0);
    }

    isLessThanOrEqualTo(expected: T): this {
        return this.#test(
            "isLessThanOrEqualTo",
            `<= ${show(expected)}`,
            () => compare(this.#actual, expected) <= 0,
        );
    }

    /** Both ends count. */
    isInRange(minimum: T, maximum: T): this {
        return this.#test(
            "isInRange",
            `from ${show(minimum)} to ${show(maximum)}`,
            () => compare(this.#actual, minimum) >= 0 && compare(this.#actual, maximum) <= 0,
        );
    }

    /** The tolerance is absolute. For dates it is in milliseconds. */
    isCloseTo(expected: T, tolerance: number): this {
        return this.#test("isCloseTo", `${show(expected)} +/- ${show(tolerance)}`, () => {
            compare(this.#actual, expected);
            return Math.abs(Number(this.#actual) - Number(expected)) <= tolerance;
        });
    }

    // Text

    containsText(expected: string, { ignoreCase }: IgnoreCase = {}): this {
        return this.#test("containsText", show(expected), () =>
            fold(this.#text(), ignoreCase).includes(fold(expected, ignoreCase)),
        );
    }

    doesNotContainText(expected: string, { ignoreCase }: IgnoreCase = {}): this {
        return this.#test(
            "doesNotContainText",
            `no ${show(expected)}`,
            () => !fold(this.#text(), ignoreCase).includes(fold(expected, ignoreCase)),
        );
    }

    startsWithText(expected: string, { ignoreCase }: IgnoreCase = {}): this {
        return this.#test("startsWithText", `${show(expected)} at the start`, () =>
            fold(this.#text(), ignoreCase).startsWith(fold(expected, ignoreCase)),
        );
    }

    endsWithText(expected: string, { ignoreCase }: IgnoreCase = {}): this {
        return this.#test("endsWithText", `${show(expected)} at the end`, () =>
            fold(this.#text(), ignoreCase).endsWith(fold(expected, ignoreCase)),
        );
    }

    /** The pattern may match anywhere in the text. Use ^ and $ for the whole text. */
    matches(pattern: RegExp | string): this {
        return this.#test("matches", `a match of ${show(pattern)}`, () => this.#text().search(pattern) >= 0);
    }

    doesNotMatch(pattern: RegExp | string): this {
        return this.#test(
            "doesNotMatch",
            `no match of ${show(pattern)}`,
            () => this.#text().search(pattern) < 0,
        );
    }

    // Arrays, sets, maps and everything else that can be iterated

    /** Counts the items, the properties of an object, or the characters of a text. */
    hasCount(expected: number): this {
        let actual;
        try {
            actual = `${this.#count()}: ${show(this.#actual)}`;
        } catch {
            // The check itself says why.
        }
        return this.#test("hasCount", String(expected), () => this.#count() === expected, { actual });
    }

    isEmpty(): this {
        return this.#test("isEmpty", "nothing in it", () => this.#count() === 0);
    }

    isNotEmpty(): this {
        return this.#test("isNotEmpty", "something in it", () => this.#count() > 0);
    }

    containsValue(expected: unknown): this {
        return this.#test("containsValue", show(expected), () => includes(this.#items(), expected));
    }

    doesNotContainValue(expected: unknown): this {
        return this.#test(
            "doesNotContainValue",
            `no ${show(expected)}`,
            () => !includes(this.#items(), expected),
        );
    }

    /** Every expected item is there. How often doesn't count. */
    containsAll(expected: Iterable<unknown>): this {
        const wanted = [...expected];
        const missing = () => {
            const items = this.#items();
            return wanted.filter((item) => !includes(items, item));
        };
        return this.#test("containsAll", `all of ${show(wanted)}`, () => !missing().length, { missing });
    }

    /** The same items in any order. How often each is there counts. */
    hasSameItemsAs(expected: Iterable<unknown>): this {
        const wanted = [...expected];
        const missing = () => without(wanted, this.#items());
        const unexpected = () => without(this.#items(), wanted);
        return this.#test(
            "hasSameItemsAs",
            `in any order: ${show(wanted)}`,
            () => !missing().length && !unexpected().length,
            { missing, unexpected },
        );
    }

    hasNoDuplicates(): this {
        return this.#test("hasNoDuplicates", "each item once", () =>
            this.#items().every((item, index, items) => !includes(items.slice(0, index), item)),
        );
    }

    isInOrder(): this {
        return this.#test("isInOrder", "items from low to high", () =>
            pairs(this.#items()).every((order) => order <= 0),
        );
    }

    isInDescendingOrder(): this {
        return this.#test("isInDescendingOrder", "items from high to low", () =>
            pairs(this.#items()).every((order) => order >= 0),
        );
    }

    /** Passes for an empty list. */
    allSatisfy(predicate: (item: ItemOf<T>) => boolean): this {
        return this.#test("allSatisfy", "true for every item", () => this.#items().every(plain(predicate)));
    }

    anySatisfy(predicate: (item: ItemOf<T>) => boolean): this {
        return this.#test("anySatisfy", "true for an item", () => this.#items().some(plain(predicate)));
    }

    noneSatisfy(predicate: (item: ItemOf<T>) => boolean): this {
        return this.#test("noneSatisfy", "true for no item", () => !this.#items().some(plain(predicate)));
    }

    // Objects and maps

    hasKey(key: unknown): this {
        return this.#test("hasKey", `key ${show(key)}`, () => this.#get(key) !== undefined);
    }

    doesNotHaveKey(key: unknown): this {
        return this.#test("doesNotHaveKey", `no key ${show(key)}`, () => this.#get(key) === undefined);
    }

    hasEntry(key: unknown, value: unknown): this {
        return this.#test("hasEntry", `${show(key)}: ${show(value)}`, () => {
            const entry = this.#get(key);
            return entry !== undefined && isEqual(entry.value, value);
        });
    }

    // JSON

    /**
     * Compares objects and lists by content, without some members at any depth.
     *
     * The class of an object and members that are undefined don't count, and neither does the case of an ignored name.
     */
    isEquivalentTo(expected: unknown, { ignoreMembers = [] }: IgnoreMembers = {}): this {
        const ignored = lower(ignoreMembers);
        return this.#test(
            "isEquivalentTo",
            show(expected),
            () => isEqual(strip(this.#actual, ignored), strip(expected, ignored)),
            { differences: () => listDifferences(this.#actual, expected, ignored) },
        );
    }

    /** Compares two JSON texts by content. Spaces and the order of properties don't count. */
    isJsonEquivalentTo(expected: string, { ignoreMembers = [] }: IgnoreMembers = {}): this {
        const ignored = lower(ignoreMembers);
        return this.#test(
            "isJsonEquivalentTo",
            show(expected),
            () => isEqual(strip(JSON.parse(this.#text()), ignored), strip(JSON.parse(expected), ignored)),
            { differences: () => listDifferences(JSON.parse(this.#text()), JSON.parse(expected), ignored) },
        );
    }

    // HTTP: a number, or a response of fetch, Fetchly, Playwright, axios, got, supertest or Node.js

    hasStatus(expected: number): this {
        return this.#status("hasStatus", showStatus(expected), (code) => code === expected);
    }

    isSuccessStatus(): this {
        return this.#status("isSuccessStatus", "200 to 299", (code) => code >= 200 && code <= 299);
    }

    isClientErrorStatus(): this {
        return this.#status("isClientErrorStatus", "400 to 499", (code) => code >= 400 && code <= 499);
    }

    isServerErrorStatus(): this {
        return this.#status("isServerErrorStatus", "500 to 599", (code) => code >= 500 && code <= 599);
    }

    isOk(): this {
        return this.#status("isOk", showStatus(200), (code) => code === 200);
    }

    isCreated(): this {
        return this.#status("isCreated", showStatus(201), (code) => code === 201);
    }

    isNoContent(): this {
        return this.#status("isNoContent", showStatus(204), (code) => code === 204);
    }

    isBadRequest(): this {
        return this.#status("isBadRequest", showStatus(400), (code) => code === 400);
    }

    isUnauthorized(): this {
        return this.#status("isUnauthorized", showStatus(401), (code) => code === 401);
    }

    isForbidden(): this {
        return this.#status("isForbidden", showStatus(403), (code) => code === 403);
    }

    isNotFound(): this {
        return this.#status("isNotFound", showStatus(404), (code) => code === 404);
    }

    #status(name: string, expected: string, test: (code: number) => boolean): this {
        const code = statusOf(this.#actual);
        return this.#test(
            name,
            expected,
            () => {
                if (code === undefined) throw new TypeError(`${typeName(this.#actual)} has no HTTP status`);
                return test(code);
            },
            { actual: code === undefined ? undefined : showStatus(code) },
        );
    }
}

type ItemOf<T> = T extends Iterable<infer Item> ? Item : unknown;

/** Starts checks on a value. Without a message, the report shows the code of the value. */
export function verify<T>(actual: T, message?: string): Check<T> {
    return new Check(actual, message || codeOf("verify") || "value");
}

interface Throws {
    /** A text in the message of the error. */
    contains?: string;
    message?: string;
}

/** Checks that a function throws an error, and returns it. It returns undefined when the check failed. */
export function verifyThrows<E = Error>(
    run: () => unknown,
    expected: ErrorClass<E> = Error as unknown as ErrorClass<E>,
    options: Throws = {},
): E | undefined {
    try {
        const result = run();
        if (isPromise(result)) {
            result.then(undefined, () => {});
            return recordError("verifyThrows", expected, options, "a promise. Use verifyRejects for those");
        }
    } catch (error) {
        return recordError("verifyThrows", expected, options, undefined, error);
    }
    return recordError("verifyThrows", expected, options, "no error");
}

/** Checks that a promise is rejected with an error, and returns it. Always await this check. */
export async function verifyRejects<E = Error>(
    run: PromiseLike<unknown> | (() => PromiseLike<unknown>),
    expected: ErrorClass<E> = Error as unknown as ErrorClass<E>,
    options: Throws = {},
): Promise<E | undefined> {
    const captured = capture();
    try {
        await (typeof run === "function" ? run() : run);
    } catch (error) {
        return recordError("verifyRejects", expected, options, undefined, error, captured);
    }
    return recordError("verifyRejects", expected, options, "no error", undefined, captured);
}

function recordError<E>(
    name: string,
    expected: ErrorClass<E>,
    { contains = "", message }: Throws,
    other: string | undefined,
    error?: unknown,
    captured: Error = capture(),
): E | undefined {
    const wanted = expected.name + (contains && ` with ${show(contains)}`);
    const isExpected = other === undefined && isInstance(error, expected);
    // An error of another realm, such as the one of Jest, has a class of its own.
    const passed =
        isExpected && String((error as { message?: unknown })?.message ?? error).includes(contains);
    const details: [string, string][] = [
        ["Expected", wanted],
        ["Actual", other ?? String(error)],
    ];
    record(passed, name, details, message || `throws ${wanted}`, captured);
    return isExpected ? (error as E) : undefined;
}

function codeOf(name: string): string | undefined {
    const source = findSource(capture());
    return source && codeOfArgument(source, name);
}

/** Writes a value as console.log does, on one line. A broken one must not hide the result of a check. */
export function show(value: unknown): string {
    try {
        return inspect(value, {
            depth: 8,
            breakLength: Infinity,
            compact: true,
            maxArrayLength: 1000,
            maxStringLength: null,
        });
    } catch (error) {
        return `<a value that could not be shown: ${error instanceof Error ? error.name : typeof error}>`;
    }
}

function typeName(value: unknown): string {
    if (value === null || value === undefined) return String(value);
    return Object.getPrototypeOf(value)?.constructor?.name || typeof value;
}

function isPlain(value: unknown): value is Record<string, unknown> {
    return Object.prototype.toString.call(value) === "[object Object]" && !(Symbol.iterator in Object(value));
}

function isInstance(value: unknown, expected: ErrorClass<unknown>): boolean {
    if (value === null || value === undefined) return false;
    if (Object(value) instanceof expected) return true;
    // Jest runs tests in a realm with classes of its own, such as another Error.
    const isBuiltIn = (globalThis as Record<string, unknown>)[expected.name] !== undefined;
    for (let type = Object.getPrototypeOf(value); isBuiltIn && type; type = Object.getPrototypeOf(type))
        if (type.constructor?.name === expected.name) return true;
    return false;
}

function isEqual(actual: unknown, expected: unknown): boolean {
    // Otherwise 0 and -0 would differ.
    return (
        actual === expected ||
        isDeepStrictEqual(actual, expected) ||
        isDeepStrictEqual(adopt(actual), adopt(expected))
    );
}

/**
 * Copies lists and plain objects that come from another realm into this one.
 *
 * In Jest, an object of a test and one from `response.json()` have different classes with the same name.
 */
function adopt(value: unknown, known = new Map<unknown, unknown>()): unknown {
    if (typeof value !== "object" || value === null) return value;
    if (known.has(value)) return known.get(value);
    const name = Object.getPrototypeOf(value)?.constructor?.name;
    if (name !== "Array" && name !== "Object") return value;
    const copy: unknown[] | Record<string, unknown> = name === "Array" ? [] : {};
    known.set(value, copy);
    for (const key of Object.keys(value))
        Object.defineProperty(copy, key, {
            value: adopt((value as Record<string, unknown>)[key], known),
            enumerable: true,
            configurable: true,
            writable: true,
        });
    return copy;
}

function includes(items: readonly unknown[], wanted: unknown): boolean {
    return items.some((item) => isEqual(item, wanted));
}

/** The items that are left when each of the others takes one away. */
function without(items: readonly unknown[], others: readonly unknown[]): unknown[] {
    const left = [...items];
    for (const other of others) {
        const index = left.findIndex((item) => isEqual(item, other));
        if (index >= 0) left.splice(index, 1);
    }
    return left;
}

/** Negative, zero, positive, or NaN when one of them is not a number. */
function compare(actual: unknown, expected: unknown): number {
    const isNumber = (value: unknown) => typeof value === "number" || typeof value === "bigint";
    const isDate = (value: unknown) => Object.prototype.toString.call(value) === "[object Date]";
    if (typeof actual === "string" && typeof expected === "string") return order(actual, expected);
    if (isNumber(actual) && isNumber(expected)) return order(actual as number, expected as number);
    if (isDate(actual) && isDate(expected)) return order(Number(actual), Number(expected));
    // Such as Temporal.PlainDate
    const own = (actual as { constructor?: { compare?: unknown } } | null | undefined)?.constructor?.compare;
    if (typeof own === "function") return own(actual, expected);
    throw new TypeError(`${typeName(actual)} and ${typeName(expected)} have no order`);
}

function order<V extends string | number>(one: V, other: V): number {
    return one < other ? -1 : one > other ? 1 : one == other ? 0 : NaN;
}

function pairs(items: readonly unknown[]): number[] {
    return items.slice(1).map((item, index) => compare(items[index], item));
}

function plain<Item>(predicate: (item: Item) => boolean): (item: unknown) => boolean {
    return (item) => {
        const result: unknown = predicate(item as Item);
        // A promise would always count as true.
        if (isPromise(result)) throw new TypeError("the function returned a promise");
        return !!result;
    };
}

function fold(text: string, ignoreCase: boolean | undefined): string {
    return ignoreCase ? text.toLowerCase() : text;
}

function lower(names: Iterable<string>): Set<string> {
    return new Set([...names].map((name) => name.toLowerCase()));
}

function strip(value: unknown, ignored: ReadonlySet<string>): unknown {
    if (Array.isArray(value)) return value.map((item) => strip(item, ignored));
    if (!isPlain(value)) return value;
    return Object.fromEntries(
        Object.entries(value)
            .filter(([name, item]) => item !== undefined && !ignored.has(name.toLowerCase()))
            .map(([name, item]) => [name, strip(item, ignored)]),
    );
}

const MAX_DIFFERENCES = 10;
const MISSING = Symbol("missing");

function listDifferences(
    actual: unknown,
    expected: unknown,
    ignored: ReadonlySet<string> = new Set(),
): string[] {
    const [found, wanted] = [strip(actual, ignored), strip(expected, ignored)];
    const areLists = Array.isArray(found) && Array.isArray(wanted);
    if (!areLists && !(isPlain(found) && isPlain(wanted))) return [];
    const lines: string[] = [];
    findDifferences(found, wanted, "$", lines);
    return lines.length > MAX_DIFFERENCES
        ? [...lines.slice(0, MAX_DIFFERENCES), "... more differences not shown"]
        : lines;
}

function findDifferences(actual: unknown, expected: unknown, path: string, lines: string[]): void {
    if (lines.length > MAX_DIFFERENCES || isEqual(actual, expected)) return;
    if (Array.isArray(actual) && Array.isArray(expected)) {
        for (let index = 0; index < Math.max(actual.length, expected.length); index++)
            findDifferences(
                index < actual.length ? actual[index] : MISSING,
                index < expected.length ? expected[index] : MISSING,
                `${path}[${index}]`,
                lines,
            );
    } else if (isPlain(actual) && isPlain(expected)) {
        const get = (from: Record<string, unknown>, name: string) =>
            Object.hasOwn(from, name) ? from[name] : MISSING;
        for (const name of [...new Set([...Object.keys(expected), ...Object.keys(actual)])].sort())
            findDifferences(get(actual, name), get(expected, name), `${path}.${name}`, lines);
    } else {
        const [wanted, found] = [expected, actual].map((item) =>
            item === MISSING ? "<missing>" : show(item),
        );
        lines.push(`${path}: expected ${wanted}, actual ${found}`);
    }
}

function statusOf(value: unknown): number | undefined {
    if (typeof value === "number") return value;
    if (typeof value !== "object" || value === null) return undefined;
    const { status, statusCode } = value as { status?: unknown; statusCode?: unknown };
    // In Playwright it is a method.
    const candidates = [typeof status === "function" ? status.call(value) : status, statusCode];
    return candidates.find((candidate): candidate is number => typeof candidate === "number");
}

function showStatus(code: number): string {
    return `${code} ${STATUS_CODES[code] ?? ""}`.trimEnd();
}
