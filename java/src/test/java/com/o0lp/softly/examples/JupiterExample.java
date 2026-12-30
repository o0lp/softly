package com.o0lp.softly.examples;

import static com.o0lp.softly.Softly.addReportSection;
import static com.o0lp.softly.Softly.step;
import static com.o0lp.softly.Softly.verify;

import com.o0lp.softly.Softly;
import com.o0lp.softly.junit.SoftlyExtension;
import java.util.concurrent.CompletableFuture;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.TestInfo;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;

/** Tests that fail on purpose. RunnersTest runs them and reads what they say. */
@ExtendWith(SoftlyExtension.class)
public class JupiterExample {
    @BeforeEach
    void open() {
        step("Open the shop");
        verify(1, "opened").isEqualTo(1);
    }

    @AfterEach
    void close(TestInfo info) {
        if (info.getDisplayName().startsWith("fails")) verify("open", "door").isEqualTo("closed");
    }

    @Test
    void passes() {
        verify(1).isEqualTo(1);
    }

    @Test
    void failsTwice() {
        addReportSection("Last response", () -> "{\"token\":\"hidden\"}");
        var total = 100;
        verify(total).isEqualTo(108);
        verify(total + 1).isEqualTo(109);
    }

    @Test
    void stops() {
        verify(1, "before").isEqualTo(2);
        throw new IllegalStateException("password=hidden", new RuntimeException("no cart"));
    }

    @Test
    void onlyStops() {
        throw new IllegalStateException("no cart");
    }

    @Test
    void stopsInAScope() {
        Softly.softScope(() -> verify(1, "signed in").isEqualTo(2));
        verify(1, "never").isEqualTo(3);
    }

    @Test
    void skips() {
        Assumptions.assumeTrue(false);
    }

    @ParameterizedTest
    @ValueSource(doubles = {1.5, 2})
    void adds(double price) {
        verify(price, "price").isEqualTo(2);
    }

    @Test
    void checksInAPool() {
        CompletableFuture.runAsync(() -> verify(1, "in a pool").isEqualTo(2)).join();
    }

    @Nested
    class Cart {
        @Test
        void isFull() {
            verify(1, "count").isEqualTo(2);
        }
    }
}
