import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { afterEach, test } from "node:test";
import * as softly from "../src/index.ts";

/** What the shared cases can't hold: JavaScript values, scopes, options and secrets as Node.js prints them. */

const { SoftlyError, TestLog, configure, softScope, verify, verifyRejects, verifyThrows } = softly;

function check(run: () => unknown): softly.TestLog {
    let log = new TestLog();
    try {
        softScope((own) => {
            log = own;
            run();
        });
    } catch (error) {
        assert(error instanceof SoftlyError);
    }
    return log;
}

const passes = (run: () => unknown) => {
    const log = check(run);
    assert.deepEqual(log.failures, []);
    assert(log.passed.length > 0);
};

/** Every check of the function must fail. Returns the details of the last one. */
const fails = (run: () => unknown) => {
    const log = check(run);
    assert.deepEqual(log.passed, []);
    assert(log.failures.length > 0);
    return Object.fromEntries(log.failures.at(-1)?.details ?? []);
};

const defaults: softly.Options = {
    redactSensitiveValues: undefined,
    redact: undefined,
    maxDetailLength: undefined,
    includeLocation: undefined,
    onFailure: undefined,
    bugReports: undefined,
    bugReportFile: undefined,
};
afterEach(() => configure(defaults));

test("content counts, and not the object", () => {
    passes(() => verify({ a: [1, { b: new Date(5) }] }).isEqualTo({ a: [1, { b: new Date(5) }] }));
    passes(() => verify(new Set([1, 2])).isEqualTo(new Set([2, 1])));
    passes(() => verify(NaN).isEqualTo(NaN));
    passes(() => verify(0).isEqualTo(-0));
    fails(() => verify({ a: 1 }).isEqualTo({ a: "1" }));
    fails(() => verify({ a: undefined }).isEqualTo({}));
    fails(() => verify<object>({ a: 1 }).isSameAs({ a: 1 }));
    passes(() =>
        verify([{ a: 1 }])
            .containsValue({ a: 1 })
            .hasSameItemsAs([{ a: 1 }])
            .isNotSameAs([{ a: 1 }]),
    );
});

test("a missing value never passes for another one", () => {
    const order: { note?: string | null } = {};
    fails(() => verify(order.note).isNull());
    fails(() => verify(order.note).isNotNull());
    fails(() => verify(order.note).isEmpty());
    fails(() => verify(order.note as unknown).isInstanceOf(Object));
    passes(() => verify(order.note).isUndefined());
});

test("only values of one kind have an order", () => {
    passes(() => verify(new Date(2)).isGreaterThan(new Date(1)).isCloseTo(new Date(5), 3));
    passes(() => verify<number | bigint>(2n).isGreaterThan(1).isInRange(2, 3));
    passes(() => verify("b").isGreaterThan("a"));
    assert.equal(
        fails(() => verify<unknown>("2").isGreaterThan(1)).Reason,
        "The check could not be made: TypeError: String and Number have no order",
    );
    fails(() => verify<unknown>(null).isLessThan(1).isLessThanOrEqualTo(1));
    fails(() => verify(NaN).isLessThanOrEqualTo(NaN).isInRange(0, 9).isCloseTo(NaN, 1));
    fails(() => verify<unknown[]>([1, "2"]).isInOrder());
});

test("collections of every kind", () => {
    passes(() =>
        verify(new Map([["a", 1]]))
            .hasCount(1)
            .hasKey("a")
            .hasEntry("a", 1)
            .doesNotHaveKey("b"),
    );
    passes(() =>
        verify(new Set([1]))
            .hasCount(1)
            .containsValue(1)
            .isNotEmpty(),
    );
    passes(() => verify({}).isEmpty().hasCount(0));
    passes(() => verify("four").hasCount(4));
    passes(() => verify([1, 2, 3].values()).hasCount(3).containsAll([1]).isInOrder());
    fails(() => verify({ a: 1 }).hasKey("toString"));
    const details = fails(() => verify([1, 2, 2]).hasSameItemsAs([1, 1, 2]));
    assert.deepEqual([details.Missing, details.Unexpected], ["[ 1 ]", "[ 2 ]"]);
});

