package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public class ModFlowTest {
    private static final String DETECT = "\nphase=Detecting client Lua bundle status=failed exit=1 line=1713 command=return 1";
    private static final String STAGE = "\nphase=Staging original Lua bundle status=failed exit=1 line=1757 command=python3";
    private static final String BUILD = "\nphase=Building selected MODs status=failed exit=1 line=1765 command=proot-distro";
    private static final String INSTALL = "\nphase=Installing selected MODs status=failed exit=1 line=1790 command=python3";

    @Test
    public void aModCommandWaitsForEveryJobThatChangesTheSameFiles() {
        assertEquals(ModFlow.Wait.NONE, ModFlow.waitFor(false, false, false, false, false, false));
        assertEquals(ModFlow.Wait.MOD, ModFlow.waitFor(true, true, true, true, true, true));
        assertEquals(ModFlow.Wait.SERVER_UPDATE, ModFlow.waitFor(false, true, true, true, true, true));
        assertEquals(ModFlow.Wait.UNINSTALL, ModFlow.waitFor(false, false, true, true, true, true));
        assertEquals(ModFlow.Wait.GAME_FILES, ModFlow.waitFor(false, false, false, true, true, true));
        assertEquals(ModFlow.Wait.GAME_INSTALL, ModFlow.waitFor(false, false, false, false, true, true));
        assertEquals(ModFlow.Wait.OTHER, ModFlow.waitFor(false, false, false, false, false, true));
    }

    @Test
    public void everyWaitButTheModsOwnSaysWhatItWaitsFor() {
        // The running MOD command shows its own progress on the button; nothing waits when nothing runs.
        assertEquals(0, ModFlow.waitMessage(ModFlow.Wait.NONE));
        assertEquals(0, ModFlow.waitMessage(ModFlow.Wait.MOD));
        assertEquals(R.string.mod_wait_server_update, ModFlow.waitMessage(ModFlow.Wait.SERVER_UPDATE));
        assertEquals(R.string.mod_wait_uninstall, ModFlow.waitMessage(ModFlow.Wait.UNINSTALL));
        assertEquals(R.string.mod_wait_game_files, ModFlow.waitMessage(ModFlow.Wait.GAME_FILES));
        assertEquals(R.string.mod_wait_game_install, ModFlow.waitMessage(ModFlow.Wait.GAME_INSTALL));
        assertEquals(R.string.mod_wait_other, ModFlow.waitMessage(ModFlow.Wait.OTHER));
    }

    @Test
    public void aFailureBeforeAnyChangeKeepsWhatWasAppliedBefore() {
        // Locks held by another job: setup.sh stops before its first step.
        assertEquals(true, ModFlow.failedBeforeChange("Another MOD operation is active.\nphase= status=failed exit=1 line=1581 command=die", false));
        assertEquals(true, ModFlow.failedBeforeChange("Another operation is using the runtime files.\nphase= status=failed", true));
        // rish never reached Shizuku: modctl prints "unavailable" for that alone.
        String stopped = "{\"ok\": false, \"unavailable\": true, \"error\": \"Shizuku is not running; open Shizuku and start it\"}";
        assertEquals(true, ModFlow.failedBeforeChange(stopped + DETECT, true));
        assertEquals(true, ModFlow.failedBeforeChange(stopped + INSTALL, false));
        // The game still runs, its data is incomplete, or there is no server to build with.
        assertEquals(true, ModFlow.failedBeforeChange("{\"ok\": false, \"error\": \"Close PGR before changing MODs.\"}" + DETECT, true));
        assertEquals(true, ModFlow.failedBeforeChange("DETECTOR_ERROR: game resource index is missing" + DETECT, true));
        assertEquals(true, ModFlow.failedBeforeChange("Run install first." + DETECT, true));
        // Termux in another Android user (work profile, second space, dual app): refused before the game is stopped.
        assertEquals(true, ModFlow.failedBeforeChange("MODs can only be changed when Termux runs in the phone's main user "
            + "(not a work profile, second space or dual app).\nphase=initializing status=failed exit=1 line=1808 command=die", false));
        assertEquals(true, ModFlow.failedBeforeChange("Start the server once before applying MODs." + BUILD, false));
        assertEquals(true, ModFlow.failedBeforeChange("Invalid gate address" + DETECT, false));
    }

    @Test
    public void onlyStepsThatNeverTouchTheGameCountAsUntouched() {
        // Staging and building only read the game; installing writes it.
        assertEquals(true, ModFlow.failedBeforeChange("rish exit 1" + STAGE, false));
        assertEquals(true, ModFlow.failedBeforeChange("Traceback\nKeyError: 'x'" + BUILD, false));
        assertEquals(false, ModFlow.failedBeforeChange("rish exit 1" + INSTALL, false));
        // An apply only stops the game and finds its files while detecting; a restore removes the MODs in that step.
        assertEquals(true, ModFlow.failedBeforeChange("rish exit 1" + DETECT, false));
        assertEquals(false, ModFlow.failedBeforeChange("rish exit 1" + DETECT, true));
        // No output, or output that names no step: the files may be half changed.
        assertEquals(false, ModFlow.failedBeforeChange("exit 1", false));
        assertEquals(false, ModFlow.failedBeforeChange("", false));
        assertEquals(false, ModFlow.failedBeforeChange(null, false));
        // Shizuku that stopped answering in the middle of a command is not "never reached".
        assertEquals(false, ModFlow.failedBeforeChange("rish timed out after 300s; stdout: ''" + INSTALL, false));
    }

    @Test
    public void aPendingStateOfAnEarlierInstallNoLongerApplies() {
        // Installed again since (a new first-install time): the game's files are its original ones.
        assertNull(ModFlow.effectiveGate(ModSelection.GATE_PENDING, 1000, 2000));
        // The same install, or a pending state saved by a version that did not record the install: still pending.
        assertEquals(ModSelection.GATE_PENDING, ModFlow.effectiveGate(ModSelection.GATE_PENDING, 1000, 1000));
        assertEquals(ModSelection.GATE_PENDING, ModFlow.effectiveGate(ModSelection.GATE_PENDING, -1, 2000));
        // Only a pending state is judged this way: an applied one is checked against the build by ModSelection.gate.
        assertEquals("local|http://127.0.0.1:8080", ModFlow.effectiveGate("local|http://127.0.0.1:8080", 1000, 2000));
        assertNull(ModFlow.effectiveGate(null, 1000, 2000));
    }

    @Test
    public void aReinstalledGameAfterAFailedChangePlaysOrAsksForTheGateAgain() {
        String effective = ModFlow.effectiveGate(ModSelection.GATE_PENDING, 1000, 2000);
        String applied = effective == null ? "off|" : effective;
        // Gate switch off: the original game opens.
        assertEquals(ModSelection.Gate.READY, ModSelection.gate(applied, false, false, "", -1, 50, -1, 2000));
        // Gate switch on: it has to be applied to the new install first.
        assertEquals(ModSelection.Gate.CHANGED, ModSelection.gate(applied, true, false, "", -1, 50, -1, 2000));
        // Not reinstalled: the half-done change still asks for an apply or a restore.
        assertEquals(ModSelection.Gate.UNFINISHED, ModSelection.gate(ModFlow.effectiveGate(ModSelection.GATE_PENDING, 2000, 2000),
            false, false, "", -1, 50, -1, 2000));
    }

    @Test
    public void aSuccessIsRecordedOnlyForTheBuildItWasMadeFor() {
        assertEquals(ModFlow.Result.RECORD, ModFlow.result("pkg", true, 50, 50, 1000, 1000));
        // Updated, or uninstalled and installed again, while the command ran.
        assertEquals(ModFlow.Result.GAME_CHANGED, ModFlow.result("pkg", true, 50, 51, 1000, 1000));
        assertEquals(ModFlow.Result.GAME_CHANGED, ModFlow.result("pkg", true, 50, 50, 1000, 3000));
        assertEquals(ModFlow.Result.GAME_REMOVED, ModFlow.result("pkg", false, 50, -1, 1000, -1));
        assertEquals(ModFlow.Result.UNKNOWN, ModFlow.result(null, true, 50, 50, 1000, 1000));
    }

    @Test
    public void aFixThatMustComeFirstIsTheModScreensOneButton() {
        for (ErrorHints.Fix fix : new ErrorHints.Fix[] {ErrorHints.Fix.OPEN_SHIZUKU, ErrorHints.Fix.STORAGE, ErrorHints.Fix.UPDATE_SERVER,
                ErrorHints.Fix.SETUP, ErrorHints.Fix.ALLOW_TERMUX, ErrorHints.Fix.OPEN_TERMUX, ErrorHints.Fix.UPGRADE_TERMUX,
                ErrorHints.Fix.SERVER_ADDRESS, ErrorHints.Fix.GET_GAME, ErrorHints.Fix.START_SERVER}) {
            assertEquals(fix.name(), true, ModFlow.fixLeads(fix));
        }
        // "Try again" stays the button; Export Logs stays beside it, and "Open MODs" is this screen.
        for (ErrorHints.Fix fix : new ErrorHints.Fix[] {ErrorHints.Fix.NONE, ErrorHints.Fix.EXPORT_LOGS, ErrorHints.Fix.MODS}) {
            assertEquals(fix.name(), false, ModFlow.fixLeads(fix));
        }
        assertEquals(false, ModFlow.fixLeads(null));
    }

    @Test
    public void everyModFailureEndsWithExactlyOneButtonOnTheModScreen() {
        // The fix that leads replaces "Try again"; one that does not leads to "Try again" alone, or beside Export Logs.
        String[] failures = {
            "{\"ok\": false, \"unavailable\": true, \"error\": \"Shizuku is not running; open Shizuku and start it\"}",
            "Termux is not allowed in Shizuku", "No space left on device", "Server runtime is incomplete.",
            "Start the server once before applying MODs.", "Invalid gate address", "Run install first.",
            "CANNOT LINK EXECUTABLE \"python3\"", "Close PGR before changing MODs.", "Another MOD operation is active.",
            "game resource index is missing"};
        for (String detail : failures) {
            ErrorHints.Fix fix = ErrorHints.fixFor("MOD_APPLY", detail);
            assertEquals(detail, fix != ErrorHints.Fix.NONE, ModFlow.fixLeads(fix));
        }
        assertEquals(ErrorHints.Fix.EXPORT_LOGS, ErrorHints.fixFor("MOD_APPLY", "rish exit 1" + INSTALL));
    }

    @Test
    public void aFailureThatReachedNoShizukuShowsTheShizukuStep() {
        assertEquals(ModFlow.Shizuku.STOPPED, ModFlow.shizukuAfterFailure(
            "{\"ok\": false, \"unavailable\": true, \"error\": \"Shizuku is not running; open Shizuku and start it\"}" + DETECT));
        assertEquals(ModFlow.Shizuku.UNAUTHORIZED, ModFlow.shizukuAfterFailure(
            "{\"ok\": false, \"unavailable\": true, \"error\": \"Termux is not allowed in Shizuku; authorize Termux in the Shizuku app\"}"));
        assertEquals(ModFlow.Shizuku.UNCHANGED, ModFlow.shizukuAfterFailure("Close PGR before changing MODs."));
        assertEquals(ModFlow.Shizuku.UNCHANGED, ModFlow.shizukuAfterFailure(null));
    }

    @Test
    public void applyWithEverySwitchOffAndNothingAppliedWaitsForASwitch() {
        // Fresh game, no record: Apply would only "restore" an original game and say "Applied".
        assertTrue(ModFlow.nothingToApply(false, false, false, ModSelection.applied(null, null, false, false, false, false, false, "")));
        // Recorded as none applied, or the game was updated since (its files are original again).
        assertTrue(ModFlow.nothingToApply(false, false, false, ModSelection.applied("off|", "", false, false, false, false, false, "")));
        assertTrue(ModFlow.nothingToApply(false, false, false, ModSelection.applied("off|", "gm", true, false, false, false, false, "")));
        // A switch is on: there is something to apply.
        assertFalse(ModFlow.nothingToApply(true, false, false, ModSelection.applied(null, null, false, true, false, false, false, "")));
        assertFalse(ModFlow.nothingToApply(false, false, true, ModSelection.applied(null, null, false, false, false, true, false, "")));
        // Every switch off over applied MODs or an applied gate: Apply restores the original game, which is wanted.
        assertFalse(ModFlow.nothingToApply(false, false, false, ModSelection.applied("off|", "gm", false, false, false, false, false, "")));
        assertFalse(ModFlow.nothingToApply(false, false, false,
            ModSelection.applied("local|http://127.0.0.1:8080", "", false, false, false, false, false, "")));
        // An unfinished change, or a record that does not say which MODs were applied: a restore may be needed.
        assertFalse(ModFlow.nothingToApply(false, false, false,
            ModSelection.applied(ModSelection.GATE_PENDING, "", false, false, false, false, false, "")));
        assertFalse(ModFlow.nothingToApply(false, false, false, ModSelection.applied("off|", null, false, false, false, false, false, "")));
        assertFalse(ModFlow.nothingToApply(false, false, false, null));
    }
}
