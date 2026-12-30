package com.o0lp.softly;

/**
 * The line of a test that made a check.
 *
 * @param file the whole path, or only the name when the file isn't on this computer
 * @param line the number of the line
 * @param frame the same place as Java names it
 */
public record Source(String file, int line, StackTraceElement frame) {}
