package jp.cradle.link;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public final class ModSelectionTest {
    private static final String SETUP = "/home/infinite-loop/setup.sh";
    private static final String PACKAGE = "com.herogame.gplay.punishing.grayraven.jp";

    @Test
    public void clientLogRunsSetupWithTheGamePackage() {
        assertArrayEquals(new String[] {SETUP, "client-log", PACKAGE}, ModSelection.clientLogArguments(SETUP, PACKAGE));
        assertArrayEquals(new String[] {SETUP, "client-log", PACKAGE, "0123456789abcdef0123456789abcdef"},
            ModSelection.clientLogArguments(SETUP, PACKAGE, "0123456789abcdef0123456789abcdef"));
    }

    @Test
    public void successfulRuntimeUpdateRestartsTheSingleServerStack() {
        assertTrue(ModSelection.restartAfterRuntimeUpdate(true));
        assertFalse(ModSelection.restartAfterRuntimeUpdate(false));
    }

    @Test
    public void bothOffRestoresOriginalBundle() {
        assertArrayEquals(
            new String[] {SETUP, "mod-apply", PACKAGE, "0", "0"},
            new ModSelection(false, false).setupArguments(SETUP, PACKAGE));
    }

    @Test
    public void enabledModesKeepIndependentFlags() {
        assertArrayEquals(
            new String[] {SETUP, "mod-apply", PACKAGE, "1", "0"},
            new ModSelection(true, false).setupArguments(SETUP, PACKAGE));
        assertArrayEquals(
            new String[] {SETUP, "mod-apply", PACKAGE, "0", "1"},
            new ModSelection(false, true).setupArguments(SETUP, PACKAGE));
        assertArrayEquals(
            new String[] {SETUP, "mod-apply", PACKAGE, "1", "1"},
            new ModSelection(true, true).setupArguments(SETUP, PACKAGE));
    }

    @Test
    public void gateCanBeAppliedWithoutOtherMods() {
        ModSelection local = new ModSelection(false, false, "local", "http://127.0.0.1:8080");
        assertFalse(local.restoring());
        assertArrayEquals(new String[] {SETUP, "mod-apply", PACKAGE, "0", "0", "local", "http://127.0.0.1:8080"}, local.setupArguments(SETUP, PACKAGE));
        assertTrue(new ModSelection(false, false).restoring());
        ModSelection remote = new ModSelection(false, true, "remote", "https://example.com:443");
        assertArrayEquals(new String[] {SETUP, "mod-apply", PACKAGE, "0", "1", "remote", "https://example.com:443"}, remote.setupArguments(SETUP, PACKAGE));
    }

    @Test
    public void launchRequiresTheAppliedModeAndOrigin() {
        assertTrue(ModSelection.gateMatches("off|", false, false, null));
        assertTrue(ModSelection.gateMatches("local|http://127.0.0.1:8080", true, false, null));
        assertTrue(ModSelection.gateMatches("remote|https://example.com", true, true, "https://example.com"));
        assertFalse(ModSelection.gateMatches("pending", false, false, null));
        assertFalse(ModSelection.gateMatches("local|http://127.0.0.1:8080", false, false, null));
        assertFalse(ModSelection.gateMatches("remote|https://example.com", true, true, "https://other.example"));
        assertFalse(ModSelection.gateMatches("remote|https://example.com", true, true, "https://user@example.com"));
    }

    @Test
    public void launchRequiresTheInstalledVersionAndInstallInstance() {
        String applied = "local|http://127.0.0.1:8080";
        assertTrue(ModSelection.gateMatches(applied, true, false, null, 491, 491, 1000, 1000));
        assertFalse(ModSelection.gateMatches(applied, true, false, null, 491, 492, 1000, 1000));
        assertFalse(ModSelection.gateMatches(applied, true, false, null, 491, 491, 1000, 2000));
        assertFalse(ModSelection.gateMatches(applied, true, false, null, -1, 491, -1, 1000));
        assertFalse(ModSelection.gateMatches("pending", true, false, null, 491, 491, 1000, 1000));
        assertTrue(ModSelection.gateMatches("off|", false, false, null, -1, 492, -1, 2000));
    }

    @Test
    public void anUnfinishedModCommandIsToldApartFromAChangedGame() {
        String applied = "local|http://127.0.0.1:8080";
        assertEquals(ModSelection.Gate.READY, ModSelection.gate(applied, true, false, null, 491, 491, 1000, 1000));
        assertEquals(ModSelection.Gate.READY, ModSelection.gate("off|", false, false, null, -1, 491, -1, 1000));
        assertEquals(ModSelection.Gate.CHANGED, ModSelection.gate(applied, true, false, null, 491, 492, 1000, 1000));
        assertEquals(ModSelection.Gate.CHANGED, ModSelection.gate(applied, false, false, null, 491, 491, 1000, 1000));
        // A failed or unanswered apply leaves "pending": with the gate switch off too, it is not "the game changed".
        assertEquals(ModSelection.Gate.UNFINISHED, ModSelection.gate(ModSelection.GATE_PENDING, false, false, null, -1, 491, -1, 1000));
        assertEquals(ModSelection.Gate.UNFINISHED, ModSelection.gate(ModSelection.GATE_PENDING, true, true, "https://example.com", 491, 491, 1000, 1000));
    }

    @Test
    public void appliedModsAreSavedAsAStableRecord() {
        assertEquals("", new ModSelection(false, false).modsState());
        assertEquals("gm", new ModSelection(true, false).modsState());
        assertEquals("lua", new ModSelection(false, true).modsState());
        assertEquals("gm,lua", new ModSelection(true, true).modsState());
        assertTrue(ModSelection.hasMod("gm,lua", "lua"));
        assertFalse(ModSelection.hasMod("gm", "lua"));
        assertFalse(ModSelection.hasMod(null, "gm"));
    }

    @Test
    public void theSummaryNamesOnlyWhatWasApplied() {
        ModSelection.Applied applied = ModSelection.applied("off|", "gm", false, true, false, false, false, "");
        assertTrue(applied.gm);
        assertFalse(applied.lua);
        assertFalse(applied.notApplied);
        ModSelection.Applied nothing = ModSelection.applied(null, null, false, false, false, false, false, "");
        assertFalse(nothing.gm || nothing.lua || nothing.notApplied);
    }

    @Test
    public void aSwitchThatWasNotAppliedIsNotShownAsActive() {
        // Lua switched on after GM was applied: GM is still the only thing applied, and the screen says it is not applied yet.
        ModSelection.Applied applied = ModSelection.applied("off|", "gm", false, true, true, false, false, "");
        assertTrue(applied.gm);
        assertFalse(applied.lua);
        assertTrue(applied.notApplied);
        // Switched on, never applied.
        assertTrue(ModSelection.applied(null, null, false, true, false, false, false, "").notApplied);
        // The gate switch counts too.
        assertTrue(ModSelection.applied("off|", "", false, false, false, true, false, "").notApplied);
        assertFalse(ModSelection.applied("local|http://127.0.0.1:8080", "", false, false, false, true, false, "").notApplied);
    }

    @Test
    public void anUnfinishedOrOutdatedApplyIsNotApplied() {
        ModSelection.Applied pending = ModSelection.applied(ModSelection.GATE_PENDING, "gm,lua", false, true, true, false, false, "");
        assertFalse(pending.gm || pending.lua);
        assertTrue(pending.notApplied);
        // The game was installed again: its files were replaced, so nothing the launcher applied is left.
        ModSelection.Applied replaced = ModSelection.applied("off|", "gm", true, true, false, false, false, "");
        assertFalse(replaced.gm);
        assertTrue(replaced.notApplied);
        assertFalse(ModSelection.applied("off|", "gm", true, false, false, false, false, "").notApplied);
    }

    @Test
    public void aRecordWithoutModsIsUnknownNotNone() {
        // Saved by an older version: the gate alone does not say which MODs went with it.
        assertTrue(ModSelection.applied("off|", null, false, true, false, false, false, "").notApplied);
        assertFalse(ModSelection.applied("off|", null, false, true, false, false, false, "").gm);
        assertFalse(ModSelection.applied("off|", null, false, false, false, false, false, "").notApplied);
    }
}
