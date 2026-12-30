package com.o0lp.softly;

import java.util.ArrayList;
import java.util.Collection;
import java.util.HashSet;
import java.util.Iterator;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.function.IntPredicate;
import java.util.function.Predicate;
import java.util.function.Supplier;
import java.util.regex.Pattern;
import java.util.stream.BaseStream;
import java.util.stream.Stream;

/**
 * Checks on one value. Each records its result and returns this object, so they can be chained.
 *
 * @param <T> the type of the value
 */
public final class Check<T> {
    /** One comparison. One that can't be made, such as {@code 1 < "a"}, is a failure and not an error. */
    private interface Comparison {
        boolean passes();
    }

    private final T actual;
    private final String message;
    private List<Object> kept;

    Check(T actual, String message) {
        this.actual = actual;
        this.message = message == null || message.isBlank() ? "value" : message;
    }

    /**
     * Compares the content of arrays, lists, sets and maps, and everything else with {@code equals}. Numbers are equal when
     * their values are, as in 1 and 1L.
     *
     * @param expected the value that it should be
     * @return these checks
     */
    public Check<T> isEqualTo(Object expected) {
        return test(
                "isEqualTo",
                show(expected),
                () -> Values.isEqual(actual, expected),
                show(actual),
                () -> join(explainEqual(expected), listDifferences(actual, expected, Set.of())));
    }

    /**
     * Passes when {@link #isEqualTo} would fail.
     *
     * @param expected the value that it should not be
     * @return these checks
     */
    public Check<T> isNotEqualTo(Object expected) {
        return test("isNotEqualTo", "not " + show(expected), () -> !Values.isEqual(actual, expected));
    }

    /**
     * Passes only for true.
     *
     * @return these checks
     */
    public Check<T> isTrue() {
        return test("isTrue", "true", () -> Boolean.TRUE.equals(actual));
    }

    /**
     * Passes only for false, and not for null.
     *
     * @return these checks
     */
    public Check<T> isFalse() {
        return test("isFalse", "false", () -> Boolean.FALSE.equals(actual));
    }

    /**
     * Passes only for null.
     *
     * @return these checks
     */
    public Check<T> isNull() {
        return test("isNull", "null", () -> actual == null);
    }

    /**
     * Fails for null.
     *
     * @return these checks
     */
    public Check<T> isNotNull() {
        return test("isNotNull", "a value", () -> actual != null);
    }

    /**
     * Asks for the same object, and not for one with the same content.
     *
     * @param expected the object
     * @return these checks
     */
    public Check<T> isSameAs(Object expected) {
        return test("isSameAs", "the same object as " + show(expected), () -> actual == expected);
    }

    /**
     * Asks for another object.
     *
     * @param expected the object that it should not be
     * @return these checks
     */
    public Check<T> isNotSameAs(Object expected) {
        return test("isNotSameAs", "another object", () -> actual != expected);
    }

    /**
     * Passes for the class, and for one that extends or implements it.
     *
     * @param expected the class
     * @return these checks
     */
    public Check<T> isInstanceOf(Class<?> expected) {
        return test(
                "isInstanceOf",
                expected.getSimpleName(),
                () -> expected.isInstance(actual),
                Values.typeName(actual) + ": " + show(actual),
                List::of);
    }

    /**
     * Fails for the class, and for one that extends or implements it.
     *
     * @param expected the class
     * @return these checks
     */
    public Check<T> isNotInstanceOf(Class<?> expected) {
        return test("isNotInstanceOf", "not " + expected.getSimpleName(), () -> !expected.isInstance(actual));
    }

    /**
     * Passes when it equals one of the values.
     *
     * @param expected the values
     * @return these checks
     */
    public Check<T> isOneOf(Collection<?> expected) {
        return test("isOneOf", "one of " + show(expected), () -> Values.includes(expected, actual));
    }

    /**
     * Compares numbers, texts, dates and everything else that is {@link Comparable}. Two types without a common order fail.
     *
     * @param expected the lower value
     * @return these checks
     */
    public Check<T> isGreaterThan(Object expected) {
        return test("isGreaterThan", "> " + show(expected), () -> Values.compare(actual, expected) > 0);
    }

    /**
     * Compares as {@link #isGreaterThan} does.
     *
     * @param expected the lowest value
     * @return these checks
     */
    public Check<T> isGreaterThanOrEqualTo(Object expected) {
        return test("isGreaterThanOrEqualTo", ">= " + show(expected), () -> Values.compare(actual, expected) >= 0);
    }

