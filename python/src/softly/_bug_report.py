"""Turns a failed test into a bug report that can be pasted into a work item without editing.

The report is Markdown that also reads well as plain text. It is
the same in every language, see spec/reports.json.
"""

from __future__ import annotations

import os
import re
import sys
import traceback
from collections.abc import Callable, Iterable, Iterator
from contextlib import contextmanager
from dataclasses import dataclass
from datetime import UTC, datetime
from itertools import groupby
from types import FrameType, TracebackType

from ._environment import BuildEnvironment, Source

HEADING = "soft assertion(s) failed."
START = "===== BUG REPORT: copy everything below this line ====="
END = "===== END OF BUG REPORT ====="

_MAX_FAILURES = 20
_MAX_STEPS_AT_EACH_END = 15
_MAX_BLOCK_LENGTH = 8000
_MAX_INLINE_LENGTH = 100
_MAX_TITLE_LENGTH = 150
_PACKAGE = os.path.dirname(os.path.abspath(__file__))
_FRAMEWORK = re.compile(
    r"/(?:(?:site|dist)-packages|python[0-9.]+t?|Lib)/"
    r"(?:_pytest/|pluggy/|unittest/|asyncio/|pytest_[a-z]+/|contextlib\.py)"
)


@dataclass(frozen=True)
class Problem:
    """One failure in a report. ``trace`` is None for a check, and the calls for an error."""

    summary: str
    expected: str | None
    actual: str
    source: Source | None
    trace: str | None = None


def create(
    problems: list[Problem],
    *,
    test: str,
    command: str,
    steps: list[str],
    sections: list[tuple[str, str]],
    clean: Callable[[str], str],
) -> str:
    """Writes the report. All texts are masked already, except the ones about the build."""
    environment = BuildEnvironment.read()
    parts = [f"# {_title(_short_name(test), problems)}"]
    about = [f"- **Test:** {_code(test)}"] if test else []
    about.append(f"- **Failed:** {datetime.now(UTC):%Y-%m-%d %H:%M:%S} UTC")
    parts.append("\n".join(about))
    parts += _describe_steps(steps, command)
    parts += _describe_problems(problems, environment)
    for title, content in sections:
        if content:
            parts += [f"## {_single_line(title)}", _block(content)]
    lines = "\n".join(f"- **{name}:** {clean(value)}" for name, value in environment.describe())
    return "\n\n".join([*parts, "## Environment", lines])


def describe_error(error: BaseException) -> tuple[str, str, Source | None]:
    """Writes the message and the calls of an error, and finds the line that raised it.

    The calls of the test framework say nothing about the bug, and a full path can name a person.
    """
    environment = BuildEnvironment.read()
    frames = traceback.StackSummary.extract(_walk(error.__traceback__))
    calls = []
    for frame in frames:
        calls.append(f'File "{environment.shorten(frame.filename)}", line {frame.lineno}, in {frame.name}')
        if frame.line:
            calls.append(f"    {frame.line}")
    own = [frame for frame in frames if environment.is_own(frame.filename)] or frames
    source = (own[-1].filename, own[-1].lineno or 0) if own else None
    message = "\n".join(
        [f"{type(error).__name__}: {error}".removesuffix(": "), *getattr(error, "__notes__", [])]
    )
    return message, "\n".join(calls), source


def _walk(trace: TracebackType | None) -> Iterator[tuple[FrameType, int]]:
    trace = _first_own(trace)
    while trace is not None:
        if trace.tb_frame.f_locals.get("__tracebackhide__") is not True:
            yield trace.tb_frame, trace.tb_lineno
        trace = trace.tb_next


def _first_own(trace: TracebackType | None) -> TracebackType | None:
    while trace is not None:
        file = os.path.abspath(trace.tb_frame.f_code.co_filename)
        if os.path.dirname(file) != _PACKAGE and not _FRAMEWORK.search(file.replace("\\", "/")):
            return trace
        trace = trace.tb_next
    return None


def add_to_file(path: str, report: str) -> None:
    """Adds a report to a file, such as the job summary of GitHub, which gives each a copy button."""
    fence = _fence(report)
    title = report.splitlines()[0].lstrip("# ")
    data = f"### {title}\n\n{fence}markdown\n{report}\n{fence}\n\n".encode()
    file = os.open(path, os.O_WRONLY | os.O_APPEND | os.O_CREAT | getattr(os, "O_BINARY", 0), 0o644)
    try:
        with _only_writer(file):
            os.write(file, data)
    finally:
        os.close(file)


@contextmanager
def _only_writer(file: int) -> Iterator[None]:
    """The workers of a test run share the file. Only Windows needs a lock to add to its end one by one."""
    if sys.platform != "win32":
        yield
        return
    import msvcrt

    def lock(mode: int) -> None:
        os.lseek(file, 0x7FFFFFFF, os.SEEK_SET)  # A place that no report reaches.
        msvcrt.locking(file, mode, 1)

    lock(msvcrt.LK_LOCK)  # Waits up to ten seconds.
    try:
        yield
    finally:
        lock(msvcrt.LK_UNLCK)


def is_enabled(setting: bool | None) -> bool:
    """Whether a failed test ends in a report. It does, unless somebody turned that off."""
    return setting if setting is not None else _variable() not in ("false", "0")


