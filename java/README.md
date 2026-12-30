# Softly for Java

Soft assertions for JUnit and TestNG. A test records every failed check instead of stopping at the first one, and fails once, at its end, with all of them in a bug report that you can paste into your tracker as it is.

> **Not released yet.** The package will be `com.o0lp:softly` on Maven Central. Until then, build it from a copy of this repository: run `mvn install -DskipTests` in `java`, and add version `0.1.0` to your project.

```java
import static com.o0lp.softly.Softly.step;
import static com.o0lp.softly.Softly.verify;

class LampTest {
    @Test
    void firstProductIsALamp() throws Exception {
        step("Read product 1");
        var address = URI.create("https://practice-automation.o0lp.com/api/products/1");
        var product = new ObjectMapper().readTree(address.toURL());

        verify(product.has("id"), "it has an id").isTrue();
        verify(product.get("name").asText()).isEqualTo("Desk lamp");
        verify(product.get("price").asDouble(), "price").isLessThan(50);
    }
}
```

The first product of our [practice site](https://practice-automation.o0lp.com) is a backpack, so two of the three checks fail. The message is a finished bug report:

```text
2 soft assertion(s) failed.

===== BUG REPORT: copy everything below this line =====

# LampTest.firstProductIsALamp: product.get("name").asText() (expected "Desk lamp", but was "Canvas Backpack") and 1 more

- **Test:** `shop.LampTest.firstProductIsALamp`
- **Failed:** 2026-12-30 02:46:53 UTC

## Steps to reproduce

1. Read product 1
2. To do all of this automatically, run the test: `mvn test -Dtest=shop.LampTest#firstProductIsALamp`

## Failure 1 of 2: product.get("name").asText()

**Expected:** `"Desk lamp"`

**Actual:** `"Canvas Backpack"`

Checked at [`src/test/java/shop/LampTest.java:18`](https://github.com/acme/shop/blob/0123456/src/test/java/shop/LampTest.java#L18).

## Failure 2 of 2: price

**Expected:** `< 50`

**Actual:** `59.99`

Checked at [`src/test/java/shop/LampTest.java:19`](https://github.com/acme/shop/blob/0123456/src/test/java/shop/LampTest.java#L19).

## Environment

- **Repository:** acme/shop
- **Branch:** main
- **Commit:** 0123456
- **Build:** https://github.com/acme/shop/actions/runs/42 (GitHub Actions)
- **System:** Ubuntu 24.04.5 LTS, amd64
- **Runtime:** Java 21.0.13.1
- **Culture:** en-US, time zone UTC

===== END OF BUG REPORT =====
```

Copy it into GitHub, Azure DevOps, Jira or any other tracker. It is Markdown, and common secrets in it are masked.

## Set it up

Softly needs Java 17 or later and no other package:

```xml
<dependency>
  <groupId>com.o0lp</groupId>
  <artifactId>softly</artifactId>
  <version>0.1.0</version>
  <scope>test</scope>
</dependency>
```

| Test framework | What to add |
|---|---|
| **JUnit** 5 or 6 | `junit.jupiter.extensions.autodetection.enabled=true` in `src/test/resources/junit-platform.properties` makes every test soft. For one class, use `@ExtendWith(SoftlyExtension.class)`. |
| **TestNG** 7.5 or later | Nothing. TestNG finds Softly by itself. |
| **Another one** | Put [`softScope`](#a-step-that-must-pass) in the test |

## How it works

- **Checks can be chained:** `verify(name).startsWithText("A").hasCount(5)`.
- **Without a message,** the report shows the code between the brackets of `verify(...)`. Java names only the line, so with two calls on one line it says `value`.
- **Setup and cleanup count too.** A failed check in `@BeforeEach`, `@AfterEach` or `@BeforeMethod` doesn't stop the test, and shows up in its report. TestNG ends a test before `@AfterMethod`, so that one has its own report.
- **An ordinary assertion** still stops the test. The report has both, the error and the failed checks from before, and is a suppressed exception of that error.
- **Tests that run at the same time** keep their own checks, also in threads that they start. A thread of a shared pool can't know its test. If several tests run then, the check throws an error that says so.
- **Outside a test,** nobody would see a recorded failure, so a failed check throws at once. That includes `@BeforeAll` and `@AfterAll`.
- **With Mockito,** which has a `verify` too, write `Softly.verify(...)`.

## Bug reports

```java
Softly.setEnvironment("Site", "https://staging.shop.example"); // once, before the tests

Softly.step("Put two chairs in the cart");
Softly.addReportSection("Last response", () -> response.body());
```

- **`step`** says what the test does, so that somebody else can follow it.
- **`addReportSection`** adds evidence. It is only read when the test fails.
- **`setEnvironment`** names the tested system. The repository, branch, commit and a link to the build come from GitHub Actions, Azure Pipelines, GitLab CI or Jenkins.
- **The name of the computer or the user** is never in a report, and paths start in the repository.
- **A copy button on GitHub:** set `SOFTLY_BUG_REPORT_FILE` to `$GITHUB_STEP_SUMMARY`, and the summary of the job shows every report in a block of its own.
- **Turn it off** with `SOFTLY_BUG_REPORTS=false`. The message is then a short list of the failures.

## Checks

| For | Checks |
|---|---|
| Any value | `isEqualTo`, `isNotEqualTo`, `isTrue`, `isFalse`, `isNull`, `isNotNull`, `isOneOf`, `isSameAs`, `isNotSameAs`, `isInstanceOf`, `isNotInstanceOf` |
| Numbers, dates and text | `isGreaterThan`, `isGreaterThanOrEqualTo`, `isLessThan`, `isLessThanOrEqualTo`, `isInRange`, `isCloseTo` |
| Text | `containsText`, `doesNotContainText`, `startsWithText`, `endsWithText`, each also with `IgnoringCase` at its end, `matches`, `doesNotMatch` |
| Arrays, collections and streams | `hasCount`, `isEmpty`, `isNotEmpty`, `containsValue`, `doesNotContainValue`, `containsAll`, `hasSameItemsAs`, `hasNoDuplicates`, `isInOrder`, `isInDescendingOrder`, `allSatisfy`, `anySatisfy`, `noneSatisfy` |
| Maps | `hasKey`, `doesNotHaveKey`, `hasEntry` |
| Objects and JSON | `isEquivalentTo` and `isJsonEquivalentTo`, both with names to leave out: `isEquivalentTo(order, "id")` |
| HTTP | `hasStatus`, `isSuccessStatus`, `isClientErrorStatus`, `isServerErrorStatus`, `isOk`, `isCreated`, `isNoContent`, `isBadRequest`, `isUnauthorized`, `isForbidden`, `isNotFound` |

- **`isEqualTo` compares content,** also of arrays and nested lists, and numbers by value: `1` is equal to `1L`. Other objects need an `equals`. `isEquivalentTo` compares their fields without one.
- **Two types have no order.** `verify("2").isGreaterThan(1)` fails, and the report says why.
- **For times,** the tolerance is a `Duration`: `verify(order.createdAt()).isCloseTo(Instant.now(), Duration.ofSeconds(5))`.
- **A condition names the type of an item:** `verify(orders).allSatisfy((Order it) -> it.total() > 0)`.
- **The HTTP checks** take a number or any response with a method such as `statusCode()`, `getStatusCode()`, `status()` or `code()`, such as those of Java, REST Assured, Spring, OkHttp and Playwright.

Exceptions have a check of their own. It returns the exception, or nothing when the check failed:

```java
Softly.verifyThrows(IllegalArgumentException.class, () -> rename("x".repeat(300)));
Softly.verifyThrows(IOException.class, "too long", () -> save(order));
```

## A step that must pass

`softScope` collects the checks of a piece of code and throws at its end. Use it when the rest of the test makes no sense after a failure, or with another test framework:

```java
Softly.softScope(() -> {
    verify(cart.items()).hasCount(1);
    verify(cart.total()).isGreaterThan(0);
});
pay(cart);
```

## Secrets

Values of names such as `password`, `token`, `apiKey` and `clientSecret` are masked in the report, in JSON, addresses, records, objects and maps. So are `Authorization` and cookie headers, bearer tokens, JSON web tokens, tokens of GitHub, and passwords in addresses. This is a safety net and does not know your own formats. Add those once, before the tests:

```java
Softly.configure(it -> it.redact(text -> text.replace(account, "<account>")));
```

What the test framework itself prints, such as `System.out` or an ordinary assertion, is not masked.

## Options

`Softly.configure(it -> ...)` changes them for all following checks, and returns the ones from before:

| Option | Default | Effect |
|---|---|---|
| `redactSensitiveValues` | `true` | The built-in masking |
| `redact` | none | Your own masking |
| `maxDetailLength` | none | Cuts longer values, and says so |
| `includeLocation` | `true` | The file and line of a failure |
| `onFailure` | none | Called after each failure |
| `bugReports` | none | `true` or `false` decides instead of `SOFTLY_BUG_REPORTS`. `true` also gives `softScope` a report. |
| `bugReportFile` | none | A file to add every report to, instead of the one in `SOFTLY_BUG_REPORT_FILE` |

## Working on it

```shell
cd java
mvn spotless:apply verify
```

[`spec/`](https://github.com/o0lp/softly/tree/main/spec) has the cases that Softly must pass in every language. Read it before you add or change a check.
