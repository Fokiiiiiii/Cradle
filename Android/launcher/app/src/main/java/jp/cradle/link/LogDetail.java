package jp.cradle.link;

import java.net.URI;
import java.util.Collections;
import java.util.HashMap;
import java.util.IdentityHashMap;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.regex.Pattern;

/**
 * Small helpers that make {@link LauncherLog} lines detailed without leaking anything: addresses without their query,
 * exceptions with their cause chain and a few frames, sizes and rates, progress milestones and summaries of errors that
 * repeat. {@link #event} never throws, so a class that is also run in plain JVM tests (where Android's clock and process
 * calls are stubs that throw) can log freely.
 */
final class LogDetail {
    private static final int FRAMES = 8;
    private static final int CAUSES = 6;
    private static final int MESSAGE_LIMIT = 600;
    /** How long identical errors are only counted before the count is written. */
    static final long REPEAT_WINDOW_MS = 5 * 60_000L;
    private static final Pattern QUERY = Pattern.compile("(\\b[a-zA-Z][a-zA-Z0-9+.-]*://[^\\s?#\"'<>]*)[?#][^\\s\"'<>]*");
    private static final Map<String, String> lastValues = new HashMap<>();
    private static final Map<String, Repeat> repeats = new HashMap<>();

    private LogDetail() { }

    /** {@link LauncherLog#event}, but never fails: a log line must not break what it describes. */
    static void event(String tag, String message) {
        try {
            LauncherLog.event(tag, message);
        } catch (RuntimeException | LinkageError unavailable) {
            // Plain JVM tests have no Android clock; the launcher on a phone always does.
        }
    }

    /** Logs {@code message} only when the value under {@code key} differs from the last one logged for it. */
    static void changed(String tag, String key, String value, String message) {
        synchronized (lastValues) {
            if (lastValues.containsKey(key) && java.util.Objects.equals(lastValues.get(key), value)) return;
            lastValues.put(key, value);
        }
        event(tag, message);
    }

    /**
     * Logs an error that may happen again and again (a poll that keeps failing) once, then only counts identical ones:
     * the count is written when a different error comes, or with the next identical one after {@link #REPEAT_WINDOW_MS}.
     */
    static void repeated(String tag, String channel, String key, String message) {
        repeated(tag, channel, key, message, System.currentTimeMillis());
    }

    /** {@code channel} keeps unrelated errors of one tag (two files polled in turn) from interrupting each other's count. */
    static void repeated(String tag, String channel, String key, String message, long now) {
        String flushed = null;
        String line = null;
        synchronized (repeats) {
            Repeat state = repeats.get(tag + "|" + channel);
            if (state != null && state.key.equals(key)) {
                state.count++;
                if (now - state.since < REPEAT_WINDOW_MS) return;
                line = message + " (repeated " + state.count + " times in " + (now - state.since) / 1000 + " s)";
                state.count = 0;
                state.since = now;
            } else {
                if (state != null && state.count > 0) {
                    flushed = "previous error repeated " + state.count + " more times: " + state.message;
                }
                repeats.put(tag + "|" + channel, new Repeat(key, message, now));
                line = message;
            }
        }
        if (flushed != null) event(tag, flushed);
        event(tag, line);
    }

    /** Forgets a repeating error of {@code tag} and {@code channel} (it stopped), writing how often it was only counted. */
    static void recovered(String tag, String channel, String message) {
        Repeat state;
        synchronized (repeats) {
            state = repeats.remove(tag + "|" + channel);
        }
        if (state == null) return;
        event(tag, message + (state.count > 0 ? " (last error repeated " + state.count + " more times: " + state.message + ")" : ""));
    }

    private static final class Repeat {
        final String key;
        final String message;
        long since;
        int count;

        Repeat(String key, String message, long since) {
            this.key = key;
            this.message = message;
            this.since = since;
        }
    }

    /** One line: class and message of an exception and of each cause, with queries removed from any address. */
    static String brief(Throwable error) {
        if (error == null) return "null";
        StringBuilder text = new StringBuilder();
        Set<Throwable> seen = Collections.newSetFromMap(new IdentityHashMap<>());
        for (Throwable current = error; current != null && seen.add(current) && seen.size() <= CAUSES; current = current.getCause()) {
            if (text.length() > 0) text.append(" <- ");
            text.append(current.getClass().getName());
            String message = message(current);
            if (message != null) text.append(": ").append(message);
        }
        return text.toString();
    }

    /** The exception, each cause and each suppressed exception, with up to {@link #FRAMES} frames apiece. */
    static String throwable(Throwable error) {
        if (error == null) return "null";
        StringBuilder text = new StringBuilder();
        Set<Throwable> seen = Collections.newSetFromMap(new IdentityHashMap<>());
        append(text, error, "", seen);
        return text.toString();
    }

