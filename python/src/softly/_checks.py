from __future__ import annotations

import ast
import dataclasses
import itertools
import json
import linecache
import re
import sys
from collections.abc import Callable, Collection, Iterable, Iterator, Mapping, Set
from contextlib import contextmanager
from enum import Enum
from http import HTTPStatus
from itertools import islice, zip_longest
from types import FrameType, ModuleType
from typing import Any, Generic, TypeVar

from ._log import record

T = TypeVar("T")
E = TypeVar("E", bound=BaseException)


class Check(Generic[T]):
    """Checks on one value. Each records its result and returns this object, so they can be chained."""

    def __init__(self, actual: T, message: str) -> None:
        self.actual = actual
        self._message = message

    def _test(
        self,
        name: str,
        test: Callable[[], Any],
        expected: str,
        *,
        actual: str | None = None,
        missing: Callable[[], list[object]] | None = None,
        unexpected: Callable[[], list[object]] | None = None,
        differences: Callable[[], list[str]] | None = None,
    ) -> Check[T]:
        """Run one comparison. One that can't be made, such as 1 < "a", is a failure and not an error."""
        __tracebackhide__ = True
        reason = None
        try:
            passed = bool(test())
        except Exception as error:
            passed = False
            reason = f"The check could not be made: {type(error).__name__}: {error}"
        details = [("Expected", expected), ("Actual", show(self.actual) if actual is None else actual)]
        if reason:
            details.append(("Reason", reason))
        elif not passed:
            for label, difference in (("Missing", missing), ("Unexpected", unexpected)):
                if difference and (items := difference()):
                    details.append((label, show(items)))
            if differences and (lines := differences()):
                details.append(("Differences", "\n".join(lines)))
        record(passed, name, details, self._message)
        return self

    def _items(self) -> Collection[Any]:
        """The items. An iterator is read once and kept, so that chained checks see the same items."""
        if self.actual is None:
            raise TypeError("the value is None")
        if not isinstance(self.actual, Collection):
            self.actual = list(self.actual)  # type: ignore[call-overload]
        return self.actual

    def _text(self) -> str:
        if not isinstance(self.actual, str):
            raise TypeError(f"the value is {type(self.actual).__name__}, not str")
        return self.actual

    # Any value

    def is_equal_to(self, expected: object) -> Check[T]:
        return self._test(
            "is_equal_to",
            lambda: self.actual == expected,
            show(expected),
            differences=lambda: _list_differences(self.actual, expected),
        )

    def is_not_equal_to(self, expected: object) -> Check[T]:
        return self._test("is_not_equal_to", lambda: self.actual != expected, f"not {show(expected)}")

    def is_true(self) -> Check[T]:
        """Passes only for True. A list with items, for example, is not True."""
        return self._test("is_true", lambda: self.actual is True, "True")

    def is_false(self) -> Check[T]:
        """Passes only for False."""
        return self._test("is_false", lambda: self.actual is False, "False")

    def is_none(self) -> Check[T]:
        return self._test("is_none", lambda: self.actual is None, "None")

    def is_not_none(self) -> Check[T]:
        return self._test("is_not_none", lambda: self.actual is not None, "not None")

    def is_same_as(self, expected: object) -> Check[T]:
        return self._test(
            "is_same_as", lambda: self.actual is expected, f"the same object as {show(expected)}"
        )

    def is_not_same_as(self, expected: object) -> Check[T]:
        return self._test("is_not_same_as", lambda: self.actual is not expected, "another object")

    def is_instance_of(self, expected: type) -> Check[T]:
        return self._test(
            "is_instance_of",
            lambda: isinstance(self.actual, expected),
            expected.__name__,
            actual=f"{type(self.actual).__name__}: {show(self.actual)}",
        )

    def is_not_instance_of(self, expected: type) -> Check[T]:
        return self._test(
            "is_not_instance_of", lambda: not isinstance(self.actual, expected), f"not {expected.__name__}"
        )

    def is_one_of(self, expected: Iterable[object]) -> Check[T]:
        options = list(expected)
        return self._test("is_one_of", lambda: self.actual in options, f"one of {show(options)}")

    # Numbers, dates and anything else with an order

    def is_greater_than(self, expected: Any) -> Check[T]:
        return self._test("is_greater_than", lambda: self.actual > expected, f"> {show(expected)}")

    def is_greater_than_or_equal_to(self, expected: Any) -> Check[T]:
        return self._test(
            "is_greater_than_or_equal_to", lambda: self.actual >= expected, f">= {show(expected)}"
        )

    def is_less_than(self, expected: Any) -> Check[T]:
        return self._test("is_less_than", lambda: self.actual < expected, f"< {show(expected)}")

    def is_less_than_or_equal_to(self, expected: Any) -> Check[T]:
        return self._test("is_less_than_or_equal_to", lambda: self.actual <= expected, f"<= {show(expected)}")

    def is_in_range(self, minimum: Any, maximum: Any) -> Check[T]:
        """Both ends count."""
        return self._test(
            "is_in_range",
            lambda: minimum <= self.actual <= maximum,
            f"from {show(minimum)} to {show(maximum)}",
        )

    def is_close_to(self, expected: Any, tolerance: Any) -> Check[T]:
        """The tolerance is absolute. For dates and times it is a timedelta."""
        return self._test(
            "is_close_to",
            lambda: abs(self.actual - expected) <= tolerance,
            f"{show(expected)} +/- {show(tolerance)}",
        )

    # Text

    def contains_text(self, expected: str, *, ignore_case: bool = False) -> Check[T]:
        return self._test(
            "contains_text",
            lambda: _fold(expected, ignore_case) in _fold(self._text(), ignore_case),
            show(expected),
        )

    def does_not_contain_text(self, expected: str, *, ignore_case: bool = False) -> Check[T]:
        return self._test(
            "does_not_contain_text",
            lambda: _fold(expected, ignore_case) not in _fold(self._text(), ignore_case),
            f"no {show(expected)}",
        )

    def starts_with_text(self, expected: str, *, ignore_case: bool = False) -> Check[T]:
        return self._test(
            "starts_with_text",
            lambda: _fold(self._text(), ignore_case).startswith(_fold(expected, ignore_case)),
            f"{show(expected)} at the start",
        )

    def ends_with_text(self, expected: str, *, ignore_case: bool = False) -> Check[T]:
        return self._test(
            "ends_with_text",
            lambda: _fold(self._text(), ignore_case).endswith(_fold(expected, ignore_case)),
            f"{show(expected)} at the end",
        )

    def matches(self, pattern: str | re.Pattern[str]) -> Check[T]:
        """The pattern may match anywhere in the text. Use ^ and $ for the whole text."""
        return self._test(
            "matches", lambda: re.search(pattern, self._text()), f"a match of {show(_pattern(pattern))}"
        )

    def does_not_match(self, pattern: str | re.Pattern[str]) -> Check[T]:
        return self._test(
            "does_not_match",
            lambda: not re.search(pattern, self._text()),
            f"no match of {show(_pattern(pattern))}",
        )

    # Lists, sets, dictionaries and other collections

    def has_count(self, expected: int) -> Check[T]:
        """Count the items, or the characters of a text."""
        try:
            actual = f"{len(self._items())}: {show(self.actual)}"
        except Exception:
            actual = show(self.actual)
        return self._test("has_count", lambda: len(self._items()) == expected, str(expected), actual=actual)

    def is_empty(self) -> Check[T]:
        return self._test("is_empty", lambda: len(self._items()) == 0, "nothing in it")

    def is_not_empty(self) -> Check[T]:
        return self._test("is_not_empty", lambda: len(self._items()) > 0, "something in it")

    def contains_value(self, expected: object) -> Check[T]:
        return self._test("contains_value", lambda: expected in list(self._items()), show(expected))

    def does_not_contain_value(self, expected: object) -> Check[T]:
        return self._test(
            "does_not_contain_value", lambda: expected not in list(self._items()), f"no {show(expected)}"
        )

    def contains_all(self, expected: Iterable[object]) -> Check[T]:
        """Every expected item is there. How often doesn't count."""
        wanted = list(expected)

        def missing() -> list[object]:
            items = list(self._items())
            return [item for item in wanted if item not in items]

        return self._test("contains_all", lambda: not missing(), f"all of {show(wanted)}", missing=missing)

    def has_same_items_as(self, expected: Iterable[object]) -> Check[T]:
        """The same items in any order. How often each is there counts."""
        wanted = list(expected)
        return self._test(
            "has_same_items_as",
            lambda: not _without(wanted, self._items()) and not _without(self._items(), wanted),
            f"in any order: {show(wanted)}",
            missing=lambda: _without(wanted, self._items()),
            unexpected=lambda: _without(self._items(), wanted),
        )

    def has_no_duplicates(self) -> Check[T]:
        def test() -> bool:
            items = list(self._items())
            return not any(item in items[:index] for index, item in enumerate(items))

        return self._test("has_no_duplicates", test, "each item once")

    def is_in_order(self) -> Check[T]:
        return self._test(
            "is_in_order",
            lambda: all(a <= b for a, b in itertools.pairwise(self._items())),
            "items from low to high",
        )

    def is_in_descending_order(self) -> Check[T]:
        return self._test(
            "is_in_descending_order",
            lambda: all(a >= b for a, b in itertools.pairwise(self._items())),
            "items from high to low",
        )

    def all_satisfy(self, predicate: Callable[[Any], object]) -> Check[T]:
        """Passes for an empty collection."""
        return self._test("all_satisfy", lambda: all(map(predicate, self._items())), "true for every item")

    def any_satisfy(self, predicate: Callable[[Any], object]) -> Check[T]:
        return self._test("any_satisfy", lambda: any(map(predicate, self._items())), "true for an item")

    def none_satisfy(self, predicate: Callable[[Any], object]) -> Check[T]:
        return self._test("none_satisfy", lambda: not any(map(predicate, self._items())), "true for no item")

    def has_key(self, key: object) -> Check[T]:
        return self._test("has_key", lambda: key in self._mapping(), f"key {show(key)}")

    def does_not_have_key(self, key: object) -> Check[T]:
        return self._test("does_not_have_key", lambda: key not in self._mapping(), f"no key {show(key)}")

    def has_entry(self, key: object, value: object) -> Check[T]:
        return self._test(
            "has_entry",
            lambda: key in self._mapping() and self._mapping()[key] == value,
            show({key: value}),
        )

    def _mapping(self) -> Mapping[Any, Any]:
        if not isinstance(self.actual, Mapping):
            raise TypeError(f"the value is {type(self.actual).__name__}, not a mapping")
        return self.actual

    # JSON

    def is_equivalent_to(self, expected: object, *, ignore_members: Iterable[str] = ()) -> Check[T]:
        """Compare what objects, dictionaries and lists hold, without some members at any depth.

        The case of an ignored name doesn't count. The objects can be of different types.
        """
        ignored = {name.lower() for name in ignore_members}
        return self._test(
            "is_equivalent_to",
            lambda: _to_data(self.actual, ignored) == _to_data(expected, ignored),
            show(expected),
            differences=lambda: _list_differences(self.actual, expected, ignored),
        )

    def is_json_equivalent_to(self, expected: str, *, ignore_members: Iterable[str] = ()) -> Check[T]:
        """Compare two JSON texts by content. Spaces and the order of properties don't count."""
        ignored = {name.lower() for name in ignore_members}
        return self._test(
            "is_json_equivalent_to",
            lambda: _to_data(json.loads(self._text()), ignored) == _to_data(json.loads(expected), ignored),
            show(expected),
            differences=lambda: _list_differences(json.loads(self._text()), json.loads(expected), ignored),
        )

    # HTTP: a number, an http.HTTPStatus, or a response of requests, httpx, aiohttp, urllib or Playwright

    def has_status(self, expected: int) -> Check[T]:
        return self._status("has_status", lambda code: code == expected, show_status(expected))

    def is_success_status(self) -> Check[T]:
        return self._status("is_success_status", lambda code: 200 <= code <= 299, "200 to 299")

    def is_client_error_status(self) -> Check[T]:
        return self._status("is_client_error_status", lambda code: 400 <= code <= 499, "400 to 499")

    def is_server_error_status(self) -> Check[T]:
        return self._status("is_server_error_status", lambda code: 500 <= code <= 599, "500 to 599")

    def is_ok(self) -> Check[T]:
        return self._status("is_ok", lambda code: code == 200, show_status(200))

    def is_created(self) -> Check[T]:
        return self._status("is_created", lambda code: code == 201, show_status(201))

    def is_no_content(self) -> Check[T]:
        return self._status("is_no_content", lambda code: code == 204, show_status(204))

    def is_bad_request(self) -> Check[T]:
        return self._status("is_bad_request", lambda code: code == 400, show_status(400))

    def is_unauthorized(self) -> Check[T]:
        return self._status("is_unauthorized", lambda code: code == 401, show_status(401))

    def is_forbidden(self) -> Check[T]:
        return self._status("is_forbidden", lambda code: code == 403, show_status(403))

    def is_not_found(self) -> Check[T]:
        return self._status("is_not_found", lambda code: code == 404, show_status(404))

    def _status(self, name: str, test: Callable[[int], bool], expected: str) -> Check[T]:
        try:
            code: int | None = status_code(self.actual)
        except TypeError:
            code = None
        return self._test(
            name,
            lambda: test(status_code(self.actual)),
            expected,
            actual=None if code is None else show_status(code),
        )


