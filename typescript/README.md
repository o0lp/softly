# Softly for TypeScript

Soft assertions for Vitest, Jest, Playwright and `node:test`. A test records every failed check instead of stopping at the first one, and fails once, at its end, with all of them in a bug report that you can paste into your tracker as it is.

> **Not released yet.** The package will be `@o0lp/softly` on npm. Until then, build it from a copy of this repository: run `npm ci && npm pack` in `typescript`, and install the file that it makes.

```ts
import { step, verify } from "@o0lp/softly";
import { test } from "vitest";

test("the first product is a lamp", async () => {
    step("Read product 1");
    const response = await fetch("https://practice-automation.o0lp.com/api/products/1");
    const product = await response.json();

    verify(response).isOk();
    verify(product.name).isEqualTo("Desk lamp");
    verify(product.price, "price").isLessThan(50);
});
```

The first product of our [practice site](https://practice-automation.o0lp.com) is a backpack, so two of the three checks fail. The message is a finished bug report:

```text
2 soft assertion(s) failed.

===== BUG REPORT: copy everything below this line =====

# lamp > the first product is a lamp: product.name (expected 'Desk lamp', but was 'Canvas Backpack') and 1 more

- **Test:** `lamp.test.ts > the first product is a lamp`
- **Failed:** 2026-12-30 02:01:00 UTC

## Steps to reproduce

1. Read product 1
2. To do all of this automatically, run the test: `npx vitest run lamp.test.ts -t "the first product is a lamp"`

## Failure 1 of 2: product.name

**Expected:** `'Desk lamp'`

**Actual:** `'Canvas Backpack'`

Checked at [`lamp.test.ts:10`](https://github.com/acme/shop/blob/0123456/lamp.test.ts#L10).

## Failure 2 of 2: price

**Expected:** `< 50`

**Actual:** `59.99`

Checked at [`lamp.test.ts:11`](https://github.com/acme/shop/blob/0123456/lamp.test.ts#L11).

## Environment

- **Repository:** acme/shop
- **Branch:** main
- **Commit:** 0123456
- **Build:** https://github.com/acme/shop/actions/runs/42 (GitHub Actions)
- **System:** Ubuntu 24.04.5 LTS, x86_64
- **Runtime:** Node.js 22.24.0
- **Culture:** en-US, time zone UTC

===== END OF BUG REPORT =====
```

Copy it into GitHub, Azure DevOps, Jira or any other tracker. It is Markdown, and common secrets in it are masked.

## Set it up

Softly needs Node.js 22 or later and no other package. It works from TypeScript and JavaScript, with `import` and `require`. One line makes every test soft:

| Test runner                    | What to add                                                                                     |
| ------------------------------ | ----------------------------------------------------------------------------------------------- |
| **Vitest** 3 or later          | `setupFiles: ["@o0lp/softly/vitest"]` under `test` in `vitest.config.ts`                        |
| **Jest**                       | `setupFilesAfterEnv: ["@o0lp/softly/jest"]` in the configuration                                |
| **Playwright**                 | `import { expect, test, verify } from "@o0lp/softly/playwright"` in place of `@playwright/test` |
| **`node:test`**                | `node --import @o0lp/softly/node --test`                                                        |
| **Another one,** such as Mocha | Put [`softScope`](#a-step-that-must-pass) in the test                                           |

## How it works

- **Checks can be chained:** `verify(name).startsWithText("A").hasCount(5)`.
- **Without a message,** the report shows the code between the brackets of `verify(...)`.
- **Hooks count too.** A failed check in `beforeEach` or `afterEach` doesn't stop the test, and shows up in its report.
- **An ordinary `expect`** still stops the test. The report has both, the error and the failed checks from before. Only in Jest it has just the checks, and Jest shows the error beside it.
- **Tests that run at the same time in one file,** such as `test.concurrent`, need a [`softScope`](#a-step-that-must-pass) each. Without one, a check throws an error that says so.
- **Outside a test,** nobody would see a recorded failure, so a failed check throws at once.

## Bug reports

```ts
import { addReportSection, setEnvironment, step } from "@o0lp/softly";

setEnvironment("Site", "https://staging.shop.example"); // once, in a setup file

step("Put two chairs in the cart");
addReportSection("Last response", () => text);
```

- **`step`** says what the test does, so that somebody else can follow it.
- **`addReportSection`** adds evidence. It is only read when the test fails.
- **`setEnvironment`** names the tested system. The repository, branch, commit and a link to the build come from GitHub Actions, Azure Pipelines, GitLab CI or Jenkins.
- **The name of the computer or the user** is never in a report, and paths start in the repository.
- **A copy button on GitHub:** set `SOFTLY_BUG_REPORT_FILE` to `$GITHUB_STEP_SUMMARY`, and the summary of the job shows every report in a block of its own.
- **Turn it off** with `SOFTLY_BUG_REPORTS=false`. The message is then a short list of the failures.

## Checks

| For                     | Checks                                                                                                                                                                                                         |
| ----------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Any value               | `isEqualTo`, `isNotEqualTo`, `isTrue`, `isFalse`, `isNull`, `isNotNull`, `isUndefined`, `isOneOf`, `isSameAs`, `isNotSameAs`, `isInstanceOf`, `isNotInstanceOf`                                                |
| Numbers, dates and text | `isGreaterThan`, `isGreaterThanOrEqualTo`, `isLessThan`, `isLessThanOrEqualTo`, `isInRange`, `isCloseTo`                                                                                                       |
| Text                    | `containsText`, `doesNotContainText`, `startsWithText`, `endsWithText`, `matches`, `doesNotMatch`                                                                                                              |
| Arrays, sets and maps   | `hasCount`, `isEmpty`, `isNotEmpty`, `containsValue`, `doesNotContainValue`, `containsAll`, `hasSameItemsAs`, `hasNoDuplicates`, `isInOrder`, `isInDescendingOrder`, `allSatisfy`, `anySatisfy`, `noneSatisfy` |
| Objects and maps        | `hasKey`, `doesNotHaveKey`, `hasEntry`                                                                                                                                                                         |
| JSON                    | `isEquivalentTo` and `isJsonEquivalentTo`, both with `{ ignoreMembers: ["id"] }`                                                                                                                               |
| HTTP                    | `hasStatus`, `isSuccessStatus`, `isClientErrorStatus`, `isServerErrorStatus`, `isOk`, `isCreated`, `isNoContent`, `isBadRequest`, `isUnauthorized`, `isForbidden`, `isNotFound`                                |

- **`isEqualTo` compares content,** also of nested objects. `isSameAs` asks for the same object.
- **`isNull` and `isNotNull` both fail for `undefined`,** so a misspelled property never passes.
- **Two types have no order.** `verify("2").isGreaterThan(1)` fails, and the report says why.
- **The HTTP checks** take a number or any response with a `status` or `statusCode`, such as those of `fetch`, Playwright, axios and supertest.

Errors have checks of their own. Both return the error:

```ts
import { verifyRejects, verifyThrows } from "@o0lp/softly";

verifyThrows(() => rename("x".repeat(300)), RangeError, { contains: "too long" });
await verifyRejects(() => save(order), TypeError);
```

## A step that must pass

`softScope` collects the checks of a function and throws at its end. Use it when the rest of the test makes no sense after a failure, in tests that run at the same time, or with another test runner:

```ts
import { softScope, verify } from "@o0lp/softly";

softScope(() => {
    verify(cart.items).hasCount(1);
    verify(cart.total).isGreaterThan(0);
});
await pay(cart);
```

Await it when the function is asynchronous.

## Secrets

Values of names such as `password`, `token`, `apiKey` and `clientSecret` are masked in the report, in JSON, addresses, objects and maps. So are `Authorization` and cookie headers, bearer tokens, JSON web tokens, tokens of GitHub, and passwords in addresses. This is a safety net and does not know your own formats. Add those in a setup file:

```ts
import { configure } from "@o0lp/softly";

configure({ redact: (text) => text.replaceAll(account, "<account>") });
```

What the test runner itself prints, such as `console.log` or an ordinary `expect`, is not masked.

## Options

`configure({ ... })` changes them for all following checks:

| Option                  | Default | Effect                                                                                             |
| ----------------------- | ------- | -------------------------------------------------------------------------------------------------- |
| `redactSensitiveValues` | `true`  | The built-in masking                                                                               |
| `redact`                | none    | Your own masking                                                                                   |
| `maxDetailLength`       | none    | Cuts longer values, and says so                                                                    |
| `includeLocation`       | `true`  | The file and line of a failure                                                                     |
| `onFailure`             | none    | Called after each failure                                                                          |
| `bugReports`            | none    | `true` or `false` decides instead of `SOFTLY_BUG_REPORTS`. `true` also gives `softScope` a report. |
| `bugReportFile`         | none    | A file to add every report to, instead of the one in `SOFTLY_BUG_REPORT_FILE`                      |

## Working on it

```shell
cd typescript
npm ci
npm run check && npm test
```

[`spec/`](https://github.com/o0lp/softly/tree/main/spec) has the cases that Softly must pass in every language. Read it before you add or change a check.
