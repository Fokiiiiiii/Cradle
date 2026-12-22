package jp.cradle.link;

import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import java.util.Map;
import java.util.TreeSet;

/**
 * The MOD switches, one per MOD, and the per-game record of what was applied, with what earlier versions saved: two
 * switches ("gm": the GM menu, "lua": every other MOD) and a record of "gm", "lua" or "gm,lua". Free of Android types.
 */
final class ModChoice {
    private ModChoice() { }

    /** The switch of one MOD in the "client-mods" preferences. */
    static String key(String id) {
        return "mod:" + id;
    }

    /** The MOD a "client-mods" key is the switch of, or null for any other key. */
    static String idOfKey(String key) {
        return key != null && key.startsWith("mod:") && ModCatalog.ID.matcher(key.substring(4)).matches() ? key.substring(4) : null;
    }

    /**
     * Whether a MOD's switch is on: its own saved choice, else what the earlier switches meant for it (the GM switch for the
     * GM menu, the Lua switch for every other MOD), so an update keeps what a player had on.
     */
    static boolean on(String id, Boolean saved, boolean legacyGm, boolean legacyLua) {
        if (saved != null) return saved;
        return ModCatalog.GM_MENU.equals(id) ? legacyGm : legacyLua;
    }

    /** The MODs to apply: those switched on among the ones that can be built for this game, sorted (a stable record). */
    static List<String> selected(Collection<String> available, Map<String, Boolean> saved, boolean legacyGm, boolean legacyLua) {
        TreeSet<String> on = new TreeSet<>();
        for (String id : available) if (on(id, saved.get(id), legacyGm, legacyLua)) on.add(id);
        return new ArrayList<>(on);
    }

    /** The applied MODs as saved per game: their ids, sorted and comma-separated; "" for none. */
    static String record(Collection<String> ids) {
        return String.join(",", new TreeSet<>(ids));
    }

    /** A saved {@link #record}, or null when there is none or it cannot be read (then what is applied is unknown). */
    static List<String> parseRecord(String record) {
        if (record == null) return null;
        TreeSet<String> ids = new TreeSet<>();
        if (record.isEmpty()) return new ArrayList<>(ids);
        for (String id : record.split(",", -1)) {
            if (!ModCatalog.ID.matcher(id).matches()) return null;
            ids.add(id);
        }
        return new ArrayList<>(ids);
    }

    /** The same MODs as an earlier version records them, saved beside the new record for a launcher that is put back. */
    static String legacyRecord(Collection<String> ids) {
        boolean gm = ids.contains(ModCatalog.GM_MENU);
        boolean lua = false;
        for (String id : ids) lua |= !ModCatalog.GM_MENU.equals(id);
        return gm ? (lua ? "gm,lua" : "gm") : lua ? "lua" : "";
    }

    /**
     * The MODs an earlier version's record names: "gm" the GM menu, "lua" every other MOD the game could take (as its Lua
     * switch built them all in). Null when it cannot be told: no record, an unreadable one, or "lua" before the MOD list is
     * known.
     */
    static List<String> fromLegacy(String legacy, Collection<String> available) {
        if (legacy == null) return null;
        TreeSet<String> ids = new TreeSet<>();
        if (legacy.isEmpty()) return new ArrayList<>(ids);
        for (String part : legacy.split(",", -1)) {
            if (part.equals("gm")) {
                ids.add(ModCatalog.GM_MENU);
            } else if (part.equals("lua")) {
                if (available == null) return null;
                for (String id : available) if (!ModCatalog.GM_MENU.equals(id)) ids.add(id);
            } else {
                return null;
            }
        }
        return new ArrayList<>(ids);
    }

    /**
     * The applied MODs per the records: the new record when there is one, else an earlier version's. Null when unknown.
     *
     * @param available the MODs the game can take now (for an earlier "lua" record), or null while the list is not known
     */
    static List<String> applied(String record, String legacy, Collection<String> available) {
        if (record != null) return parseRecord(record);
        return fromLegacy(legacy, available);
    }
}
