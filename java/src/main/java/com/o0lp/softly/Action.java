package com.o0lp.softly;

/**
 * A piece of a test, usually a lambda. It may throw a checked exception.
 *
 * @param <X> what it throws
 */
@FunctionalInterface
public interface Action<X extends Exception> {
    /**
     * Does it.
     *
     * @throws X when it fails
     */
    void run() throws X;
}
