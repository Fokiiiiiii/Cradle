package jp.cradle.link;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertTrue;

import java.nio.charset.StandardCharsets;
import java.util.LinkedHashMap;
import java.util.Map;

import org.junit.Test;

public class SystemNamesTest {
    @Test
    public void exitReasonsHaveNamesAndHints() {
        assertEquals("SIGNALED", SystemNames.exitReason(2));
        assertEquals("ANR", SystemNames.exitReason(6));
        assertEquals("PACKAGE_UPDATED", SystemNames.exitReason(16));
        assertEquals("REASON_99", SystemNames.exitReason(99));
        assertTrue(SystemNames.exitHint(2, 9).contains("SIGKILL"));
        assertEquals("ended by signal 15", SystemNames.exitHint(2, 15));
        assertEquals("the app exited with status 3", SystemNames.exitHint(1, 3));
        assertEquals("", SystemNames.exitHint(13, 0));
    }

    @Test
    public void systemCodesHaveNames() {
        assertEquals("CACHED", SystemNames.importance(400));
        assertEquals("FOREGROUND_SERVICE", SystemNames.importance(125));
        assertEquals("IMPORTANCE_7", SystemNames.importance(7));
        assertEquals("RUNNING_CRITICAL", SystemNames.trimLevel(15));
        assertEquals("COMPLETE", SystemNames.trimLevel(80));
        assertEquals("LEVEL_1", SystemNames.trimLevel(1));
        assertEquals("SEVERE", SystemNames.thermalStatus(3));
        assertEquals("RESTRICTED", SystemNames.standbyBucket(45));
        assertEquals("on, app restricted", SystemNames.dataSaver(3));
        assertEquals("disabled by user", SystemNames.enabledSetting(3));
        assertEquals("full", SystemNames.batteryStatus(5));
        assertEquals("overheat", SystemNames.batteryHealth(3));
        assertEquals("wifi", SystemNames.transport(1));
        assertEquals("vpn", SystemNames.transport(4));
        assertEquals("dark", SystemNames.nightMode(0x21));
        assertEquals("light", SystemNames.nightMode(0x11));
        assertEquals("landscape", SystemNames.orientation(2));
    }

    @Test
    public void plugBitsAreNamed() {
        assertEquals("unplugged", SystemNames.plugged(0));
        assertEquals("AC", SystemNames.plugged(1));
        assertEquals("USB+wireless", SystemNames.plugged(6));
        assertEquals("dock+0x10", SystemNames.plugged(8 | 16));
    }

    @Test
    public void aDiffListsOnlyWhatChanged() {
        Map<String, String> before = new LinkedHashMap<>();
        before.put("orientation", "portrait");
        before.put("fontScale", "1.0");
        before.put("night", "light");
        Map<String, String> after = new LinkedHashMap<>(before);
        assertEquals("", SystemNames.diff(before, after));
        after.put("orientation", "landscape");
        after.put("fontScale", "1.3");
        after.remove("night");
        after.put("locales", "ja-JP");
        assertEquals("fontScale 1.0->1.3, locales null->ja-JP, night light->null, orientation portrait->landscape",
            SystemNames.diff(before, after));
    }

    @Test
    public void theBatteryIsLoggedInSteps() {
        String base = SystemNames.batteryKey(52, 0, 3, 2, 301);
        assertEquals(base, SystemNames.batteryKey(54, 0, 3, 2, 349));
        assertNotEquals(base, SystemNames.batteryKey(49, 0, 3, 2, 301));
        assertNotEquals(base, SystemNames.batteryKey(52, 2, 3, 2, 301));
        assertNotEquals(base, SystemNames.batteryKey(52, 0, 2, 2, 301));
        assertNotEquals(base, SystemNames.batteryKey(52, 0, 3, 3, 301));
        assertNotEquals(base, SystemNames.batteryKey(52, 0, 3, 2, 351));
        assertEquals(SystemNames.batteryKey(-1, 0, 1, 1, -10), SystemNames.batteryKey(-1, 0, 1, 1, -1));
        assertEquals(50, SystemNames.percent(50, 100));
        assertEquals(50, SystemNames.percent(1, 2));
        assertEquals(-1, SystemNames.percent(-1, 100));
        assertEquals(-1, SystemNames.percent(10, 0));
    }

    @Test
    public void anExceptionKeepsItsCausesWithinTheFrameBudget() {
        IllegalStateException cause = new IllegalStateException("inner");
        RuntimeException outer = new RuntimeException("outer", cause);
        outer.addSuppressed(new IllegalArgumentException("suppressed"));
        String text = SystemNames.throwable(outer, 500);
        assertTrue(text, text.startsWith("java.lang.RuntimeException: outer\n"));
        assertTrue(text, text.contains("\tSuppressed: java.lang.IllegalArgumentException: suppressed\n"));
        assertTrue(text, text.contains("Caused by: java.lang.IllegalStateException: inner\n"));
        assertTrue(text, text.contains("\tat jp.cradle.link.SystemNamesTest.anExceptionKeepsItsCausesWithinTheFrameBudget"));

        String bounded = SystemNames.throwable(deep(300), 50);
        int frames = bounded.split("\tat ", -1).length - 1;
        assertEquals(50, frames);
        assertTrue(bounded, bounded.contains("frames not logged"));
    }

