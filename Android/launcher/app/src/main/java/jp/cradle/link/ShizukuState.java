package jp.cradle.link;

/**
 * What the launcher knows about Shizuku. {@link #UNAUTHORIZED} is the status check's own answer (rish reached Shizuku,
 * which refused Termux); {@link #UNKNOWN} is no answer at all (Termux did not reply in time, the check failed or could
 * not be sent), whose cause can be Termux as well as Shizuku, so it never tells the user to allow Termux in Shizuku.
 */
enum ShizukuState {
    MISSING,
    CHECKING,
    RUNNING,
    STOPPED,
    UNAUTHORIZED,
    UNKNOWN;

    /** What the one button next to it does. */
    enum Next { INSTALL, WAIT, NONE, OPEN_SHIZUKU, CHECK_AGAIN }

    /**
     * @param running      the last answer: TRUE running, FALSE stopped, null no usable answer
     * @param unauthorized the last answer was "unknown": rish reached Shizuku without permission
     */
    static ShizukuState of(boolean installed, boolean checking, Boolean running, boolean unauthorized) {
        if (!installed) return MISSING;
        if (checking) return CHECKING;
        if (Boolean.TRUE.equals(running)) return RUNNING;
        if (Boolean.FALSE.equals(running)) return STOPPED;
        return unauthorized ? UNAUTHORIZED : UNKNOWN;
    }

    Next next() {
        switch (this) {
            case MISSING: return Next.INSTALL;
            case CHECKING: return Next.WAIT;
            case RUNNING: return Next.NONE;
            case STOPPED:
            case UNAUTHORIZED: return Next.OPEN_SHIZUKU;
            default: return Next.CHECK_AGAIN;
        }
    }
}
