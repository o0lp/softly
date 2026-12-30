package com.o0lp.softly;

import java.util.regex.Pattern;

/** Writes values in Markdown that also reads well as plain text. */
final class Markdown {
    private static final int MAX_BLOCK_LENGTH = 8000;
    private static final Pattern BACKTICKS = Pattern.compile("`+");

    private Markdown() {}

    static String code(String text) {
        if (text.isEmpty()) return "(empty)";
        var quotes = "`".repeat(longestRun(text) + 1);
        return quotes.equals("`") ? quotes + text + quotes : quotes + " " + text + " " + quotes;
    }

    static String block(String content) {
        if (content.length() > MAX_BLOCK_LENGTH)
            content = content.substring(0, MAX_BLOCK_LENGTH)
                    + "\n... (%d more characters)".formatted(content.length() - MAX_BLOCK_LENGTH);
        var fence = fenceFor(content);
        return fence + "text\n" + content + "\n" + fence;
    }

    /** A fence has to be longer than any row of backticks in its content. */
    static String fenceFor(String content) {
        return "`".repeat(Math.max(3, longestRun(content) + 1));
    }

    private static int longestRun(String text) {
        return BACKTICKS
                .matcher(text)
                .results()
                .mapToInt(it -> it.group().length())
                .max()
                .orElse(0);
    }

    static String singleLine(String text) {
        return text.replaceAll("[\\r\\n]+", " ").strip();
    }

    static String shorten(String text, int length) {
        return text.length() > length ? text.substring(0, length).stripTrailing() + "..." : text;
    }
}