    @Test
    public void aCircularCauseDoesNotLoop() {
        RuntimeException first = new RuntimeException("first");
        RuntimeException second = new RuntimeException("second", first);
        first.initCause(second);
        String text = SystemNames.throwable(second, 100);
        assertTrue(text, text.contains("[circular reference: java.lang.RuntimeException: second]"));
    }

    private static RuntimeException deep(int depth) {
        if (depth == 0) return new RuntimeException("deep");
        return deep(depth - 1);
    }

    @Test
    public void anAnrExcerptLeadsWithTheMainThreadAndDropsTheFingerprint() {
        StringBuilder other = new StringBuilder("\"worker\" prio=5 tid=9 Waiting\n");
        for (int index = 0; index < 2000; index++) other.append("  at worker.frame").append(index).append('\n');
        String trace = "----- pid 123 at 2026-12-17 -----\nCmd line: jp.cradle.link\nBuild fingerprint: 'brand/device/x:15/ID/1:user/release-keys'\nABI: 'arm64'\n\n"
            + other + "\n\"main\" prio=5 tid=1 Blocked\n  at jp.cradle.link.MainActivity.render(MainActivity.java:1)\n\n";
        String excerpt = SystemNames.anrExcerpt(trace, 8192, 4096);
        assertFalse(excerpt, excerpt.contains("fingerprint"));
        assertTrue(excerpt, excerpt.contains("Cmd line: jp.cradle.link"));
        assertTrue(excerpt, excerpt.contains("\"main\" prio=5 tid=1 Blocked\n  at jp.cradle.link.MainActivity.render"));
        assertTrue(excerpt, excerpt.indexOf("\"main\"") < excerpt.indexOf("\"worker\""));
        assertTrue(excerpt.length() + " chars", excerpt.length() <= 4096);
        assertTrue(excerpt, excerpt.contains("chars cut]"));
    }

    @Test
    public void binaryTombstonesYieldTheirReadableParts() {
        byte[] text = "plain text trace\n".getBytes(StandardCharsets.UTF_8);
        assertFalse(SystemNames.looksBinary(text, text.length));
        byte[] binary = {0x0a, 0x07, 'S', 'I', 'G', 'S', 'E', 'G', 'V', 0x12, 0x00, 0x01, 'l', 'i', 'b', 'c', '.', 's', 'o',
            0x02, 'x', 0x03, 'S', 'I', 'G', 'S', 'E', 'G', 'V'};
        assertTrue(SystemNames.looksBinary(binary, binary.length));
        assertEquals("SIGSEGV\nlibc.so\n", SystemNames.printableStrings(binary, binary.length, 6, 100));
        assertEquals("SIGSEGV\n[...]", SystemNames.printableStrings(binary, binary.length, 6, 12));
        assertFalse(SystemNames.looksBinary(new byte[0], 0));
    }

    @Test
    public void meminfoFieldsArePicked() {
        String meminfo = "MemTotal:        7654321 kB\nMemAvailable:    1234567 kB\nSwapTotal:       4194300 kB\nSwapFree:         100000 kB\n";
        assertEquals("MemAvailable=1234567kB, SwapFree=100000kB", SystemNames.meminfo(meminfo, "MemAvailable", "Missing", "SwapFree"));
        assertEquals("", SystemNames.meminfo("", "SwapTotal"));
    }

    @Test
    public void sizesAndClipping() {
        assertEquals("512 B", SystemNames.bytes(512));
        assertEquals("1.5 KB", SystemNames.bytes(1536));
        assertEquals("3.0 GB", SystemNames.bytes(3L << 30));
        assertEquals("unknown", SystemNames.bytes(-1));
        assertEquals("short", SystemNames.clip("short", 10));
        String clipped = SystemNames.clip("x".repeat(1000), 100);
        assertTrue(clipped, clipped.length() <= 100);
        assertTrue(clipped, clipped.endsWith("chars cut]\n"));
        assertEquals("", SystemNames.clip(null, 5));
    }

    @Test
    public void theStateSummaryNeverSplitsACharacter() {
        assertArrayEquals("abc".getBytes(StandardCharsets.UTF_8), SystemNames.utf8Within("abc", 128));
        byte[] cut = SystemNames.utf8Within("ああああ", 7);
        assertEquals(6, cut.length);
        assertEquals("ああ", new String(cut, StandardCharsets.UTF_8));
    }
}
