import { expect, step, test, verify } from "@o0lp/softly/playwright";

const order = { total: 100, items: ["pen", "paper"] };

test("passes", ({}) => {
    verify(order.items).hasCount(2);
});

test.describe("cart (new)", () => {
    test("adds $tax", ({}) => {
        step("Open order 42");
        verify(order.total, "order total").isEqualTo(108);
        verify(order.items).hasCount(3);
    });

    test("stops with an error", ({}) => {
        verify(order.total).isEqualTo(1);
        expect(order.total).toBe(2);
    });

    test("only an error", ({}) => {
        expect(order.total).toBe(3);
    });
});
