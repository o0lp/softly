package com.o0lp.softly;

import java.util.List;
import java.util.Optional;

/**
 * One failed check. Its texts are already masked.
 *
 * @param number the number of the check in its test, from 1. Checks that passed count too.
 * @param assertion the name of the check, such as {@code isEqualTo}
 * @param details what was expected, what was there, and more for some checks
 * @param message what was checked: the message of the test, or the code of the value
 * @param location the file, from the current folder, and the line
 * @param source the whole path and the line
 */
public record Failure(
        int number,
        String assertion,
        List<Detail> details,
        String message,
        Optional<String> location,
        Optional<Source> source) {

    /**
     * A part of a failure.
     *
     * @param name such as {@code Expected}
     * @param text the text
     */
    public record Detail(String name, String text) {}

    /** Writes the failure as in the short list, for people who turn the reports off. */
    @Override
    public String toString() {
        var text = new StringBuilder("[FAIL]\nAssertion #")
                .append(number)
                .append(": ")
                .append(assertion);
        for (var detail : details)
            text.append('\n').append(detail.name).append(": ").append(detail.text);
        location.ifPresent(place -> text.append("\nLocation: ").append(place));
        return text.append("\nMessage: ").append(message).toString();
    }
}
