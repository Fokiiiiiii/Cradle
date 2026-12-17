package jp.cradle.link;

/**
 * The first-run wizard: from what is installed and granted, decide the single next action the primary button
 * offers. Free of Android types so the order is unit-testable.
 */
final class SetupFlow {
    enum Step {
        TERMUX_MISSING(true, R.string.step_termux_missing),
        TERMUX_PERMISSION(true, R.string.step_termux_permission),
        TERMUX_BOOTSTRAP(true, R.string.step_termux_bootstrap),
        TERMUX_CONFIRM(true, R.string.step_termux_confirm),
        RUNTIME(true, R.string.step_runtime),
        /** No game on the phone: the wizard's button downloads it. */
        NO_CLIENT(false, R.string.wiz_download_game),
        PLAY(true, R.string.step_play),
        CANCEL(true, R.string.step_cancel),
        BUSY(false, R.string.step_busy),
        /** Waiting on a short check (Termux's status, the server's release information): shown, and not tappable again. */
        CHECKING(false, R.string.step_checking);

        final boolean enabled;
        /** The button's label as a string resource, in the device's language. */
        final int labelRes;

        Step(boolean enabled, int labelRes) {
            this.enabled = enabled;
            this.labelRes = labelRes;
        }
    }

    static final class State {
        boolean termuxInstalled;
        boolean termuxPermission;
        /** Termux accepts commands from this app (allow-external-apps is on), proven by a command that worked. */
        boolean termuxReady;
        boolean bootstrapOpened;
        boolean runtimeInstalled;
        boolean clientInstalled;
        boolean busy;
        boolean playing;
        /** A tap started a check whose answer decides what comes next ("I pasted it" asked Termux, or the update info loads). */
        boolean checking;
    }

    /**
     * Termux refuses commands from other apps until allow-external-apps is set, and an app cannot set it for
     * Termux, so the user runs this one harmless line once. It also asks for Termux's storage permission, which
     * setup.sh needs for /sdcard/Download/InfiniteLoop (logs and Mod staging). It asks only when shared storage is not
     * readable yet: termux-setup-storage stops at a (y/n) question when ~/storage already exists, hence the yes. Everything after that is done by the launcher.
     */
    static final String BOOTSTRAP_COMMAND =
        "ls /sdcard/Download >/dev/null 2>&1 || yes | termux-setup-storage; mkdir -p ~/.termux && { grep -qx 'allow-external-apps=true' ~/.termux/termux.properties 2>/dev/null"
            + " || echo 'allow-external-apps=true' >> ~/.termux/termux.properties; }; termux-reload-settings";

    private SetupFlow() { }

    /** True until Termux, its permission, its command access and the server are all in place: the full-screen wizard. */
    static boolean setupPending(State state) {
        return !state.termuxInstalled || !state.termuxPermission || !state.termuxReady || !state.runtimeInstalled;
    }

    static Step next(State state) {
        Step step = decide(state);
        String inputs = "termux " + (state.termuxInstalled ? "installed" : "missing") + ", permission " + state.termuxPermission
            + ", ready " + state.termuxReady + ", bootstrap opened " + state.bootstrapOpened + ", server installed " + state.runtimeInstalled
            + ", client installed " + state.clientInstalled + ", busy " + state.busy + ", playing " + state.playing
            + ", checking " + state.checking;
        // The screen asks twice per refresh (with and without busy/playing); each kind is logged only when it changes.
        LogDetail.changed("state", "setup-step:" + (state.busy || state.playing), step + "|" + inputs, "setup step " + step + " (" + inputs + ")");
        return step;
    }

    private static Step decide(State state) {
        if (state.playing) return Step.CANCEL;
        if (state.busy) return Step.BUSY;
        if (state.checking) return Step.CHECKING;
        if (!state.termuxInstalled) return Step.TERMUX_MISSING;
        if (!state.termuxPermission) return Step.TERMUX_PERMISSION;
        if (!state.termuxReady) return state.bootstrapOpened ? Step.TERMUX_CONFIRM : Step.TERMUX_BOOTSTRAP;
        if (!state.runtimeInstalled) return Step.RUNTIME;
        if (!state.clientInstalled) return Step.NO_CLIENT;
        return Step.PLAY;
    }
}
