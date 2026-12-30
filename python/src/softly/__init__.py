"""Soft assertions: a test records every failure and fails once, at the end, with all of them."""

from ._checks import Check, verify, verify_raises
from ._log import Failure, Options, SoftlyError, TestLog, configure, current_log, soft_scope

__all__ = [
    "Check",
    "Failure",
    "Options",
    "SoftlyError",
    "TestLog",
    "configure",
    "current_log",
    "soft_scope",
    "verify",
    "verify_raises",
]
