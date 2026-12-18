package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public final class ModViewTest {
    private static final ModSelection.Applied MATCHES = new ModSelection.Applied(true, false, false);
    private static final ModSelection.Applied DIFFERS = new ModSelection.Applied(false, false, true);
    private static final ModSelection.Applied NOTHING = new ModSelection.Applied(false, false, false);

    @Test
    public void aRunningCommandIsTheStatusWhateverElseIsShown() {
        ModView applying = ModView.of(true, false, ModView.Need.SHIZUKU, true, true, true, true, DIFFERS);
        assertEquals(ModView.Status.APPLYING, applying.status);
        assertEquals(StatusTone.WORKING, applying.tone);
        assertEquals(ModView.Status.RESTORING, ModView.of(true, true, ModView.Need.NONE, false, false, false, false, NOTHING).status);
    }

    @Test
    public void anErrorComesBeforeTheMissingStep() {
        ModView view = ModView.of(false, false, ModView.Need.SHIZUKU, true, true, false, false, MATCHES);
        assertEquals(ModView.Status.PROBLEM, view.status);
        assertEquals(StatusTone.BAD, view.tone);
    }

    @Test
    public void aMissingStepIsNeverReportedAsApplied() {
        assertEquals(ModView.Status.NEEDS_TERMUX, ModView.of(false, false, ModView.Need.TERMUX, false, true, false, false, MATCHES).status);
        assertEquals(ModView.Status.NEEDS_SETUP, ModView.of(false, false, ModView.Need.SETUP, false, true, false, false, MATCHES).status);
        ModView shizuku = ModView.of(false, false, ModView.Need.SHIZUKU, false, true, false, false, MATCHES);
        assertEquals(ModView.Status.NEEDS_SHIZUKU, shizuku.status);
        assertEquals(StatusTone.ATTENTION, shizuku.tone);
    }

    @Test
    public void switchesThatDifferFromTheFilesAreNotApplied() {
        ModView view = ModView.of(false, false, ModView.Need.NONE, false, false, true, false, DIFFERS);
        assertEquals(ModView.Status.NOT_APPLIED, view.status);
        assertEquals(StatusTone.ATTENTION, view.tone);
        // An unknown record is not proof of anything applied.
        assertEquals(ModView.Status.NOT_APPLIED, ModView.of(false, false, ModView.Need.NONE, false, true, false, false, null).status);
    }

    @Test
    public void appliedNamesTheMods() {
        ModView view = ModView.of(false, false, ModView.Need.NONE, false, true, false, true, MATCHES);
        assertEquals(ModView.Status.APPLIED, view.status);
        assertEquals(StatusTone.GOOD, view.tone);
        assertTrue(view.gm);
        assertFalse(view.lua);
        assertTrue(view.gate);
    }

    @Test
    public void everySwitchOffWithNothingDifferentSaysSo() {
        ModView view = ModView.of(false, false, ModView.Need.NONE, false, false, false, false, NOTHING);
        assertEquals(ModView.Status.NOTHING_ON, view.status);
        assertEquals(StatusTone.NEUTRAL, view.tone);
    }
}
