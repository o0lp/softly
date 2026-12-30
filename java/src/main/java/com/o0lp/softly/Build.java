package com.o0lp.softly;

import java.io.IOException;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.InvalidPathException;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.TimeZone;
import java.util.function.UnaryOperator;
import java.util.regex.Pattern;

/**
 * Describes the build that runs a test, from the variables that CI systems set.
 *
 * <p>It never reads a variable that can hold a secret, and never says the name of the computer or the user.
 */
final class Build {
    private static final Map<String, String> CUSTOM = Collections.synchronizedMap(new LinkedHashMap<>());
    private static final Pattern SYSTEM = Pattern.compile("(?m)^PRETTY_NAME=\"?(.*?)\"?$");

    /** Reads a variable. A test of Softly itself puts something else here. */
    static UnaryOperator<String> variables = System::getenv;

    private String system = "";
    private String repository = "";
    private String branch = "";
    private String commit = "";
    private String address = "";
    private String root = "";
    /** The address of the source at this commit, to which a path can be added. */
    private String source = "";

    Build() {
        if (!get("GITHUB_ACTIONS").isEmpty()) {
            system = "GitHub Actions";
            repository = get("GITHUB_REPOSITORY");
            branch = first(get("GITHUB_HEAD_REF"), get("GITHUB_REF_NAME"));
            commit = get("GITHUB_SHA");
            var site = get("GITHUB_SERVER_URL") + "/" + repository;
            address = site + "/actions/runs/" + get("GITHUB_RUN_ID");
            root = get("GITHUB_WORKSPACE");
            source = site + "/blob/" + commit + "/";
        } else if (!get("TF_BUILD").isEmpty()) {
            system = "Azure Pipelines";
            repository = get("BUILD_REPOSITORY_NAME");
            branch = first(get("SYSTEM_PULLREQUEST_SOURCEBRANCH"), get("BUILD_SOURCEBRANCHNAME"));
            commit = get("BUILD_SOURCEVERSION");
            address = get("SYSTEM_COLLECTIONURI") + encode(get("SYSTEM_TEAMPROJECT")) + "/_build/results?buildId="
                    + get("BUILD_BUILDID");
            root = get("BUILD_SOURCESDIRECTORY");
        } else if (!get("GITLAB_CI").isEmpty()) {
            system = "GitLab CI";
            repository = get("CI_PROJECT_PATH");
            branch = get("CI_COMMIT_REF_NAME");
            commit = get("CI_COMMIT_SHA");
            address = get("CI_JOB_URL");
            root = get("CI_PROJECT_DIR");
            source = get("CI_PROJECT_URL") + "/-/blob/" + commit + "/";
        } else if (!get("JENKINS_URL").isEmpty()) {
            system = "Jenkins";
            branch = first(get("BRANCH_NAME"), get("GIT_BRANCH"));
            commit = get("GIT_COMMIT");
            address = get("BUILD_URL");
            root = get("WORKSPACE");
        }
    }

    static void setEnvironment(String name, String value) {
        if (value == null) CUSTOM.remove(name);
        else CUSTOM.put(name, value);
    }

    static String get(String variable) {
        var value = variables.apply(variable);
        return value == null ? "" : value.strip();
    }

    private static String first(String one, String other) {
        return one.isEmpty() ? other : one;
    }

    private static String encode(String text) {
        return URLEncoder.encode(text, StandardCharsets.UTF_8).replace("+", "%20");
    }

    List<String> describe(UnaryOperator<String> clean) {
        Map<String, String> values;
        synchronized (CUSTOM) {
            values = new LinkedHashMap<>(CUSTOM);
        }
        values.put("Repository", repository);
        values.put("Branch", branch);
        values.put("Commit", commit);
        values.put("Build", address.isEmpty() ? "" : "%s (%s)".formatted(address, system));
        values.put("System", describeSystem() + ", " + System.getProperty("os.arch"));
        values.put("Runtime", "Java " + System.getProperty("java.version"));
        values.put(
                "Culture",
                Locale.getDefault().toLanguageTag() + ", time zone "
                        + TimeZone.getDefault().getID());
        var lines = new ArrayList<String>();
        values.forEach((name, value) -> {
            if (!value.isBlank()) lines.add("- **%s:** %s".formatted(name, clean.apply(value)));
        });
        return lines;
    }

    private static String describeSystem() {
        try {
            var name = SYSTEM.matcher(Files.readString(Path.of("/etc/os-release")));
            if (name.find()) return name.group(1);
        } catch (IOException | RuntimeException error) {
            // Not every system has the file.
        }
        return System.getProperty("os.name") + " " + System.getProperty("os.version");
    }

    /** Writes a file and line, as a link when the CI system says where the source is. */
    String link(Source place) {
        var text = Markdown.code(shorten(place.file()) + ":" + place.line());
        var relative = relative(place.file());
        if (relative == null || source.isEmpty()) return text;
        var path = encode(relative).replace("%2F", "/");
        return "[%s](%s%s#L%d)".formatted(text, source, path, place.line());
    }

    /**
     * Leaves out the folders above the repository, or all folders when that is not known.
     *
     * <p>A full path often contains the name of a person.
     */
    String shorten(String file) {
        var relative = relative(file);
        return relative == null ? file.replaceFirst("^.*[\\\\/]", "") : relative;
    }

    private String relative(String file) {
        var path = file.replace('\\', '/');
        var folder = (root.isEmpty() ? findRepository(file) : root)
                .replace('\\', '/')
                .replaceFirst("/+$", "");
        var isInside =
                !folder.isEmpty() && path.toLowerCase(Locale.ROOT).startsWith(folder.toLowerCase(Locale.ROOT) + "/");
        return isInside ? path.substring(folder.length() + 1) : null;
    }

    private static String findRepository(String file) {
        try {
            // .git is a file in a worktree or a submodule.
            for (var folder = Path.of(file).getParent(); folder != null; folder = folder.getParent())
                if (Files.exists(folder.resolve(".git"))) return folder.toString();
        } catch (InvalidPathException error) {
            // The name of a class can have characters that a path can't.
        }
        return "";
    }
}