test("conditions for items", () => {
    const list = verify([1, 2]);
    passes(() =>
        list
            .allSatisfy((item) => item > 0)
            .anySatisfy((item) => item > 1)
            .noneSatisfy((item) => item > 2),
    );
    fails(() => list.allSatisfy((item) => item > 1));
    const result = fails(() => list.allSatisfy((async () => false) as unknown as () => boolean));
    assert.match(result.Reason ?? "", /returned a promise/);
});

test("text can ignore case, and a pattern can be used again", () => {
    passes(() =>
        verify("Ready").containsText("READ", { ignoreCase: true }).startsWithText("re", { ignoreCase: true }),
    );
    passes(() => verify("Ready").endsWithText("DY", { ignoreCase: true }));
    fails(() => verify("Ready").doesNotContainText("READ", { ignoreCase: true }));
    const pattern = /[0-9]/g;
    passes(() => verify("a1").matches(pattern).matches(pattern));
});

test("a list or an object says where it differs", () => {
    const differences = (run: () => unknown) => fails(run)["Differences"];
    assert.equal(
        differences(() => verify([1, "b"]).isEqualTo([1, "a", { c: 1 }])),
        "$[1]: expected 'a', actual 'b'\n$[2]: expected { c: 1 }, actual <missing>",
    );
    assert.equal(
        differences(() => verify('{"a":1}').isJsonEquivalentTo('{"b":1}')),
        "$.a: expected <missing>, actual 1\n$.b: expected 1, actual <missing>",
    );
    const many = Array.from({ length: 12 }, (_, index) => index);
    assert.match(
        differences(() => verify(many).isEqualTo(many.map((item) => item + 1))) ?? "",
        /\$\[9\].*\n\.\.\. more differences not shown$/,
    );
    assert.equal(
        differences(() => verify([1]).isEqualTo("a")),
        undefined,
    );
});

test("masked JSON stays JSON", () => {
    assert.equal(
        fails(() => verify('{ "password": "a", "id": 1 }').isEqualTo(""))["Actual"],
        `'{ "password": "***", "id": 1 }'`,
    );
});

test("equivalent objects can leave out members", () => {
    class Order {
        id = 1;
        lines = [{ ID: 2, item: "chair", note: undefined }];
    }
    passes(() =>
        verify(new Order()).isEquivalentTo({ lines: [{ item: "chair" }] }, { ignoreMembers: ["id"] }),
    );
    fails(() =>
        verify(new Order()).isEquivalentTo({ lines: [{ item: "table" }] }, { ignoreMembers: ["id"] }),
    );
});

test("a status comes from every kind of response", () => {
    passes(() =>
        verify(new Response("", { status: 201 }))
            .isCreated()
            .isSuccessStatus(),
    );
    passes(() => verify({ status: () => 404 }).isNotFound());
    passes(() => verify({ statusCode: 500 }).isServerErrorStatus());
    assert.equal(fails(() => verify({ status: 500 }).isOk()).Actual, "500 Internal Server Error");
    assert.match(fails(() => verify({ status: "ok" }).isOk()).Reason ?? "", /Object has no HTTP status/);
});

test("types", () => {
    passes(() => verify("a").isInstanceOf(String).isNotInstanceOf(Number));
    passes(() => verify(new TypeError()).isInstanceOf(Error));
    assert.equal(fails(() => verify([1]).isInstanceOf(Map)).Actual, "Array: [ 1 ]");
});

test("thrown errors", async () => {
    const throws = () => {
        throw new TypeError("too long");
    };
    passes(() => assert(verifyThrows(throws, TypeError, { contains: "long" }) instanceof TypeError));
    passes(() => verifyThrows(throws));
    assert.equal(fails(() => verifyThrows(throws, RangeError)).Actual, "TypeError: too long");
    fails(() => verifyThrows(throws, TypeError, { contains: "short" }));
    assert.equal(fails(() => verifyThrows(() => 1)).Actual, "no error");
    assert.match(fails(() => verifyThrows(() => Promise.reject(new Error()))).Actual ?? "", /verifyRejects/);
    await softScope(async (log) => {
        const error = await verifyRejects(async () => throws(), TypeError);
        assert.equal(error?.message, "too long");
        await verifyRejects(Promise.reject(new Error("x")));
        assert.equal(log.passed.length, 2);
    });
    await assert.rejects(
        softScope(async () => {
            await verifyRejects(Promise.resolve(1));
        }),
        /Actual: no error\nLocation: test.softly\.test\.ts:\d+\nMessage: throws Error/,
    );
});

