package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import java.io.IOException;
import java.net.UnknownHostException;

import org.junit.Test;

public class LogDetailTest {
    @Test
    public void addressesKeepSchemeHostAndPathOnly() {
        assertEquals("https://objects.githubusercontent.com/a/b.apk",
            LogDetail.url("https://user:pw@objects.githubusercontent.com/a/b.apk?X-Amz-Signature=abc#part"));
        assertEquals("http://127.0.0.1:8080/", LogDetail.url("http://127.0.0.1:8080/?token=1"));
        assertTrue(LogDetail.url("not an address").startsWith("("));
    }

    @Test
    public void exceptionsNameTheirCausesWithoutQueries() {
        IOException error = new IOException("GET https://h.example/p?token=secret failed", new UnknownHostException("github.com"));
        String brief = LogDetail.brief(error);
        assertTrue(brief, brief.contains("java.io.IOException: GET https://h.example/p?[query omitted] failed"));
        assertTrue(brief, brief.contains("java.net.UnknownHostException: github.com"));
        assertFalse(brief, brief.contains("secret"));
        String full = LogDetail.throwable(error);
        assertTrue(full, full.contains("\n  at "));
        assertTrue(full, full.contains("Caused by: java.net.UnknownHostException"));
    }

    @Test
    public void progressIsWorthALineOncePerTenPercent() {
        LogDetail.Milestones milestones = new LogDetail.Milestones();
        int lines = 0;
        for (long done = 0; done <= 1000; done += 7) if (milestones.due(done, 1000, 0)) lines++;
        assertTrue("lines " + lines, lines <= 11);
        LogDetail.Milestones unknown = new LogDetail.Milestones();
        assertTrue(unknown.due(1, -1, 0));
        assertFalse(unknown.due(2, -1, 4_999));
        assertTrue(unknown.due(3, -1, 5_000));
    }

    @Test
    public void sizesAndRatesReadPlainly() {
        assertEquals("512 B", LogDetail.bytes(512));
        assertEquals("1048576 B (1.0 MB)", LogDetail.bytes(1 << 20));
        assertEquals("unknown", LogDetail.bytes(-1));
        assertEquals("1.00 MB/s", LogDetail.rate(1 << 20, 1000));
        assertEquals("012345678901...", LogDetail.prefix("0123456789012345678901234567890123456789"));
    }

    @Test
    public void loggingNeverThrowsWithoutAndroid() {
        LogDetail.event("test", "a line");
        LogDetail.changed("test", "key", "v", "changed");
        LogDetail.repeated("test", "channel", "same", "error", 0);
        LogDetail.repeated("test", "channel", "same", "error", 1);
        LogDetail.recovered("test", "channel", "recovered");
    }
}