def verify(actual: T, message: str | None = None) -> Check[T]:
    """Start checks on a value. Without a message, the report shows the code of the value."""
    return Check(actual, message or _source_of_argument(sys._getframe(1)) or "value")


class Caught(Generic[E]):
    """The exception that a block of :func:`verify_raises` raised, or None."""

    exception: E | None = None


@contextmanager
def verify_raises(expected: type[E], contains: str = "", message: str | None = None) -> Iterator[Caught[E]]:
    """Check that a block raises an exception, with a text in its message if you give one."""
    __tracebackhide__ = True
    caught: Caught[E] = Caught()
    wanted = expected.__name__ + (f" with {show(contains)}" if contains else "")
    actual, passed = "no exception", False
    try:
        yield caught
    except Exception as error:
        actual = f"{type(error).__name__}: {error}"
        if isinstance(error, expected):
            passed = contains in str(error)
            caught.exception = error
    record(passed, "verify_raises", [("Expected", wanted), ("Actual", actual)], message or f"raises {wanted}")


def show(value: object) -> str:
    """The repr. A broken one must not hide the result of a check."""
    try:
        return repr(value)
    except Exception as error:
        return f"<{type(value).__name__}, its repr raised {type(error).__name__}>"


def status_code(value: object) -> int:
    for candidate in (value, getattr(value, "status_code", None), getattr(value, "status", None)):
        if isinstance(candidate, int) and not isinstance(candidate, bool):
            return int(candidate)
    raise TypeError(f"{type(value).__name__} has no HTTP status")


