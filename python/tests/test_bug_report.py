"""What the shared reports in spec/ can't hold: build systems, limits, and errors of Python."""

import sys

import pytest

import softly
from softly import TestLog, soft_scope, verify
from softly._environment import BuildEnvironment

VARIABLES = ["GITHUB_ACTIONS", "TF_BUILD", "GITLAB_CI", "JENKINS_URL", "BRANCH_NAME", "GITHUB_HEAD_REF"]
VARIABLES += ["SYSTEM_PULLREQUEST_SOURCEBRANCH", "SOFTLY_BUG_REPORTS", "SOFTLY_BUG_REPORT_FILE"]


@pytest.fixture(autouse=True)
def forget_the_real_build(monkeypatch):
    for name in VARIABLES:
        monkeypatch.delenv(name, raising=False)


GITHUB = {
    "GITHUB_ACTIONS": "true",
    "GITHUB_SERVER_URL": "https://github.com",
    "GITHUB_REPOSITORY": "acme/shop",
    "GITHUB_SHA": "abc",
    "GITHUB_RUN_ID": "7",
    "GITHUB_REF_NAME": "9/merge",
    "GITHUB_HEAD_REF": "fix",
    "GITHUB_WORKSPACE": "/work",
}
AZURE = {
    "TF_BUILD": "True",
    "BUILD_REPOSITORY_NAME": "shop",
    "BUILD_SOURCEBRANCHNAME": "main",
    "BUILD_SOURCEVERSION": "abc",
    "SYSTEM_COLLECTIONURI": "https://dev.azure.com/acme/",
    "SYSTEM_TEAMPROJECT": "My Shop",
    "BUILD_BUILDID": "7",
    "BUILD_SOURCESDIRECTORY": "/work",
}
GITLAB = {
    "GITLAB_CI": "true",
    "CI_PROJECT_PATH": "acme/shop",
    "CI_COMMIT_REF_NAME": "main",
    "CI_COMMIT_SHA": "abc",
    "CI_JOB_URL": "https://gitlab.com/acme/shop/-/jobs/7",
    "CI_PROJECT_DIR": "/work/",
    "CI_PROJECT_URL": "https://gitlab.com/acme/shop",
}
JENKINS = {
    "JENKINS_URL": "https://ci.test/",
    "GIT_BRANCH": "main",
    "GIT_COMMIT": "abc",
    "BUILD_URL": "https://ci.test/job/7/",
    "WORKSPACE": "/work",
}
PLACE = "`tests/A B.py:3`"


@pytest.mark.parametrize(
    ("variables", "build", "branch", "place"),
    [
        (
            GITHUB,
            "https://github.com/acme/shop/actions/runs/7 (GitHub Actions)",
            "fix",
            f"[{PLACE}](https://github.com/acme/shop/blob/abc/tests/A%20B.py#L3)",
        ),
        (
            AZURE,
            "https://dev.azure.com/acme/My%20Shop/_build/results?buildId=7 (Azure Pipelines)",
            "main",
            PLACE,
        ),
        (
            GITLAB,
            "https://gitlab.com/acme/shop/-/jobs/7 (GitLab CI)",
            "main",
            f"[{PLACE}](https://gitlab.com/acme/shop/-/blob/abc/tests/A%20B.py#L3)",
        ),
        (JENKINS, "https://ci.test/job/7/ (Jenkins)", "main", PLACE),
    ],
)
def test_the_build_is_linked(variables, build, branch, place, monkeypatch):
    for name, value in variables.items():
        monkeypatch.setenv(name, value)
    environment = BuildEnvironment.read()
    assert environment.link(("/work/tests/A B.py", 3), lambda text: f"`{text}`") == place
    lines = TestLog().bug_report(error="broke").splitlines()
    for line in (f"- **Build:** {build}", f"- **Branch:** {branch}", "- **Commit:** abc"):
        assert line in lines


def test_a_path_outside_a_repository_never_names_a_person():
    environment = BuildEnvironment.read()
    assert environment.shorten("/home/maria/shop/cart.py") == "cart.py"
    assert environment.shorten("C:\\Users\\maria\\cart.py") == "cart.py"


def test_every_failure_is_listed_up_to_a_limit():
    with pytest.raises(softly.SoftlyError) as caught, soft_scope() as log:
        for number in range(1, 23):
            verify(number, f"check {number}").is_equal_to(0)
    assert "BUG REPORT" not in str(caught.value)
    report = log.bug_report()
    assert report.startswith("# check 1 (expected 0, but was 1) and 21 more\n")
    assert "## Failure 2 of 22: check 2\n" in report and "**Actual:** `20`" in report
    assert "check 21" not in report
    assert "\n2 more failures are in the log of the test.\n" in report


def test_reports_without_pytest_when_asked_for(monkeypatch):
    monkeypatch.setenv("SOFTLY_BUG_REPORTS", "true")
    with pytest.raises(softly.SoftlyError) as caught, soft_scope() as log:
        log.step("Open the cart")
        verify([1, 2], "items").contains_all([1, 3])
    message = str(caught.value)
    assert message.startswith("1 soft assertion(s) failed.\n\n===== BUG REPORT")
    assert message.endswith("\n\n===== END OF BUG REPORT =====")
    assert "1. Open the cart\n" in message
    assert "items:\n\n```text\n[1, 2]\nMissing: [3]\n```" in message


def test_many_steps_are_shortened():
    log = TestLog()
    for number in range(1, 43):
        log.step(f"Click\n{number}")
    lines = log.bug_report().splitlines()
    assert "15. Click 15" in lines
    assert "16. (12 more steps, which are in the log of the test)" in lines
    assert "28. Click 28" in lines and "42. Click 42" in lines
    assert lines[0] == "# Test report"


def test_long_texts_are_cut_and_cannot_end_their_block():
    log = TestLog()
    log.add_report_section("Page", lambda: "x" * 9000)
    log.add_report_section("Nothing", lambda: None)
    report = log.bug_report(error="first\n````\nlast")
    assert "`````text\nfirst\n````\nlast\n`````" in report
    assert "... (1000 more characters)" in report
    assert "Nothing" not in report


def test_an_error_has_its_line_its_notes_and_not_what_is_hidden():
    def hidden():
        __tracebackhide__ = True
        raise ValueError

    try:
        hidden()
    except ValueError as error:
        line = sys.exc_info()[2].tb_lineno
        error.add_note("password=hunter2")
        report = TestLog().bug_report(error=error, test="tests/test_cart.py::TestCart::test_a[a.b]")
    assert report.startswith("# TestCart.test_a[a.b]: ValueError\n")
    assert "ValueError\npassword=***\n" in report
    assert f"Thrown at `python/tests/test_bug_report.py:{line}`.\n" in report
    assert f'File "python/tests/test_bug_report.py", line {line}, in ' in report
    assert "in hidden" not in report


def test_the_tested_system_can_be_named_and_forgotten():
    softly.set_environment("Shop version", "2.3")
    try:
        assert "- **Shop version:** 2.3" in TestLog().bug_report().splitlines()
    finally:
        softly.set_environment("Shop version", None)
    assert "Shop version" not in TestLog().bug_report()