    /**
     * Compares as {@link #isGreaterThan} does.
     *
     * @param expected the higher value
     * @return these checks
     */
    public Check<T> isLessThan(Object expected) {
        return test("isLessThan", "< " + show(expected), () -> Values.compare(actual, expected) < 0);
    }

    /**
     * Compares as {@link #isGreaterThan} does.
     *
     * @param expected the highest value
     * @return these checks
     */
    public Check<T> isLessThanOrEqualTo(Object expected) {
        return test("isLessThanOrEqualTo", "<= " + show(expected), () -> Values.compare(actual, expected) <= 0);
    }

    /**
     * Compares as {@link #isGreaterThan} does. Both ends count.
     *
     * @param minimum the lowest value
     * @param maximum the highest value
     * @return these checks
     */
    public Check<T> isInRange(Object minimum, Object maximum) {
        return test(
                "isInRange",
                "from " + show(minimum) + " to " + show(maximum),
                () -> Values.compare(actual, minimum) >= 0 && Values.compare(actual, maximum) <= 0);
    }

    /**
     * Passes when the distance is not more than the tolerance.
     *
     * @param expected the number or the time
     * @param tolerance the distance, for times a {@link java.time.Duration}
     * @return these checks
     */
    public Check<T> isCloseTo(Object expected, Object tolerance) {
        return test(
                "isCloseTo",
                show(expected) + " +/- " + show(tolerance),
                () -> Values.isClose(actual, expected, tolerance));
    }

    /**
     * Looks for a text in the text. Upper and lower case count.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> containsText(String expected) {
        return test("containsText", show(expected), () -> text().contains(expected));
    }

    /**
     * Passes when a text is not in the text. Upper and lower case count.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> doesNotContainText(String expected) {
        return test("doesNotContainText", "no " + show(expected), () -> !text().contains(expected));
    }

    /**
     * Looks at the start of the text. Upper and lower case count.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> startsWithText(String expected) {
        return test("startsWithText", show(expected) + " at the start", () -> text().startsWith(expected));
    }

    /**
     * Looks at the end of the text. Upper and lower case count.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> endsWithText(String expected) {
        return test("endsWithText", show(expected) + " at the end", () -> text().endsWith(expected));
    }

    /**
     * Looks for a text in the text, in upper or lower case.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> containsTextIgnoringCase(String expected) {
        return test(
                "containsTextIgnoringCase",
                show(expected) + " in any case",
                () -> fold(text()).contains(fold(expected)));
    }

    /**
     * Passes when a text is not in the text, in upper or lower case.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> doesNotContainTextIgnoringCase(String expected) {
        return test(
                "doesNotContainTextIgnoringCase",
                "no " + show(expected) + " in any case",
                () -> !fold(text()).contains(fold(expected)));
    }

    /**
     * Looks at the start of the text, in upper or lower case.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> startsWithTextIgnoringCase(String expected) {
        return test(
                "startsWithTextIgnoringCase",
                show(expected) + " at the start, in any case",
                () -> fold(text()).startsWith(fold(expected)));
    }

    /**
     * Looks at the end of the text, in upper or lower case.
     *
     * @param expected the text
     * @return these checks
     */
    public Check<T> endsWithTextIgnoringCase(String expected) {
        return test(
                "endsWithTextIgnoringCase",
                show(expected) + " at the end, in any case",
                () -> fold(text()).endsWith(fold(expected)));
    }

    /**
     * Looks for a pattern anywhere in the text. Use ^ and $ for the whole text.
     *
     * @param pattern a regular expression
     * @return these checks
     */
    public Check<T> matches(String pattern) {
        return test(
                "matches",
                "a match of " + show(pattern),
                () -> Pattern.compile(pattern).matcher(text()).find());
    }

    /**
     * Passes when a pattern is nowhere in the text.
     *
     * @param pattern a regular expression
     * @return these checks
     */
    public Check<T> doesNotMatch(String pattern) {
        return test(
                "doesNotMatch",
                "no match of " + show(pattern),
                () -> !Pattern.compile(pattern).matcher(text()).find());
    }

    /**
     * Counts the items, the entries of a map, or the characters of a text.
     *
     * @param expected the number
     * @return these checks
     */
    public Check<T> hasCount(int expected) {
        return test("hasCount", String.valueOf(expected), () -> count() == expected, showCount(), List::of);
    }

