const { step, verify } = require("@o0lp/softly");

const order = { total: 100, items: ["pen", "paper"] };

test("passes", () => {
    // Node.js itself makes these, with classes that are not the ones of a Jest test.
    verify(structuredClone(order)).isEqualTo({ total: 100, items: ["pen", "paper"] });
    verify(new TypeError("x")).isInstanceOf(Error);
});

describe("cart (new)", () => {
    beforeEach(() => step("Open order 42"));

    test("adds $tax", () => {
        verify(order.total, "order total").isEqualTo(108);
        verify(order.items).hasCount(3);
    });

    test("stops with an error", () => {
        verify(order.total).isEqualTo(1);
        expect(order.total).toBe(2);
    });
});
