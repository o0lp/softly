import { addReportSection, step, verify, verifyRejects } from "@o0lp/softly";
import { afterEach, beforeEach, describe, expect, test } from "vitest";

const order = { total: 100, items: ["pen", "paper"], password: "hidden" };

test("passes", () => {
    verify(order.total).isGreaterThan(1).isCloseTo(101, 1);
});

describe("cart (new)", () => {
    beforeEach(() => {
        step("Open order 42");
    });

    test("adds $tax", async () => {
        addReportSection("Order", () => JSON.stringify(order));
        verify(order.total, "order total").isEqualTo(108);
        await verifyRejects(Promise.reject(new TypeError("no cart")), RangeError);
        verify(
            // The whole argument belongs to the report.
            order.items.map((item) => item.length),
        ).hasCount(3);
    });

    test("stops with an error", () => {
        verify(order.total).isEqualTo(1);
        expect(order.total).toBe(2);
    });

    test("only an error", () => {
        expect(order.total).toBe(3);
    });
});

describe("a check in a hook", () => {
    afterEach(() => {
        verify(order.total).isEqualTo(4);
    });
    test("counts", () => {});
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