test("without a message, the report has the code", () => {
    const order = { total: 1, "a)": [2] };
    const messages = check(() => {
        verify(order.total).isEqualTo(2);
        softly.verify(order["a)"].map((item) => [item, ")"])).isEqualTo([]);
        verify(
            order.total, // of the order
        ).isEqualTo(3);
        verify(order.total, "total").isEqualTo(4);
    }).failures.map(({ message }) => message);
    assert.deepEqual(messages, [
        "order.total",
        'order["a)"].map((item) => [item, ")"])',
        "order.total",
        "total",
    ]);
});

test("a scope throws all failures, and returns the result", async () => {
    assert.equal(
        softScope(() => 5),
        5,
    );
    assert.equal(await softScope(async () => 6), 6);
    assert.throws(
        () =>
            softScope(() => {
                verify(1, "one").isEqualTo(2);
                verify(3, "three").isEqualTo(4);
            }),
        (error) => {
            assert(error instanceof SoftlyError);
            assert.match(
                error.message,
                /^2 soft assertion\(s\) failed\.\n\n\[FAIL\]\nAssertion #1: isEqualTo\nExpected: 2\nActual: 1\nLocation: test.softly\.test\.ts:\d+\nMessage: one\n\[FAIL\]\nAssertion #2/,
            );
            return true;
        },
    );
});

test("an error in a scope also says what failed before", async () => {
    const stop = async () => {
        verify(1, "one").isEqualTo(2);
        await null;
        throw new RangeError("stopped");
    };
    await assert.rejects(softScope(stop), (error: Error) => {
        assert(error instanceof RangeError);
        assert.match(error.message, /^stopped\n\n1 soft assertion/);
        assert.match(error.stack ?? "", /Message: one\n\s+at /);
        return true;
    });
});

test("scopes at the same time keep their own checks", async () => {
    const counts = await Promise.all(
        [1, 2, 3].map((count) =>
            softScope(async (log) => {
                for (let index = 0; index < count; index++) {
                    await new Promise((resolve) => setTimeout(resolve, 2));
                    verify(index).isEqualTo(index);
                }
                return log.passed.length;
            }),
        ),
    );
    assert.deepEqual(counts, [1, 2, 3]);
});

test("outside a test, a failure throws at once", () => {
    assert.throws(() => verify(1).isEqualTo(2), SoftlyError);
    assert.equal(softly.currentLog(), undefined);
    softly.step("nobody sees this");
});

test("secrets as Node.js prints them", () => {
    class User {
        password = "hidden";
        name = "Ann";
    }
    const values = [
        new User(),
        { apiKey: `hid'den "hidden"`, id: 1 },
        { "api-key": "hidden" },
        { tokens: ["hidden", "b"], id: 1 },
        { credentials: new Map([["pin", "hidden"]]) },
        { secret: new User() },
        new Map([["password", "hidden"]]),
        [["Authorization", "hidden"]],
        new Headers({ Authorization: "Basic hidden", Cookie: "id=hidden" }),
        { password: "back\\slash\\" + "hidden" },
        { password: "`hidden`'\"" },
        `password=hidden`,
    ];
    for (const value of values) {
        const actual = fails(() => verify<unknown>(value).isEqualTo("x")).Actual ?? "";
        assert(!actual.includes("hid"), actual);
        assert(actual.includes("***"), actual);
    }
    assert.match(
        fails(() => verify(new User()).isEqualTo(new User() && ({} as User))).Actual ?? "",
        /name: 'Ann'/,
    );
    assert.equal(
        fails(() => verify<unknown>({ token: null, total: 1 }).isNull()).Actual,
        "{ token: null, total: 1 }",
    );
});