def is_requested(setting: bool | None) -> bool:
    """Whether somebody asked for reports, also where the short list is usual."""
    return setting if setting is not None else _variable() in ("true", "1")


def _variable() -> str:
    return os.environ.get("SOFTLY_BUG_REPORTS", "").lower()


def _title(test: str, problems: list[Problem]) -> str:
    if not problems:
        return test or "Test report"
    first = problems[0]
    title = _single_line(first.summary) if first.trace is None else first.actual.splitlines()[0]
    if (
        first.trace is None
        and first.expected is not None
        and _is_short(first.expected)
        and _is_short(first.actual)
    ):
        title += f" (expected {first.expected}, but was {first.actual})"
    title = _shorten(f"{test}: {title}" if test else title, _MAX_TITLE_LENGTH)
    return title if len(problems) == 1 else f"{title} and {len(problems) - 1} more"


def _is_short(value: str | None) -> bool:
    return value is not None and 0 < len(value) <= 40 and "\n" not in value


def _short_name(test: str) -> str:
    """Keeps the last two parts of "tests/test_cart.py::TestCart::test_tax[1.5]" or "Shop.CartTests.Tax"."""
    name, bracket, arguments = re.match(r"([^\[(]*)([\[(]?)(.*)", test, re.DOTALL).groups()  # type: ignore[union-attr]
    if "::" in name:
        file, *names = name.split("::")
        name = ".".join([os.path.basename(file).removesuffix(".py"), *names])
    return ".".join(name.split(".")[-2:]) + bracket + arguments


def _describe_steps(steps: list[str], command: str) -> list[str]:
    # A test that polls would otherwise fill the report with the same step.
    lines = []
    for step, group in groupby(steps):
        count = len(list(group))
        lines.append(step if count == 1 else f"{step} ({count} times in a row)")
    if command:
        run = "To do all of this automatically, run the test" if lines else "Run the automated test"
        lines.append(f"{run}: {_code(command)}")
    numbered = [f"{number}. {line}" for number, line in enumerate(lines, 1)]
    skipped = len(lines) - 2 * _MAX_STEPS_AT_EACH_END
    if skipped > 1:
        note = f"{_MAX_STEPS_AT_EACH_END + 1}. ({skipped} more steps, which are in the log of the test)"
        numbered = [*numbered[:_MAX_STEPS_AT_EACH_END], note, *numbered[-_MAX_STEPS_AT_EACH_END:]]
    return ["## Steps to reproduce", "\n".join(numbered)] if numbered else []


def _describe_problems(problems: list[Problem], environment: BuildEnvironment) -> list[str]:
    parts: list[str] = []
    if len(problems) == 1:
        problem = problems[0]
        label = f"{_single_line(problem.summary)}:" if problem.trace is None else None
        if problem.expected is not None:
            parts += ["## Expected result", *_value(label, problem.expected)]
        return [*parts, "## Actual result", *_value(label, problem.actual), *_where(problem, environment)]
    for number, problem in enumerate(problems[:_MAX_FAILURES], 1):
        summary = _shorten(_single_line(problem.summary), _MAX_TITLE_LENGTH)
        parts.append(f"## Failure {number} of {len(problems)}: {summary}")
        if problem.expected is not None:
            parts += _value("**Expected:**", problem.expected)
        parts += [*_value("**Actual:**", problem.actual), *_where(problem, environment)]
    if len(problems) > _MAX_FAILURES:
        parts.append(f"{len(problems) - _MAX_FAILURES} more failures are in the log of the test.")
    return parts


def _where(problem: Problem, environment: BuildEnvironment) -> Iterable[str]:
    if problem.source is not None:
        verb = "Checked" if problem.trace is None else "Thrown"
        yield f"{verb} at {environment.link(problem.source, _code)}."
    if problem.trace:
        yield _block(problem.trace)


def _value(label: str | None, value: str) -> list[str]:
    if len(value) <= _MAX_INLINE_LENGTH and "\n" not in value:
        return [value if label is None else f"{label} {_code(value)}"]
    return [_block(value)] if label is None else [label, _block(value)]


def _block(content: str) -> str:
    if len(content) > _MAX_BLOCK_LENGTH:
        content = f"{content[:_MAX_BLOCK_LENGTH]}\n... ({len(content) - _MAX_BLOCK_LENGTH} more characters)"
    fence = _fence(content)
    return f"{fence}text\n{content}\n{fence}"


def _fence(content: str) -> str:
    """A fence has to be longer than any row of backticks in its content."""
    return "`" * max(3, _longest_run(content) + 1)


def _code(value: str) -> str:
    if not value:
        return "(empty)"
    quotes = "`" * (_longest_run(value) + 1)
    return f"{quotes}{value}{quotes}" if quotes == "`" else f"{quotes} {value} {quotes}"


def _longest_run(text: str) -> int:
    return max(map(len, re.findall("`+", text)), default=0)


def _single_line(text: str) -> str:
    return " ".join(filter(None, text.splitlines())).strip()


def _shorten(text: str, length: int) -> str:
    return f"{text[:length].rstrip()}..." if len(text) > length else text
