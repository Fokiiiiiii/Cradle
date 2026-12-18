package jp.cradle.link;

final class ModSelection {
    final boolean gm;
    final boolean lua;
    final String gateMode;
    final String gateOrigin;

    ModSelection(boolean gm, boolean lua) {
        this(gm, lua, "off", "");
    }

    ModSelection(boolean gm, boolean lua, String gateMode, String gateOrigin) {
        this.gm = gm;
        this.lua = lua;
        this.gateMode = gateMode;
        this.gateOrigin = gateOrigin;
    }

    boolean restoring() { return !gm && !lua && gateMode.equals("off"); }

    String gateState() { return gateMode + "|" + gateOrigin; }

    /**
     * The GM and Lua MODs of this selection, saved beside the gate state once a MOD command succeeded: "gm", "lua",
     * "gm,lua", or "" for none. A missing record means unknown (applied by a version that did not save it).
     */
    String modsState() { return gm ? (lua ? "gm,lua" : "gm") : lua ? "lua" : ""; }

    static boolean hasMod(String modsState, String mod) {
        if (modsState == null || modsState.isEmpty()) return false;
        for (String part : modsState.split(",")) if (part.equals(mod)) return true;
        return false;
    }

    /** What is applied to the client, as far as the launcher's own records show; the switches alone prove nothing. */
    static final class Applied {
        final boolean gm;
        final boolean lua;
        /** The switches differ from what was applied, or the last MOD command did not finish. */
        final boolean notApplied;
        /**
         * The record says which MODs the game's files hold: saved with the MOD list, never saved (nothing was applied), or
         * replaced since by an update or reinstall. False for a record of an older version that saved only the gate.
         */
        final boolean known;

        Applied(boolean gm, boolean lua, boolean notApplied) {
            this(gm, lua, notApplied, true);
        }

        Applied(boolean gm, boolean lua, boolean notApplied, boolean known) {
            this.gm = gm;
            this.lua = lua;
            this.notApplied = notApplied;
            this.known = known;
        }
    }

    /**
     * The applied MODs against the switches.
     *
     * @param appliedGate  the saved gate state ("mode|origin", {@link #GATE_PENDING}, or null when none was saved)
     * @param appliedMods  the saved {@link #modsState()}, or null when unknown
     * @param buildChanged the game was installed again or updated since the record was saved (its files were replaced)
     */
    static Applied applied(String appliedGate, String appliedMods, boolean buildChanged, boolean gm, boolean lua,
                           boolean gate, boolean remote, String origin) {
        if (GATE_PENDING.equals(appliedGate)) return new Applied(false, false, true, false);
        String gateNow = buildChanged || appliedGate == null ? "off|" : appliedGate;
        String modsNow = buildChanged ? "" : appliedMods;
        boolean appliedGm = hasMod(modsNow, "gm");
        boolean appliedLua = hasMod(modsNow, "lua");
        boolean modsDiffer = modsNow == null ? gm || lua : appliedGm != gm || appliedLua != lua;
        return new Applied(appliedGm, appliedLua, modsDiffer || !gateMatches(gateNow, gate, remote, origin),
            buildChanged || modsNow != null || appliedGate == null);
    }

    /** Saved as the gate state while a MOD command runs; it stays only when that command failed or never answered. */
    static final String GATE_PENDING = "pending";

    /** Whether PLAY may open the game: the applied gate matches, something changed since, or the last MOD command did not finish. */
    enum Gate { READY, CHANGED, UNFINISHED }

    /**
     * The applied gate against what PLAY needs. An apply or restore that failed or never answered leaves the state pending:
     * the client files may be half changed, so the user applies or restores again, whatever the gate switch says now.
     */
    static Gate gate(String applied, boolean enabled, boolean remote, String origin, long savedVersion, long currentVersion,
                     long savedInstall, long currentInstall) {
        if (GATE_PENDING.equals(applied)) {
            LogDetail.changed("state", "gate-match", GATE_PENDING,
                "server gate unfinished: the last MOD apply or restore failed or never answered");
            return Gate.UNFINISHED;
        }
        return gateMatches(applied, enabled, remote, origin, savedVersion, currentVersion, savedInstall, currentInstall)
            ? Gate.READY : Gate.CHANGED;
    }

    static boolean gateMatches(String applied, boolean enabled, boolean remote, String origin) {
        String mode = enabled ? (remote ? "remote" : "local") : "off";
        String target = mode.equals("local") ? "http://127.0.0.1:8080" : mode.equals("remote") ? RuntimeState.origin(origin == null ? "" : origin) : "";
        return target != null && (mode + "|" + target).equals(applied);
    }

    static boolean gateMatches(String applied, boolean enabled, boolean remote, String origin, long savedVersion, long currentVersion, long savedInstall, long currentInstall) {
        boolean target = gateMatches(applied, enabled, remote, origin);
        boolean build = !enabled || savedVersion >= 0 && savedVersion == currentVersion && savedInstall >= 0 && savedInstall == currentInstall;
        String wanted = enabled ? (remote ? "remote " + RuntimeState.origin(origin == null ? "" : origin) : "local") : "off";
        String versions = ", client version code saved " + savedVersion + " / installed " + currentVersion + ", install time saved "
            + savedInstall + " / installed " + currentInstall;
        // The log names only the kind of server address; the raw inputs serve to notice a change.
        String shown = "applied " + describeGate(applied) + ", wanted "
            + (enabled ? (remote ? "remote " + LogDetail.address(RuntimeState.origin(origin == null ? "" : origin)) : "local") : "off") + versions;
        LogDetail.changed("state", "gate-match", target + "|" + build + "|" + applied + "|" + wanted + versions,
            "server gate " + (target && build ? "matches" : "does NOT match")
            + " (" + (target ? "" : "target differs; ") + (build ? "" : "client build changed since it was applied; ") + shown + ")");
        return target && build;
    }

    /** A saved gate state ("mode|origin") for the log: the mode and only the kind of its address. */
    private static String describeGate(String applied) {
        if (applied == null) return "null";
        int bar = applied.indexOf('|');
        if (bar < 0) return applied.isEmpty() ? "(none)" : "(" + applied.length() + " chars)";
        String address = applied.substring(bar + 1);
        return applied.substring(0, bar) + (address.isEmpty() ? "" : "|" + LogDetail.address(address));
    }

    /** bash arguments that write the game's logcat to Download/InfiniteLoop/client.log. */
    static String[] clientLogArguments(String setup, String packageName) {
        return new String[] {setup, "client-log", packageName};
    }

    static String[] clientLogArguments(String setup, String packageName, String captureId) {
        LogDetail.event("state", "client log capture requested for " + packageName + " (capture " + captureId + ")");
        return new String[] {setup, "client-log", packageName, captureId};
    }

    static boolean restartAfterRuntimeUpdate(boolean success) {
        return success;
    }

    String[] setupArguments(String setup, String packageName) {
        LogDetail.event("state", "MOD selection for " + packageName + ": GM " + gm + ", Lua " + lua + ", server gate " + gateMode
            + (gateOrigin.isEmpty() ? "" : " " + LogDetail.address(gateOrigin)) + (restoring() ? " (restoring the original client)" : ""));
        if (!gateMode.equals("off")) return new String[] {setup, "mod-apply", packageName, gm ? "1" : "0", lua ? "1" : "0", gateMode, gateOrigin};
        return new String[] {
            setup,
            "mod-apply",
            packageName,
            gm ? "1" : "0",
            lua ? "1" : "0"
        };
    }
}
