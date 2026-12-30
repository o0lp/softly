package com.o0lp.softly;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.TreeMap;

/** Says where two lists, maps or objects differ, such as {@code $.items[1].price: expected 7, actual 6}. */
final class Differences {
    private static final int MOST = 10;
    private static final Object MISSING = new Object();

    private final List<String> lines = new ArrayList<>();

    private Differences() {}

    /** Without lines when there is nothing to compare member by member. */
    static List<String> list(Object actual, Object expected, Set<String> ignored) {
        var result = new Differences();
        try {
            var found = Values.toData(actual, ignored);
            var wanted = Values.toData(expected, ignored);
            var areLists = found instanceof List && wanted instanceof List;
            if (!areLists && !(found instanceof Map && wanted instanceof Map)) return List.of();
            result.find(found, wanted, "$");
        } catch (IllegalArgumentException | StackOverflowError error) {
            // An object that contains itself. The rest of the report still says what was expected.
            return List.of();
        }
        if (result.lines.size() <= MOST) return result.lines;
        result.lines.set(MOST, "... more differences not shown");
        return result.lines.subList(0, MOST + 1);
    }

    private void find(Object actual, Object expected, String path) {
        if (lines.size() > MOST || Values.isEqual(actual, expected)) return;
        if (actual instanceof List<?> items && expected instanceof List<?> others) {
            for (var index = 0; index < Math.max(items.size(), others.size()); index++)
                find(get(items, index), get(others, index), path + "[" + index + "]");
        } else if (actual instanceof Map<?, ?> members && expected instanceof Map<?, ?> others) {
            var names = new TreeMap<String, Object>();
            for (var map : List.of(others, members)) for (var key : map.keySet()) names.put(String.valueOf(key), key);
            names.forEach((name, key) -> find(get(members, key), get(others, key), path + "." + name));
        } else {
            lines.add("%s: expected %s, actual %s".formatted(path, show(expected), show(actual)));
        }
    }

    private static Object get(List<?> items, int index) {
        return index < items.size() ? items.get(index) : MISSING;
    }

    private static Object get(Map<?, ?> members, Object key) {
        return members.containsKey(key) ? members.get(key) : MISSING;
    }

    private static String show(Object value) {
        return value == MISSING ? "<missing>" : Values.show(value);
    }
}
