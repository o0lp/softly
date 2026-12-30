package com.o0lp.softly.examples;

import static com.o0lp.softly.Softly.step;
import static com.o0lp.softly.Softly.verify;

import org.testng.SkipException;
import org.testng.annotations.AfterMethod;
import org.testng.annotations.BeforeMethod;
import org.testng.annotations.DataProvider;
import org.testng.annotations.Test;

/** Tests that fail on purpose. RunnersTest runs them and reads what they say. */
public class TestNgExample {
    @BeforeMethod
    public void open() {
        step("Open the shop");
    }

    @AfterMethod
    public void close() {
        verify(1, "closed").isEqualTo(1);
    }

    @Test
    public void passes() {
        verify(1).isEqualTo(1);
    }

    @Test
    public void failsTwice() {
        verify(100, "total").isEqualTo(108);
        verify(101, "tax").isEqualTo(109);
    }

    @Test
    public void stops() {
        verify(1, "before").isEqualTo(2);
        throw new IllegalStateException("no cart");
    }

    @Test(expectedExceptions = IllegalStateException.class)
    public void expectsAnError() {
        throw new IllegalStateException("no cart");
    }

    @Test(expectedExceptions = IllegalStateException.class)
    public void expectsAnErrorAndFails() {
        verify(1, "before").isEqualTo(2);
        throw new IllegalStateException("no cart");
    }

    @Test
    public void skips() {
        throw new SkipException("not here");
    }

    @DataProvider
    public Object[][] prices() {
        return new Object[][] {{1.5}, {2.0}};
    }

    @Test(dataProvider = "prices")
    public void adds(double price) {
        verify(price, "price").isEqualTo(2);
    }

    @Test(timeOut = 5000)
    public void hasALimit() {
        verify(1, "in time").isEqualTo(2);
    }

    /** A setup that fails: the test is skipped, and the next one starts with nothing of it. */
    public static class Broken {
        @BeforeMethod
        public void open() {
            verify(1, "ready").isEqualTo(2);
            throw new IllegalStateException("no shop");
        }

        @Test
        public void neverRuns() {}
    }

    /** A cleanup that fails. */
    public static class Cleanup {
        @Test
        public void passes() {}

        @AfterMethod
        public void close() {
            verify(1, "closed").isEqualTo(2);
            verify(1, "locked").isEqualTo(2);
        }
    }
}
