import assert from "node:assert/strict";
import { afterEach, describe, test } from "node:test";
import { step, verify } from "@o0lp/softly";

const order = { total: 100, items: ["pen", "paper"] };

test("passes", () => {
    verify(order.items).hasCount(2);
});

describe("cart (new)", () => {
    test("adds $tax", () => {
        step("Open order 42");
        verify(order.total, "order total").isEqualTo(108);
        verify(order.items).hasCount(3);
    });

    test("only an error", () => {
        assert.equal(order.total, 2);
    });

    test("outer", async (context) => {
        await context.test("inner", () => {
            verify(order.total).isEqualTo(5);
        });
        verify(order.total).isEqualTo(6);
    });
});

describe("at the same time", { concurrency: true }, () => {
    for (const name of ["one", "two"])
        test(name, async () => {
            await new Promise((resolve) => setTimeout(resolve, 20));
            verify(name).isEqualTo("three");
        });
});

describe("a hook that fails", () => {
    afterEach(() => {
        if (order.total === 100) throw new RangeError("no browser");
    });
    test("still reports", () => {
        verify(order.total).isEqualTo(5);
    });
});

test("comes next", () => {
    verify(order.total).isEqualTo(100);
});
