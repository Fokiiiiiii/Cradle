package jp.cradle.link;

/**
 * Whether the game's relay still answers while the game is in front and the launcher is not. One missed check is not
 * enough (the relay is restarted within seconds when it fails); {@link #MISSES} in a row are, and the first answer after
 * that clears it again.
 */
final class RelayWatch {
    static final long INTERVAL_MS = 10_000;
    static final int MISSES = 3;

    enum Change { NONE, DOWN, UP }

    private int misses;
    private boolean down;

    /** Missed checks in a row so far (for the log). */
    int misses() { return misses; }

    boolean down() { return down; }

    Change onCheck(boolean answered) {
        if (answered) {
            misses = 0;
            if (!down) return Change.NONE;
            down = false;
            return Change.UP;
        }
        if (down || ++misses < MISSES) return Change.NONE;
        down = true;
        return Change.DOWN;
    }
}
