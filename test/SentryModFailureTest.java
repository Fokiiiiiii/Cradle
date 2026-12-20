package jp.cradle.link;

import io.sentry.Sentry;
import io.sentry.SentryEvent;
import java.util.concurrent.atomic.AtomicReference;

public final class SentryModFailureTest {
    public static void main(String[] args) {
        AtomicReference<SentryEvent> captured = new AtomicReference<>();
        Sentry.init(options -> {
            options.setDsn("https://public@example.invalid/1");
            options.setEnableUncaughtExceptionHandler(false);
            options.setEnableShutdownHook(false);
            options.setBeforeSend((event, hint) -> { captured.set(event); return null; });
        });
        String raw = "Traceback (most recent call last):\n"
            + "  File \"/private/token-secret/modctl.py\", line 1113, in main\n"
            + "    discover(client)\nTypeError: 'ArgumentParser' object is not callable\n"
            + "token=do-not-send\nphase=Detecting client Lua bundle status=failed exit=1";
        SentryModFailure.capture(raw, 1, 0, false);
        SentryEvent event = captured.get();
        if (event == null || !"MOD_APPLY TypeError".equals(event.getMessage().getFormatted())) throw new AssertionError("message");
        if (!"Detecting client Lua bundle".equals(event.getTags().get("mod_phase"))) throw new AssertionError("phase");
        if (!"modctl.py:1113:main".equals(event.getExtras().get("python_frame"))) throw new AssertionError("frame");
        if (!"1".equals(event.getExtras().get("exit_code"))) throw new AssertionError("exit");
        if (event.getExtras().toString().contains("do-not-send") || event.getTags().toString().contains("token-secret")) throw new AssertionError("secret");
        captured.set(null);
        SentryModFailure.capture(null, 8, -1, true);
        event = captured.get();
        if (event == null || !"MOD_APPLY unknown".equals(event.getMessage().getFormatted())) throw new AssertionError("unknown");
        if (!"restore".equals(event.getTags().get("operation")) || event.getExtras().containsKey("python_frame")) throw new AssertionError("scope");
        Sentry.close();
    }
}
