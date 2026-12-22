package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

import java.util.Arrays;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import org.junit.Test;

public final class ModChoiceTest {
    private static final List<String> AVAILABLE = Arrays.asList("gm-menu", "ascnet-menu", "arena-forge", "my-mod");

    @Test
    public void eachModHasItsOwnSwitchKey() {
        assertEquals("mod:arena-forge", ModChoice.key("arena-forge"));
        assertEquals("arena-forge", ModChoice.idOfKey("mod:arena-forge"));
        assertNull(ModChoice.idOfKey("gm"));
        assertNull(ModChoice.idOfKey("mod:a,b"));
        assertNull(ModChoice.idOfKey(null));
    }

    @Test
    public void anUpdateKeepsWhatTheEarlierTwoSwitchesHadOn() {
        Map<String, Boolean> none = new HashMap<>();
        // GM on: the GM menu only.
        assertEquals(Collections.singletonList("gm-menu"), ModChoice.selected(AVAILABLE, none, true, false));
        // Lua on: every other MOD, the player's own too, as the Lua switch built them all in.
        assertEquals(Arrays.asList("arena-forge", "ascnet-menu", "my-mod"), ModChoice.selected(AVAILABLE, none, false, true));
        assertEquals(Arrays.asList("arena-forge", "ascnet-menu", "gm-menu", "my-mod"), ModChoice.selected(AVAILABLE, none, true, true));
        assertTrue(ModChoice.selected(AVAILABLE, none, false, false).isEmpty());
    }

    @Test
    public void aModsOwnSwitchWinsOverTheEarlierOnes() {
        Map<String, Boolean> saved = new HashMap<>();
        saved.put("arena-forge", false);
        saved.put("gm-menu", true);
        assertEquals(Arrays.asList("ascnet-menu", "gm-menu", "my-mod"), ModChoice.selected(AVAILABLE, saved, false, true));
        // A switch saved for a MOD the game cannot take, or that is gone, is not sent.
        saved.put("gone", true);
        assertEquals(Collections.singletonList("gm-menu"), ModChoice.selected(AVAILABLE, saved, false, false));
    }

    @Test
    public void theRecordIsStableAndReadBack() {
        assertEquals("arena-forge,gm-menu", ModChoice.record(Arrays.asList("gm-menu", "arena-forge")));
        assertEquals("", ModChoice.record(Collections.emptyList()));
        assertEquals(Arrays.asList("arena-forge", "gm-menu"), ModChoice.parseRecord("gm-menu,arena-forge"));
        assertTrue(ModChoice.parseRecord("").isEmpty());
        assertNull(ModChoice.parseRecord(null));
        assertNull(ModChoice.parseRecord("a,,b"));
        assertEquals("gm,lua", ModChoice.legacyRecord(Arrays.asList("gm-menu", "my-mod")));
        assertEquals("", ModChoice.legacyRecord(Collections.emptyList()));
    }

    @Test
    public void anEarlierRecordIsReadAsTheModsItBuiltIn() {
        assertEquals(Collections.singletonList("gm-menu"), ModChoice.fromLegacy("gm", null));
        assertTrue(ModChoice.fromLegacy("", null).isEmpty());
        assertEquals(Arrays.asList("arena-forge", "ascnet-menu", "gm-menu", "my-mod"), ModChoice.fromLegacy("gm,lua", AVAILABLE));
        // "lua" means every MOD of the list: unknown until the list is read.
        assertNull(ModChoice.fromLegacy("lua", null));
        assertNull(ModChoice.fromLegacy("something", AVAILABLE));
        assertNull(ModChoice.fromLegacy(null, AVAILABLE));
        // The new record wins; without it the earlier one is read.
        assertEquals(Collections.singletonList("my-mod"), ModChoice.applied("my-mod", "gm,lua", AVAILABLE));
        assertEquals(Collections.singletonList("gm-menu"), ModChoice.applied(null, "gm", AVAILABLE));
        assertNull(ModChoice.applied(null, null, AVAILABLE));
    }

    @Test
    public void aMigratedPlayerSeesTheModsAppliedAsBefore() {
        // GM and Lua were on and applied by the earlier version: the same MODs are on now, and they show as applied.
        Map<String, Boolean> none = new HashMap<>();
        List<String> selected = ModChoice.selected(AVAILABLE, none, true, true);
        ModSelection.Applied applied = ModSelection.applied("off|", ModChoice.applied(null, "gm,lua", AVAILABLE), false, selected);
        assertFalse(applied.notApplied);
        assertEquals(selected, applied.mods);
    }
}
