package jp.cradle.link;

import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.regex.Pattern;

/**
 * The MODs a player can choose one by one, as the server's runtime lists them ({@code setup.sh mod-list}, see
 * modctl.py {@code mod_list}): the MODs bundled with the server and the player's own in Termux's Mods folder. Core MODs
 * are always installed and never listed. Free of Android types, so the parsing and the order are unit-tested.
 */
final class ModCatalog {
    static final String HEADER = "cradle-mod-list 1";
    /** A MOD id is its folder name and travels in Termux arguments, comma-separated: modctl.py MOD_ID and setup.sh. */
    static final Pattern ID = Pattern.compile("[A-Za-z0-9][A-Za-z0-9._-]{0,63}");
    static final String GM_MENU = "gm-menu";
    static final String CLASSIC_LOBBY = "classic-lobby";
    /** The only game the classic lobby is built for (setup.sh apply_mods, modctl.py CLASSIC_PACKAGE). */
    static final String CLASSIC_PACKAGE = "com.herogame.gplay.punishing.grayraven.jp";
    static final String HIDDEN_COATINGS = "hidden-coatings";
    /** The bundled MODs in the order the MOD screen shows them; any other bundled MOD follows, then the player's own. */
    private static final List<String> BUNDLED_ORDER =
        java.util.Arrays.asList(GM_MENU, "ascnet-menu", "arena-forge", HIDDEN_COATINGS, CLASSIC_LOBBY);
    /**
     * The bundled MODs the earlier "Lua MODs" switch built in (every bundled MOD but the GM menu, before MODs got their own
     * switches). A bundled MOD added since was never under that switch, so it starts off until the player turns it on.
     */
    private static final List<String> LEGACY_LUA_BUNDLED = java.util.Arrays.asList("ascnet-menu", "arena-forge", CLASSIC_LOBBY);

    static final class Entry {
        final String id;
        final boolean bundled;
        /** From the MOD's mod.json; the launcher shows its own translated name for a bundled MOD it knows. */
        final String name;
        final String description;

        Entry(String id, boolean bundled, String name, String description) {
            this.id = id;
            this.bundled = bundled;
            this.name = name;
            this.description = description;
        }
    }

    /** In the order the MOD screen shows them. */
    final List<Entry> entries;
    /** Folders the runtime could not offer, with why ("name" or "mod.json"), for the log. */
    final Map<String, String> skipped;

    private ModCatalog(List<Entry> entries, Map<String, String> skipped) {
        this.entries = Collections.unmodifiableList(entries);
        this.skipped = Collections.unmodifiableMap(skipped);
    }

    /** What the runtime printed, or null when it is not a MOD list (an older runtime, a failure, a cut-off answer). */
    static ModCatalog parse(String output) {
        if (output == null) return null;
        boolean header = false;
        Map<String, Entry> found = new LinkedHashMap<>();
        Map<String, String> skipped = new LinkedHashMap<>();
        for (String line : output.split("\n")) {
            line = line.endsWith("\r") ? line.substring(0, line.length() - 1) : line;
            if (!header) {
                header = line.equals(HEADER);
                continue;
            }
            String[] fields = line.split("\t", -1);
            if (fields.length == 5 && fields[0].equals("mod") && ID.matcher(fields[1]).matches() && !fields[1].equals("core")
                    && (fields[2].equals("bundled") || fields[2].equals("own"))) {
                String name = fields[3].trim().isEmpty() ? fields[1] : fields[3].trim();
                found.put(fields[1], new Entry(fields[1], fields[2].equals("bundled"), name, fields[4].trim()));
            } else if (fields.length == 3 && fields[0].equals("skip")) {
                skipped.put(fields[1], fields[2]);
            }
        }
        if (!header) return null;
        List<Entry> entries = new ArrayList<>(found.values());
        entries.sort((a, b) -> {
            if (a.bundled != b.bundled) return a.bundled ? -1 : 1;
            if (a.bundled) {
                int ia = rank(a.id);
                int ib = rank(b.id);
                if (ia != ib) return Integer.compare(ia, ib);
                return a.id.compareTo(b.id);
            }
            int byName = a.name.toLowerCase(Locale.ROOT).compareTo(b.name.toLowerCase(Locale.ROOT));
            return byName != 0 ? byName : a.id.compareTo(b.id);
        });
        return new ModCatalog(entries, skipped);
    }

    private static int rank(String id) {
        int index = BUNDLED_ORDER.indexOf(id);
        return index < 0 ? BUNDLED_ORDER.size() : index;
    }

    /** Whether the runtime said "I do not know that command": an older server, which needs an update to list MODs. */
    static boolean olderRuntime(String output) {
        return output != null && !output.contains(HEADER) && output.contains("Usage: bash setup.sh {");
    }

    /** Whether the MOD can be built for this game: the classic lobby only for the JP game it was made for. */
    static boolean availableFor(String id, String gamePackage) {
        return !CLASSIC_LOBBY.equals(id) || CLASSIC_PACKAGE.equals(gamePackage);
    }

    Entry find(String id) {
        for (Entry entry : entries) if (entry.id.equals(id)) return entry;
        return null;
    }

    /** The ids of the MODs that can be built for this game, in screen order. */
    List<String> ids(String gamePackage) {
        List<String> ids = new ArrayList<>();
        for (Entry entry : entries) if (availableFor(entry.id, gamePackage)) ids.add(entry.id);
        return ids;
    }

    /**
     * Whether the earlier "Lua MODs" switch built this MOD in: the bundled MODs it knew, and the player's own MODs (it built
     * every folder). Never the GM menu, which had its own switch.
     */
    static boolean builtByLegacyLua(Entry entry) {
        return entry.bundled ? LEGACY_LUA_BUNDLED.contains(entry.id) : !GM_MENU.equals(entry.id);
    }

    /** The ids of the MODs the earlier "Lua MODs" switch built in that can be built for this game, in screen order. */
    List<String> legacyLuaIds(String gamePackage) {
        List<String> ids = new ArrayList<>();
        for (Entry entry : entries) if (availableFor(entry.id, gamePackage) && builtByLegacyLua(entry)) ids.add(entry.id);
        return ids;
    }

    /** One line for the log: the ids, with "*" for the player's own, and what was skipped. */
    String describe() {
        StringBuilder text = new StringBuilder();
        for (Entry entry : entries) text.append(text.length() == 0 ? "" : ", ").append(entry.id).append(entry.bundled ? "" : "*");
        if (text.length() == 0) text.append("none");
        if (!skipped.isEmpty()) text.append("; skipped ").append(skipped);
        return text.toString();
    }
}
