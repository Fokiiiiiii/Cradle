package jp.cradle.link;

import android.content.Context;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.ArrayDeque;
import java.util.Date;
import java.util.Locale;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/**
 * The launcher's own log, kept on disk so that it survives the process: before it, everything the launcher noted lived in
 * memory and was gone after Android killed the app, which is exactly when a log is needed. Every line is redacted before it is
 * written, and the files rotate, so the log never holds more than {@link #FILES} times {@link #FILE_LIMIT} bytes.
 *
 * <p>Lines are written on one background thread so that a slow disk never holds up the screen. Lines noted before {@link #init}
 * wait in memory (at most {@link #EARLY_LIMIT}) and are written once the folder is known.
 */
final class LauncherLog {
    static final long FILE_LIMIT = 1 << 20;
    static final int FILES = 4;
    static final String NAME = "launcher.log";
    private static final int EARLY_LIMIT = 500;
    private static final Object LOCK = new Object();
    private static final ArrayDeque<String> early = new ArrayDeque<>();
    private static final ExecutorService writer = Executors.newSingleThreadExecutor(task -> {
        Thread thread = new Thread(task, "launcher-log");
        thread.setDaemon(true);
        return thread;
    });
    private static File folder;
    private static long sequence;

    private LauncherLog() { }

    static void init(Context context) {
        init(new File(context.getApplicationContext().getFilesDir(), "logs"));
    }

    static void init(File logs) {
        synchronized (LOCK) {
            if (folder != null) return;
            folder = logs;
            StringBuilder pending = new StringBuilder();
            while (!early.isEmpty()) pending.append(early.removeFirst());
            if (pending.length() > 0) enqueue(pending.toString());
        }
    }

    /** Notes one event. tag says where it comes from (app, termux, vpn, net...), message what happened. */
    static void event(String tag, String message) {
        String line = line(new Date(), android.os.SystemClock.elapsedRealtime(), android.os.Process.myPid(),
            Thread.currentThread().getName(), tag, message);
        synchronized (LOCK) {
            if (folder == null) {
                if (early.size() >= EARLY_LIMIT) early.removeFirst();
                early.addLast(line);
                return;
            }
            enqueue(line);
        }
    }

    /** Builds one log line: local time with milliseconds and zone, time since boot, process, thread, sequence and tag. */
    static String line(Date now, long sinceBoot, int pid, String thread, String tag, String message) {
        long number;
        synchronized (LOCK) {
            number = ++sequence;
        }
        String text = LogRedaction.text(message == null ? "null" : message);
        // A message of several lines stays one entry: the continuation lines are indented under it.
        text = text.replace("\r\n", "\n").replace("\r", "\n").replace("\n", "\n    ");
        return new SimpleDateFormat("yyyy-MM-dd HH:mm:ss.SSSZ", Locale.ROOT).format(now)
            + " +" + sinceBoot + "ms pid=" + pid + " [" + thread + "] #" + number + " " + tag + ": " + text + "\n";
    }

    private static void enqueue(String text) {
        File target = folder;
        try {
            writer.execute(() -> append(target, text));
        } catch (RuntimeException rejected) {
            append(target, text);
        }
    }

    /** Waits briefly for lines still being written: for a crash, which ends the process right after its last line. */
    static void flush(long millis) {
        java.util.concurrent.CountDownLatch done = new java.util.concurrent.CountDownLatch(1);
        try {
            writer.execute(done::countDown);
            done.await(millis, TimeUnit.MILLISECONDS);
        } catch (RuntimeException | InterruptedException ignored) { }
    }

    static void append(File logs, String text) {
        synchronized (LOCK) {
            try {
                if (!logs.isDirectory() && !logs.mkdirs()) return;
                File current = new File(logs, NAME);
                if (current.length() + text.length() > FILE_LIMIT) rotate(logs);
                try (FileOutputStream out = new FileOutputStream(current, true)) {
                    out.write(text.getBytes(StandardCharsets.UTF_8));
                }
            } catch (IOException ignored) {
                // A full disk must not stop the launcher; the export says how much of the log it found.
            }
        }
    }

    private static void rotate(File logs) {
        new File(logs, NAME + "." + (FILES - 1)).delete();
        for (int index = FILES - 2; index >= 1; index--) {
            File from = new File(logs, NAME + "." + index);
            if (from.exists()) from.renameTo(new File(logs, NAME + "." + (index + 1)));
        }
        new File(logs, NAME).renameTo(new File(logs, NAME + ".1"));
    }

    /** The whole log, oldest line first, at most maxBytes of its newest part. */
    static String read(int maxBytes) {
        File logs;
        synchronized (LOCK) {
            logs = folder;
        }
        if (logs == null) return "";
        flush(2000);
        return read(logs, maxBytes);
    }

    static String read(File logs, int maxBytes) {
        synchronized (LOCK) {
            StringBuilder text = new StringBuilder();
            long total = 0;
            java.util.List<File> files = new java.util.ArrayList<>();
            for (int index = FILES - 1; index >= 1; index--) files.add(new File(logs, NAME + "." + index));
            files.add(new File(logs, NAME));
            for (File file : files) total += file.isFile() ? file.length() : 0;
            long skip = Math.max(0, total - maxBytes);
            for (File file : files) {
                if (!file.isFile()) continue;
                long length = file.length();
                if (skip >= length) {
                    skip -= length;
                    continue;
                }
                try (RandomAccessFile in = new RandomAccessFile(file, "r")) {
                    in.seek(skip);
                    byte[] data = new byte[(int) Math.min(Integer.MAX_VALUE, length - skip)];
                    in.readFully(data);
                    text.append(new String(data, StandardCharsets.UTF_8));
                } catch (IOException error) {
                    text.append("[could not read ").append(file.getName()).append(": ").append(error).append("]\n");
                }
                skip = 0;
            }
            return text.toString();
        }
    }
}
