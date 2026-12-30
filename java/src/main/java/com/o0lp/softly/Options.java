package com.o0lp.softly;

import java.nio.file.Path;
import java.util.function.Consumer;
import java.util.function.UnaryOperator;

/** How checks are recorded. Set them for a whole run with {@link Softly#configure(Consumer)}. */
public final class Options {
    boolean redactSensitiveValues = true;
    UnaryOperator<String> redact;
    int maxDetailLength = Integer.MAX_VALUE;
    boolean includeLocation = true;
    Consumer<Failure> onFailure;
    Boolean bugReports;
    Path bugReportFile;

    Options() {}

    Options(Options other) {
        redactSensitiveValues = other.redactSensitiveValues;
        redact = other.redact;
        maxDetailLength = other.maxDetailLength;
        includeLocation = other.includeLocation;
        onFailure = other.onFailure;
        bugReports = other.bugReports;
        bugReportFile = other.bugReportFile;
    }

    /**
     * Masks common secrets, such as passwords, tokens and Authorization headers.
     *
     * @param redactSensitiveValues true by default
     * @return these options
     */
    public Options redactSensitiveValues(boolean redactSensitiveValues) {
        this.redactSensitiveValues = redactSensitiveValues;
        return this;
    }

    /**
     * Adds your own masking, after the built-in one.
     *
     * @param redact gets a text and returns the masked one, or null for none
     * @return these options
     */
    public Options redact(UnaryOperator<String> redact) {
        this.redact = redact;
        return this;
    }

    /**
     * Cuts longer messages and values. The report says how much was cut.
     *
     * @param maxDetailLength the number of characters
     * @return these options
     */
    public Options maxDetailLength(int maxDetailLength) {
        if (maxDetailLength < 1) throw new IllegalArgumentException("The length must be at least 1.");
        this.maxDetailLength = maxDetailLength;
        return this;
    }

    /**
     * Adds the file and line to a failure.
     *
     * @param includeLocation true by default
     * @return these options
     */
    public Options includeLocation(boolean includeLocation) {
        this.includeLocation = includeLocation;
        return this;
    }

    /**
     * Sets what is called after each failure.
     *
     * @param onFailure gets the failure, or null for nothing
     * @return these options
     */
    public Options onFailure(Consumer<Failure> onFailure) {
        this.onFailure = onFailure;
        return this;
    }

    /**
     * Decides whether a failed test ends in a bug report, instead of the variable SOFTLY_BUG_REPORTS. It does by
     * default. True also gives {@link Softly#softScope} a report.
     *
     * @param bugReports true or false
     * @return these options
     */
    public Options bugReports(boolean bugReports) {
        this.bugReports = bugReports;
        return this;
    }

    /**
     * Adds every report to a file, instead of the one in SOFTLY_BUG_REPORT_FILE.
     *
     * @param bugReportFile the file
     * @return these options
     */
    public Options bugReportFile(Path bugReportFile) {
        this.bugReportFile = bugReportFile;
        return this;
    }
}
