import { verify } from "@o0lp/softly";
import { test } from "vitest";

test("is soft", () => {
    verify(1).isEqualTo(2);
    verify(1).isEqualTo(3);
});
