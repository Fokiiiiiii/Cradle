package jp.cradle.link;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

/**
 * What the runtime update's status command printed: its result once it has ended, or, while it runs, the step it is on
 * and the install phases reached so far. Termux reads both from its own files, so progress shows without the user
 * granting the launcher a shared folder.
 */
final class UpdateStatus {
    /** The exit code or "interrupted" once the update has ended; null while it is still running. */
    final String result;
    /** The last line of update-progress.txt, or null. */
    final String step;
    /** The install log's "phase=..." lines, oldest first. */
    final List<String> phases;

    private UpdateStatus(String result, String step, List<String> phases) {
        this.result = result;
        this.step = step;
        this.phases = Collections.unmodifiableList(phases);
    }

    static UpdateStatus parse(String output) {
        String result = null;
        String step = null;
        List<String> phases = new ArrayList<>();
        for (String raw : (output == null ? "" : output).split("\\r?\\n")) {
            String line = raw.trim();
            if (line.isEmpty()) continue;
            if (line.startsWith("step=")) {
                String text = line.substring("step=".length()).trim();
                if (!text.isEmpty()) step = text;
            } else if (line.startsWith("phase=")) {
                phases.add(line);
            } else if (result == null) {
                result = line;
            }
        }
        String last = phases.isEmpty() ? "none" : phases.get(phases.size() - 1);
        String summary = "result " + (result == null ? "running" : result) + ", step " + step + ", " + phases.size() + " phase line(s), last " + last;
        LogDetail.changed("state", "runtime-update-status", summary, "runtime update status: " + summary);
        return new UpdateStatus(result, step, phases);
    }
}
