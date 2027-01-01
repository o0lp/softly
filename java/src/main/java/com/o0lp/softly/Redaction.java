package com.o0lp.softly;

import java.util.List;
import java.util.regex.Pattern;

/**
 * Masks common secrets, so that a report can be pasted into a bug ticket.
 *
 * <p>The rules are the ones of the C# package, plus the ways in which Java prints a value. spec/redaction.json has the
 * cases that every language must pass. The possessive repeats (*+) keep Java from running out of stack in a long text.
 */
final class Redaction {
    static final String MASK = "***";

    private static final String NAMES =
            "password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token"
                    + "|id[_-]?token|(?:x-)?api[_-]?key|x-auth-token";
    // The names of properties say more, so there it is enough that they end like this.
    private static final String KEYS = "[\\w-]*(?:password|passwd|pwd|secret|token|api[_-]?key)s?|credentials?|pw"
            + "|(?:set-)?cookies?|(?:proxy-)?authorization";
    // Any number of backslashes before a quote keeps the text going. Too much can get masked, never too little.
    private static final String DOUBLE_QUOTED = "\"(?:[^\"\\\\]++|\\\\++[^\\\\])*+(?:\"|\\\\*+\\z)";
    private static final String TEXT = "(?:'(?:[^'\\\\]++|\\\\++[^\\\\])*+(?:'|\\\\*+\\z)|" + DOUBLE_QUOTED + ")";
    private static final String HEADER = "(?:(?:set-)?cookie|(?:x-)?api-key|x-auth-token)\\s*:\\s*";
    private static final String NUMBER = "-?[0-9][0-9.eE+-]*+";

    private record Rule(Pattern pattern, String mask) {
        static Rule of(String pattern, String mask) {
            return new Rule(Pattern.compile(pattern, Pattern.CASE_INSENSITIVE), mask);
        }
    }

    private static final List<Rule> RULES = List.of(
            // User[name=Ann, password=two words] and User(name=Ann, password=two words), as records and Lombok print
            // them
            Rule.of("((?<=[\\[({]|, )(?:" + KEYS + ")=)(?![\"'\\[{(])[^,\\])}\\r\\n]++", "$1" + MASK),
            // password=..., in an address, a connection string or a sentence
            Rule.of("((?<![\\w-])(?:" + NAMES + ")=)(?![\"'])[^&\\s\"';,)]+", "$1" + MASK),
            // {"password": "..."}
            Rule.of("(\"(?:" + KEYS + ")\"\\s*:\\s*)(?:" + DOUBLE_QUOTED + "|" + NUMBER + ")", "$1\"" + MASK + "\""),
            // JSON inside a JSON string
            Rule.of(
                    "((?<!\\\\)\\\\+\"(?:" + KEYS
                            + ")\\\\+\"\\s*:\\s*\\\\+\")[^\"\\\\]*(?:\\\\(?!\\\\*\")[^\"\\\\]*)*+",
                    "$1" + MASK),
            // password: "..." and password="..."
            Rule.of(
                    "((?:(?<![\\w-])(?:" + KEYS + ")|'(?:" + KEYS + ")')(?::\\s|=))(?:" + TEXT + "|" + NUMBER + ")",
                    "$1\"" + MASK + "\""),
            // $.user.password: expected "...", actual "...", in the list of differences
            Rule.of("(\\.(?:" + KEYS + ")(?:[.\\[][^\\r\\n]*?)?: expected )[^\\r\\n]++", "$1" + MASK),
            Rule.of(
                    "(\\b(?:proxy-)?authorization\\s*[:=]\\s*(?:basic|bearer|digest|negotiate"
                            + "|token|api[-_]?key)\\s+)[^\\r\\n'\"`]+",
                    "$1" + MASK),
            // In -H 'Cookie: ...' \ of a command, the quote and the backslash that end the line stay. Everything before
            // them goes, because a value can have quotes too.
            Rule.of(
                    "(([\"'])" + HEADER + ")(?!\\s)[^\\r\\n]*?(\\2[ \\t]*(?:\\\\[ \\t]*)?(?![^\\r\\n]))"
                            + "|((?:(?<![\\w-])|(?<=\\\\n))" + HEADER + ")[^\\r\\n]+",
                    "$1$4" + MASK + "$3"),
            // https://user:password@host
            Rule.of("(?<=://)[^/\\s:@]+:[^/\\s@]+(?=@)", MASK),
            // JSON web tokens and the tokens of GitHub, wherever they are
            Rule.of(
                    "\\b(?:eyJ[a-z0-9_-]{8,}\\.[a-z0-9_-]{8,}\\.[a-z0-9_-]*|gh[pousr]_[a-z0-9]{20,}"
                            + "|github_pat_[a-z0-9_]{20,})",
                    MASK),
            // Needs a digit, so that prose such as "bearer authentication" stays readable.
            Rule.of("(\\bbearer\\s+)(?=[a-z._~+/-]*[0-9])[a-z0-9._~+/-]{8,}=*", "$1" + MASK));

    // The name of a list or an object, also in JSON inside a text, where each quote has backslashes.
    private static final Pattern NESTED_KEY = Pattern.compile(
            "(?:(?<!\\\\)(\\\\*[\"'])(?:" + KEYS + ")\\1|(?<![\\w\"'\\\\-])(?:" + KEYS + "))(?:\\s*:\\s*|=)"
                    // The name of a class can come before the bracket, such as User[ of a record.
                    + "(?=[\\w$.]*[\\[{(])"
                    // Fetchly has masked this one already.
                    + "(?!\\[REDACTED\\])",
            Pattern.CASE_INSENSITIVE);
    private static final Pattern BRACKET_OR_QUOTE = Pattern.compile("(?<!\\\\)(\\\\*)([\"'\\[\\]{}()])");

    private Redaction() {}

    static String mask(String text) {
        text = maskNested(text);
        for (var rule : RULES) text = rule.pattern.matcher(text).replaceAll(rule.mask);
        return text;
    }

    /** Masks a list or an object under a sensitive name as a whole. */
    private static String maskNested(String text) {
        var result = new StringBuilder();
        var position = 0;
        var key = NESTED_KEY.matcher(text);
        while (key.find()) {
            if (key.start() < position) continue;
            var quote = key.group(1) == null ? "\"" : key.group(1);
            result.append(text, position, key.end()).append(quote).append(MASK).append(quote);
            position = endOfNested(text, key.end(), quote.length() - 1);
        }
        return result.append(text, position, text.length()).toString();
    }

    /** Finds the bracket that closes the first one, or the end of the text when it was cut. */
    private static int endOfNested(String text, int start, int backslashes) {
        var match = BRACKET_OR_QUOTE.matcher(text);
        var depth = 0;
        var openQuote = "";
        for (var found = match.find(start); found; found = match.find()) {
            var before = match.group(1).length();
            var character = match.group(2);
            if ("\"'".contains(character)) {
                // Inside a text, a quote with other backslashes than the ones around it belongs to the text.
                var isEnd = before == backslashes || backslashes == 0 && before % 2 == 0;
                if (openQuote.isEmpty()) openQuote = character;
                else if (character.equals(openQuote) && isEnd) openQuote = "";
            } else if (openQuote.isEmpty()) {
                depth += "[{(".contains(character) ? 1 : -1;
                if (depth == 0) return match.end();
            }
        }
        return text.length();
    }
}
