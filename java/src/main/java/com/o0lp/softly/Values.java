package com.o0lp.softly;

import java.lang.reflect.Array;
import java.lang.reflect.InvocationTargetException;
import java.lang.reflect.Modifier;
import java.math.BigDecimal;
import java.time.Duration;
import java.time.temporal.Temporal;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Collections;
import java.util.Date;
import java.util.HashSet;
import java.util.IdentityHashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.StringJoiner;

/** Compares values, and writes them. */
final class Values {
    private static final int MAX_ITEMS = 1000;
    private static final int MAX_DEPTH = 8;

    private Values() {}

    // Comparing

    /** Compares the content of arrays, lists, sets and maps. Numbers are equal when their values are, as in 1 and 1L. */
    static boolean isEqual(Object actual, Object expected) {
        if (actual == expected) return true;
        if (actual == null || expected == null) return false;
        if (actual instanceof Number one && expected instanceof Number other) {
            var first = toDecimal(one);
            var second = toDecimal(other);
            // NaN and the numbers of other libraries know best themselves.
            return first == null || second == null ? one.equals(other) : first.compareTo(second) == 0;
        }
        var items = ordered(actual);
        var others = ordered(expected);
        if (items != null && others != null) {
            if (items.size() != others.size()) return false;
            for (var index = 0; index < items.size(); index++)
                if (!isEqual(items.get(index), others.get(index))) return false;
            return true;
        }
        if (actual instanceof Set<?> one && expected instanceof Set<?> other)
            return one.size() == other.size()
                    && without(new ArrayList<>(one), new ArrayList<>(other)).isEmpty();
        if (actual instanceof Map<?, ?> one && expected instanceof Map<?, ?> other) {
            if (one.size() != other.size()) return false;
            for (var entry : one.entrySet())
                if (!other.containsKey(entry.getKey()) || !isEqual(entry.getValue(), other.get(entry.getKey())))
                    return false;
            return true;
        }
        return actual.equals(expected);
    }

    /** The items of an array or a list, or null for everything else. */
    static List<?> ordered(Object value) {
        if (value instanceof List<?> list) return list;
        if (!value.getClass().isArray()) return null;
        var items = new ArrayList<Object>();
        for (var index = 0; index < Array.getLength(value); index++) items.add(Array.get(value, index));
        return items;
    }

    static boolean includes(Collection<?> items, Object wanted) {
        return items.stream().anyMatch(it -> isEqual(it, wanted));
    }

    /** The items that are left when each of the others takes one away. */
    static List<Object> without(List<?> items, List<?> others) {
        var left = new ArrayList<Object>(items);
        for (var other : others) {
            for (var index = 0; index < left.size(); index++) {
                if (!isEqual(left.get(index), other)) continue;
                left.remove(index);
                break;
            }
        }
        return left;
    }

    /** Negative, zero or positive. */
    static int compare(Object actual, Object expected) {
        if (actual instanceof Number one && expected instanceof Number other) {
            var first = toDecimal(one);
            var second = toDecimal(other);
            if (first != null && second != null) return first.compareTo(second);
            if (Double.isNaN(one.doubleValue()) || Double.isNaN(other.doubleValue()))
                throw new IllegalArgumentException("NaN has no order");
            return Double.compare(one.doubleValue(), other.doubleValue());
        }
        if (actual instanceof Comparable<?> && expected != null) {
            try {
                @SuppressWarnings("unchecked")
                var comparable = (Comparable<Object>) actual;
                return comparable.compareTo(expected);
            } catch (ClassCastException error) {
                // Said below, in words.
            }
        }
        throw new IllegalArgumentException("%s and %s have no order".formatted(typeName(actual), typeName(expected)));
    }

    static boolean isClose(Object actual, Object expected, Object tolerance) {
        if (tolerance instanceof Duration limit) {
            Duration distance;
            if (actual instanceof Temporal one && expected instanceof Temporal other)
                distance = Duration.between(other, one);
            else if (actual instanceof Date one && expected instanceof Date other)
                distance = Duration.ofMillis(one.getTime() - other.getTime());
            else if (actual instanceof Duration one && expected instanceof Duration other) distance = one.minus(other);
            else throw new IllegalArgumentException("only two times have a distance in time");
            return distance.abs().compareTo(limit) <= 0;
        }
        if (!(actual instanceof Number one) || !(expected instanceof Number other) || !(tolerance instanceof Number))
            throw new IllegalArgumentException(
                    "%s and %s have no distance".formatted(typeName(actual), typeName(expected)));
        var first = toDecimal(one);
        var second = toDecimal(other);
        if (first == null || second == null) return one.equals(other);
        return first.subtract(second).abs().compareTo(new BigDecimal(tolerance.toString())) <= 0;
    }

    /** Null for NaN, an infinite number, and a number that doesn't write itself as one. */
    private static BigDecimal toDecimal(Number number) {
        try {
            // From the text, so that 0.1f and 0.1 are the same number.
            return new BigDecimal(number.toString());
        } catch (NumberFormatException error) {
            return null;
        }
    }

    // Objects as data

    /** Turns records and objects into maps, without the ignored members, at any depth. */
    static Object toData(Object value, Set<String> ignored) {
        return toData(value, ignored, Collections.newSetFromMap(new IdentityHashMap<>()));
    }

