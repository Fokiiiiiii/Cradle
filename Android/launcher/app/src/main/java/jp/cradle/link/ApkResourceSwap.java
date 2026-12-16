package jp.cradle.link;

import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;

final class ApkResourceSwap {
    static final String RESULT = "jp.cradle.link.APK_RESOURCE_RESULT";
    static final String HOLD = "hold";
    static final String HELD = "held";
    static final String UNINSTALL = "uninstall";
    static final String INSTALL = "install";
    static final String AWAIT_APK = "await_apk";
    static final String RESTORE = "restore";
    static final String RESTORE_FAILED = "restore_failed";
    private static final long JOB_TIMEOUT_MS = 15 * 60_000L;

    record Job(int sessionId, String packageName, String phase, String signer, long installedAt,
               long updatedAt, boolean localPatch, long startedAt, String resourceHash) {
        boolean original(PackageInfo info) {
            return info != null && installedAt == info.firstInstallTime && updatedAt == info.lastUpdateTime;
        }

        boolean canRestore(PackageInfo info) throws IOException {
            return info != null && (original(info) || OfficialApkInstaller.hasSigner(info, signer));
        }
    }

    enum UninstallAction { WAIT, INSTALL, RESTORE }

    static UninstallAction afterUninstall(boolean installed, boolean promptActive, boolean focused) {
        if (!installed) return UninstallAction.INSTALL;
        return !promptActive && focused ? UninstallAction.RESTORE : UninstallAction.WAIT;
    }

    private ApkResourceSwap() { }

    private static SharedPreferences state(Context context) {
        return context.getSharedPreferences("apk-resource-swap", Context.MODE_PRIVATE);
    }

    static Job get(Context context) {
        SharedPreferences p = state(context);
        String name = p.getString("package", "");
        if (ClientPackages.region(name) == null) return null;
        return new Job(p.getInt("session", -1), name, p.getString("phase", AWAIT_APK),
            p.getString("signer", ""), p.getLong("installed", 0), p.getLong("updated", 0),
            p.getBoolean("local", false), p.getLong("started", 0), p.getString("resource_hash", ""));
    }

    static boolean start(Context context, OfficialApkInstaller.Plan plan, String phase) {
        return set(context, new Job(plan.sessionId(), plan.packageName(), phase, plan.signer(), plan.installedAt(),
            plan.updatedAt(), plan.localPatch(), 0, plan.resourceHash()), phase, 0);
    }

    static boolean set(Context context, Job job, String phase, long startedAt) {
        return state(context).edit().putInt("session", job.sessionId()).putString("package", job.packageName())
            .putString("phase", phase).putString("signer", job.signer()).putLong("installed", job.installedAt())
            .putLong("updated", job.updatedAt()).putBoolean("local", job.localPatch())
            .putLong("started", startedAt).putString("resource_hash", job.resourceHash()).commit();
    }

    static void clear(Context context) {
        state(context).edit().clear().commit();
        TermuxResultReceiver.clear(context, RESULT);
    }

    static boolean running(Context context, Job job) {
        if (job.startedAt() == 0 || System.currentTimeMillis() - job.startedAt() >= JOB_TIMEOUT_MS) return false;
        return stateForTermux(context).contains(RESULT);
    }

    private static SharedPreferences stateForTermux(Context context) {
        return context.getSharedPreferences("termux-operations", Context.MODE_PRIVATE);
    }

    static void installFinished(Context context, int session, int status) {
        Job job = get(context);
        if (job != null && job.sessionId() == session && INSTALL.equals(job.phase())) {
            set(context, job, status == PackageInstaller.STATUS_SUCCESS ? RESTORE : AWAIT_APK, 0);
        }
    }

    static boolean run(Context context, Job job, String operation) throws IOException {
        if (ClientPackages.region(job.packageName()) == null || !(HOLD.equals(operation) || RESTORE.equals(operation))) {
            throw new IOException("Invalid resource move");
        }
        String source;
        try (InputStream input = context.getAssets().open("apk-resource-swap.sh");
             ByteArrayOutputStream output = new ByteArrayOutputStream()) {
            byte[] buffer = new byte[4096];
            for (int count; (count = input.read(buffer)) != -1; ) output.write(buffer, 0, count);
            source = new String(output.toByteArray(), StandardCharsets.UTF_8).replace("\r\n", "\n");
        }
        String encoded = android.util.Base64.encodeToString(source.getBytes(StandardCharsets.UTF_8), android.util.Base64.NO_WRAP);
        String call = "printf '%s' " + quote(encoded) + " | /system/bin/base64 -d | /system/bin/sh -s "
            + quote(job.packageName()) + " " + quote(operation) + " " + quote(job.resourceHash()) + " 2>&1";
        String wrapper = "set -e; root=\"$HOME/.local/share/infinite-loop\"; "
            + "rish=\"$root/current/rish/rish\"; [ -x \"$rish\" ] || rish=\"$root/rish/rish\"; "
            + "export RISH_APPLICATION_ID=com.termux; "
            + "ready=0; if [ -x \"$rish\" ] && proof=$(timeout 15 \"$rish\" -c id 2>&1); then "
            + "case \"$proof\" in *'uid=2000(shell) gid=2000(shell)'*) ready=1 ;; esac; fi; "
            + "if [ \"$ready\" != 1 ]; then printf 'CRADLE_APK_RESOURCES_UNSTARTED\\n'; exit 10; fi; "
            + "status=0; output=$(\"$rish\" -c " + quote(call) + " 2>&1) || status=$?; "
            + "printf '%s\\n' \"$output\"; exit \"$status\"";
        Intent callback = new Intent(RESULT).putExtra("operation", operation)
            .putExtra("package", job.packageName()).putExtra("session", job.sessionId());
        if (!set(context, job, operation, System.currentTimeMillis())) return false;
        if (TermuxCommands.run(context, new String[] {"-c", wrapper}, callback)) return true;
        TermuxResultReceiver.clear(context, RESULT);
        set(context, job, operation, 0);
        return false;
    }

    private static String quote(String text) {
        return "'" + text.replace("'", "'\"'\"'") + "'";
    }
}
