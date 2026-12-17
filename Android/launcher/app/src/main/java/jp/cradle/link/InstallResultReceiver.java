package jp.cradle.link;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInstaller;
import android.widget.Toast;

public final class InstallResultReceiver extends BroadcastReceiver {
    private static final String CHANNEL = "install";
    private static final int NOTIFICATION_ID = NotificationIds.INSTALL_CONFIRM;
    /**
     * The last refused install ({@link InstallFailure#detail}), kept until the launcher shows it in its error area: a
     * toast vanishes, and the launcher may be closed when the installer answers. A new install session clears it.
     */
    static final String FAILURE_KEY = "failure";

    private static void clearNotification(Context context) {
        NotificationManager manager = context.getSystemService(NotificationManager.class);
        if (manager != null) manager.cancel(NOTIFICATION_ID);
    }

    private static SharedPreferences state(Context context) {
        return context.getSharedPreferences("install-session", Context.MODE_PRIVATE);
    }

    static synchronized boolean recordSession(Context context, int id) {
        boolean saved = state(context).edit().clear().putInt("id", id).commit();
        LogDetail.event("install", "install session " + id + " recorded as the launcher's pending installation" + (saved ? "" : " (SAVE FAILED)"));
        return saved;
    }

    static synchronized boolean clearSession(Context context, int id) {
        SharedPreferences preferences = state(context);
        int recorded = preferences.getInt("id", -1);
        if (recorded != id) {
            LogDetail.event("install", "install session " + id + " not cleared: the recorded session is " + recorded);
            return false;
        }
        preferences.edit().remove("id").remove("waiting").remove("confirmation").apply();
        clearNotification(context);
        LogDetail.event("install", "install session " + id + " cleared");
        return true;
    }

    static synchronized boolean pending(Context context) {
        int id = state(context).getInt("id", -1);
        if (id < 0) return false;
        PackageInstaller.SessionInfo session = context.getPackageManager().getPackageInstaller().getSessionInfo(id);
        boolean pending = session != null && session.isSealed();
        LogDetail.changed("install", "install-pending", id + ":" + (session == null ? "gone" : session.isSealed() ? "sealed" : "open"),
            "install session " + id + " is " + (session == null ? "gone from the installer" : session.isSealed()
                ? "sealed (waiting for the installer)" : "open (not yet committed)") + " -> pending=" + pending);
        return pending;
    }

    private static synchronized boolean recordConfirmation(Context context, int id, Intent confirmation) {
        SharedPreferences preferences = state(context);
        int recorded = preferences.getInt("id", -1);
        if (recorded != id) {
            LogDetail.event("install", "install session " + id + ": confirmation ignored, the recorded session is " + recorded + " (stale result)");
            return false;
        }
        boolean saved = preferences.edit().putBoolean("waiting", true)
            .putString("confirmation", confirmation.toUri(Intent.URI_INTENT_SCHEME)).commit();
        LogDetail.event("install", "install session " + id + ": confirmation intent saved" + (saved ? "" : " (SAVE FAILED)"));
        return true;
    }

    static void resumePending(Context context) {
        SharedPreferences preferences = state(context);
        int id = preferences.getInt("id", -1);
        if (!preferences.getBoolean("waiting", false) || id < 0) return;
        if (context.getPackageManager().getPackageInstaller().getSessionInfo(id) == null) {
            LogDetail.event("install", "resume: install session " + id + " no longer exists in the installer; clearing it");
            clearSession(context, id);
            return;
        }
        String uri = preferences.getString("confirmation", null);
        if (uri == null) {
            LogDetail.event("install", "resume: install session " + id + " waits for confirmation but no confirmation intent was saved");
            return;
        }
        try {
            Intent confirmation = Intent.parseUri(uri, Intent.URI_INTENT_SCHEME);
            PendingIntent pending = PendingIntent.getActivity(context, id, confirmation, PendingIntent.FLAG_NO_CREATE | PendingIntent.FLAG_IMMUTABLE);
            if (pending != null) {
                pending.send();
                clearNotification(context);
                LogDetail.event("install", "resume: install session " + id + " confirmation shown again");
            } else {
                LogDetail.event("install", "resume: install session " + id + " has no live confirmation PendingIntent (process restarted?)");
            }
        } catch (java.net.URISyntaxException | PendingIntent.CanceledException ignored) {
            LogDetail.event("install", "resume: install session " + id + " confirmation could not be shown: " + LogDetail.brief(ignored));
        }
    }