    private static Object toData(Object value, Set<String> ignored, Set<Object> parents) {
        if (value == null) return null;
        Map<?, ?> members;
        var items = value instanceof Set<?> set ? new ArrayList<>(set) : ordered(value);
        if (items != null) members = null;
        else if (value instanceof Map<?, ?> map) members = map;
        else members = membersOf(value);
        if (items == null && members == null) return value;
        if (!parents.add(value)) throw new IllegalArgumentException("an object contains itself");
        try {
            if (items != null) {
                var list = new ArrayList<Object>();
                for (var item : items) list.add(toData(item, ignored, parents));
                return value instanceof Set<?> ? new HashSet<>(list) : list;
            }
            Map<Object, Object> data = new LinkedHashMap<>();
            members.forEach((name, member) -> {
                if (!ignored.contains(String.valueOf(name).toLowerCase(Locale.ROOT)))
                    data.put(name, toData(member, ignored, parents));
            });
            return data;
        } finally {
            parents.remove(value);
        }
    }

    /** The parts of a record or the fields of an object, or null for what is a value of its own, such as a date. */
    private static Map<String, Object> membersOf(Object value) {
        var type = value.getClass();
        if (value instanceof Enum<?>
                || type.getClassLoader() == null
                || type.getName().startsWith("java.")) return null;
        Map<String, Object> members = new LinkedHashMap<>();
        try {
            for (var parent = type; parent != null && parent.getClassLoader() != null; parent = parent.getSuperclass())
                for (var field : parent.getDeclaredFields()) {
                    if (Modifier.isStatic(field.getModifiers()) || field.isSynthetic()) continue;
                    if (!field.trySetAccessible()) return null;
                    members.putIfAbsent(field.getName(), field.get(value));
                }
        } catch (IllegalAccessException error) {
            return null;
        }
        return members;
    }

    // HTTP

    /** The status of a number or a response, or null when it has none. */
    static Integer statusOf(Object value) {
        if (value instanceof Integer || value instanceof Long || value instanceof Short)
            return ((Number) value).intValue();
        if (value == null) return null;
        // Fetchly and Playwright, Java itself and REST Assured, Spring and Apache, OkHttp, Apache 5.
        for (var name : List.of("status", "statusCode", "getStatusCode", "code", "getCode", "getStatus")) {
            var status = call(value, name);
            if (status instanceof Integer number) return number;
            // Spring has an object for it.
            if (status != null && call(status, "value") instanceof Integer number) return number;
        }
        return null;
    }

    private static Object call(Object value, String name) {
        for (var type : publicTypes(value.getClass(), new ArrayList<>())) {
            try {
                return type.getMethod(name).invoke(value);
            } catch (NoSuchMethodException | IllegalAccessException | InvocationTargetException error) {
                // Another type or another name can have it.
            }
        }
        return null;
    }

    /** The class of a response is often hidden, and only what it implements can be called. */
    private static List<Class<?>> publicTypes(Class<?> type, List<Class<?>> types) {
        if (type == null) return types;
        if (Modifier.isPublic(type.getModifiers())) types.add(type);
        for (var parent : type.getInterfaces()) publicTypes(parent, types);
        return publicTypes(type.getSuperclass(), types);
    }

    // Writing

    static String typeName(Object value) {
        if (value == null) return "null";
        var type = value.getClass();
        return type.getSimpleName().isEmpty() ? type.getName() : type.getSimpleName();
    }

    /** Writes a value on one line, except a text with several. A broken one must not hide the result of a check. */
    static String show(Object value) {
        try {
            if (!(value instanceof CharSequence)) return write(value, 0);
            // As it is, so that JSON stays readable.
            var quote = value.toString().contains("\"") ? "'" : "\"";
            return quote + value + quote;
        } catch (RuntimeException | StackOverflowError error) {
            return "<a value that could not be shown: %s>".formatted(typeName(error));
        }
    }

    private static String write(Object value, int depth) {
        if (value == null) return "null";
        // With escapes, so that the masking always finds the end of a text. A text can have quotes around a secret of
        // its
        // own, which the escapes hide, so it is masked before.
        if (value instanceof CharSequence text) {
            var hasMask = Softly.options().redactSensitiveValues;
            return '"' + escape(hasMask ? Redaction.mask(text.toString()) : text.toString()) + '"';
        }
        if (value instanceof Character character) return "'" + character + "'";
        if (value instanceof Class<?> type) return type.getSimpleName();
        var items = value instanceof Collection<?> collection ? collection : ordered(value);
        if (items != null) {
            if (depth > MAX_DEPTH) return "[...]";
            var text = new StringJoiner(", ", "[", "]");
            items.stream().limit(MAX_ITEMS).forEach(it -> text.add(write(it, depth + 1)));
            if (items.size() > MAX_ITEMS) text.add("... %d more items".formatted(items.size() - MAX_ITEMS));
            return text.toString();
        }
        if (value instanceof Map<?, ?> map) {
            if (depth > MAX_DEPTH) return "{...}";
            var text = new StringJoiner(", ", "{", "}");
            map.forEach((key, item) -> text.add(write(key, depth + 1) + ": " + write(item, depth + 1)));
            return text.toString();
        }
        var members = hasOwnText(value) ? null : membersOf(value);
        if (members == null) return String.valueOf(value);
        if (depth > MAX_DEPTH) return typeName(value) + "[...]";
        var text = new StringJoiner(", ", typeName(value) + "[", "]");
        members.forEach((name, item) -> text.add(name + "=" + write(item, depth + 1)));
        return text.toString();
    }

    /** The text that Java makes for a record has no quotes, and the one for an object says nothing. */
    private static boolean hasOwnText(Object value) {
        try {
            var type = value.getClass().getMethod("toString").getDeclaringClass();
            if (type == Object.class) return false;
            // A record has one in any case. Its own says something else than the one that Java makes.
            return !value.getClass().isRecord() || !value.toString().startsWith(typeName(value) + "[");
        } catch (NoSuchMethodException error) {
            return true;
        }
    }

    private static String escape(String text) {
        return text.replace("\\", "\\\\")
                .replace("\"", "\\\"")
                .replace("\n", "\\n")
                .replace("\r", "\\r")
                .replace("\t", "\\t");
    }
}
