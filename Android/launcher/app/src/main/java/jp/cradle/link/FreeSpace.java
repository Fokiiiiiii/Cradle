package jp.cradle.link;

import java.io.IOException;
import java.util.Locale;

/** The free-storage check made before a download writes its first byte. */
final class FreeSpace {
    /** Room kept free beyond the download, so the server's database and logs never meet a full disk. */
    static final long MARGIN = 64L << 20;

    private FreeSpace() { }

    /**
     * Fails when {@code needed} bytes and the margin do not fit in {@code usable}, so a full phone gets "free up space"
     * instead of a half-written file and a full disk under the running server. An unknown size or free space passes.
     */
    static void require(long needed, long usable) throws IOException {
        if (needed <= 0 || usable < 0 || needed + MARGIN <= usable) return;
        long missing = needed + MARGIN - usable;
        throw new IOException(String.format(Locale.ROOT, "%d MB more free storage is required", (missing + (1 << 20) - 1) >> 20));
    }
}