def show_status(code: int) -> str:
    try:
        return f"{code} {HTTPStatus(code).phrase}"
    except ValueError:
        return str(code)


def _fold(text: str, ignore_case: bool) -> str:
    return text.casefold() if ignore_case else text


def _pattern(pattern: str | re.Pattern[str]) -> str:
    return pattern if isinstance(pattern, str) else pattern.pattern


def _without(items: Iterable[object], others: Iterable[object]) -> list[object]:
    """The items that are left when each of the others takes one away. Works without hashes."""
    left = list(items)
    for other in others:
        if other in left:
            left.remove(other)
    return left


def _to_data(value: object, ignored: Set[str] = frozenset()) -> object:
    """Turn objects into dictionaries, at any depth and without the ignored members."""
    if (members := _members_of(value)) is not None:
        return {
            k: _to_data(v, ignored)
            for k, v in members.items()
            if not (isinstance(k, str) and k.lower() in ignored)
        }
    if isinstance(value, (list, tuple)):
        return [_to_data(item, ignored) for item in value]
    return value


def _members_of(value: object) -> Mapping[Any, object] | None:
    """The parts of an object, or None for what is a value of its own, such as a date."""
    if isinstance(value, Mapping):
        return value
    if isinstance(value, type):
        return None
    if dataclasses.is_dataclass(value):
        return {
            field.name: getattr(value, field.name) for field in dataclasses.fields(value) if field.compare
        }
    if isinstance(value, tuple) and hasattr(value, "_fields"):  # a named tuple
        return dict(zip(value._fields, value, strict=True))
    # An object without a comparison of its own only equals itself, which says nothing about what it holds.
    is_plain = type(value).__eq__ is object.__eq__ and not callable(value)
    if (is_plain or hasattr(type(value), "__pydantic_fields__")) and not isinstance(
        value, (Enum, ModuleType, BaseException)
    ):
        return getattr(value, "__dict__", None)
    return None


