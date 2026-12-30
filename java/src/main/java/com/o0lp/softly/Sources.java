package com.o0lp.softly;

import java.io.IOException;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayDeque;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import java.util.concurrent.ConcurrentHashMap;
import java.util.regex.Pattern;
import java.util.stream.Collectors;

/** Finds the line of a test that made a check, and the code of the value in it. */
final class Sources {
    private static final StackWalker WALKER = StackWalker.getInstance(StackWalker.Option.RETAIN_CLASS_REFERENCE);
    private static final String OWN_PACKAGE = Sources.class.getPackageName();
    private static final Map<String, Optional<Path>> FILES = new ConcurrentHashMap<>();
    private static final Map<Path, List<String>> LINES = new ConcurrentHashMap<>();
    private static final Pattern TOKEN =
            Pattern.compile("//.*|(?s:/\\*.*?\\*/)|\"\"\"(?s:(?:[^\"\\\\]++|\\\\.|\"(?!\"\"))*+)\"\"\""
                    + "|\"(?:[^\"\\\\\\n]++|\\\\.)*+\"|'(?:[^'\\\\\\n]|\\\\.)+'"
                    // The comma in Map<String, Integer> doesn't end an argument.
                    + "|<[\\w .,?\\[\\]&]*(?:<[\\w .,?\\[\\]&]*>[\\w .,?\\[\\]&]*)*>|[()\\[\\]{},]");

    private Sources() {}

    /** The first line outside of Softly and of Java itself. */
    static Optional<Source> findCaller() {
        return WALKER.walk(frames -> frames.filter(it -> !isSkipped(it.getDeclaringClass()))
                .findFirst()
                .map(it -> toSource(it.toStackTraceElement())));
    }

    private static boolean isSkipped(Class<?> type) {
        if (type.getClassLoader() == null || type.isHidden()) return true;
        if (!type.getPackageName().startsWith(OWN_PACKAGE)) return false;
        var own = Sources.class.getProtectionDomain().getCodeSource();
        var other = type.getProtectionDomain().getCodeSource();
        return own == null || other == null || own.getLocation().equals(other.getLocation());
    }

    static Source toSource(StackTraceElement frame) {
        var name = frame.getFileName() == null ? frame.getClassName() : frame.getFileName();
        var file = findFile(frame).map(Path::toString).orElse(name);
        return new Source(file, frame.getLineNumber(), frame);
    }

    /** Whether the class was compiled from a file of this project, and not taken from a library. */
    static boolean isOwn(StackTraceElement frame) {
        return findFile(frame).isPresent();
    }

    /**
     * Java only knows the name of the file. The rest follows from the folder of the class, which is in the same module
     * as {@code src}.
     */
    private static Optional<Path> findFile(StackTraceElement frame) {
        var name = frame.getFileName();
        if (name == null || frame.getLineNumber() < 1) return Optional.empty();
        // Not a lambda, because a map can't be asked again while it works.
        var found = FILES.get(frame.getClassName());
        if (found == null) {
            found = searchFile(frame.getClassName(), name);
            FILES.put(frame.getClassName(), found);
        }
        return found;
    }

    private static Optional<Path> searchFile(String className, String fileName) {
        var loader = Thread.currentThread().getContextClassLoader();
        var resource = (loader == null ? Sources.class.getClassLoader() : loader)
                .getResource(className.replace('.', '/') + ".class");
        if (resource == null || !resource.getProtocol().equals("file")) return Optional.empty();
        var end = className.lastIndexOf('.');
        var folder = end < 0 ? "" : className.substring(0, end).replace('.', '/');
        try {
            for (var module = Path.of(URI.create(resource.toString())).getParent();
                    module != null;
                    module = module.getParent()) {
                if (!Files.isDirectory(module.resolve("src"))) continue;
                // Such as src/test/java. Kotlin can leave out the folders of the package.
                try (var roots = Files.find(module.resolve("src"), 2, (path, info) -> info.isDirectory())) {
                    for (var root : roots.toList())
                        for (var file : List.of(root.resolve(folder).resolve(fileName), root.resolve(fileName)))
                            if (Files.isRegularFile(file)) return Optional.of(file);
                }
            }
        } catch (IOException | IllegalArgumentException error) {
            // A report without the folder is better than none.
        }
        return Optional.empty();
    }

    /** The code of the first argument of a call, or nothing when the file can't be read. */
    static Optional<String> codeOfArgument(Source source, String name) {
        var path = findFile(source.frame());
        if (path.isEmpty()) return Optional.empty();
        var lines = LINES.computeIfAbsent(path.get(), Sources::read);
        if (source.line() > lines.size()) return Optional.empty();
        var line = lines.get(source.line() - 1);
        var call = Pattern.compile("\\b" + name + "\\s*\\(").matcher(line);
        // Java doesn't say which of two calls on a line it was.
        if (!call.find()) return Optional.empty();
        var start = call.end();
        if (call.find()) return Optional.empty();
        var rest = lines.stream().skip(source.line()).limit(20).collect(Collectors.joining("\n"));
        return firstArgument(line.substring(start) + "\n" + rest);
    }

    private static List<String> read(Path file) {
        try {
            return new String(Files.readAllBytes(file), StandardCharsets.UTF_8)
                    .lines()
                    .toList();
        } catch (IOException error) {
            return List.of();
        }
    }

    private static Optional<String> firstArgument(String code) {
        var open = new ArrayDeque<String>();
        var result = new StringBuilder();
        var position = 0;
        var token = TOKEN.matcher(code);
        while (token.find()) {
            var text = token.group();
            if (text.startsWith("//") || text.startsWith("/*")) {
                result.append(code, position, token.start()).append(' ');
                position = token.end();
            } else if (text.equals("(") || text.equals("[") || text.equals("{")) open.push(text);
            else if (open.isEmpty() && (text.equals(")") || text.equals(","))) {
                result.append(code, position, token.start());
                return Optional.of(result.toString().strip().replaceAll("\\s+", " "))
                        .filter(it -> !it.isEmpty());
            } else if (text.equals(")") || text.equals("]") || text.equals("}")) open.poll();
        }
        return Optional.empty();
    }
}
