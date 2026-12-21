package jp.cradle.link;

import android.content.Intent;

/**
 * The app icon's long-press shortcuts (res/xml/shortcuts.xml): open the database tool, or export the logs. Only the two
 * known names are accepted; an intent from elsewhere with any other value does nothing.
 */
final class LauncherShortcuts {
    static final String EXTRA = "jp.cradle.link.SHORTCUT";
    static final String DB_TOOL = "dbtool";
    static final String LOGS = "logs";
    /** The database shortcut waits up to WAIT_TRIES × WAIT_STEP_MS for the server check after a cold start. */
    static final int WAIT_TRIES = 8;
    static final long WAIT_STEP_MS = 1_000;

    private LauncherShortcuts() { }

    /** The shortcut a launch intent asks for, or null. */
    static String from(Intent intent) {
        if (intent == null) return null;
        try {
            return kind(intent.getStringExtra(EXTRA));
        } catch (RuntimeException unreadable) {
            return null;
        }
    }

    /** As {@link #from}, and removes the extra so a restored or re-delivered intent does not run it again. */
    static String take(Intent intent) {
        String kind = from(intent);
        if (kind != null) {
            try {
                intent.removeExtra(EXTRA);
            } catch (RuntimeException ignored) {
                // The shortcut still runs once; this launch only.
            }
        }
        return kind;
    }

    static String kind(String value) {
        return DB_TOOL.equals(value) || LOGS.equals(value) ? value : null;
    }
}