    /**
     * Passes for an array, a list, a map or a text with nothing in it. Null fails.
     *
     * @return these checks
     */
    public Check<T> isEmpty() {
        return test("isEmpty", "nothing in it", () -> count() == 0);
    }

    /**
     * Passes for an array, a list, a map or a text with something in it. Null fails.
     *
     * @return these checks
     */
    public Check<T> isNotEmpty() {
        return test("isNotEmpty", "something in it", () -> count() > 0);
    }

    /**
     * Looks for an item.
     *
     * @param expected the item
     * @return these checks
     */
    public Check<T> containsValue(Object expected) {
        return test("containsValue", show(expected), () -> Values.includes(items(), expected));
    }

    /**
     * Passes when an item is not there.
     *
     * @param expected the item
     * @return these checks
     */
    public Check<T> doesNotContainValue(Object expected) {
        return test("doesNotContainValue", "no " + show(expected), () -> !Values.includes(items(), expected));
    }

    /**
     * Looks for every item. How often one is there doesn't count.
     *
     * @param expected the items
     * @return these checks
     */
    public Check<T> containsAll(Collection<?> expected) {
        return test(
                "containsAll",
                "all of " + show(expected),
                () -> missing(expected).isEmpty(),
                show(actual),
                () -> list("Missing", missing(expected)));
    }

    /**
     * Asks for the same items in any order. How often each is there counts.
     *
     * @param expected the items
     * @return these checks
     */
    public Check<T> hasSameItemsAs(Collection<?> expected) {
        var wanted = new ArrayList<Object>(expected);
        return test(
                "hasSameItemsAs",
                "in any order: " + show(expected),
                () -> Values.without(wanted, items()).isEmpty()
                        && Values.without(items(), wanted).isEmpty(),
                show(actual),
                () -> list("Missing", Values.without(wanted, items()), "Unexpected", Values.without(items(), wanted)));
    }

    /**
     * Passes when each item is there once.
     *
     * @return these checks
     */
    public Check<T> hasNoDuplicates() {
        return test("hasNoDuplicates", "each item once", () -> hasNoRepeat(items()));
    }

    /**
     * Passes when no item is lower than the one before.
     *
     * @return these checks
     */
    public Check<T> isInOrder() {
        return test("isInOrder", "items from low to high", () -> isSorted(items(), 1));
    }

    /**
     * Passes when no item is higher than the one before.
     *
     * @return these checks
     */
    public Check<T> isInDescendingOrder() {
        return test("isInDescendingOrder", "items from high to low", () -> isSorted(items(), -1));
    }

    /**
     * Passes when the function is true for every item, and for an empty list.
     *
     * @param <I> the type of an item
     * @param predicate the function, with the type of an item, such as {@code (Order it) -> it.isPaid()}
     * @return these checks
     */
    public <I> Check<T> allSatisfy(Predicate<I> predicate) {
        return test(
                "allSatisfy",
                "true for every item",
                () -> Check.<I>cast(items()).stream().allMatch(predicate));
    }

    /**
     * Passes when the function is true for an item.
     *
     * @param <I> the type of an item
     * @param predicate the function, with the type of an item, such as {@code (Order it) -> it.isPaid()}
     * @return these checks
     */
    public <I> Check<T> anySatisfy(Predicate<I> predicate) {
        return test(
                "anySatisfy",
                "true for an item",
                () -> Check.<I>cast(items()).stream().anyMatch(predicate));
    }

    /**
     * Passes when the function is true for no item.
     *
     * @param <I> the type of an item
     * @param predicate the function, with the type of an item, such as {@code (Order it) -> it.isPaid()}
     * @return these checks
     */
    public <I> Check<T> noneSatisfy(Predicate<I> predicate) {
        return test(
                "noneSatisfy",
                "true for no item",
                () -> Check.<I>cast(items()).stream().noneMatch(predicate));
    }

    /**
     * Looks for a key of a map. Its value can be null.
     *
     * @param key the key
     * @return these checks
     */
    public Check<T> hasKey(Object key) {
        return test("hasKey", "key " + show(key), () -> map().containsKey(key));
    }

    /**
     * Passes when a map doesn't have a key.
     *
     * @param key the key
     * @return these checks
     */
    public Check<T> doesNotHaveKey(Object key) {
        return test("doesNotHaveKey", "no key " + show(key), () -> !map().containsKey(key));
    }