    /** The name of a {@link PackageInstaller} status code, for the log. */
    static String statusName(int status) {
        switch (status) {
            case -1: return "STATUS_PENDING_USER_ACTION";
            case 0: return "STATUS_SUCCESS";
            case 1: return "STATUS_FAILURE";
            case 2: return "STATUS_FAILURE_BLOCKED";
            case 3: return "STATUS_FAILURE_ABORTED";
            case 4: return "STATUS_FAILURE_INVALID";
            case 5: return "STATUS_FAILURE_CONFLICT";
            case 6: return "STATUS_FAILURE_STORAGE";
            case 7: return "STATUS_FAILURE_INCOMPATIBLE";
            case 8: return "STATUS_FAILURE_TIMEOUT";
            default: return "STATUS_" + status;
        }
    }

    @Override
    @SuppressWarnings("deprecation")
    public void onReceive(Context context, Intent intent) {
        LauncherLog.init(context);
        int status = intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        int id = intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1);
        LogDetail.event("install", "installer result: session " + id + " status " + status + " " + statusName(status)
            + (intent.hasExtra(PackageInstaller.EXTRA_STATUS) ? "" : " (no status extra)")
            + ", package " + intent.getStringExtra(PackageInstaller.EXTRA_PACKAGE_NAME)
            + ", legacy status " + (intent.hasExtra("android.content.pm.extra.LEGACY_STATUS")
                ? String.valueOf(intent.getIntExtra("android.content.pm.extra.LEGACY_STATUS", 0)) : "none")
            + (intent.hasExtra("android.content.pm.extra.OTHER_PACKAGE_NAME")
                ? ", conflicting package " + intent.getStringExtra("android.content.pm.extra.OTHER_PACKAGE_NAME") : "")
            + (intent.hasExtra(PackageInstaller.EXTRA_STORAGE_PATH) ? ", storage path " + intent.getStringExtra(PackageInstaller.EXTRA_STORAGE_PATH) : "")
            + ", message " + intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE)
            + ", user-action intent " + (intent.hasExtra(Intent.EXTRA_INTENT) ? "present" : "absent")
            + ", launcher in front " + MainActivity.foreground);
        if (id < 0) {
            LogDetail.event("install", "installer result ignored: no session id");
            return;
        }
        if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            Intent confirm = intent.getParcelableExtra(Intent.EXTRA_INTENT);
            if (confirm == null) {
                LogDetail.event("install", "install session " + id + " needs the user but carries no confirmation intent; nothing to show");
                return;
            }
            confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            PendingIntent confirmation = PendingIntent.getActivity(context, id, confirm, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
            if (!recordConfirmation(context, id, confirm)) return;
            if (MainActivity.foreground) {
                LogDetail.event("install", "install session " + id + ": showing the system confirmation now");
                context.startActivity(confirm);
            } else {
                LogDetail.event("install", "install session " + id + ": launcher in background, posting a notification");
                notifyUser(context, confirmation);
            }
        } else {
            if (!clearSession(context, id)) {
                LogDetail.event("install", "installer result for session " + id + " ignored (stale: not the recorded session)");
                return;
            }
            boolean show = InstallFailure.worthShowing(status);
            LogDetail.event("install", "install session " + id + " ended: " + statusName(status)
                + (status == PackageInstaller.STATUS_SUCCESS ? "" : show ? " (failure kept for the launcher's error area)"
                    : " (the user cancelled or the installer stopped; no message shown)"));
            if (show) {
                String failure = InstallFailure.detail(status, intent.getStringExtra(PackageInstaller.EXTRA_PACKAGE_NAME),
                    intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE));
                state(context).edit().putString(FAILURE_KEY, failure).apply();
                // The launcher shows it with its fix button; only a launcher in the background needs a word now.
                if (!MainActivity.foreground) Toast.makeText(context, InstallFailure.messageFor(status), Toast.LENGTH_LONG).show();
            }
        }
    }

    private static void notifyUser(Context context, PendingIntent confirmation) {
        NotificationManager manager = context.getSystemService(NotificationManager.class);
        if (manager == null) {
            LogDetail.event("install", "no notification service: the confirmation waits until the launcher is opened");
            return;
        }
        LogDetail.event("install", "notifications " + (manager.areNotificationsEnabled() ? "enabled" : "DISABLED (the user will not see it)"));
        manager.createNotificationChannel(new NotificationChannel(CHANNEL, context.getString(R.string.notify_channel_installs), NotificationManager.IMPORTANCE_DEFAULT));
        manager.notify(NOTIFICATION_ID, new Notification.Builder(context, CHANNEL)
            .setSmallIcon(android.R.drawable.stat_sys_download_done)
            .setContentTitle("Infinite Loop")
            .setContentText(context.getString(R.string.notify_install_confirm))
            .setContentIntent(confirmation)
            .setAutoCancel(true)
            .build());
    }
}
