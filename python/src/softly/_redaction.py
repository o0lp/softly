"""Masks common secrets, so that a report can be pasted into a bug ticket.

The rules are the ones of the C# package, plus the ways in which Python prints a value.
spec/redaction.json has the cases that every language must pass.
"""

from __future__ import annotations

import re

MASK = "***"

_NAMES = (
    r"password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token"
    r"|id[_-]?token|(?:x-)?api[_-]?key|x-auth-token"
)
# The names of properties say more, so there it is enough that they end like this.
_KEYS = (
    r"[\w-]*(?:password|passwd|pwd|secret|token|api[_-]?key)s?|credentials?|pw"
    r"|(?:set-)?cookies?|(?:proxy-)?authorization"
)
# repr() doubles the backslash before a quote, so any number of them keeps the text going. A text that
# ends with a backslash can get too much masked, never too little. Possessive, so it can't get slow.
_DOUBLE_QUOTED = r'"(?:[^"\\]|\\++.)*+(?:"|\Z)'
_STRING = rf"""[bB]?(?:'(?:[^'\\]|\\++.)*+(?:'|\Z)|{_DOUBLE_QUOTED})"""
_HEADER = r"(?:(?:set-)?cookie|(?:x-)?api-key|x-auth-token)\s*:\s*"
_NUMBER = r"-?[0-9][0-9.eE+-]*"
_FLAGS = re.IGNORECASE | re.ASCII | re.DOTALL

_RULES: tuple[tuple[re.Pattern[str], str], ...] = (
    # password=..., in an address, a connection string or a sentence
    (re.compile(rf"((?<![\w-])(?:{_NAMES})=)(?![\"'])[^&\s\"';,)]+", _FLAGS), rf"\1{MASK}"),
    # {"password": "..."}
    (
        re.compile(rf"(\"(?:{_KEYS})\"\s*:\s*)(?:{_DOUBLE_QUOTED}|{_NUMBER})", _FLAGS),
        rf'\1"{MASK}"',
    ),
    # JSON inside a JSON string. repr() doubles the backslashes.
    (
        re.compile(rf"((?<!\\)\\+\"(?:{_KEYS})\\+\"\s*:\s*\\+\")[^\"\\]*", _FLAGS),
        rf"\1{MASK}",
    ),
    # {'password': '...'}
    (re.compile(rf"('(?:{_KEYS})'\s*:\s*)(?:{_STRING}|{_NUMBER})", _FLAGS), rf"\1'{MASK}'"),
    # Header lists: ('Authorization', '...')
    (re.compile(rf"(\(b?'(?:{_KEYS})',\s*){_STRING}", _FLAGS), rf"\1'{MASK}'"),
    # User(password='...'), as dataclasses print themselves
    (
        re.compile(rf"((?<![\w-])(?:{_KEYS})=)(?:{_STRING}|{_NUMBER})", _FLAGS),
        rf"\1'{MASK}'",
    ),
    # $.user.password: expected '...', actual '...', in the list of differences
    (re.compile(rf"(\.(?:{_KEYS})(?:[.\[][^\r\n]*?)?: expected )[^\r\n]+", _FLAGS), rf"\1{MASK}"),
    (
        re.compile(
            r"(\b(?:proxy-)?authorization\s*[:=]\s*(?:basic|bearer|digest|negotiate|token|api[-_]?key)\s+)[^\r\n'\"]+",
            _FLAGS,
        ),
        rf"\1{MASK}",
    ),
    # In -H 'Cookie: ...' \ of a command, the quote and the backslash that end the line stay. Everything
    # before them goes, because a value can have quotes too.
    (
        re.compile(
            rf"(([\"']){_HEADER})(?!\s)[^\r\n]*?(\2[ \t]*(?:\\[ \t]*)?(?![^\r\n]))"
            rf"|((?:(?<![\w-])|(?<=\\n)){_HEADER})[^\r\n]+",
            _FLAGS,
        ),
        rf"\1\4{MASK}\3",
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


# The name of a list or an object, also in JSON inside a text, where each quote has backslashes. Dataclasses
# write the name without quotes, and a value such as UUID('...') has the name of its class before the bracket.
_NESTED_KEY = re.compile(
    rf"(?:(?<!\\)(?P<quote>\\*+[\"'])(?:{_KEYS})(?P=quote)\s*[:=]\s*|(?<![\w\-\"'\\])(?:{_KEYS})=)"
    r"(?=(?:[\w.]++)?[\[{(])",
    _FLAGS,
)
_BRACKET_OR_QUOTE = re.compile(r"(?<!\\)(\\*+)([\"'\[\]{}()])")


def mask_secrets(text: str) -> str:
    text = _mask_nested(text)
    for pattern, replacement in _RULES:
        text = pattern.sub(replacement, text)
    return text


def _mask_nested(text: str) -> str:
    """Masks a list or an object under a sensitive name as a whole."""
    parts = []
    position = 0
    while key := _NESTED_KEY.search(text, position):
        quote = key["quote"] or "'"
        parts += [text[position : key.end()], quote, MASK, quote]
        position = _end_of_nested(text, key.end(), len(quote) - 1)
    return "".join([*parts, text[position:]])


def _end_of_nested(text: str, start: int, backslashes: int) -> int:
    """Finds the bracket that closes the one at the start, or the end of the text when it was cut."""
    depth = 0
    open_quote = ""
    for match in _BRACKET_OR_QUOTE.finditer(text, start):
        before, character = len(match[1]), match[2]
        if character in "\"'":
            # Inside a text, a quote with other backslashes than the ones around it belongs to the text.
            is_end = before == backslashes or (backslashes == 0 and before % 2 == 0)
            if not open_quote:
                open_quote = character
            elif character == open_quote and is_end:
                open_quote = ""
        elif not open_quote:
            depth += 1 if character in "[{(" else -1
            if depth == 0:
                return match.end()
    return len(text)
