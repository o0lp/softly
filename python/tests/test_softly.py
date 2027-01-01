import dataclasses
import datetime
import http
import re
import threading
import time
from dataclasses import dataclass
from fractions import Fraction

import pytest

import softly
from softly import SoftlyError, configure, current_log, soft_scope, verify, verify_raises
from softly._redaction import mask_secrets


@pytest.fixture
def options():
    before = configure()
    yield
    configure(**{field.name: getattr(before, field.name) for field in dataclasses.fields(before)})


def failures_of(check):
    try:
        with soft_scope():
            check()
    except SoftlyError as error:
        return error.failures
    return ()


def test_report_has_every_failure_and_the_line_of_each():
    order = {"total": 12, "items": [1, 2]}
    with pytest.raises(SoftlyError) as caught, soft_scope():
        verify(order["total"], "order total").is_equal_to(10)
        verify(order["total"]).is_greater_than(1)
        verify(order["items"]).has_count(3)
    line = test_report_has_every_failure_and_the_line_of_each.__code__.co_firstlineno + 3
    file = verify_file()
    assert str(caught.value) == (
        "2 soft assertion(s) failed.\n"
        "\n"
        "[FAIL]\n"
        "Assertion #1: is_equal_to\n"
        "Expected: 10\n"
        "Actual: 12\n"
        f"Location: {file}:{line}\n"
        "Message: order total\n"
        "[FAIL]\n"
        "Assertion #3: has_count\n"
        "Expected: 3\n"
        "Actual: 2: [1, 2]\n"
        f"Location: {file}:{line + 2}\n"
        'Message: order["items"]'
    )


def verify_file():
    return softly._log._shorten(__file__)


def test_message_is_the_code_of_the_value_over_more_lines():
    name = "é"
    (failure,) = failures_of(
        lambda: verify(
            name.upper()
            .lower(),
        ).is_equal_to("x")
    )  # fmt: skip
    assert failure.message == "name.upper() .lower()"


def test_checks_are_chained_and_an_iterator_is_read_once():
    (failure,) = failures_of(lambda: verify(n for n in (1, 2)).has_count(2).contains_value(2).is_empty())
    assert failure.assertion == "is_empty"
    assert ("Actual", "[1, 2]") in failure.details


def test_a_comparison_that_cannot_be_made_is_a_failure():
    (failure,) = failures_of(lambda: verify(1).is_less_than("a"))
    assert "TypeError" in dict(failure.details)["Reason"]


def test_a_broken_repr_does_not_hide_the_result():
    class Broken:
        def __repr__(self):
            raise ValueError

    (failure,) = failures_of(lambda: verify(Broken()).is_none())
    assert "its repr raised ValueError" in dict(failure.details)["Actual"]


def test_differences_of_lists_are_named():
    (failure,) = failures_of(lambda: verify([1, 2]).has_same_items_as([2, 3]))
    assert dict(failure.details)["Missing"] == "[3]"
    assert dict(failure.details)["Unexpected"] == "[1]"


def test_lists_and_objects_say_where_they_differ():
    def differences(check):
        return dict(failures_of(check)[0].details).get("Differences")

    assert differences(lambda: verify([1, "b"]).is_equal_to([1, "a", 3])) == (
        "$[1]: expected 'a', actual 'b'\n$[2]: expected 3, actual <missing>"
    )
    assert differences(lambda: verify('{"a": 1}').is_json_equivalent_to('{"b": 1}')) == (
        "$.a: expected <missing>, actual 1\n$.b: expected 1, actual <missing>"
    )
    many = differences(lambda: verify([1] * 12).is_equal_to([2] * 12))
    assert many.endswith("$[9]: expected 2, actual 1\n... more differences not shown")
    assert differences(lambda: verify([1]).is_equal_to("a")) is None


def test_objects_are_compared_by_what_they_hold():
    @dataclass
    class Line:
        id: int
        item: str

    class Order:
        def __init__(self, number, *lines):
            self.number, self.lines = number, list(lines)

    order = Order(1, Line(1, "tea"))
    with soft_scope():
        verify(order).is_equivalent_to(Order(1, Line(1, "tea")))
        verify(order).is_equivalent_to(Order(1, Line(2, "tea")), ignore_members=["ID"])
        verify(order).is_equivalent_to({"number": 1, "lines": [{"id": 1, "item": "tea"}]})
        verify(Fraction(1, 2)).is_equivalent_to(Fraction(1, 2))
    assert "$.lines[0].item: expected 'cup', actual 'tea'" in str(
        failures_of(lambda: verify(order).is_equivalent_to(Order(1, Line(1, "cup"))))[0].details
    )


def test_other_checks():
    day = datetime.datetime(2026, 12, 30)
    marker = object()

    def passing():
        verify("Ready").contains_text("rEA", ignore_case=True).does_not_contain_text("x", ignore_case=True)
        verify("Ready").starts_with_text("rE", ignore_case=True).ends_with_text("DY", ignore_case=True)
        verify("Ready").matches(re.compile("READY", re.I))
        verify(day).is_close_to(day + datetime.timedelta(seconds=1), datetime.timedelta(seconds=2))
        verify(marker).is_same_as(marker).is_not_same_as(object())
        verify(1).is_instance_of(int).is_not_instance_of(str)
        verify([1, 2]).all_satisfy(bool).any_satisfy(lambda n: n > 1).none_satisfy(lambda n: n > 2)
        verify([]).all_satisfy(bool)
        verify({"Id": 1, "a": [{"id": 2, "b": 3}]}).is_equivalent_to({"a": [{"b": 3}]}, ignore_members=["ID"])

    def failing():
        verify(marker).is_same_as(object()).is_not_same_as(marker)
        verify(1).is_instance_of(str).is_not_instance_of(int)
        verify([]).any_satisfy(bool)
        verify([0]).all_satisfy(bool).none_satisfy(lambda n: n == 0)
        verify({"a": 1}).is_equivalent_to({"a": 2})

    assert failures_of(passing) == ()
    assert len(failures_of(failing)) == 8