test("masking is fast", () => {
    const begin = performance.now();
    for (const text of [
        '"'.repeat(20_000),
        "\\".repeat(20_000),
        `"password":"${"\\".repeat(20_000)}`,
        "a-".repeat(10_000),
    ])
        fails(() => verify(text).isEqualTo("x"));
    assert(performance.now() - begin < 3000);
});

test("options", () => {
    const seen: softly.Failure[] = [];
    const before = configure({
        redact: (text) => text.replaceAll("4111", "<card>"),
        maxDetailLength: 20,
        includeLocation: false,
        onFailure: (failure) => {
            seen.push(failure);
            throw new RangeError();
        },
    });
    assert.equal(before.redact, undefined);
    const log = check(() => verify("4111 and a lot more text").isEqualTo("x"));
    assert.match(
        String(log.failures[0]?.details[1]),
        /^Actual,'<card> and a lot mo\.\.\. \[truncated \d+ characters\]$/,
    );
    assert.equal(log.failures[0]?.location, undefined);
    assert.equal(seen.length, 1);
    assert.deepEqual(log.warnings, ["The onFailure callback threw RangeError."]);
    configure({
        redact: () => {
            throw new Error();
        },
    });
    assert.equal(fails(() => verify("hidden").isEqualTo("x")).Actual, "***");
    configure({ ...defaults, redactSensitiveValues: false });
    assert.equal(fails(() => verify("password=x").isEqualTo("x")).Actual, "'password=x'");
});

test("a report can be asked for, and goes to the file of the build", () => {
    const folder = mkdtempSync(join(tmpdir(), "softly-"));
    const file = join(folder, "summary.md");
    configure({ bugReports: true, bugReportFile: file });
    softly.setEnvironment("Site", "https://shop.test");
    const run = () =>
        softScope(() => {
            softly.step("Open the cart");
            softly.addReportSection("Broken", () => {
                throw new RangeError();
            });
            verify("```", "text").isEqualTo("x");
        });
    assert.throws(
        run,
        /===== BUG REPORT[^]*1\. Open the cart[^]*could not be read \(RangeError\)[^]*===== END/,
    );
    assert.throws(run);
    softly.setEnvironment("Site", undefined);
    const text = readFileSync(file, "utf8");
    assert.equal(text.split("### text (expected 'x'").length, 3);
    assert.match(text, /\n`````markdown\n# text/);
    assert.match(text, /- \*\*Site:\*\* https:\/\/shop\.test/);
    configure({ bugReportFile: folder });
    assert.throws(run, SoftlyError);
    rmSync(folder, { recursive: true });
});

test("a report of an error has its cause and its place", () => {
    const report = new TestLog().bugReport({
        error: new Error("outer", { cause: new TypeError("password=hidden") }),
    });
    assert.match(report, /```text\nError: outer\nCaused by: TypeError: password=\*\*\*\n```/);
    assert.match(report, /Thrown at .*test\/softly\.test\.ts:\d+/);
    assert(!report.includes(process.cwd()));
    assert.match(new TestLog().bugReport({ error: "text" }), /^# text\n/);
});

test("a long run of steps is cut", () => {
    const log = new TestLog();
    for (let index = 1; index <= 40; index++) log.step(`Step ${index}`);
    assert.match(log.bugReport(), /\n15\. Step 15\n16\. \(10 more steps, .*\)\n26\. Step 26\n/);
});

test("a tool sees the end of every test", () => {
    const ended: softly.EndedTest[] = [];
    const stop = softly.onTestEnd((item) => ended.push(item));
    const passed = softly.startTest("a.test.ts > passes");
    verify(1).isEqualTo(1);
    assert.equal(softly.currentLog(), passed.log);
    assert.equal(passed.end({ command: "run" }), undefined);
    const failed = softly.startTest("a.test.ts > fails");
    verify(1).isEqualTo(2);
    assert.throws(() => failed.end({ command: "run" }), SoftlyError);
    stop();
    softly.startTest("a.test.ts > later").end({ command: "run" });
    assert.deepEqual(
        ended.map(({ name, report }) => [name, report?.includes("# a > fails: 1 (expected 2, but was 1)")]),
        [
            ["a.test.ts > passes", undefined],
            ["a.test.ts > fails", true],
        ],
    );
});