    private static void append(StringBuilder text, Throwable error, String prefix, Set<Throwable> seen) {
        Throwable current = error;
        String label = prefix;
        while (current != null && seen.add(current) && seen.size() <= CAUSES * 2) {
            if (text.length() > 0) text.append('\n');
            text.append(label).append(current.getClass().getName());
            String message = message(current);
            if (message != null) text.append(": ").append(message);
            StackTraceElement[] frames = current.getStackTrace();
            for (int index = 0; index < Math.min(FRAMES, frames.length); index++) text.append("\n  at ").append(frames[index]);
            if (frames.length > FRAMES) text.append("\n  ... ").append(frames.length - FRAMES).append(" more frames");
            for (Throwable suppressed : current.getSuppressed()) append(text, suppressed, "Suppressed: ", seen);
            current = current.getCause();
            label = "Caused by: ";
        }
    }

    private static String message(Throwable error) {
        String message = error.getMessage();
        if (message == null || message.isEmpty()) return null;
        if (error.getCause() != null && message.equals(error.getCause().toString())) return null;
        message = withoutQueries(message);
        return message.length() > MESSAGE_LIMIT ? message.substring(0, MESSAGE_LIMIT) + "...(" + message.length() + " chars)" : message;
    }

    /** {@code text} with the query and fragment of every address in it replaced by a marker. */
    static String withoutQueries(String text) {
        return text == null ? null : QUERY.matcher(text).replaceAll("$1?[query omitted]");
    }

    /** scheme://host[:port]/path of an address: no user, query or fragment. */
    static String url(String address) {
        if (address == null) return "null";
        try {
            URI uri = new URI(address);
            if (uri.getScheme() == null || uri.getHost() == null) return "(unparsed address, " + address.length() + " chars)";
            String path = uri.getRawPath() == null ? "" : uri.getRawPath();
            return uri.getScheme() + "://" + uri.getHost() + (uri.getPort() < 0 ? "" : ":" + uri.getPort()) + path;
        } catch (java.net.URISyntaxException | RuntimeException invalid) {
            return "(invalid address, " + address.length() + " chars)";
        }
    }

    /** "1234567 B (1.2 MB)"; "unknown" for a negative size. */
    static String bytes(long count) {
        if (count < 0) return "unknown";
        if (count < 1024) return count + " B";
        if (count < 1 << 20) return String.format(Locale.ROOT, "%d B (%.1f KB)", count, count / 1024.0);
        if (count < 1L << 30) return String.format(Locale.ROOT, "%d B (%.1f MB)", count, count / 1048576.0);
        return String.format(Locale.ROOT, "%d B (%.2f GB)", count, count / 1073741824.0);
    }

    /** Throughput of {@code count} bytes in {@code millis}: "3.2 MB/s". */
    static String rate(long count, long millis) {
        if (count <= 0) return "0 B/s";
        if (millis <= 0) return "instant";
        double perSecond = count * 1000.0 / millis;
        if (perSecond >= 1 << 20) return String.format(Locale.ROOT, "%.2f MB/s", perSecond / 1048576.0);
        if (perSecond >= 1024) return String.format(Locale.ROOT, "%.1f KB/s", perSecond / 1024.0);
        return String.format(Locale.ROOT, "%.0f B/s", perSecond);
    }

    /** The first 12 characters of a hash, enough to tell two apart in a log. */
    static String prefix(String hash) {
        if (hash == null) return "null";
        return hash.length() <= 12 ? hash : hash.substring(0, 12) + "...";
    }

    /** Monotonic milliseconds, for durations. */
    static long now() {
        return System.nanoTime() / 1_000_000L;
    }

    /** Whether a long operation's progress is worth a line: each new 10%, or every 5 seconds when the size is unknown. */
    static final class Milestones {
        static final long UNKNOWN_SIZE_INTERVAL_MS = 5_000;
        private int decile = -1;
        private long lastAt = Long.MIN_VALUE;

        synchronized boolean due(long done, long total, long nowMillis) {
            if (total > 0) {
                int current = (int) Math.min(10, Math.max(0, done * 10 / total));
                if (current <= decile) return false;
                decile = current;
                return true;
            }
            if (lastAt != Long.MIN_VALUE && nowMillis - lastAt < UNKNOWN_SIZE_INTERVAL_MS) return false;
            lastAt = nowMillis;
            return true;
        }
    }

    /** "45%" of a known size, or "?" when it is unknown. */
    static String percent(long done, long total) {
        return total > 0 ? Math.min(100, done * 100 / total) + "%" : "?";
    }
}
