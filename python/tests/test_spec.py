"""The cases in the spec folder, which the Softly of every language must pass."""

import json
import re
from pathlib import Path

import pytest

import softly
from softly import Check, soft_scope, verify

SPEC = Path(__file__).parents[2] / "spec"
CHECKS = json.loads((SPEC / "checks.json").read_text("utf-8"))
CASES = json.loads((SPEC / "assertions.json").read_text("utf-8"))
SECRETS = json.loads((SPEC / "redaction.json").read_text("utf-8"))


def report_of(value: object) -> str:
    try:
        with soft_scope():
            verify(value).is_equal_to("something else")
    except softly.SoftlyError as error:
        return str(error)
    raise AssertionError("The check passed.")


@pytest.mark.parametrize("case", CASES, ids=lambda case: f"{case['check']}-{case['actual']}-{case['args']}")
def test_case(case):
    python = CHECKS["python"]
    if case["check"] not in python["names"]:
        pytest.skip(python["instead"].get(case["check"], "not yet"))
    args, options = case["args"], {}
    if case["check"] == "IsJsonEquivalentTo" and len(args) > 1:
        args, options = args[:1], {"ignore_members": args[1]}

    log = None
    try:
        with soft_scope() as log:
            getattr(verify(case["actual"]), python["names"][case["check"]])(*args, **options)
    except softly.SoftlyError:
        pass

    assert (len(log.passed), len(log.failures)) == ((1, 0) if case["pass"] else (0, 1))


@pytest.mark.parametrize("text", SECRETS["masked"])
def test_secret_is_masked(text):
    for value in (text, {"text": text}, [text]):
        report = report_of(value)
        assert SECRETS["secret"] not in report
        assert "***" in report


@pytest.mark.parametrize("text", SECRETS["readable"])
def test_text_stays_readable(text):
    assert text in report_of(text)


@pytest.mark.parametrize("case", SECRETS["exact"], ids=lambda case: case["text"])
def test_text_is_masked_exactly(case):
    log = softly.TestLog()
    log.add_report_section("Command", lambda: case["text"])
    report = log.bug_report()
    assert "\n" + case["result"].replace("\r\n", "\n") + "\n" in report.replace("\r\n", "\n")


def test_every_check_of_csharp_has_an_answer():
    python = CHECKS["python"]
    answers = [*python["names"], *python["instead"], *python["notYet"]]
    assert sorted(answers) == CHECKS["csharp"]


def test_every_check_is_listed():
    checks = {name for name, value in vars(Check).items() if callable(value) and not name.startswith("_")}
    assert checks | {"verify_raises"} == set(CHECKS["python"]["names"].values())


BUILD = {
    "GITHUB_ACTIONS": "true",
    "GITHUB_SERVER_URL": "https://github.com",
    "GITHUB_REPOSITORY": "acme/shop",
    "GITHUB_REF_NAME": "main",
    "GITHUB_HEAD_REF": "",
    "GITHUB_SHA": "0123456",
    "GITHUB_RUN_ID": "42",
}


@pytest.mark.parametrize(
    "case", json.loads((SPEC / "differences.json").read_text("utf-8")), ids=lambda case: case["name"]
)
def test_differences(case):
    with pytest.raises(softly.SoftlyError) as caught, soft_scope() as log:
        verify(case["actual"]).is_equivalent_to(case["expected"], ignore_members=case.get("ignore", []))
    assert dict(log.failures[0].details)["Differences"].split("\n") == case["differences"]
    assert "\n".join(case["differences"]) in str(caught.value)


@pytest.mark.parametrize(
    "case", json.loads((SPEC / "reports.json").read_text("utf-8")), ids=lambda case: case["name"]
)
def test_report(case, monkeypatch):
    for name, value in BUILD.items():
        monkeypatch.setenv(name, value)
    log = softly.TestLog()
    for step in case.get("steps", []):
        log.step(step)
    for title, text in case.get("sections", {}).items():
        log.add_report_section(title, lambda text=text: text)
    failures = []
    for failure in case.get("failures", []):
        with pytest.raises(softly.SoftlyError) as caught, soft_scope():
            verify(failure["actual"], failure["message"]).is_equal_to(failure["expected"])
        failures += caught.value.failures

    report = log.bug_report(
        failures, test=case.get("test", ""), command=case.get("command", ""), error=case.get("error")
    )

    report = re.sub(r"[\d-]{10} [\d:]{8} UTC", "{date} UTC", report)
    report = re.sub(r"(?m)^Checked at .*\.$", "Checked at {place}.", report)
    report = re.sub(r"(?m)^(- \*\*(?:System|Runtime|Culture):\*\*) .+$", r"\1 {system}", report)
    assert report.split("\n") == case["report"]
