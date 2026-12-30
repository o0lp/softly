"""Soft assertions: a test records every failure and fails once, at the end, with all of them."""

from ._checks import Check, verify, verify_raises
from ._environment import set_environment
from ._log import (
    Failure,
    Options,
    SoftlyError,
    TestLog,
    add_report_section,
    configure,
    current_log,
    reports_enabled,
    soft_scope,
    step,
)

__all__ = [
    "Check",
    "Failure",
    "Options",
    "SoftlyError",
    "TestLog",
    "add_report_section",
    "configure",
    "current_log",
    "reports_enabled",
    "set_environment",
    "soft_scope",
    "step",
    "verify",
    "verify_raises",
]
