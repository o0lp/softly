import pytest


def run(pytester, code, *args):
    pytester.makepyfile("import pytest, threading, unittest\nfrom softly import verify, soft_scope\n" + code)
    return pytester.runpytest_subprocess(*args)


def test_one_test_reports_every_failure(pytester):
    result = run(
        pytester,
        """
def test_order():
    total = 12
    verify(total, "total").is_equal_to(10)
    verify(total).is_equal_to(12)
    verify("draft", "status").is_equal_to("paid")
""",
    )
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(
        [
            "2 soft assertion(s) failed.",
            "===== BUG REPORT: copy everything below this line =====",
            "# test_*.test_order: total (expected 10, but was 12) and 1 more",
            "- [*][*]Test:[*][*] `test_*.py::test_order`",
            '1. Run the automated test: `pytest "test_*.py::test_order"`',
            "## Failure 1 of 2: total",
            "Checked at `test_*.py:6`.",
            "## Failure 2 of 2: status",
            "[*][*]Actual:[*][*] `'draft'`",
            "===== END OF BUG REPORT =====",
            "*Softly checks that passed*",
            "[[]PASS[]] Assertion #2: is_equal_to - total",
            "FAILED test_*.py::test_order - 2 soft assertion*",
        ]
    )
    result.stdout.no_fnmatch_line("*pytest_plugin*")


def test_a_passing_test_passes_and_prints_nothing(pytester):
    result = run(pytester, "def test_a():\n    verify(1).is_equal_to(1)")
    result.assert_outcomes(passed=1)
    result.stdout.no_fnmatch_line("*PASS]*")


def test_an_error_and_the_failed_checks_are_both_shown(pytester):
    result = run(pytester, "def test_a():\n    verify(1, 'first').is_equal_to(2)\n    assert 3 == 4")
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(
        [
            "*assert 3 == 4*",
            "*Bug report*",
            "# test_*.test_a: first (expected 2, but was 1) and 1 more",
            "## Failure 2 of 2: The test stopped with an error",
            "[*][*]Actual:[*][*] `AssertionError: assert 3 == 4`",
            "Thrown at `test_*.py:5`.",
            'File "test_*.py", line 5, in test_a',
        ]
    )


@pytest.mark.parametrize("where", ["test", "fixture"])
def test_a_skip_never_hides_a_failure(pytester, where):
    code = "def test_a():\n    verify(1).is_equal_to(2)\n    pytest.skip('later')"
    if where == "fixture":
        code = f"@pytest.fixture\n{code.replace('test_a', 'broken')}\ndef test_a(broken):\n    pass"
    result = run(pytester, code)
    assert result.ret == 1
    result.stdout.fnmatch_lines(["1 soft assertion(s) failed."])


def test_checks_in_fixtures(pytester):
    result = run(
        pytester,
        """
@pytest.fixture
def resource():
    verify(1, "before").is_equal_to(2)
    yield
    verify(1, "after").is_equal_to(2)

def test_a(resource):
    verify(1, "in the test").is_equal_to(2)
    print("the test ran")

def test_b():
    verify(1).is_equal_to(1)
""",
    )
    result.assert_outcomes(failed=1, passed=1, errors=1)
    result.stdout.fnmatch_lines(["after: `1`", "*: before", "*: in the test", "the test ran"])
    assert str(result.stdout).count("1 of 2: before") == 1


def test_a_failure_in_a_thread_counts(pytester):
    result = run(
        pytester,
        """
def test_a():
    thread = threading.Thread(target=lambda: verify(1).is_equal_to(2))
    thread.start()
    thread.join()
""",
    )
    result.assert_outcomes(failed=1)


def test_expected_failures_and_unittest_classes(pytester):
    result = run(
        pytester,
        """
@pytest.mark.xfail(strict=True)
def test_known():
    verify(1).is_equal_to(2)

class Old(unittest.TestCase):
    def test_a(self):
        verify(1).is_equal_to(2)
        verify(1).is_equal_to(3)
""",
    )
    result.assert_outcomes(xfailed=1, failed=1)
    result.stdout.fnmatch_lines(["2 soft assertion(s) failed."])


