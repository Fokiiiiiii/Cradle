package jp.cradle.link;

/**
 * What the uninstall screen shows as done or possible, from the launcher's records and the installed packages rather
 * than from taps in this screen, so a reopened screen or a restarted launcher shows the same thing.
 */
final class UninstallState {
    private UninstallState() { }

    /** What "Restore MODs" can do now. */
    enum Restore {
        /** The last MOD command restored the original client (or applied nothing). */
        DONE,
        /** The game is not installed, so there is nothing to restore. */
        NO_GAME,
        /** The launcher never changed this game's files. */
        NOTHING_APPLIED,
        /** The restore runs in the server's files, which were deleted. */
        NO_SERVER,
        /** The restore changes the game's files through Shizuku, which is not ready. */
        NEEDS_SHIZUKU,
        AVAILABLE
    }

    /**
     * @param appliedGate the saved gate state for the game ("mode|origin", {@link ModSelection#GATE_PENDING}, or null)
     * @param appliedMods the saved {@link ModSelection#modsState()}, or null when unknown (no record, or an older version)
     */
    static Restore restore(boolean gameInstalled, String appliedGate, String appliedMods, boolean serverInstalled,
                           boolean shizukuRunning) {
        if (!gameInstalled) return Restore.NO_GAME;
        if (!ModSelection.GATE_PENDING.equals(appliedGate)) {
            if (appliedGate == null && appliedMods == null) return Restore.NOTHING_APPLIED;
            // Only a record that names the MODs can say none are left: an older version saved the gate alone.
            if ("".equals(appliedMods) && (appliedGate == null || "off|".equals(appliedGate))) return Restore.DONE;
        }
        if (!serverInstalled) return Restore.NO_SERVER;
        return shizukuRunning ? Restore.AVAILABLE : Restore.NEEDS_SHIZUKU;
    }

    /**
     * Whether the server's data is gone: Termux answered at least once and its last answer (or the delete step) says
     * the runtime is not installed. Before Termux ever answered nothing is known, so the step stays offered.
     */
    static boolean serverDataGone(boolean termuxAnswered, boolean runtimeInstalled) {
        return termuxAnswered && !runtimeInstalled;
    }
}
