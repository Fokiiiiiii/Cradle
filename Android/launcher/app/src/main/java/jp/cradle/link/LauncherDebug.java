package jp.cradle.link;

import android.content.Context;
import android.content.SharedPreferences;
import java.net.URI;

final class LauncherDebug {
    static final int TAPS_REQUIRED = 7;
    static final long TAP_WINDOW_MS = 3_000L;
    static final String DEFAULT_ORIGIN = "http://127.0.0.1:8080";
    private static final String PREFS = "setup";
    private static final String KEY_ENABLED = "launcherDebugMode";
    private static final String KEY_ORIGIN = "launcherDebugPatchOrigin";
    private static final String KEY_VERBOSE = "launcherDebugVerbose";

    enum TapOutcome { NONE, REMAINING, ENABLED, DISABLED }

    static final class TapResult {
        final TapOutcome outcome;
        final int remaining;

        TapResult(TapOutcome outcome, int remaining) {
            this.outcome = outcome;
            this.remaining = remaining;
        }
    }

    static final class TapTracker {
        private int count;
        private long windowStartMs;

        TapResult tap(long nowMs, boolean currentlyEnabled) {
            if (count == 0 || nowMs - windowStartMs > TAP_WINDOW_MS) {
                count = 0;
                windowStartMs = nowMs;
            }
            count++;
            if (count >= TAPS_REQUIRED) {
                count = 0;
                windowStartMs = 0L;
                return new TapResult(currentlyEnabled ? TapOutcome.DISABLED : TapOutcome.ENABLED, 0);
            }
            int left = TAPS_REQUIRED - count;
            if (!currentlyEnabled && left <= 3) {
                return new TapResult(TapOutcome.REMAINING, left);
            }
            return new TapResult(TapOutcome.NONE, left);
        }

        void reset() {
            count = 0;
            windowStartMs = 0L;
        }
    }

    private LauncherDebug() { }

    static boolean isEnabled(Context context) {
        return prefs(context).getBoolean(KEY_ENABLED, false);
    }

    static void setEnabled(Context context, boolean enabled) {
        prefs(context).edit().putBoolean(KEY_ENABLED, enabled).apply();
    }

    static boolean toggle(Context context) {
        boolean next = !isEnabled(context);
        setEnabled(context, next);
        return next;
    }

    static String patchOrigin(Context context) {
        String raw = prefs(context).getString(KEY_ORIGIN, DEFAULT_ORIGIN);
        String normalized = normalizeOrigin(raw);
        return normalized == null ? DEFAULT_ORIGIN : normalized;
    }

    static boolean setPatchOrigin(Context context, String rawOrigin) {
        String normalized = normalizeOrigin(rawOrigin);
        if (normalized == null) return false;
        prefs(context).edit().putString(KEY_ORIGIN, normalized).apply();
        return true;
    }

    static void resetPatchOrigin(Context context) {
        prefs(context).edit().remove(KEY_ORIGIN).apply();
    }

    static boolean verboseLogging(Context context) {
        return prefs(context).getBoolean(KEY_VERBOSE, false);
    }

    static void setVerboseLogging(Context context, boolean enabled) {
        prefs(context).edit().putBoolean(KEY_VERBOSE, enabled).apply();
    }

    static String normalizeOrigin(String raw) {
        if (raw == null) return null;
        for (int i = 0; i < raw.length(); i++) {
            char ch = raw.charAt(i);
            if (ch < 0x20 || ch == 0x7f) return null;
        }
        String trimmed = raw.trim();
        while (trimmed.endsWith("/")) {
            trimmed = trimmed.substring(0, trimmed.length() - 1);
        }
        if (trimmed.isEmpty() || trimmed.length() > 2000) return null;
        for (int i = 0; i < trimmed.length(); i++) {
            if (Character.isWhitespace(trimmed.charAt(i))) return null;
        }
        try {
            URI uri = URI.create(trimmed);
            String scheme = uri.getScheme();
            if (!("http".equalsIgnoreCase(scheme) || "https".equalsIgnoreCase(scheme))) return null;
            if (uri.getHost() == null || uri.getHost().isEmpty()) return null;
            if (uri.getRawUserInfo() != null) return null;
            return trimmed;
        } catch (IllegalArgumentException invalid) {
            return null;
        }
    }

    private static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }
}