    /**
     * Looks for a key of a map with a value.
     *
     * @param key the key
     * @param value the value
     * @return these checks
     */
    public Check<T> hasEntry(Object key, Object value) {
        return test(
                "hasEntry",
                show(key) + ": " + show(value),
                () -> map().containsKey(key) && Values.isEqual(map().get(key), value));
    }

    /**
     * Compares the data of records and objects, also of nested ones and without {@code equals}, by their fields. Their class
     * doesn't count, so a map can stand for an object.
     *
     * @param expected the data
     * @param ignoredMembers names that don't count, at any depth, in upper or lower case
     * @return these checks
     */
    public Check<T> isEquivalentTo(Object expected, String... ignoredMembers) {
        return test(
                "isEquivalentTo",
                show(expected),
                () -> Values.isEqual(
                        Values.toData(actual, lower(ignoredMembers)), Values.toData(expected, lower(ignoredMembers))),
                null,
                () -> listDifferences(actual, expected, lower(ignoredMembers)));
    }

    /**
     * Compares two JSON texts by content. Spaces and the order of properties don't count.
     *
     * @param expected the JSON
     * @param ignoredMembers names that don't count, at any depth, in upper or lower case
     * @return these checks
     */
    public Check<T> isJsonEquivalentTo(String expected, String... ignoredMembers) {
        return test(
                "isJsonEquivalentTo",
                show(expected),
                () -> Values.isEqual(
                        Values.toData(Json.parse(text()), lower(ignoredMembers)),
                        Values.toData(Json.parse(expected), lower(ignoredMembers))),
                null,
                () -> listDifferences(Json.parse(text()), Json.parse(expected), lower(ignoredMembers)));
    }

    /**
     * Checks the HTTP status of a number or a response. Every object with a method such as {@code statusCode()} or
     * {@code status()} is a response.
     *
     * @param expected the status
     * @return these checks
     */
    public Check<T> hasStatus(int expected) {
        return status("hasStatus", showStatus(expected), code -> code == expected);
    }

    /**
     * Passes for a status from 200 to 299, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isSuccessStatus() {
        return status("isSuccessStatus", "200 to 299", code -> code / 100 == 2);
    }

    /**
     * Passes for a status from 400 to 499, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isClientErrorStatus() {
        return status("isClientErrorStatus", "400 to 499", code -> code / 100 == 4);
    }

    /**
     * Passes for a status from 500 to 599, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isServerErrorStatus() {
        return status("isServerErrorStatus", "500 to 599", code -> code / 100 == 5);
    }

    /**
     * Passes for the status 200, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isOk() {
        return status("isOk", showStatus(200), code -> code == 200);
    }

    /**
     * Passes for the status 201, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isCreated() {
        return status("isCreated", showStatus(201), code -> code == 201);
    }

    /**
     * Passes for the status 204, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isNoContent() {
        return status("isNoContent", showStatus(204), code -> code == 204);
    }

    /**
     * Passes for the status 400, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isBadRequest() {
        return status("isBadRequest", showStatus(400), code -> code == 400);
    }

    /**
     * Passes for the status 401, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isUnauthorized() {
        return status("isUnauthorized", showStatus(401), code -> code == 401);
    }

    /**
     * Passes for the status 403, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isForbidden() {
        return status("isForbidden", showStatus(403), code -> code == 403);
    }

    /**
     * Passes for the status 404, see {@link #hasStatus}.
     *
     * @return these checks
     */
    public Check<T> isNotFound() {
        return status("isNotFound", showStatus(404), code -> code == 404);
    }

    private Check<T> test(String name, String expected, Comparison comparison) {
        return test(name, expected, comparison, null, List::of);
    }

    private Check<T> test(
            String name, String expected, Comparison comparison, String shown, Supplier<List<Failure.Detail>> more) {
        var hasPassed = false;
        var details = new ArrayList<Failure.Detail>();
        try {
            hasPassed = comparison.passes();
            if (!hasPassed) details.addAll(more.get());
        } catch (RuntimeException | StackOverflowError error) {
            var reason = error instanceof IllegalArgumentException ? error.getMessage() : error.toString();
            details.add(new Failure.Detail("Reason", "The check could not be made: " + reason));
        }
        if (!hasPassed) {
            details.add(0, new Failure.Detail("Expected", expected));
            details.add(1, new Failure.Detail("Actual", shown == null ? show(actual) : shown));
        }
        Softly.record(hasPassed, name, details, message);
        return this;
    }

