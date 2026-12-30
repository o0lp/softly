"""Makes every pytest test soft: a failed check is recorded, and the test fails once, at its end."""

from __future__ import annotations

from collections.abc import Generator
from typing import Any

import pytest

from ._log import Failure, SoftlyError, TestLog, format_failures, reports_enabled, set_test_log


class _State:
    def __init__(self) -> None:
        self.log = TestLog()
        self.reported = 0
        self.beside_error: list[Failure] = []
        """Failed checks of a phase that something else ended."""

    def new_failures(self) -> list[Failure]:
        failures = self.log.failures[self.reported :]
        self.reported += len(failures)
        return failures


_state = pytest.StashKey[_State]()


@pytest.hookimpl(wrapper=True, tryfirst=True)
def pytest_runtest_setup(item: pytest.Item) -> Generator[None, object, object]:
    __tracebackhide__ = True
    state = item.stash[_state] = _State()  # A new one for each attempt, also when a plugin runs a test again.
    set_test_log(state.log)
    try:
        # Failures of a fixture wait for the end of the test, unless setting up ended early.
        return (yield)
    except BaseException as error:
        _combine(state, error)
        raise


@pytest.hookimpl(wrapper=True, tryfirst=True)
def pytest_runtest_call(item: pytest.Item) -> Generator[None, object, object]:
    __tracebackhide__ = True
    return (yield from _phase(item))


@pytest.hookimpl(wrapper=True, tryfirst=True)
def pytest_runtest_teardown(item: pytest.Item) -> Generator[None, object, object]:
    __tracebackhide__ = True
    try:
        return (yield from _phase(item))
    finally:
        set_test_log(None)


def _phase(item: pytest.Item) -> Generator[None, object, object]:
    __tracebackhide__ = True
    state = item.stash[_state]
    try:
        result = yield
    except BaseException as error:
        _combine(state, error)
        raise
    failures = state.new_failures()
    if failures:
        raise SoftlyError(failures)
    return result


def _combine(state: _State, error: BaseException) -> None:
    """Something else ended the test. Show the failed checks too, and never let a skip hide them."""
    __tracebackhide__ = True
    failures = state.new_failures()
    if not failures:
        return
    if isinstance(error, pytest.skip.Exception):
        raise SoftlyError(failures) from None
    state.beside_error = failures


class _Report:
    """Shows the failures without the traceback, which would only lead into this plugin."""

    def __init__(self, text: str, item: pytest.Item) -> None:
        self.text = text
        path, line, _ = item.location
        self.reprcrash = _Crash(path, (line or 0) + 1, self.text)

    def __str__(self) -> str:
        return self.text

    def toterminal(self, writer: Any) -> None:
        for line in self.text.splitlines():
            writer.line(line, red=line.startswith("[FAIL]"), bold=line.startswith("[FAIL]"))


class _Crash:
    def __init__(self, path: str, lineno: int, message: str) -> None:
        self.path, self.lineno = path, lineno
        self.message = message.splitlines()[0]  # For the short summary, which has one line for each test.


@pytest.hookimpl(wrapper=True)
def pytest_runtest_makereport(
    item: pytest.Item, call: pytest.CallInfo[None]
) -> Generator[None, pytest.TestReport, pytest.TestReport]:
    report = yield
    state = item.stash.get(_state, None)
    if not (report.failed and call.excinfo and state):
        return report
    error = call.excinfo.value
    beside_error, state.beside_error = state.beside_error, []
    text = None
    if reports_enabled():
        about = {"test": item.nodeid, "command": f'pytest "{item.nodeid}"'}
        if isinstance(error, SoftlyError):
            text = state.log.publish_report([*beside_error, *error.failures], **about)
        else:
            text = state.log.publish_report(beside_error, error=error, **about)
    if isinstance(error, SoftlyError):
        failures = [*beside_error, *error.failures]
        report.longrepr = _Report(str(SoftlyError(failures, text)), item)  # type: ignore[assignment]
    elif text:
        # pytest shows the error itself above it.
        report.sections.append(("Bug report", text))
    elif beside_error:
        report.sections.append(("softly", format_failures(beside_error)))
    lines = [f"[STEP {number}] {step}" for number, step in enumerate(state.log.steps, 1)]
    lines += state.log.passed + [f"[WARNING] {warning}" for warning in state.log.warnings]
    if lines:
        report.sections.append(("Softly checks that passed", "\n".join(lines)))
    return report
