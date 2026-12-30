package com.o0lp.softly;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.regex.Pattern;

/** Reads JSON to compare it, so that Softly needs no other library. Objects become maps, and numbers BigDecimal. */
final class Json {
    private static final Pattern NUMBER = Pattern.compile("-?(?:0|[1-9][0-9]*)(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?");
    private static final Pattern UNICODE = Pattern.compile("u[0-9a-fA-F]{4}");
    private static final int MAX_DEPTH = 500;

    private final String text;
    private int position;
    private int depth;

    private Json(String text) {
        this.text = text;
    }

    static Object parse(String text) {
        var json = new Json(text);
        var value = json.value();
        json.skipSpaces();
        if (json.position < text.length()) throw json.error("more text after the end");
        return value;
    }

    private Object value() {
        skipSpaces();
        if (position == text.length()) throw error("a missing value");
        switch (text.charAt(position)) {
            case '{':
                return object();
            case '[':
                return list();
            case '"':
                return string();
            default:
        }
        for (var word : new String[] {"true", "false", "null"}) {
            if (!text.startsWith(word, position)) continue;
            position += word.length();
            return word.equals("null") ? null : (Object) word.equals("true");
        }
        var number = NUMBER.matcher(text).region(position, text.length());
        if (!number.lookingAt()) throw error("something else than a value");
        position = number.end();
        return new BigDecimal(number.group());
    }

    private Map<String, Object> object() {
        Map<String, Object> members = new LinkedHashMap<>();
        enter();
        if (next('}')) return leave(members);
        do {
            skipSpaces();
            if (position == text.length() || text.charAt(position) != '"') throw error("a name without quotes");
            var name = string();
            if (!next(':')) throw error("a name without a colon");
            members.put(name, value());
        } while (next(','));
        if (!next('}')) throw error("an object without an end");
        return leave(members);
    }

    private List<Object> list() {
        List<Object> items = new ArrayList<>();
        enter();
        if (next(']')) return leave(items);
        do items.add(value());
        while (next(','));
        if (!next(']')) throw error("a list without an end");
        return leave(items);
    }

    private void enter() {
        position++;
        if (++depth > MAX_DEPTH) throw error("too many levels");
    }

    private <V> V leave(V value) {
        depth--;
        return value;
    }

    private String string() {
        var result = new StringBuilder();
        for (position++; position < text.length(); position++) {
            var character = text.charAt(position);
            if (character == '"') {
                position++;
                return result.toString();
            }
            if (character < ' ') throw error("a line break or a tab in a text");
            if (character != '\\') {
                result.append(character);
                continue;
            }
            if (++position == text.length()) break;
            var code = text.charAt(position);
            var index = "\"\\/bfnrt".indexOf(code);
            if (index >= 0) result.append("\"\\/\b\f\n\r\t".charAt(index));
            else if (code == 'u'
                    && UNICODE.matcher(text).region(position, text.length()).lookingAt()) {
                result.append((char) Integer.parseInt(text.substring(position + 1, position + 5), 16));
                position += 4;
            } else throw error("an escape that JSON doesn't have");
        }
        throw error("a text without an end");
    }

    private boolean next(char wanted) {
        skipSpaces();
        if (position == text.length() || text.charAt(position) != wanted) return false;
        position++;
        return true;
    }

    private void skipSpaces() {
        while (position < text.length() && " \t\r\n".indexOf(text.charAt(position)) >= 0) position++;
    }

    private IllegalArgumentException error(String what) {
        return new IllegalArgumentException("the text is not JSON: %s at character %d".formatted(what, position + 1));
    }
}