    private Check<T> status(String name, String expected, IntPredicate test) {
        var code = Values.statusOf(actual);
        Comparison comparison = () -> {
            if (code == null) throw new IllegalArgumentException(Values.typeName(actual) + " has no HTTP status");
            return test.test(code);
        };
        return test(name, expected, comparison, code == null ? null : showStatus(code), List::of);
    }

    private static String showStatus(int code) {
        return (code + " " + Statuses.REASONS.getOrDefault(code, "")).strip();
    }

    private static String show(Object value) {
        return Values.show(value);
    }

    /** The items. A stream or an iterator is read once and kept, so that chained checks see the same items. */
    private List<Object> items() {
        if (kept != null) return kept;
        var items = new ArrayList<Object>();
        if (actual instanceof Iterable<?> iterable) iterable.forEach(items::add);
        else if (actual instanceof Iterator<?> iterator) iterator.forEachRemaining(items::add);
        else if (actual instanceof BaseStream<?, ?> stream) stream.iterator().forEachRemaining(items::add);
        else if (actual != null && actual.getClass().isArray()) items.addAll(Values.ordered(actual));
        else throw new IllegalArgumentException("the value is %s, not a list".formatted(Values.typeName(actual)));
        kept = items;
        return items;
    }

    private int count() {
        if (actual instanceof CharSequence text) return text.length();
        return actual instanceof Map<?, ?> map ? map.size() : items().size();
    }

    private String showCount() {
        try {
            return count() + ": " + show(actual);
        } catch (RuntimeException error) {
            // The check itself says why.
            return show(actual);
        }
    }

    private String text() {
        if (actual instanceof CharSequence text) return text.toString();
        throw new IllegalArgumentException("the value is %s, not a text".formatted(Values.typeName(actual)));
    }

    private Map<?, ?> map() {
        if (actual instanceof Map<?, ?> map) return map;
        throw new IllegalArgumentException("the value is %s, not a map".formatted(Values.typeName(actual)));
    }

    private List<Object> missing(Collection<?> expected) {
        var items = items();
        var missing = new ArrayList<Object>(expected);
        missing.removeIf(it -> Values.includes(items, it));
        return missing;
    }

    private static List<Failure.Detail> list(Object... namesAndItems) {
        var details = new ArrayList<Failure.Detail>();
        for (var index = 0; index < namesAndItems.length; index += 2)
            if (namesAndItems[index + 1] instanceof List<?> items && !items.isEmpty())
                details.add(new Failure.Detail(namesAndItems[index].toString(), show(items)));
        return details;
    }

    private static List<Failure.Detail> listDifferences(Object actual, Object expected, Set<String> ignored) {
        var lines = Differences.list(actual, expected, ignored);
        return lines.isEmpty() ? List.of() : List.of(new Failure.Detail("Differences", String.join("\n", lines)));
    }

    private static List<Failure.Detail> join(List<Failure.Detail> some, List<Failure.Detail> others) {
        return Stream.concat(some.stream(), others.stream()).toList();
    }

    /** An object without equals only equals itself, which nobody can see in the report. */
    private List<Failure.Detail> explainEqual(Object expected) {
        if (actual == null || expected == null || !show(actual).equals(show(expected))) return List.of();
        var types = actual.getClass() == expected.getClass()
                ? "but equals says that they differ. isEquivalentTo compares their data."
                : "but one is %s and the other %s.".formatted(Values.typeName(actual), Values.typeName(expected));
        return List.of(new Failure.Detail("Reason", "They look the same, " + types));
    }

    @SuppressWarnings("unchecked")
    private static <I> List<I> cast(List<Object> items) {
        return (List<I>) items;
    }

    private static boolean hasNoRepeat(List<Object> items) {
        for (var index = 0; index < items.size(); index++)
            if (Values.includes(items.subList(0, index), items.get(index))) return false;
        return true;
    }

    private static boolean isSorted(List<Object> items, int direction) {
        for (var index = 1; index < items.size(); index++)
            if (Values.compare(items.get(index - 1), items.get(index)) * direction > 0) return false;
        return true;
    }

    private static String fold(String text) {
        return text.toLowerCase(Locale.ROOT);
    }

    private static Set<String> lower(String... names) {
        var result = new HashSet<String>();
        for (var name : names) result.add(fold(name));
        return result;
    }
}
