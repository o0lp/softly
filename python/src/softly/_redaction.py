"""Masks common secrets, so that a report can be pasted into a bug ticket.

The rules are the ones of the C# package, plus the ways in which Python prints a value.
spec/redaction.json has the cases that every language must pass.
"""

from __future__ import annotations

import re

MASK = "***"

_NAMES = (
    r"password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token"
    r"|id[_-]?token|(?:x-)?api[_-]?key"
)
_NAMES_AND_HEADER = rf"{_NAMES}|(?:proxy-)?authorization"
# repr() doubles the backslash before a quote, so any number of them keeps the text going. A text that
# ends with a backslash can get too much masked, never too little. Possessive, so it can't get slow.
_DOUBLE_QUOTED = r'"(?:[^"\\]|\\++.)*+(?:"|\Z)'
_STRING = rf"""[bB]?(?:'(?:[^'\\]|\\++.)*+(?:'|\Z)|{_DOUBLE_QUOTED})"""
_NUMBER = r"-?[0-9][0-9.eE+-]*"
_FLAGS = re.IGNORECASE | re.ASCII | re.DOTALL

_RULES: tuple[tuple[re.Pattern[str], str], ...] = (
    # password=..., in an address, a connection string or a sentence
    (re.compile(rf"((?<![\w-])(?:{_NAMES})=)(?![\"'])[^&\s\"';,)]+", _FLAGS), rf"\1{MASK}"),
    # {"password": "..."}
    (
        re.compile(rf"(\"(?:{_NAMES_AND_HEADER})\"\s*:\s*)(?:{_DOUBLE_QUOTED}|{_NUMBER})", _FLAGS),
        rf'\1"{MASK}"',
    ),
    # JSON inside a JSON string. repr() doubles the backslashes.
    (
        re.compile(rf"((?<!\\)\\+\"(?:{_NAMES_AND_HEADER})\\+\"\s*:\s*\\+\")[^\"\\]*", _FLAGS),
        rf"\1{MASK}",
    ),
    # {'password': '...'}
    (re.compile(rf"('(?:{_NAMES_AND_HEADER})'\s*:\s*)(?:{_STRING}|{_NUMBER})", _FLAGS), rf"\1'{MASK}'"),
    # Header lists: ('Authorization', '...')
    (re.compile(rf"(\(b?'(?:{_NAMES_AND_HEADER})',\s*){_STRING}", _FLAGS), rf"\1'{MASK}'"),
    # User(password='...'), as dataclasses print themselves
    (
        re.compile(rf"((?<![a-z0-9])(?:{_NAMES_AND_HEADER})=)(?:{_STRING}|{_NUMBER})", _FLAGS),
        rf"\1'{MASK}'",
    ),
    (
        re.compile(
            r"(\b(?:proxy-)?authorization\s*[:=]\s*(?:basic|bearer|digest|negotiate)\s+)[^\r\n'\"]+", _FLAGS
        ),
        rf"\1{MASK}",
    ),
    (
        re.compile(
            r"((?:^|['\"]|\\n)[<>\s]*(?:(?:set-)?cookie|(?:x-)?api-key)\s*:\s*)[^\r\n]+",
            _FLAGS | re.MULTILINE,
        ),
        rf"\1{MASK}",
    ),
    # https://user:password@host
    (re.compile(r"(?<=://)[^/\s:@]+:[^/\s@]+(?=@)", _FLAGS), MASK),
    # JSON web tokens and the tokens of GitHub, wherever they are
    (
        re.compile(
            r"\b(?:eyJ[a-z0-9_-]{8,}\.[a-z0-9_-]{8,}\.[a-z0-9_-]*|gh[pousr]_[a-z0-9]{20,}|github_pat_[a-z0-9_]{20,})",
            _FLAGS,
        ),
        MASK,
    ),
    # Needs a digit, so that prose such as "bearer authentication" stays readable.
    (re.compile(r"(\bbearer\s+)(?=[a-z._~+/-]*[0-9])[a-z0-9._~+/-]{8,}=*", _FLAGS), rf"\1{MASK}"),
)


def mask_secrets(text: str) -> str:
    for pattern, replacement in _RULES:
        text = pattern.sub(replacement, text)
    return text
