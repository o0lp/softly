# Softly for Python

Soft assertions for Python tests. A test records every failed check instead of stopping at the first one, and fails once, at its end, with all of them in a bug report that you can paste into your tracker as it is.

```shell
pip install softly
```

```python
from softly import step, verify


def test_order(client):
    step("Open order 42")
    response = client.get("/orders/42")
    order = response.json()

    verify(response).is_ok()
    verify(order["total"], "order total").is_equal_to(10)
    verify(order["items"]).has_count(3)
```

There is nothing to set up: the pytest plugin comes with the package. If the first and last check fail, pytest prints a finished bug report:

````text
2 soft assertion(s) failed.

===== BUG REPORT: copy everything below this line =====

# test_orders.test_order: response (expected 200 OK, but was 500 Internal Server Error) and 1 more

- **Test:** `tests/test_orders.py::test_order`
- **Failed:** 2026-12-30 14:03:11 UTC

## Steps to reproduce

1. Open order 42
2. To do all of this automatically, run the test: `pytest "tests/test_orders.py::test_order"`

## Failure 1 of 2: response

**Expected:** `200 OK`

**Actual:** `500 Internal Server Error`

Checked at [`tests/test_orders.py:9`](https://github.com/acme/shop/blob/0123456/tests/test_orders.py#L9).

## Failure 2 of 2: order["items"]

**Expected:** `3`

**Actual:** `2: ['pen', 'paper']`

Checked at [`tests/test_orders.py:11`](https://github.com/acme/shop/blob/0123456/tests/test_orders.py#L11).

## Environment

- **Repository:** acme/shop
- **Branch:** main
- **Commit:** 0123456
- **Build:** https://github.com/acme/shop/actions/runs/42 (GitHub Actions)
- **System:** Ubuntu 24.04.5 LTS, x86_64
- **Runtime:** Python 3.13.18
- **Culture:** en_US, time zone UTC

===== END OF BUG REPORT =====
````

Copy it into GitHub, Azure DevOps, Jira or any other tracker. It is Markdown, and common secrets in it are masked.

Softly needs Python 3.11 or later and no other package. The plugin needs pytest 8 or later.

## How it works

- **Checks can be chained:** `verify(name).starts_with_text("A").has_count(5)`.
- **Without a message,** the report shows the code between the brackets of `verify(...)`.
- **Fixtures count too.** A failed check in a fixture doesn't stop the test, and shows up in its report.
- **An ordinary `assert`** still stops the test. The bug report below its error has both, the error and the failed checks from before.
- **A skip never hides a failure,** and a failed check in another thread counts.
- **Outside a test,** nobody would see a recorded failure, so a failed check raises at once.

## Bug reports

```python
from softly import add_report_section, set_environment, step

set_environment("Site", "https://staging.shop.example")  # once, in conftest.py

step("Put two chairs in the cart")
add_report_section("Last response", lambda: response.text)
```

- **`step`** says what the test does, so that somebody else can follow it.
- **`add_report_section`** adds evidence. It is only read when the test fails.
- **`set_environment`** names the tested system. The repository, branch, commit and a link to the build come from GitHub Actions, Azure Pipelines, GitLab CI or Jenkins.
- **The name of the computer or the user** is never in a report, and paths start in the repository.
- **A copy button on GitHub:** set `SOFTLY_BUG_REPORT_FILE` to `$GITHUB_STEP_SUMMARY`, and the summary of the job shows every report in a block of its own.
- **Turn it off** with `SOFTLY_BUG_REPORTS=false`. The message is then a short list of the failures.

## Checks

| For | Checks |
|---|---|
| Any value | `is_equal_to`, `is_not_equal_to`, `is_true`, `is_false`, `is_none`, `is_not_none`, `is_one_of`, `is_same_as`, `is_not_same_as`, `is_instance_of`, `is_not_instance_of` |
| Numbers and dates | `is_greater_than`, `is_greater_than_or_equal_to`, `is_less_than`, `is_less_than_or_equal_to`, `is_in_range`, `is_close_to` |
| Text | `contains_text`, `does_not_contain_text`, `starts_with_text`, `ends_with_text`, `matches`, `does_not_match` |
| Collections | `has_count`, `is_empty`, `is_not_empty`, `contains_value`, `does_not_contain_value`, `contains_all`, `has_same_items_as`, `has_no_duplicates`, `is_in_order`, `is_in_descending_order`, `all_satisfy`, `any_satisfy`, `none_satisfy` |
| Dictionaries | `has_key`, `does_not_have_key`, `has_entry` |
| Objects and JSON | `is_equivalent_to` and `is_json_equivalent_to`, both with `ignore_members=["id"]` |
| HTTP | `has_status`, `is_success_status`, `is_client_error_status`, `is_server_error_status`, `is_ok`, `is_created`, `is_no_content`, `is_bad_request`, `is_unauthorized`, `is_forbidden`, `is_not_found` |

The HTTP checks take a number or any response with a `status_code` or a `status`, such as those of requests, httpx and Playwright.

Exceptions have a block of their own:

```python
from softly import verify_raises

with verify_raises(ValueError, "too long") as caught:
    rename("x" * 300)
```

## A step that must pass

`soft_scope` collects the checks of a block and raises at its end. Use it when the rest of the test makes no sense after a failure, or without pytest:

```python
from softly import soft_scope, verify

with soft_scope():
    verify(cart.items).has_count(1)
    verify(cart.total).is_greater_than(0)
pay(cart)
```

## Secrets

Values of names such as `password`, `token`, `api_key`, `client_secret` and `x-auth-token` are masked in the report, in JSON, addresses, dictionaries and dataclasses. So are credentials in `Authorization` headers using `Basic`, `Bearer`, `Digest`, `Negotiate`, `Token` or `ApiKey`, cookie headers, bearer tokens, JSON web tokens, tokens of GitHub, and passwords in addresses. This is a safety net and does not know your own formats. Add those in `conftest.py`:

```python
from softly import configure

configure(redact=lambda text: text.replace(ACCOUNT, "<account>"))
```

What pytest itself prints, such as the output of `print` or an ordinary `assert`, is not masked.

## Options

`configure(...)` changes them for all following checks:

| Option | Default | Effect |
|---|---|---|
| `redact_sensitive_values` | `True` | The built-in masking |
| `redact` | `None` | Your own masking |
| `max_detail_length` | `None` | Cuts longer values, and says so |
| `include_location` | `True` | The file and line of a failure |
| `on_failure` | `None` | Called after each failure, for example to take a screenshot |
| `bug_reports` | `None` | `True` or `False` decides instead of `SOFTLY_BUG_REPORTS`. `True` also gives `soft_scope` a report outside pytest. |
| `bug_report_file` | `None` | A file to add every report to, instead of the one in `SOFTLY_BUG_REPORT_FILE` |

## Working on it

```shell
cd python
pip install -e . --group dev
ruff format --check && ruff check && mypy && pytest
```

[`spec/`](https://github.com/o0lp/softly/tree/main/spec) has the cases that Softly must pass in every language. Read it before you add or change a check.
