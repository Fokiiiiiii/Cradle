package jp.cradle.link;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.net.ProxyInfo;
import android.net.VpnService;
import java.util.concurrent.atomic.AtomicReference;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.ParcelFileDescriptor;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

public final class GameProxyVpnService extends VpnService {
    /** Set while the server is gone under a running game; read (and cleared) by the launcher when it is opened. */
    static final String DROP_PREFS = "server-drop";
    static final String DROPPED_KEY = "serverDropped";
    private static final String CHANNEL_ID = "cradle-link";
    private static final String ALERT_CHANNEL_ID = "cradle-link-alert";
    private static final int ALERT_ID = 2;
    private static volatile GameProxyVpnService active;
    private static final AtomicReference<String> lastError = new AtomicReference<>();
    private ParcelFileDescriptor tunnel;
    private String appliedPackage;
    // While the game is in front the launcher checks nothing: this does, so a server that stopped (Termux closed, the
    // phone ran out of memory) is reported in a notification instead of as endless loading in the game.
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final ExecutorService checker = Executors.newSingleThreadExecutor();
    private final RelayWatch watch = new RelayWatch();
    private final Runnable check = new Runnable() {
        @Override public void run() {
            if (tunnel == null) return;
            try {
                checker.execute(() -> {
                    boolean answered = relayAnswers();
                    handler.post(() -> onRelayCheck(answered));
                });
            } catch (java.util.concurrent.RejectedExecutionException ignored) {
                return;
            }
            handler.postDelayed(this, RelayWatch.INTERVAL_MS);
        }
    };

    static boolean isConnected() { return active != null; }
    static boolean isConnectedFor(String gamePackage) {
        GameProxyVpnService service = active;
        return service != null && gamePackage.equals(service.appliedPackage);
    }
    static String takeError() {
        return lastError.getAndSet(null);
    }

    static void disconnect() {
        GameProxyVpnService service = active;
        if (service == null) return;
        service.closeTunnel();
        service.stopForeground(STOP_FOREGROUND_REMOVE);
        service.stopSelf();
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        LauncherLog.init(this);
        try {
            String gamePackage = intent == null ? "" : intent.getStringExtra("gamePackage");
            if (gamePackage == null || gamePackage.isBlank()) throw new IllegalArgumentException("Game package missing");
            if (tunnel != null && !gamePackage.equals(appliedPackage)) closeTunnel();
            if (tunnel == null) {
                startForeground(1, notification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
                tunnel = new Builder()
                    .setSession("Infinite Loop")
                    .addAddress("10.18.0.2", 32)
                    .addAllowedApplication(gamePackage)
                    .setHttpProxy(ProxyInfo.buildDirectProxy("127.0.0.1", 18084))
                    .establish();
                if (tunnel != null) {
                    appliedPackage = gamePackage;
                    active = this;
                    handler.removeCallbacks(check);
                    handler.postDelayed(check, RelayWatch.INTERVAL_MS);
                }
                else {
                    lastError.set("RELAY_ESTABLISH: No tunnel returned");
                    stopSelf();
                }
            }
        } catch (RuntimeException | android.content.pm.PackageManager.NameNotFoundException exception) {
            lastError.set("RELAY_START: " + ErrorHints.describe(exception));
            closeTunnel();
            stopSelf();
        }
        return START_NOT_STICKY;
    }

    private Notification notification() {
        NotificationManager manager = getSystemService(NotificationManager.class);
        manager.createNotificationChannel(new NotificationChannel(CHANNEL_ID, getString(R.string.notify_channel_relay), NotificationManager.IMPORTANCE_LOW));
        Notification.Builder builder = new Notification.Builder(this, CHANNEL_ID)
            .setContentTitle("Infinite Loop")
            .setContentText(getString(R.string.notify_relay_active))
            .setSmallIcon(android.R.drawable.stat_sys_warning)
            .setOngoing(true);
        // Tapping the notification brings the launcher back, where the relay can be stopped.
        Intent open = getPackageManager().getLaunchIntentForPackage(getPackageName());
        if (open != null) builder.setContentIntent(android.app.PendingIntent.getActivity(this, 0, open, android.app.PendingIntent.FLAG_IMMUTABLE));
        return builder.build();
    }

    private static boolean relayAnswers() {
        try (Socket socket = new Socket()) {
            socket.connect(new InetSocketAddress("127.0.0.1", 18084), 2000);
            return true;
        } catch (java.io.IOException exception) {
            return false;
        }
    }

    private void onRelayCheck(boolean answered) {
        if (tunnel == null) return;
        NotificationManager manager = getSystemService(NotificationManager.class);
        switch (watch.onCheck(answered)) {
            case DOWN: {
                // The launcher, opened again, says why and offers the one setting that keeps Termux running.
                getSharedPreferences(DROP_PREFS, MODE_PRIVATE).edit().putBoolean(DROPPED_KEY, true).apply();
                manager.createNotificationChannel(new NotificationChannel(ALERT_CHANNEL_ID,
                    getString(R.string.notify_channel_alert), NotificationManager.IMPORTANCE_HIGH));
                Notification.Builder builder = new Notification.Builder(this, ALERT_CHANNEL_ID)
                    .setContentTitle(getString(R.string.notify_server_stopped_title))
                    .setContentText(getString(R.string.notify_server_stopped))
                    .setStyle(new Notification.BigTextStyle().bigText(getString(R.string.notify_server_stopped)))
                    .setSmallIcon(android.R.drawable.stat_sys_warning)
                    .setAutoCancel(true);
                Intent open = getPackageManager().getLaunchIntentForPackage(getPackageName());
                if (open != null) builder.setContentIntent(android.app.PendingIntent.getActivity(this, 1, open, android.app.PendingIntent.FLAG_IMMUTABLE));
                try {
                    manager.notify(ALERT_ID, builder.build());
                } catch (SecurityException ignored) { }
                break;
            }
            case UP:
                getSharedPreferences(DROP_PREFS, MODE_PRIVATE).edit().remove(DROPPED_KEY).apply();
                manager.cancel(ALERT_ID);
                break;
            default:
                break;
        }
    }

    @Override
    public void onRevoke() {
        lastError.set("RELAY_REVOKED");
        closeTunnel();
        stopSelf();
        super.onRevoke();
    }

    @Override
    public void onDestroy() {
        closeTunnel();
        checker.shutdownNow();
        getSystemService(NotificationManager.class).cancel(ALERT_ID);
        super.onDestroy();
    }

    private void closeTunnel() {
        handler.removeCallbacks(check);
        if (active == this) active = null;
        appliedPackage = null;
        if (tunnel != null) {
            try {
                tunnel.close();
            } catch (java.io.IOException exception) {
                lastError.set("RELAY_CLOSE: " + exception.getClass().getSimpleName());
            }
            tunnel = null;
        }
    }

    @Override
    public IBinder onBind(Intent intent) {
        return super.onBind(intent);
    }
}
