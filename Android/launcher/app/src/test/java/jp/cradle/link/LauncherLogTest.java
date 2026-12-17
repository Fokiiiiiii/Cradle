package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import java.io.File;
import java.nio.file.Files;
import java.util.Date;

import org.junit.Test;

public class LauncherLogTest {
    @Test
    public void aLineCarriesTimeProcessThreadAndTagAndHidesSecrets() {
        String line = LauncherLog.line(new Date(0), 1234, 42, "main", "termux", "exit 1\nsecond line");
        assertTrue(line, line.contains(" +1234ms pid=42 [main] #"));
        assertTrue(line, line.contains(" termux: exit 1\n    second line\n"));
        String secret = LauncherLog.line(new Date(0), 1, 1, "main", "app", "password=hunter2");
        assertFalse(secret, secret.contains("hunter2"));
    }

    @Test
    public void theLogRotatesAndNeverHoldsMoreThanItsFiles() throws Exception {
        File logs = Files.createTempDirectory("launcher-log").toFile();
        try {
            char[] filler = new char[1000];
            java.util.Arrays.fill(filler, 'x');
            String block = new String(filler) + "\n";
            int blocks = (int) (LauncherLog.FILES * LauncherLog.FILE_LIMIT / block.length()) + 2000;
            for (int index = 0; index < blocks; index++) LauncherLog.append(logs, index + " " + block);
            long total = 0;
            for (File file : logs.listFiles()) total += file.length();
            assertTrue("total " + total, total <= LauncherLog.FILES * LauncherLog.FILE_LIMIT);
            String text = LauncherLog.read(logs, Integer.MAX_VALUE);
            assertTrue(text.endsWith((blocks - 1) + " " + block));
            assertFalse(text.startsWith("0 "));
            String tail = LauncherLog.read(logs, 5000);
            assertTrue(tail.length() <= 5000);
            assertTrue(tail.endsWith((blocks - 1) + " " + block));
        } finally {
            for (File file : logs.listFiles()) file.delete();
            logs.delete();
        }
    }

    @Test
    public void anEmptyFolderReadsAsNothing() throws Exception {
        File logs = Files.createTempDirectory("launcher-log").toFile();
        assertEquals("", LauncherLog.read(logs, 1000));
        logs.delete();
    }
}