def test_a_scope_ends_a_step(pytester):
    result = run(
        pytester,
        """
def test_a():
    with soft_scope():
        verify(1, "one").is_equal_to(2)
        verify(1, "two").is_equal_to(2)
    print("never reached")
""",
    )
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(["2 soft assertion(s) failed."])
    result.stdout.no_fnmatch_line("never reached")


def test_a_helper_can_hide_itself(pytester):
    result = run(
        pytester,
        """
def check_order(value):
    __tracebackhide__ = True
    verify(value).is_equal_to(2)

def test_a():
    check_order(1)
""",
    )
    result.stdout.fnmatch_lines(["Checked at `test_*.py:9`."])


def test_junit_and_xdist_have_the_report(pytester):
    result = run(pytester, "def test_a():\n    verify(1).is_equal_to(2)", "-n1", "--junitxml=out.xml")
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(["1 soft assertion(s) failed.", "# test_*.test_a: 1 (expected 2, but was 1)"])
    assert ".test_a: 1 (expected 2, but was 1)" in (pytester.path / "out.xml").read_text("utf-8")


def test_steps_evidence_and_the_tested_system(pytester):
    pytester.makeconftest("import softly\nsoftly.set_environment('Shop version', '2.3')")
    result = run(
        pytester,
        """
import softly

def test_a():
    softly.step("Sign in with token=hunter2")
    softly.add_report_section("Last response", lambda: '{"password":"hunter2"}')
    softly.add_report_section("Broken", lambda: 1 / 0)
    raise KeyError("password=hunter2")

def test_b():
    softly.add_report_section("Never read", lambda: print("too early"))
""",
    )
    result.assert_outcomes(failed=1, passed=1)
    text = result.stdout.str()
    report = text[text.index("===== BUG") : text.index("===== END")]
    assert "hunter2" not in report and "too early" not in text
    for line in (
        "1. Sign in with token=***",
        '{"password":"***"}',
        "This part could not be read (ZeroDivisionError).",
        "- **Shop version:** 2.3",
    ):
        assert line in report.splitlines()


def test_a_report_is_added_to_the_file_of_the_build(pytester, monkeypatch):
    summary = pytester.path / "summary.md"
    summary.write_text("# Build\n", "utf-8")
    monkeypatch.setenv("SOFTLY_BUG_REPORT_FILE", str(summary))
    result = run(
        pytester,
        """
@pytest.mark.parametrize("number", range(8))
def test_a(number):
    verify(number, "```").is_equal_to(-1)

@pytest.mark.xfail
def test_known():
    verify(1).is_equal_to(2)

def test_skipped():
    pytest.skip()
""",
        "-n4",
    )
    result.assert_outcomes(failed=8, xfailed=1, skipped=1)
    text = summary.read_text("utf-8")
    assert text.startswith("# Build\n### ")
    assert text.count("````markdown\n# ") == text.count("\n````\n") == 8


def test_a_file_that_cannot_be_written_keeps_the_failure(pytester, monkeypatch):
    monkeypatch.setenv("SOFTLY_BUG_REPORT_FILE", str(pytester.path / "missing" / "a.md"))
    result = run(pytester, "def test_a():\n    verify(1).is_equal_to(2)")
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(["*WARNING*could not be added to its file (FileNotFoundError)."])


def test_the_short_list_is_still_available(pytester, monkeypatch):
    monkeypatch.setenv("SOFTLY_BUG_REPORTS", "false")
    result = run(
        pytester,
        """
def test_a():
    verify(1, "one").is_equal_to(2)

def test_b():
    verify(1, "two").is_equal_to(2)
    raise KeyError
""",
    )
    result.stdout.fnmatch_lines(["Assertion #1: is_equal_to", "Message: one", "Message: two"])
    result.stdout.no_fnmatch_line("*BUG REPORT*")


def test_an_error_without_a_line_of_the_test(pytester):
    result = run(pytester, "def test_a(no_such_fixture):\n    pass")
    result.assert_outcomes(errors=1)
    result.stdout.fnmatch_lines(["# test_*.test_a: *no_such_fixture*", "## Actual result"])
