package jp.cradle.link;

import io.sentry.Sentry;
import io.sentry.SentryLevel;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class SentryModFailure {
    private static final Pattern EXCEPTION = Pattern.compile("(?m)^(TypeError|ValueError|RuntimeError|PermissionError|FileNotFoundError|ModuleNotFoundError|ImportError|OSError):");
    private static final Pattern FRAME = Pattern.compile("(?m)^\\s*File [\"'][^\r\n\"']*[/\\\\]modctl\\.py[\"'], line ([0-9]{1,6}), in ([A-Za-z_][A-Za-z0-9_]{0,63})\\s*$");
    private static final String[] PHASES = {"Detecting client Lua bundle", "Staging original Lua bundle", "Building selected MODs", "Installing selected MODs"};

    private SentryModFailure() { }

    static String exceptionType(String detail) {
        Matcher match = EXCEPTION.matcher(detail == null ? "" : detail);
        return match.find() ? match.group(1) : "unknown";
    }

    static String phase(String detail) {
        String input = detail == null ? "" : detail;
        for (String phase : PHASES) if (input.contains("phase=" + phase + " status=failed")) return phase;
        return "unknown";
    }

    static String frame(String detail) {
        Matcher match = FRAME.matcher(detail == null ? "" : detail);
        String frame = "";
        while (match.find()) frame = "modctl.py:" + match.group(1) + ":" + match.group(2);
        return frame;
    }

    static void capture(String detail, int exitCode, int errorCode, boolean restoring) {
        try {
            String tail = detail == null ? "" : detail.length() > 16384 ? detail.substring(detail.length() - 16384) : detail;
            String kind = exceptionType(tail);
            String phase = phase(tail);
            String frame = frame(tail);
            Sentry.captureMessage("MOD_APPLY " + kind, SentryLevel.ERROR, scope -> {
                scope.setTag("operation", restoring ? "restore" : "apply");
                scope.setTag("mod_phase", phase);
                scope.setExtra("exit_code", Integer.toString(exitCode));
                scope.setExtra("termux_error", Integer.toString(errorCode));
                if (!frame.isEmpty()) scope.setExtra("python_frame", frame);
            });
        } catch (RuntimeException | LinkageError ignored) { }
    }
}