class Requests:
    status_code = 404


class Playwright:
    status = 404


@pytest.mark.parametrize("response", [404, http.HTTPStatus.NOT_FOUND, Requests(), Playwright()])
def test_status_of_a_response(response):
    assert failures_of(lambda: verify(response).is_not_found().has_status(404)) == ()
    (failure,) = failures_of(lambda: verify(response).is_ok())
    assert dict(failure.details) == {"Expected": "200 OK", "Actual": "404 Not Found"}


def test_something_without_a_status_fails():
    (failure,) = failures_of(lambda: verify("text").is_ok())
    assert "no HTTP status" in dict(failure.details)["Reason"]


def test_verify_raises():
    def passing():
        with verify_raises(ValueError, "bad") as caught:
            raise ValueError("a bad value")
        assert str(caught.exception) == "a bad value"

    def failing():
        with verify_raises(ValueError):
            pass
        with verify_raises(ValueError):
            raise KeyError("x")
        with verify_raises(ValueError, "bad"):
            raise ValueError("good")

    assert failures_of(passing) == ()
    failures = failures_of(failing)
    assert [dict(failure.details)["Actual"] for failure in failures] == [
        "no exception",
        "KeyError: 'x'",
        "ValueError: good",
    ]
    first = failing.__code__.co_firstlineno
    assert [failure.location for failure in failures] == [f"{verify_file()}:{first + n}" for n in (1, 3, 5)]


@dataclasses.dataclass
class User:
    name: str
    password: str


@pytest.mark.parametrize(
    "value",
    [
        {"password": "LEAK"},
        {"password": "it's LEAK"},
        {"api_key": 'a"LEAK'},
        {b"token": b"LEAK"},
        {"Authorization": "Custom LEAK"},
        [("Authorization", "Custom LEAK"), (b"token", b"LEAK")],
        User("ann", "LEAK"),
        {"outer": [{"client_secret": "LEAK"}]},
        '{"body": "{\\"password\\": \\"LEAK\\"}", "it\'s": 1}',
    ],
    ids=repr,
)
def test_secrets_in_what_python_prints(value):
    (failure,) = failures_of(lambda: verify(value).is_none())
    assert "LEAK" not in str(failure)
    assert "***" in str(failure)


def test_a_check_outside_a_test_stops_at_once():
    log = current_log()
    softly._log.set_test_log(None)
    try:
        with pytest.raises(SoftlyError):
            verify(1).is_equal_to(2)
        verify(1).is_equal_to(1)
    finally:
        softly._log.set_test_log(log)


def test_an_error_in_a_scope_shows_the_failures_too():
    with pytest.raises(ZeroDivisionError) as caught, soft_scope():
        verify(1).is_equal_to(2)
        _ = 1 / 0
    assert "1 soft assertion(s) failed." in caught.value.__notes__[0]


def test_threads_number_their_checks_once():
    with soft_scope() as log:
        import contextvars

        def work():
            for _ in range(200):
                verify(1).is_equal_to(1)

        threads = [threading.Thread(target=contextvars.copy_context().run, args=(work,)) for _ in range(5)]
        for thread in threads:
            thread.start()
        for thread in threads:
            thread.join()
    assert len({line.split(":")[0] for line in log.passed}) == 1000


def test_options(options):
    seen = []
    configure(
        redact=lambda text: text.replace("4711", "<account>"),
        max_detail_length=20,
        include_location=False,
        on_failure=seen.append,
    )
    (failure,) = failures_of(lambda: verify("4711" + "x" * 50).is_none())
    assert failure.location is None
    assert dict(failure.details)["Actual"] == "'<account>xxxxxxxxxx... [truncated 41 characters]"
    assert seen == [failure]


def test_a_broken_callback_masks_and_never_stops_the_test(options):
    def broken(_):
        raise RuntimeError("LEAK")

    configure(redact=broken, on_failure=broken)
    with pytest.raises(SoftlyError) as caught, soft_scope() as log:
        verify("LEAK").is_none()
    assert "LEAK" not in str(caught.value)
    assert any("on_failure" in text for text in log.warnings)
    assert "LEAK" not in str(log.warnings)


@pytest.mark.parametrize(
    "text",
    [
        '"password":"' + "\\" * 50_000,
        "'password': '" + 'a\\"' * 25_000,
        "password" * 9_000,
        "\n<" * 50_000,
        "token=a." * 10_000,
    ],
)
def test_masking_a_long_text_is_fast(text):
    start = time.perf_counter()
    mask_secrets(text)
    assert time.perf_counter() - start < 1


@dataclass
class _Session:
    user: str
    passwords: list
    cookies: dict
    token: tuple


class _Wrapped:
    def __init__(self, value):
        self.value = value

    def __repr__(self):
        return f"{type(self).__name__}({self.value!r})"


@pytest.mark.parametrize(
    "value",
    [
        _Session("ann", ["LEAK"], {}, ()),
        _Session("ann", [], {"sid": "LEAK"}, ()),
        _Session("ann", [], {}, ("LEAK",)),
        {"token": _Wrapped("LEAK")},
        {"credentials": {"pin": _Wrapped("LEAK")}},
    ],
)
def test_masks_lists_and_wrappers_as_python_prints_them(value):
    masked = mask_secrets(repr(value))
    assert "LEAK" not in masked
    assert "***" in masked
