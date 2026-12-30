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
            "Assertion #1: is_equal_to",
            "Location: test_*.py:6",
            "Message: total",
            "Assertion #3: is_equal_to",
            "Message: status",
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
    result.stdout.fnmatch_lines(["*assert 3 == 4*", "*1 soft assertion(s) failed.*", "Message: first"])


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
    result.stdout.fnmatch_lines(["Message: after", "Message: before", "Message: in the test", "the test ran"])
    assert str(result.stdout).count("Message: before") == 1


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
    result.stdout.fnmatch_lines(["Location: test_*.py:9"])


def test_junit_and_xdist_have_the_report(pytester):
    result = run(pytester, "def test_a():\n    verify(1).is_equal_to(2)", "-n1", "--junitxml=out.xml")
    result.assert_outcomes(failed=1)
    result.stdout.fnmatch_lines(["1 soft assertion(s) failed.", "Assertion #1: is_equal_to"])
    assert "Assertion #1: is_equal_to" in (pytester.path / "out.xml").read_text("utf-8")
