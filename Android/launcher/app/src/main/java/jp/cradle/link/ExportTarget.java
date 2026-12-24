package jp.cradle.link;

import java.io.FileNotFoundException;
import java.io.IOException;
import java.io.OutputStream;

/**
 * The file a player picked to save data into. The picker may hand back a file that already exists (the system asks
 * "overwrite?"): its old bytes must not survive past the new end.
 */
final class ExportTarget {
    /** Opens a content address for writing in the given mode. */
    interface Opener {
        OutputStream open(String mode) throws IOException;
    }

    /** Write from the start and cut off the rest; plain "w" does not truncate on Android 10 and later. */
    static final String TRUNCATE = "wt";
    /** For a provider that refuses "wt" (some cloud providers only know "w"). */
    static final String PLAIN = "w";

    private ExportTarget() {
    }

    /** The stream, or null when the provider gave none. Falls back to {@link #PLAIN} only when "wt" is refused as a mode. */
    static OutputStream open(Opener opener) throws IOException {
        try {
            return opener.open(TRUNCATE);
        } catch (IllegalArgumentException | UnsupportedOperationException | FileNotFoundException refused) {
            LogDetail.event("dbtool", "export file refused mode wt (" + LogDetail.brief(refused) + "); opening it with w");
            return opener.open(PLAIN);
        }
    }
}
