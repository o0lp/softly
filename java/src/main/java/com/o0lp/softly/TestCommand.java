package com.o0lp.softly;

import java.nio.file.Files;
import java.nio.file.Path;

/** Writes the command that runs one test, for the setup of a test framework of your own. */
public final class TestCommand {
    private TestCommand() {}

    /**
     * Writes a command for Maven or Gradle, whichever the current folder is built with.
     *
     * @param type the class of the test
     * @param method the name of the test
     * @return the command, or an empty text when neither is there
     */
    public static String of(Class<?> type, String method) {
        return of(type, method, Path.of("").toAbsolutePath());
    }

    static String of(Class<?> type, String method, Path folder) {
        // Shells and Gradle give the $ of an inner class a meaning of its own.
        var isNested = type.getName().contains("$");
        if (Files.exists(folder.resolve("pom.xml"))) {
            var runner = wrapper(folder, "mvnw", "mvn");
            var test = type.getName().replace('$', '?') + "#" + method;
            // Maven runs these with another plugin, in a later phase.
            var top = isNested ? type.getName().replaceFirst("\\$.*", "") : type.getName();
            var isIntegration = top.endsWith("IT") || top.endsWith("ITCase");
            var option = (isIntegration ? "-Dit.test=" : "-Dtest=") + test;
            return "%s %s %s"
                    .formatted(runner, isIntegration ? "verify" : "test", isNested ? '"' + option + '"' : option);
        }
        if (Files.exists(folder.resolve("build.gradle")) || Files.exists(folder.resolve("build.gradle.kts"))) {
            var test = type.getName().replace('$', '*') + "." + method;
            return "%s test --tests %s"
                    .formatted(wrapper(folder, "gradlew", "gradle"), isNested ? '"' + test + '"' : test);
        }
        return "";
    }

    /** A module has the wrapper of its project, a few folders up. */
    private static String wrapper(Path folder, String name, String otherwise) {
        for (var parent = folder; parent != null; parent = parent.getParent()) {
            if (!Files.exists(parent.resolve(name))) continue;
            var path = folder.relativize(parent.resolve(name)).toString().replace('\\', '/');
            return path.startsWith("..") ? path : "./" + path;
        }
        return otherwise;
    }
}
