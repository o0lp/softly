package com.o0lp.softly;

import java.util.Optional;

/**
 * What a test framework knows about a test that ended.
 *
 * @param name its class and method, such as {@code com.shop.CartTest.addsTax}
 * @param log its checks
 * @param report the bug report between its lines, or nothing for a test that passed
 */
public record EndedTest(String name, TestLog log, Optional<String> report) {}
