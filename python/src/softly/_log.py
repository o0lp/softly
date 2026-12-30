from __future__ import annotations

import os
import sys
import threading
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from contextvars import ContextVar
from dataclasses import dataclass, replace
from types import FrameType
from typing import Any

from ._redaction import MASK, mask_secrets

_PACKAGE = os.path.dirname(os.path.abspath(__file__))


@dataclass(frozen=True)
class Failure:
    """One failed check. Its texts are already masked."""

    number: int
    assertion: str
    details: tuple[tuple[str, str], ...]
    message: str
    location: str | None

    def __str__(self) -> str:
        lines = ["[FAIL]", f"Assertion #{self.number}: {self.assertion}"]
        lines += [f"{name}: {value}" for name, value in self.details]
        if self.location:
            lines.append(f"Location: {self.location}")
        return "\n".join([*lines, f"Message: {self.message}"])


@dataclass(frozen=True)
class Options:
    """How checks are recorded. Set them for a whole run with :func:`configure`."""

    redact_sensitive_values: bool = True
    """Mask common secrets, such as passwords, tokens and Authorization headers."""

    redact: Callable[[str], str] | None = None
    """Your own masking, after the built-in one."""

    max_detail_length: int | None = None
    """Cut longer messages and values. The report says how much was cut."""

    include_location: bool = True
    """Add the file and line to a failure."""

    on_failure: Callable[[Failure], None] | None = None
    """Called after each failure, for example to take a screenshot."""


class SoftlyError(AssertionError):
    """The failed checks of a test."""

    def __init__(self, failures: list[Failure]) -> None:
        self.failures = tuple(failures)
        super().__init__(format_failures(failures))


def format_failures(failures: list[Failure]) -> str:
    return "\n".join([f"{len(failures)} soft assertion(s) failed.", "", *map(str, failures)])


class TestLog:
    """The checks of one test, in order."""

    __test__ = False  # Not a test class, whatever pytest makes of its name.

    def __init__(self) -> None:
        self._lock = threading.Lock()
        self._count = 0
        self._failures: list[Failure] = []
        self._passes: list[str] = []
        self._warnings: list[str] = []

    @property
    def failures(self) -> list[Failure]:
        with self._lock:
            return list(self._failures)

    @property
    def passed(self) -> list[str]:
        """One line for each check that passed."""
        with self._lock:
            return list(self._passes)

    @property
    def warnings(self) -> list[str]:
        """What went wrong in a callback of :class:`Options`."""
        with self._lock:
            return list(self._warnings)

    def raise_if_failed(self) -> None:
        """Raise one error with every failure so far."""
        __tracebackhide__ = True
        failures = self.failures
        if failures:
            raise SoftlyError(failures)

    def _record(self, passed: bool, assertion: str, details: list[tuple[str, str]], message: str) -> None:
        options = _options
        message = self._clean(" ".join(message.split()), options)
        cleaned = tuple((name, self._clean(value, options)) for name, value in details)
        location = find_location() if not passed and options.include_location else None
        with self._lock:
            self._count += 1
            if passed:
                self._passes.append(f"[PASS] Assertion #{self._count}: {assertion} - {message}")
                return
            failure = Failure(self._count, assertion, cleaned, message, location)
            self._failures.append(failure)
        if options.on_failure:
            try:
                options.on_failure(failure)
            except Exception as error:
                self._warn(f"The on_failure callback raised {type(error).__name__}.")

    def _clean(self, text: str, options: Options) -> str:
        if options.redact_sensitive_values:
            text = mask_secrets(text)
        if options.redact:
            try:
                text = options.redact(text)
                if not isinstance(text, str):
                    raise TypeError
            except Exception as error:
                self._warn(f"The redact callback failed ({type(error).__name__}), so the text was masked.")
                text = MASK
        limit = options.max_detail_length
        if limit is not None and len(text) > limit:
            text = f"{text[:limit]}... [truncated {len(text) - limit} characters]"
        return text

    def _warn(self, text: str) -> None:
        with self._lock:
            self._warnings.append(text)


_options = Options()
_scope: ContextVar[TestLog | None] = ContextVar("softly_scope", default=None)
# The log of the running pytest test. Not a context variable, because a new thread starts without those
# and a failed check in a thread would get lost. One process runs one test at a time.
_test_log: TestLog | None = None


def configure(**changes: Any) -> Options:
    """Change the :class:`Options` for all following checks, and return the ones from before."""
    global _options
    before = _options
    _options = replace(_options, **changes)
    return before


def set_test_log(log: TestLog | None) -> None:
    global _test_log
    _test_log = log


def current_log() -> TestLog | None:
    """The log that a check goes to now, or None outside a test and a scope."""
    return _scope.get() or _test_log


@contextmanager
def soft_scope() -> Iterator[TestLog]:
    """Collect the checks of a block, and raise one error at its end when any failed.

    Use it without pytest, or for a step whose failures must stop the test.
    """
    __tracebackhide__ = True
    log = TestLog()
    token = _scope.set(log)
    try:
        yield log
    except Exception as error:
        # Both have to be seen: what failed softly, and what ended the block.
        if log.failures:
            error.add_note(format_failures(log.failures))
        raise
    finally:
        _scope.reset(token)
    log.raise_if_failed()


def record(passed: bool, assertion: str, details: list[tuple[str, str]], message: str) -> None:
    __tracebackhide__ = True
    log = current_log()
    if log is not None:
        log._record(passed, assertion, details, message)
        return
    # Nobody would ever look at this log, so a failure stops here instead of getting lost.
    log = TestLog()
    log._record(passed, assertion, details, message)
    log.raise_if_failed()


def find_location() -> str | None:
    """The first line outside Softly. ``__tracebackhide__ = True`` skips a helper, as in pytest."""
    frame: FrameType | None = sys._getframe(1)
    while frame is not None:
        file = frame.f_code.co_filename
        # contextlib runs the code of verify_raises.
        inside = (
            os.path.dirname(os.path.abspath(file)) == _PACKAGE
            or frame.f_globals.get("__name__") == "contextlib"
        )
        if not inside and frame.f_locals.get("__tracebackhide__") is not True:
            return f"{_shorten(file)}:{frame.f_lineno}"
        frame = frame.f_back
    return None


def _shorten(file: str) -> str:
    """A path from the current folder is shorter, and leaves out the name of the user."""
    try:
        relative = os.path.relpath(file)
    except ValueError:  # Another drive on Windows.
        return file
    return file if relative.startswith("..") else relative
