from __future__ import annotations

import os
import sys
import threading
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from contextvars import ContextVar
from dataclasses import dataclass, field, replace
from functools import partial
from types import FrameType
from typing import Any

from . import _bug_report
from ._bug_report import Problem
from ._environment import Source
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
    source: Source | None = field(default=None, repr=False)
    """The whole path and the line."""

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

    bug_reports: bool | None = None
    """Whether a failed test ends in a bug report. By default it does, unless SOFTLY_BUG_REPORTS is false."""

    bug_report_file: str | None = None
    """A file to add every report to. By default the one in SOFTLY_BUG_REPORT_FILE, if there is one."""


class SoftlyError(AssertionError):
    """The failed checks of a test."""

    def __init__(self, failures: list[Failure], report: str | None = None) -> None:
        self.failures = tuple(failures)
        super().__init__(
            f"{len(failures)} {_bug_report.HEADING}\n\n{report}" if report else format_failures(failures)
        )


def format_failures(failures: list[Failure]) -> str:
    return "\n".join([f"{len(failures)} {_bug_report.HEADING}", "", *map(str, failures)])


class TestLog:
    """The checks of one test, in order."""

    __test__ = False  # Not a test class, whatever pytest makes of its name.

    def __init__(self) -> None:
        self._lock = threading.Lock()
        self._count = 0
        self._failures: list[Failure] = []
        self._passes: list[str] = []
        self._warnings: list[str] = []
        self._steps: list[str] = []
        self._sections: list[tuple[str, Callable[[], str | None]]] = []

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

    @property
    def steps(self) -> list[str]:
        with self._lock:
            return list(self._steps)

    def step(self, description: str) -> None:
        """Say what the test does next, so that somebody else can follow it. The bug report has the steps."""
        step = self._clean(" ".join(description.split()), _options)
        with self._lock:
            self._steps.append(step)

    def add_report_section(self, title: str, read: Callable[[], str | None]) -> None:
        """Add evidence to the bug report, such as the last response. It is only read when the test fails."""
        with self._lock:
            self._sections.append((title, read))

    def raise_if_failed(self) -> None:
        """Raise one error with every failure so far.

        Its message is a short list, or a bug report when somebody asked for those with
        ``configure(bug_reports=True)`` or SOFTLY_BUG_REPORTS=true.
        """
        __tracebackhide__ = True
        failures = self.failures
        if failures:
            asked = _bug_report.is_requested(_options.bug_reports)
            raise SoftlyError(failures, self.publish_report(failures) if asked else None)

    def bug_report(
        self,
        failures: list[Failure] | None = None,
        *,
        test: str = "",
        command: str = "",
        error: BaseException | str | None = None,
    ) -> str:
        """Write the bug report of this test, for a test runner of your own.

        ``test`` is the name of the test, ``command`` runs only that test, and ``error`` is what ended it, if
        that was not a check.
        """
        options = _options
        clean = partial(self._clean, options=options)
        problems = [_to_problem(failure) for failure in (self.failures if failures is None else failures)]
        if error is not None:
            message, trace, source = (
                (error, "", None) if isinstance(error, str) else _bug_report.describe_error(error)
            )
            title = "The test stopped with an error"
            wanted = "The test finishes without an error."
            problems.append(
                Problem(title, wanted, clean(message).strip() or "(no message)", source, clean(trace))
            )
        with self._lock:
            sections = list(self._sections)
        return _bug_report.create(
            problems,
            test=clean(test),
            command=clean(command),
            steps=self.steps,
            sections=[(title, self._read(read, options)) for title, read in sections],
            clean=clean,
        )

    def publish_report(self, failures: list[Failure] | None = None, **about: Any) -> str:
        """Write the report between its lines, and add it to the file of the build."""
        report = self.bug_report(failures, **about)
        path = _options.bug_report_file or os.environ.get("SOFTLY_BUG_REPORT_FILE", "").strip()
        if path:
            try:
                _bug_report.add_to_file(path, report)
            except OSError as error:  # A failed check matters more than its file.
                self._warn(f"The bug report could not be added to its file ({type(error).__name__}).")
        return f"{_bug_report.START}\n\n{report}\n\n{_bug_report.END}"

    def _read(self, read: Callable[[], str | None], options: Options) -> str:
        try:
            return self._clean(read() or "", options).strip()
        except Exception as error:
            return f"This part could not be read ({type(error).__name__})."

    def _record(self, passed: bool, assertion: str, details: list[tuple[str, str]], message: str) -> None:
        options = _options
        message = self._clean(" ".join(message.split()), options)
        cleaned = tuple((name, self._clean(value, options)) for name, value in details)
        source = find_source() if not passed and options.include_location else None
        location = f"{_shorten(source[0])}:{source[1]}" if source else None
        with self._lock:
            self._count += 1
            if passed:
                self._passes.append(f"[PASS] Assertion #{self._count}: {assertion} - {message}")
                return
            failure = Failure(self._count, assertion, cleaned, message, location, source)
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


def _to_problem(failure: Failure) -> Problem:
    expected = actual = None
    rest = []
    for name, value in failure.details:
        if name == "Expected":
            expected = value
        elif name == "Actual":
            actual = value
        else:
            rest.append(f"{name}: {value}")
    return Problem(
        failure.message or failure.assertion,
        expected,
        "\n".join(filter(None, [actual, *rest])),
        failure.source,
    )


def step(description: str) -> None:
    """Say what the test does next, so that somebody else can follow it. The bug report has the steps."""
    if log := current_log():
        log.step(description)


def add_report_section(title: str, read: Callable[[], str | None]) -> None:
    """Add evidence to the bug report, such as the last response. It is only read when the test fails."""
    if log := current_log():
        log.add_report_section(title, read)


def configure(**changes: Any) -> Options:
    """Change the :class:`Options` for all following checks, and return the ones from before."""
    global _options
    before = _options
    _options = replace(_options, **changes)
    return before


def reports_enabled() -> bool:
    """Whether a failed pytest test gets a bug report. A tool can then skip collecting evidence for one."""
    return _bug_report.is_enabled(_options.bug_reports)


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


def find_source() -> Source | None:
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
            return os.path.abspath(file), frame.f_lineno
        frame = frame.f_back
    return None


def _shorten(file: str) -> str:
    """A path from the current folder is shorter, and leaves out the name of the user."""
    try:
        relative = os.path.relpath(file)
    except ValueError:  # Another drive on Windows.
        return file
    return file if relative.startswith("..") else relative
