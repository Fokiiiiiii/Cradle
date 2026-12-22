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
    public void everyApplyAndRestoreLeavesTheGamesLoginAsShipped() {
        // Saved as the value older versions used for "no server connection MOD", so a downgrade reads it the same way.
        assertEquals("off|", new ModSelection(true, true).appliedState());
        assertEquals("off|", new ModSelection(false, false).appliedState());
        assertTrue(ModSelection.leftoverConnection("local|http://127.0.0.1:8080"));
        assertTrue(ModSelection.leftoverConnection("remote|https://example.com"));
        assertFalse(ModSelection.leftoverConnection("off|"));
        assertFalse(ModSelection.leftoverConnection(ModSelection.PENDING));
        assertFalse(ModSelection.leftoverConnection(null));
    }

    @Test
    public void playIsReadyWithoutAnyServerConnectionMod() {
        // Nothing applied, or MODs applied by this version: the relay serves the local or the custom server.
        for (String state : new String[] {null, "off|"}) {
            assertEquals(ModSelection.Play.READY, ModSelection.play(state, false, null, 491, 491, 1000, 1000));
            assertEquals(ModSelection.Play.READY, ModSelection.play(state, true, "https://example.com", 491, 491, 1000, 1000));
        }
        // A game updated since its MODs were applied plays too: the update only took the MODs away.
        assertEquals(ModSelection.Play.READY, ModSelection.play("off|", false, null, 491, 492, 1000, 1000));
    }

    @Test
    public void anUnfinishedModCommandStillStopsPlay() {
        assertEquals(ModSelection.Play.UNFINISHED, ModSelection.play(ModSelection.PENDING, false, null, -1, 491, -1, 1000));
        assertEquals(ModSelection.Play.UNFINISHED, ModSelection.play(ModSelection.PENDING, true, "https://example.com", 491, 491, 1000, 1000));
    }

    @Test
    public void anOlderServerConnectionModPlaysOnlyWhileItPointsAtTheServerPlayUses() {
        String local = "local|http://127.0.0.1:8080";
        String remote = "remote|https://example.com";
        // Same server as the relay serves: nothing differs, the game opens (Apply on the MOD screen cleans it up).
        assertEquals(ModSelection.Play.READY, ModSelection.play(local, false, null, 491, 491, 1000, 1000));
        assertEquals(ModSelection.Play.READY, ModSelection.play(remote, true, "https://example.com", 491, 491, 1000, 1000));
        // Another server: the game would sign in elsewhere, so it asks for the MODs to be applied again.
        assertEquals(ModSelection.Play.OTHER_SERVER, ModSelection.play(local, true, "https://example.com", 491, 491, 1000, 1000));
        assertEquals(ModSelection.Play.OTHER_SERVER, ModSelection.play(remote, false, null, 491, 491, 1000, 1000));
        assertEquals(ModSelection.Play.OTHER_SERVER, ModSelection.play(remote, true, "https://other.example", 491, 491, 1000, 1000));
        assertEquals(ModSelection.Play.OTHER_SERVER, ModSelection.play(remote, true, "https://user@example.com", 491, 491, 1000, 1000));
        // No build in the record: it cannot prove the game replaced its files.
        assertEquals(ModSelection.Play.OTHER_SERVER, ModSelection.play(remote, false, null, -1, 491, -1, 1000));
        // The game was updated or installed again since: its files, and the old connection with them, were replaced.
        assertEquals(ModSelection.Play.READY, ModSelection.play(remote, false, null, 491, 492, 1000, 1000));
        assertEquals(ModSelection.Play.READY, ModSelection.play(remote, false, null, 491, 491, 1000, 2000));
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
        ModSelection.Applied applied = ModSelection.applied("off|", "gm", false, true, false);
        assertTrue(applied.gm);
        assertFalse(applied.lua);
        assertFalse(applied.notApplied);
        ModSelection.Applied nothing = ModSelection.applied(null, null, false, false, false);
        assertFalse(nothing.gm || nothing.lua || nothing.notApplied);
    }

    @Test
    public void aSwitchThatWasNotAppliedIsNotShownAsActive() {
        // Lua switched on after GM was applied: GM is still the only thing applied, and the screen says it is not applied yet.
        ModSelection.Applied applied = ModSelection.applied("off|", "gm", false, true, true);
        assertTrue(applied.gm);
        assertFalse(applied.lua);
        assertTrue(applied.notApplied);
        // Switched on, never applied.
        assertTrue(ModSelection.applied(null, null, false, true, false).notApplied);
    }

    @Test
    public void anOlderServerConnectionModInTheFilesIsNotAppliedUntilApplyCleansItUp() {
        ModSelection.Applied leftover = ModSelection.applied("local|http://127.0.0.1:8080", "gm", false, true, false);
        assertTrue(leftover.gm);
        assertTrue(leftover.notApplied);
        assertTrue(ModSelection.applied("remote|https://example.com", "", false, false, false).notApplied);
        // Replaced by a game update or reinstall: nothing of it is left.
        assertFalse(ModSelection.applied("remote|https://example.com", "", true, false, false).notApplied);
    }

    @Test
    public void anUnfinishedOrOutdatedApplyIsNotApplied() {
        ModSelection.Applied pending = ModSelection.applied(ModSelection.PENDING, "gm,lua", false, true, true);
        assertFalse(pending.gm || pending.lua);
        assertTrue(pending.notApplied);
        // The game was installed again: its files were replaced, so nothing the launcher applied is left.
        ModSelection.Applied replaced = ModSelection.applied("off|", "gm", true, true, false);
        assertFalse(replaced.gm);
        assertTrue(replaced.notApplied);
        assertFalse(ModSelection.applied("off|", "gm", true, false, false).notApplied);
    }

    @Test
    public void aRecordWithoutModsIsUnknownNotNone() {
        // Saved by an older version: the state alone does not say which MODs went with it.
        assertTrue(ModSelection.applied("off|", null, false, true, false).notApplied);
        assertFalse(ModSelection.applied("off|", null, false, true, false).gm);
        assertFalse(ModSelection.applied("off|", null, false, false, false).notApplied);
        assertFalse(ModSelection.applied("off|", null, false, false, false).known);
    }
}