MAX_DIFFERENCES = 10
_MISSING = object()


def _list_differences(actual: object, expected: object, ignored: Set[str] = frozenset()) -> list[str]:
    actual, expected = _to_data(actual, ignored), _to_data(expected, ignored)
    if not isinstance(actual, (dict, list)) or type(actual) is not type(expected):
        return []
    lines = list(islice(_find_differences(actual, expected, "$"), MAX_DIFFERENCES + 1))
    return lines if len(lines) <= MAX_DIFFERENCES else [*lines[:-1], "... more differences not shown"]


def _find_differences(actual: object, expected: object, path: str) -> Iterator[str]:
    if isinstance(actual, dict) and isinstance(expected, dict):
        for key in sorted({**expected, **actual}, key=str):
            name = f"{path}.{key}"
            yield from _find_differences(actual.get(key, _MISSING), expected.get(key, _MISSING), name)
    elif isinstance(actual, list) and isinstance(expected, list):
        for index, (left, right) in enumerate(zip_longest(actual, expected, fillvalue=_MISSING)):
            yield from _find_differences(left, right, f"{path}[{index}]")
    elif not actual == expected:
        wanted, found = ("<missing>" if item is _MISSING else show(item) for item in (expected, actual))
        yield f"{path}: expected {wanted}, actual {found}"


def _source_of_argument(frame: FrameType) -> str | None:
    """The code between the brackets of verify(...), read from the source file."""
    try:
        positions = next(itertools.islice(frame.f_code.co_positions(), frame.f_lasti // 2, None))
        first, last, start, end = positions
        if first is None or last is None or start is None or end is None:
            return None
        lines = [
            linecache.getline(frame.f_code.co_filename, number, frame.f_globals).encode()
            for number in range(first, last + 1)
        ]
        lines[-1] = lines[-1][:end]
        lines[0] = lines[0][start:]
        source = b"".join(lines).decode()
        call = ast.parse(source, mode="eval").body
        if isinstance(call, ast.Call) and call.args:
            return ast.get_source_segment(source, call.args[0])
    except (StopIteration, SyntaxError, ValueError):
        pass
    return None
