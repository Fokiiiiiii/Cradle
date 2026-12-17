package jp.cradle.link;

import android.content.Context;
import android.content.Intent;
import android.util.Base64;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

final class ClientCdnCommand {
    private ClientCdnCommand() { }

    private static String asset(Context context, String name) throws IOException {
        try (InputStream input = context.getAssets().open(name);
             ByteArrayOutputStream source = new ByteArrayOutputStream()) {
            byte[] buffer = new byte[8192];
            for (int count; (count = input.read(buffer)) != -1; ) source.write(buffer, 0, count);
            return Base64.encodeToString(source.toByteArray(), Base64.NO_WRAP);
        }
    }

    static boolean run(Context context, String job, String[] arguments, Intent callback) throws IOException {
        String script = "set -e; mkdir -p \"$HOME/.cache\"; "
            // Emptied once held: a job does not record itself, so no MOD command takes the lock for an ended run's.
            + "exec 8>>\"$HOME/.cache/infinite-loop-mod.lock\"; flock -w 10 8; : > \"$HOME/.cache/infinite-loop-mod.lock\"; "
            + "exec 7>\"$HOME/.cache/infinite-loop-components.lock\"; flock -s -w 10 7; "
            + "active=$(realpath \"$HOME/.local/share/infinite-loop/current\"); "
            + "runtime=\"$active/runtime\"; test -d \"$runtime\"; "
            + "work=$(mktemp -d \"$runtime/.cradle-cdn.XXXXXXXX\"); "
            + "trap 'rm -f \"$work/clientcdn.py\" \"$work/modctl.py\"; "
            + "rmdir \"$work\"' EXIT; "
            + "printf '%s' \"$2\" | base64 -d > \"$work/clientcdn.py\"; "
            + "printf '%s' \"$3\" | base64 -d > \"$work/modctl.py\"; "
            + "export CRADLE_CDN_JOB=\"$1\" CRADLE_CLIENT_RUNTIME=\"$runtime\"; shift 3; "
            + "python3 -B \"$work/clientcdn.py\" \"$active\" \"$@\"";
        String cdn = asset(context, "clientcdn.py");
        String transport = asset(context, "modctl.py");
        List<String> launch = new ArrayList<>(List.of("-c", script, "cradle-client-cdn", job, cdn, transport));
        launch.addAll(Arrays.asList(arguments));
        LogDetail.event("termux", "client CDN job " + job + ": " + (arguments.length == 0 ? "no arguments" : "action " + arguments[0]
            + (arguments.length > 1 ? " + " + (arguments.length - 1) + " argument(s)" : "")) + ", scripts clientcdn.py "
            + cdn.length() + " and modctl.py " + transport.length() + " base64 chars");
        return TermuxCommands.run(context, launch.toArray(new String[0]), callback);
    }

    static boolean progress(Context context, String job, Intent callback) {
        if (job == null || !job.matches("[0-9a-f]{32}")) {
            LogDetail.event("termux", "client CDN progress not asked: job id " + (job == null ? "missing" : "malformed"));
            return false;
        }
        String script = "path=\"$HOME/.cache/infinite-loop-logs/.cdn-$1.progress\"; "
            + "if [ -s \"$path\" ]; then cat \"$path\"; fi";
        return TermuxCommands.run(context, new String[] {"-c", script, "cradle-client-cdn", job}, callback);
    }
}
