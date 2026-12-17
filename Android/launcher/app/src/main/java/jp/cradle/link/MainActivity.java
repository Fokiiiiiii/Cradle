package jp.cradle.link;

import android.app.Activity;
import android.app.DownloadManager;
import android.app.Dialog;
import android.app.PendingIntent;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.net.Uri;
import android.net.VpnService;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.provider.DocumentsContract;
import android.provider.Settings;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.Window;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.FutureTask;

import jp.cradle.link.RuntimeUpdate.Phase;

public final class MainActivity extends Activity {
    private enum Screen { MAIN, SETTINGS, ACCOUNT, REGION, CLIENT_CDN, CLIENT_CHECK, DISPLAY, LANGUAGE, MOD, DIAG, EXPORT, UNINSTALL, UPDATES }

    private enum HomeSetting {
        FILES(Screen.CLIENT_CHECK, R.string.client_manage_title),
        MODS(Screen.MOD, R.string.set_mod),
        CONNECTION(Screen.REGION, R.string.settings_game_connection),
        DISPLAY(Screen.DISPLAY, R.string.set_display),
        UPDATES(Screen.UPDATES, R.string.set_update),
        DIAGNOSTICS(Screen.DIAG, R.string.diagnostics);

        final Screen screen;
        final int title;

        HomeSetting(Screen screen, int title) {
            this.screen = screen;
            this.title = title;
        }
    }

    private static final int VPN_REQUEST = 10;
    private static final int TERMUX_PERMISSION_REQUEST = 11;
    private static final int TERMUX_STOP_PERMISSION_REQUEST = 12;
    private static final int LOG_FOLDER_REQUEST = 13;
    private static final int TERMUX_MOD_PERMISSION_REQUEST = 15;
    private static final int TERMUX_UPDATE_PERMISSION_REQUEST = 16;
    private static final int WIZARD_PERMISSION_REQUEST = 17;
    private static final int CLIENT_CDN_PERMISSION_REQUEST = 18;
    private static final int OFFICIAL_APK_REQUEST = 19;
    private static final int OFFICIAL_UNINSTALL_REQUEST = 20;
    private static final int NOTIFICATION_PERMISSION_REQUEST = 21;
    private static final String CLIENT_CDN_PROGRESS_RESULT = "jp.cradle.link.CLIENT_CDN_PROGRESS_RESULT";
    private static final String CLIENT_CDN_APPLY_RESULT = "jp.cradle.link.CLIENT_CDN_APPLY_RESULT";
    private static final String PRELOAD_COMPAT_RESULT = "jp.cradle.link.PRELOAD_COMPAT_RESULT";
    private static final String TERMUX_PACKAGE = TermuxCommands.PACKAGE;
    private static final String TERMUX_RUN_PERMISSION = TermuxCommands.PERMISSION;
    private static final String SETUP_PATH = "/data/data/com.termux/files/home/.local/share/infinite-loop/setup.sh";
    private static final String UNINSTALL_ACTION = "jp.cradle.link.UNINSTALL_RESULT";
    private static final String SHIZUKU_ACTION = "jp.cradle.link.SHIZUKU_RESULT";
    private static final String RUNTIME_STATE_ACTION = "jp.cradle.link.RUNTIME_STATE";
    private static final String STACK_START_ACTION = "jp.cradle.link.STACK_START_RESULT";
    private static final String ACCOUNT_CREATE_ACTION = "jp.cradle.link.ACCOUNT_CREATE";
    private static final String UPDATE_STATUS_ACTION = "jp.cradle.link.UPDATE_STATUS";
    private static final String UPDATE_ACTION = "jp.cradle.link.UPDATE_RESULT";
    private static final String STATUS_ACTION = "jp.cradle.link.TERMUX_STATUS";
    private static final long SHIZUKU_CHECK_TIMEOUT_MS = 30_000;
    // The guest gives each service up to three minutes while its process lives and reports a failure at once; this window is
    // the backstop for a start that stops making progress, and every service that comes online renews it.
    private static final long START_TIMEOUT_MS = 200_000;
    /** How long "I pasted it" waits for Termux to answer before saying the command has not run. */
    private static final long BOOTSTRAP_CHECK_MS = 10_000;
    private static final long PROBE_INTERVAL_MS = 2_000;
    /** Local port checks are cheap, so a start or stop in progress is noticed within half a second. */
    private static final long ACTIVE_PROBE_INTERVAL_MS = 500;
    private static final long IDLE_PROBE_INTERVAL_MS = 15_000;
    private static final long UPDATE_CHECK_INTERVAL_MS = 15 * 60_000;
    private static final long CLIENT_LOG_TIMEOUT_MS = 60_000;
    private static final long ACCOUNT_CREATE_TIMEOUT_MS = 60_000;
    private static final ExecutorService ACCOUNT_EXECUTOR = Executors.newSingleThreadExecutor();
    private static final int[] SERVICE_PORTS = {27017, 8080, 2335, 18084};
    private static final String[] LANGUAGE_TAGS = {"", "ja", "en", "ko", "zh-CN", "zh-TW"};
    private static final String[] LANGUAGE_NAMES = {null, "日本語", "English", "한국어", "简体中文", "繁體中文"};
    private static final RegionProfile[] REGIONS = {
        new RegionProfile("EN", "com.kurogame.punishing.grayraven.en"),
        new RegionProfile("JP", "com.herogame.gplay.punishing.grayraven.jp"),
        new RegionProfile("TW", "com.kurogame.punishing.grayraven.tw"),
        new RegionProfile("KR", "com.kurogame.punishing.grayraven.kr"),
        new RegionProfile("CN", "com.kurogame.haru.kuro")
    };

    static volatile boolean foreground;

    private final ExecutorService executor = Executors.newSingleThreadExecutor();
    private final ExecutorService updateExecutor = Executors.newSingleThreadExecutor();
    private boolean officialApkWorking;
    private boolean localApkWorking;
    private final Runnable apkResourcePoll = new Runnable() {
        @Override public void run() {
            if (destroyed || !visible) return;
            resumeApkResources();
            if (ApkResourceSwap.get(MainActivity.this) != null) ui.postDelayed(this, 1500);
        }
    };
    private int officialPreparedSession = -1;
    private final List<java.lang.ref.WeakReference<Dialog>> shownDialogs = new ArrayList<>();
    private boolean uninstallPromptActive;
    private final ExecutorService accountExecutor = Executors.newSingleThreadExecutor();
    private final Handler ui = new Handler(Looper.getMainLooper());
    private boolean destroyed;
    private final Runnable probe = this::checkServices;
    private final Runnable updateVpnButton = this::refreshVpnButton;
    private final ArrayDeque<String> recentLog = new ArrayDeque<>();
    private final ArrayDeque<Screen> backStack = new ArrayDeque<>();
    private final List<String> playerNames = new ArrayList<>();
    private final List<String> playerLabels = new ArrayList<>();
    private final List<Long> playerUids = new ArrayList<>();

    private Palette pal;
    private Widgets w;
    private FrameLayout host;
    private ScrollView scroll;
    private LinearLayout content;
    private UiKit.Progress appProgress;
    private UiKit.Progress dependencyProgress;
    private Button dependencyButton;
    private UiKit.Chain runtimeChain;
    private TextView runtimeDetail;
    private TextView runtimePercent;
    private LinearLayout runtimePhases;
    private Screen screen = Screen.MAIN;
    private Screen renderedScreen;
    /** The back stack depth of the rendered screen, to tell a forward move from a back move. */
    private int renderedDepth;

    private boolean updateChecking;
    private long lastUpdateCheckAt;
    private final SharedPreferences.OnSharedPreferenceChangeListener installStateChanged = (state, key) -> {
        if ((key == null || "id".equals(key)) && MainActivity.this.visible &&
                (screen == Screen.MAIN || screen == Screen.SETTINGS || screen == Screen.UPDATES)) render();
    };
    private boolean appCheckFailed;
    private boolean updateCheckFailed;
    private boolean updateChecked;
    /** The app update or dependency download runs as a {@link BackgroundJobs} job; these mirror it (see readJobs). */
    private boolean appUpdating;
    private String availableTag;
    private boolean dependencyBusy;
    private static final String APP_UPDATE_JOB = "app-update";
    private static final String DEPENDENCY_JOB = "dependency";
    private final Runnable jobWatcher = () -> postIfActive(this::syncJobs);
    private boolean termuxStatusReady;
    private boolean runtimeStatusInstalled;
    /** termuxStatusReady came from the last answer, kept in the setup prefs, and this Activity has not heard Termux yet. */
    private boolean termuxStatusAssumed;
    private String dependencyStatus = "";
    private SetupFlow.Step wizardStep = SetupFlow.Step.BUSY;
    private SetupFlow.Step wizardBase = SetupFlow.Step.BUSY;
    private boolean fullScreenWizard;
    private boolean setupFailed;
    private boolean setupFinished;
    private boolean noClientDismissed;
    /** "I pasted it" was tapped: install once Termux answers the status check, or say the command did not run. */
    private boolean installAfterStatus;
    /** Back from Termux with the command copied and Termux not yet ready: a status answer then starts the install. */
    private boolean installWhenTermuxAnswers;
    private final Runnable bootstrapCheckTimeout = () -> {
        if (!installAfterStatus) return;
        installAfterStatus = false;
        errorText = getString(R.string.err_bootstrap_not_run);
        refreshWizard();
    };
    private int playStep;
    private record PreloadCompatibility(String region, String version, String build, String matrixHash) { }
    private PreloadCompatibility preloadCompatibility;
    private String preloadPlayRegion;
    private boolean preloadWaitingForProbe;
    /** Play was tapped while the service state was stale: the probe it started carries the tap through when it ends. */
    private boolean playWaitingForProbe;
    private long vpnStartDeadline;
    /** The relay already got its one automatic retry since it last connected. */
    private boolean relayRetried;
    private boolean playSawStart;
    private RuntimeUpdate runtimeUpdate;
    private boolean runtimeMetadataChecking;
    private UpdateChecker.ServerBuild selectedServerBuild;
    private Phase updatePhase = Phase.IDLE;
    private String updateDetail = "";
    private int installPhase = -1;
    private float updateFraction = -1f;
    private int updateStage = -1;
    private float updateInStage = -1f;
    private float appFraction = -1f;
    private float dependencyFraction = -1f;
    private long updateStartedAt;
    private long updateStatusProbeAt;
    private int selectedRegionIndex = 1;
    private String playerCurrent = "";
    private boolean playerSynced;
    private boolean playerSyncing;
    private boolean accountChanging;
    private boolean accountDeleting;
    private boolean maintenanceRequested;
    private String maintenanceDelete;
    private long maintenanceDeadline;
    private boolean restartStackAfterStop;
    private RuntimeState runtimeState = RuntimeState.read("");
    private long runtimeProbeAt = -1;
    private boolean visible;
    private boolean probing;
    private long lastServiceCheckAt;
    private long startDeadline;
    private int startProgress;
    private boolean stopping;
    private boolean stoppingRemote;
    private boolean lastTimedOut;
    private int onlineServices = -1;
    private final boolean[] serviceUp = new boolean[SERVICE_PORTS.length];
    private long runningSince;
    private boolean vpnConnected;
    private String errorText;
    /** Downloads of Termux or Shizuku that failed in a row; the second one also opens the release page. */
    private int dependencyFailures;
    /** The errorText that {@link #errorFix} belongs to; any other errorText (or none) shows no fix button. */
    private String errorFixText;
    private ErrorHints.Fix errorFix = ErrorHints.Fix.NONE;
    /** What a long press on {@link #errorFixText} copies for a support message. */
    private String errorReport;
    /** The errorText whose entrance animation already played, so a re-render does not replay it. */
    private String errorAnimated;
    /** The custom-server address as typed on the region screen; saved only once usable (see {@link #commitAddress}). */
    private String addressDraft;
    private EditText addressField;
    /** The user tried to turn the custom server on without a usable address: the hint shows even for an empty field. */
    private boolean addressInsist;
    private String notice;
    private ModSelection pendingModSelection;
    private boolean modBusy;
    /** Whether Shizuku's service answers rish: null until checked. */
    private Boolean shizukuRunning;
    private boolean shizukuUnauthorized;
    private boolean shizukuChecking;
    private long shizukuCheckedAt;
    private long shizukuOperationId;
    private boolean shizukuPrompt;
    private boolean shizukuRecheck;
    private boolean modRestoring;
    private int modLabelRes = R.string.apply_mods;
    private boolean collectingClientLog;
    private byte[] inAppLogcat;
    private boolean freshClientLog;
    private String clientLogCaptureName;
    private String exportCaptureCache;
    private boolean restoringExportCapture;
    private boolean exportAfterRestore;
    private Uri logFolder;
    private int exportPhase;
    private int exportStep;
    private LogZip.Result exportResult;
    private long[] exportSizes;
    private boolean unModDone;
    private boolean unDataDone;
    private boolean unFilesDone;
    private int unBusy;

    private final Runnable updateProgressPoll = new Runnable() {
        @Override
        public void run() {
            if (destroyed || updatePhase != Phase.INSTALLING) return;
            long expires = runtimeUpdate.expires();
            if (expires <= System.currentTimeMillis()) {
                finishRuntimeUpdate(false, "Runtime update timed out");
                return;
            }
            long now = SystemClock.elapsedRealtime();
            if (updateStatusProbeAt == 0 || now - updateStatusProbeAt >= 5_000) {
                updateStatusProbeAt = now;
                queryUpdateStatus();
            }
            // With a granted folder the progress is read from it every two seconds; without one, Termux's status answer
            // (every five seconds above) carries it, so the update never has to ask for a folder first.
            Uri folder = savedLogFolder();
            if (folder != null) executeIfActive(executor, () -> {
                String step = LogExport.lastLine(getContentResolver(), folder, "update-progress.txt", "");
                // apt and pip print far more than 16 KB between two phases, so look further back for the last one.
                List<String> phases = "Installing".equals(step)
                    ? LogExport.lines(getContentResolver(), folder, "install.log.tmp", "phase=", 262144) : new ArrayList<>();
                showUpdateProgress(step, phases);
            });
            ui.postDelayed(this, 2000);
        }
    };

    /** Shows the update's step and install phases; may be called from any thread. */
    private void showUpdateProgress(String step, List<String> phases) {
        long seconds = (SystemClock.elapsedRealtime() - updateStartedAt) / 1000;
        String elapsed = String.format(Locale.US, "%d:%02d", seconds / 60, seconds % 60);
        String label;
        int index = -1;
        if ("Installing".equals(step)) {
            label = getString(R.string.progress_install);
            if (!phases.isEmpty()) {
                label += " · " + localizedStep(ProgressSteps.phaseName(phases.get(phases.size() - 1)));
                index = ProgressSteps.furthestInstallPhase(phases);
            }
        } else {
            label = localizedStep(step);
        }
        String text = getString(R.string.updating_server_step, label, elapsed);
        int phaseIndex = index;
        postIfActive(() -> {
            if (updatePhase != Phase.INSTALLING) return;
            updateDetail = text;
            // Progress never goes backwards: an empty or buried line in the logs keeps what was shown.
            installPhase = ProgressSteps.advance(installPhase, phaseIndex);
            updateFraction = ProgressSteps.advance(updateFraction, ProgressSteps.fraction(step, installPhase));
            int stage = ProgressSteps.stage(step);
            if (stage >= updateStage) {
                float inStage = ProgressSteps.inStage(step, installPhase);
                updateInStage = stage == updateStage && inStage < 0 ? updateInStage : inStage;
                updateStage = stage;
            }
            updateRuntimeProgress();
        });
    }

    private final Runnable accountCreateTimeout = () -> {
        finishAccountCreate();
        playerSynced = false;
        reportError("ACCOUNT_ADD", "Account creation result timed out");
        if (runtimeState.mode == RuntimeState.Mode.LOCAL) syncPlayers();
    };

    private final Runnable clientLogTimeout = () -> finishClientLog("Client log timed out");

    private static final class RegionProfile {
        final String name;
        final String packageName;

        RegionProfile(String name, String packageName) {
            this.name = name;
            this.packageName = packageName;
        }
    }

    @Override
    protected void attachBaseContext(Context base) {
        String tag = Palette.prefs(base).getString("lang", "");
        if (tag.isEmpty()) {
            super.attachBaseContext(base);
            return;
        }
        Configuration configuration = new Configuration(base.getResources().getConfiguration());
        configuration.setLocale(Locale.forLanguageTag(tag));
        super.attachBaseContext(base.createConfigurationContext(configuration));
    }

    @Override
    public void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        runtimeUpdate = new RuntimeUpdate(this);
        AppUpdater.sweepOrphanSessions(getApplicationContext());
        pal = Palette.of(this);
        w = new Widgets(this, pal);
        if (savedInstanceState != null) {
            selectedRegionIndex = savedInstanceState.getInt("region", 1);
            pendingCdnApply = savedInstanceState.getString("pendingCdnApply");
            clientCdnApplying = savedInstanceState.getString("clientCdnApplying");
            clientCdnJob = savedInstanceState.getString("clientCdnJob");
            clientCdnFreshRegion = savedInstanceState.getString("clientCdnFreshRegion");
            pendingCdnOperation = savedInstanceState.getString("pendingCdnOperation");
            clientCdnOperation = savedInstanceState.getString("clientCdnOperation");
            clientAuditRegion = savedInstanceState.getString("clientAuditRegion");
            clientAuditPlan = savedInstanceState.getString("clientAuditPlan");
            clientAuditBytes = savedInstanceState.getLong("clientAuditBytes");
            startDeadline = savedInstanceState.getLong("startDeadline");
            startProgress = savedInstanceState.getInt("startProgress");
            stopping = savedInstanceState.getBoolean("stopping");
            stoppingRemote = savedInstanceState.getBoolean("stoppingRemote");
            restartStackAfterStop = savedInstanceState.getBoolean("restartStackAfterStop");
            maintenanceRequested = savedInstanceState.getBoolean("maintenanceRequested");
            maintenanceDelete = savedInstanceState.getString("maintenanceDelete");
            maintenanceDeadline = savedInstanceState.getLong("maintenanceDeadline");
            runtimeProbeAt = savedInstanceState.getLong("runtimeProbeAt", -1);
            selectedServerBuild = UpdateChecker.ServerBuild.from(savedInstanceState.getString("selectedServerCommit", ""),
                savedInstanceState.getString("selectedServerHash", ""));
            int phase = savedInstanceState.getInt("updatePhase");
            if (phase >= 0 && phase < Phase.values().length) updatePhase = Phase.values()[phase];
            screen = Screen.values()[savedInstanceState.getInt("screen", 0)];
            int[] stack = savedInstanceState.getIntArray("stack");
            if (stack != null) for (int value : stack) backStack.addLast(Screen.values()[value]);
            noClientDismissed = savedInstanceState.getBoolean("noClientDismissed");
            unModDone = savedInstanceState.getBoolean("unModDone");
            unDataDone = savedInstanceState.getBoolean("unDataDone");
            unFilesDone = savedInstanceState.getBoolean("unFilesDone");
            freshClientLog = savedInstanceState.getBoolean("freshClientLog");
            clientLogCaptureName = savedInstanceState.getString("clientLogCaptureName");
            exportCaptureCache = savedInstanceState.getString("exportCaptureCache");
            if (exportCaptureCache != null) {
                restoringExportCapture = true;
                String cacheName = exportCaptureCache;
                executeIfActive(executor, () -> {
                    byte[] restored = null;
                    try { restored = ExportCapture.load(getCacheDir(), cacheName); }
                    catch (IOException error) { record("Client log restore failed: " + error.getClass().getSimpleName()); }
                    byte[] result = restored;
                    postIfActive(() -> {
                        inAppLogcat = result;
                        restoringExportCapture = false;
                        if (exportAfterRestore) {
                            exportAfterRestore = false;
                            buildZip();
                        }
                    });
                });
            }
            playStep = savedInstanceState.getInt("playStep");
            vpnStartDeadline = savedInstanceState.getLong("vpnStartDeadline");
            playSawStart = savedInstanceState.getBoolean("playSawStart");
            modBusy = savedInstanceState.getBoolean("modBusy");
            modRestoring = savedInstanceState.getBoolean("modRestoring");
            if (modBusy) modLabelRes = modRestoring ? R.string.restoring : R.string.building;
            if (savedInstanceState.getBoolean("pendingMod")) {
                pendingModSelection = new ModSelection(savedInstanceState.getBoolean("pendingModGm"),
                    savedInstanceState.getBoolean("pendingModLua"), savedInstanceState.getString("pendingModGateMode", "off"),
                    savedInstanceState.getString("pendingModGateOrigin", ""));
            }
        } else {
            String savedPackage = getPreferences(MODE_PRIVATE).getString("regionPackage", "");
            int saved = -1;
            for (int index = 0; index < REGIONS.length; index++) {
                if (REGIONS[index].packageName.equals(savedPackage)) saved = index;
            }
            int region = startupRegion(saved);
            if (region >= 0) selectedRegionIndex = region;
        }
        if (savedInstanceState == null) requestNotificationsOnce();
        readJobs();
        long expires = runtimeUpdate.expires();
        if (expires > 0) {
            updatePhase = Phase.INSTALLING;
            updateStartedAt = SystemClock.elapsedRealtime() - Math.max(0, RuntimeUpdate.TIMEOUT_MS - (expires - System.currentTimeMillis()));
            updateDetail = getString(R.string.updating_runtime_to, currentVersion());
            ui.postDelayed(updateProgressPoll, 500);
        } else if (updatePhase == Phase.INSTALLING) {
            updatePhase = Phase.IDLE;
        }
        getWindow().setBackgroundDrawable(new ColorDrawable(pal.ground));
        getWindow().setStatusBarColor(Color.TRANSPARENT);
        getWindow().setNavigationBarColor(Color.TRANSPARENT);
        getWindow().setNavigationBarContrastEnforced(false);
        if (!pal.dark) {
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        }
        host = new FrameLayout(this);
        if (pal.asc) host.setBackground(new UiKit.HatchDrawable(this, pal.ground, 0x14D4102F, true));
        else host.setBackgroundColor(pal.ground);
        scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setOverScrollMode(View.OVER_SCROLL_NEVER);
        content = w.column();
        scroll.addView(content, new FrameLayout.LayoutParams(Widgets.MATCH, Widgets.WRAP));
        host.addView(scroll, new FrameLayout.LayoutParams(Widgets.MATCH, Widgets.MATCH));
        host.setOnApplyWindowInsetsListener((view, insets) -> {
            host.setPadding(insets.getSystemWindowInsetLeft(), insets.getSystemWindowInsetTop(),
                insets.getSystemWindowInsetRight(), insets.getSystemWindowInsetBottom());
            return insets;
        });
        setContentView(host);
        host.requestApplyInsets();
        ApkResourceSwap.Job swap = ApkResourceSwap.get(this);
        if (swap != null && screen == Screen.MAIN) {
            String region = ClientPackages.region(swap.packageName());
            for (int index = 0; index < REGIONS.length; index++) {
                if (REGIONS[index].name.equals(region)) {
                    selectedRegionIndex = index;
                    break;
                }
            }
            screen = Screen.CLIENT_CHECK;
        }
        showAvailableUpdate();
        refreshWizard();
    }

    private void go(Screen target) {
        backStack.addLast(screen);
        screen = target;
        if (target == Screen.EXPORT) openExport();
        if (target == Screen.MOD) checkShizuku();
        if (target == Screen.ACCOUNT && !playerSynced && !accountChanging && !playerSyncing) {
            if (runtimeState.mode == RuntimeState.Mode.LOCAL) syncPlayers();
            else if (onlineServices == 0) requestMaintenance(null);
        }
        render();
        scroll.scrollTo(0, 0);
    }

    private void goBack() {
        if (backStack.isEmpty()) return;
        screen = backStack.removeLast();
        render();
        scroll.scrollTo(0, 0);
    }

    @Override
    public void onBackPressed() {
        if (!backStack.isEmpty()) goBack();
        else super.onBackPressed();
    }

    private void render() {
        if (content == null) return;
        appProgress = null;
        dependencyProgress = null;
        dependencyButton = null;
        runtimeChain = null;
        runtimeDetail = null;
        runtimePercent = null;
        runtimePhases = null;
        int offset = renderedScreen == screen ? scroll.getScrollY() : 0;
        // A re-render of the region screen keeps the address being typed where it was: text, cursor and focus.
        EditText typing = renderedScreen == Screen.REGION && screen == Screen.REGION ? addressField : null;
        boolean refocus = typing != null && typing.hasFocus();
        int selectionStart = typing == null ? 0 : typing.getSelectionStart();
        int selectionEnd = typing == null ? 0 : typing.getSelectionEnd();
        if (renderedScreen == Screen.REGION && screen != Screen.REGION) {
            commitAddress();
            addressDraft = null;
            addressInsist = false;
        }
        addressField = null;
        content.removeAllViews();
        switch (screen) {
            case SETTINGS: renderSettings(); break;
            case ACCOUNT: renderAccount(); break;
            case REGION: renderRegion(); break;
            case CLIENT_CDN:
            case CLIENT_CHECK: renderClientManagement(); break;
            case DISPLAY: renderDisplay(); break;
            case LANGUAGE: renderDisplay(); break;
            case MOD: renderMod(); break;
            case DIAG: renderDiagnostics(); break;
            case EXPORT: renderExport(); break;
            case UNINSTALL: renderUninstall(); break;
            case UPDATES: renderUpdates(); break;
            default:
                if (fullScreenWizard) renderWizard();
                else renderMain();
        }
        if (refocus && addressField != null) {
            int length = addressField.length();
            addressField.requestFocus();
            addressField.setSelection(Math.min(Math.max(selectionStart, 0), length), Math.min(Math.max(selectionEnd, 0), length));
        }
        if (renderedScreen != screen && UiKit.animationsEnabled(this)) {
            // Forward slides in from the right, back from the left, anything else only fades: the motion says which way
            // the user went.
            int depth = backStack.size();
            float from = renderedScreen == null || depth == renderedDepth ? 0f : w.dp(depth > renderedDepth ? 28 : -28);
            content.animate().cancel();
            content.setAlpha(0f);
            content.setTranslationX(from);
            content.animate().alpha(1f).translationX(0f).setDuration(200)
                .setInterpolator(new android.view.animation.DecelerateInterpolator(1.6f)).start();
        }
        renderedScreen = screen;
        renderedDepth = backStack.size();
        scroll.post(() -> { if (!destroyed) scroll.scrollTo(0, offset); });
    }

    private LinearLayout padded(float top) {
        LinearLayout box = w.column();
        box.setPadding(w.dp(20), w.dp(top), w.dp(20), w.dp(24));
        return box;
    }

    private void addSubScreenBar(CharSequence title) {
        content.addView(w.topBar(title, false, this::goBack, null, getString(R.string.back), null));
    }

    private boolean groupUp(int group) {
        if (onlineServices < 0) return false;
        if (group == 0) return serviceUp[0];
        if (group == 1) return serviceUp[1] && serviceUp[2];
        return serviceUp[3];
    }

    private int[] chainStates() {
        boolean starting = startDeadline != 0 && !stopping;
        int[] states = new int[DiagnosticsSummary.PART_NAMES.length];
        for (int group = 0; group < states.length; group++) {
            if (groupUp(group)) states[group] = UiKit.STATE_UP;
            else if (starting) states[group] = UiKit.STATE_BOOT;
            else if (lastTimedOut) states[group] = UiKit.STATE_BAD;
            else states[group] = UiKit.STATE_OFF;
        }
        return states;
    }

    /** The server parts in plain words, in the device's language: data, game server, connection. */
    private String[] chainNames() {
        String[] names = new String[DiagnosticsSummary.PART_NAMES.length];
        for (int part = 0; part < names.length; part++) names[part] = getString(DiagnosticsSummary.PART_NAMES[part]);
        return names;
    }

    private int headlineRes() {
        if (updatePhase != Phase.IDLE) return R.string.st_updating;
        if (startDeadline != 0) return stopping ? R.string.stopping : R.string.starting;
        if (lastTimedOut) return R.string.st_failed;
        if (onlineServices < 0) return R.string.checking_server;
        if (servicesReady()) return R.string.running;
        if (remoteStopped()) return R.string.stopped;
        if (onlineServices == 0) return R.string.stopped;
        return R.string.services;
    }

    private boolean runtimeOutdated() {
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        if (!setup.getBoolean("runtimeInstalled", false)) return false;
        UpdateChecker.ServerBuild published = cachedServerBuild();
        String installedRevision = setup.getString("serverRevision", "");
        return !currentVersion().equals(setup.getString("runtimeVersion", ""))
            || (published != null && !published.commit.equals(installedRevision));
    }

    private void renderMain() {
        content.addView(w.topBar("Infinite Loop", true, null, () -> go(Screen.SETTINGS), null, getString(R.string.settings)));
        renderUpdateActions();
        UiKit.Band band = new UiKit.Band(this, pal);
        band.setPadding(w.dp(20), w.dp(22), w.dp(20), w.dp(28));
        LinearLayout head = new LinearLayout(this);
        head.setGravity(Gravity.CENTER_VERTICAL);
        LinearLayout.LayoutParams headlineParams = w.params(0, Widgets.WRAP);
        headlineParams.weight = 1;
        head.addView(w.headline(getString(headlineRes())), headlineParams);
        boolean allUp = servicesReady();
        boolean updating = updatePhase != Phase.IDLE;
        if (updating && updatePhase == Phase.INSTALLING) {
            runtimePercent = w.text(updateFraction >= 0 ? Math.round(updateFraction * 100) + "%" : "", 13, pal.sub);
            head.addView(runtimePercent);
        }
        else if (allUp && startDeadline == 0 && updatePhase == Phase.IDLE && runningSince != 0) {
            long minutes = (SystemClock.elapsedRealtime() - runningSince) / 60_000;
            if (minutes >= 1) head.addView(w.text(getString(R.string.minutes, (int) minutes), 13, pal.sub));
        }
        band.addView(head);
        UiKit.Chain chain = new UiKit.Chain(this, pal);
        if (updatePhase == Phase.INSTALLING) runtimeChain = chain;
        if (updating) {
            int stage = updatePhase == Phase.INSTALLING && updateStage >= 0 ? updateStage : 0;
            float within = updatePhase == Phase.INSTALLING && updateStage >= 0 ? updateInStage : -1f;
            int[] stageStates = new int[4];
            float[] stageFills = new float[4];
            for (int index = 0; index < 4; index++) {
                stageStates[index] = index < stage ? UiKit.STATE_UP : index == stage ? UiKit.STATE_BOOT : UiKit.STATE_OFF;
                stageFills[index] = index == stage ? within : -1f;
            }
            chain.set(new String[] {getString(R.string.upd_seg_prepare), getString(R.string.upd_seg_download),
                getString(R.string.upd_seg_unpack), getString(R.string.upd_seg_install)}, stageStates, stageFills);
        } else {
            chain.set(chainNames(), chainStates());
        }
        band.addView(chain, w.params(Widgets.MATCH, Widgets.WRAP, 18, 0));
        String detail = null;
        int detailColor = pal.sub;
        if (updatePhase == Phase.INSTALLING) detail = updateDetail;
        else if (updatePhase != Phase.IDLE) detail = getString(R.string.checking_server);
        else if (errorText != null) {
            detail = errorText;
            detailColor = pal.bad;
        } else if (notice != null) detail = notice;
        if (detail != null) {
            TextView detailView = w.paragraph(detail, detailColor);
            if (updatePhase == Phase.INSTALLING) runtimeDetail = detailView;
            band.addView(detailView, w.params(Widgets.MATCH, Widgets.WRAP, 16, 0));
            if (detail == errorText) addErrorFix(band, detailView);
        }
        content.addView(band, w.params(Widgets.MATCH, Widgets.WRAP, 8, 0));

        LinearLayout actions = padded(14);
        boolean busy = startDeadline != 0 || updatePhase != Phase.IDLE;
        boolean partial = onlineServices > 0 && !allUp && !remoteStopped();
        String primaryLabel;
        boolean primaryEnabled = !busy;
        if (playStep != 0) {
            primaryLabel = getString(R.string.step_cancel);
            primaryEnabled = true;
        } else if (busy) {
            primaryLabel = getString(startDeadline != 0 ? (stopping ? R.string.stopping : R.string.starting) : R.string.st_updating);
        } else if (allUp) {
            boolean noClient = wizardBase == SetupFlow.Step.NO_CLIENT;
            primaryLabel = getString(noClient ? R.string.step_no_client : R.string.step_play);
            primaryEnabled = !noClient;
        } else if (lastTimedOut || partial) {
            primaryLabel = getString(R.string.ex_retry);
        } else {
            primaryLabel = getString(R.string.start_server);
        }
        Button primary = w.wide(UiKit.PRIMARY, primaryLabel, this::onPrimary);
        primary.setEnabled(primaryEnabled);
        actions.addView(primary);
        if (runtimeState.canStop(busy || accountDeleting || accountChanging || maintenanceRequested, playStep != 0, onlineServices)) {
            actions.addView(w.wide(UiKit.OUTLINE, getString(R.string.stop_server), () -> runTermuxStack(true)));
        }
        content.addView(actions);

        String account = null;
        int index = playerNames.indexOf(playerCurrent);
        if (index >= 0 && index < playerLabels.size()) account = playerLabels.get(index);
        content.addView(w.divider());
        content.addView(w.row(getString(R.string.set_account), account, pal.sub, w.chevronBox(),
            () -> go(Screen.ACCOUNT)));
        content.addView(w.divider());
        content.addView(w.row(getString(R.string.export_logs), null, pal.sub, w.iconBox(UiKit.Icon.TRAY, pal.sub),
            () -> go(Screen.EXPORT)));
        content.addView(w.divider());
        renderPinnedSettings();
    }

    private View thinBar(String key, float fraction) {
        UiKit.Progress bar = new UiKit.Progress(this, pal, 6);
        bar.set(key, fraction);
        if ("app".equals(key)) appProgress = bar;
        if ("dependency".equals(key)) dependencyProgress = bar;
        LinearLayout.LayoutParams params = w.params(Widgets.MATCH, w.dp(6), 4, 10);
        params.leftMargin = w.dp(20);
        params.rightMargin = w.dp(20);
        bar.setLayoutParams(params);
        return bar;
    }

    private void updateRuntimeProgress() {
        if (runtimeDetail != null) runtimeDetail.setText(updateDetail);
        if (runtimePercent != null) runtimePercent.setText(updateFraction >= 0 ? Math.round(updateFraction * 100) + "%" : "");
        if (runtimeChain != null) {
            if (fullScreenWizard) {
                String[] names = {getString(R.string.wiz_seg_termux), getString(R.string.wiz_seg_allow), getString(R.string.wiz_seg_paste), getString(R.string.wiz_seg_server)};
                runtimeChain.set(names, new int[] {UiKit.STATE_UP, UiKit.STATE_UP, UiKit.STATE_UP, UiKit.STATE_BOOT},
                    new float[] {-1f, -1f, -1f, updateFraction});
            } else {
                int stage = Math.max(0, updateStage);
                int[] states = new int[4];
                float[] fills = new float[4];
                for (int index = 0; index < 4; index++) {
                    states[index] = index < stage ? UiKit.STATE_UP : index == stage ? UiKit.STATE_BOOT : UiKit.STATE_OFF;
                    fills[index] = index == stage ? updateInStage : -1f;
                }
                runtimeChain.set(new String[] {getString(R.string.upd_seg_prepare), getString(R.string.upd_seg_download),
                    getString(R.string.upd_seg_unpack), getString(R.string.upd_seg_install)}, states, fills);
            }
        }
        if (runtimePhases != null) {
            String[] phases = {getString(R.string.wiz_ph_prepare), getString(R.string.wiz_ph_ubuntu), getString(R.string.wiz_ph_system),
                getString(R.string.wiz_ph_python), getString(R.string.wiz_ph_deploy)};
            for (int phase = 0; phase < phases.length; phase++) {
                int state = installPhase < 0 ? UiKit.STATE_OFF : phase < installPhase ? UiKit.STATE_UP : phase == installPhase ? UiKit.STATE_BOOT : UiKit.STATE_OFF;
                View old = runtimePhases.getChildAt(phase);
                if (old != null && !Integer.valueOf(state).equals(old.getTag())) {
                    View replacement = phaseRow(phases[phase], state);
                    replacement.setTag(state);
                    runtimePhases.removeViewAt(phase);
                    runtimePhases.addView(replacement, phase);
                }
            }
        }
    }

    private void renderWizard() {
        content.addView(w.topBar(getString(R.string.wiz_title), true, null, null, null, null));
        boolean installing = updatePhase != Phase.IDLE;
        int index;
        int titleRes;
        CharSequence hint;
        int currentState = UiKit.STATE_NOW;
        switch (wizardBase) {
            case TERMUX_MISSING: index = 0; titleRes = R.string.wiz_t_termux; hint = getString(R.string.step_termux_missing_hint); break;
            case TERMUX_PERMISSION: index = 1; titleRes = R.string.wiz_t_allow; hint = getString(R.string.step_termux_permission_hint); break;
            case TERMUX_BOOTSTRAP: index = 2; titleRes = R.string.wiz_t_paste; hint = getString(R.string.step_termux_bootstrap_hint); break;
            case TERMUX_CONFIRM: index = 2; titleRes = R.string.wiz_t_confirm; hint = getString(R.string.step_termux_confirm_hint); break;
            case RUNTIME: index = 3; titleRes = R.string.wiz_t_server; hint = getString(R.string.step_runtime_hint); break;
            default: index = 4; titleRes = R.string.wiz_t_noclient; hint = getString(R.string.step_no_client_hint); break;
        }
        boolean failedView = false;
        if (setupFinished) {
            index = 4;
            titleRes = R.string.wiz_t_ready;
            hint = getString(R.string.step_play_hint);
        } else if (installing) {
            index = 3;
            titleRes = R.string.wiz_t_install;
            hint = updatePhase == Phase.INSTALLING ? updateDetail : getString(R.string.checking_server);
            currentState = UiKit.STATE_BOOT;
        } else if (setupFailed) {
            index = 3;
            // This is the first install: "update failed" would name something the player never started.
            titleRes = R.string.wiz_t_install_failed;
            hint = errorText == null ? "" : errorText;
            currentState = UiKit.STATE_BAD;
            failedView = true;
        }
        UiKit.Band band = new UiKit.Band(this, pal);
        band.setPadding(w.dp(20), w.dp(26), w.dp(20), w.dp(40));
        band.addView(w.headline(getString(titleRes)));
        TextView hintView = w.paragraph(hint, failedView ? pal.bad : pal.sub);
        if (updatePhase == Phase.INSTALLING) runtimeDetail = hintView;
        band.addView(hintView, w.params(Widgets.MATCH, Widgets.WRAP, 10, 0));
        UiKit.Chain chain = new UiKit.Chain(this, pal);
        if (updatePhase == Phase.INSTALLING) runtimeChain = chain;
        String[] names = {getString(R.string.wiz_seg_termux), getString(R.string.wiz_seg_allow), getString(R.string.wiz_seg_paste), getString(R.string.wiz_seg_server)};
        int[] states = new int[4];
        for (int segment = 0; segment < 4; segment++) {
            states[segment] = segment < index ? UiKit.STATE_UP : segment == index ? currentState : UiKit.STATE_OFF;
        }
        float[] fills = {-1f, -1f, -1f, installing && updatePhase == Phase.INSTALLING ? updateFraction : -1f};
        chain.set(names, states, fills);
        band.addView(chain, w.params(Widgets.MATCH, Widgets.WRAP, 22, 0));
        content.addView(band, w.params(Widgets.MATCH, Widgets.WRAP, 8, 0));

        LinearLayout body = padded(14);
        if (installing) {
            runtimePhases = body;
            String[] phases = {getString(R.string.wiz_ph_prepare), getString(R.string.wiz_ph_ubuntu), getString(R.string.wiz_ph_system),
                getString(R.string.wiz_ph_python), getString(R.string.wiz_ph_deploy)};
            for (int phase = 0; phase < phases.length; phase++) {
                int state = installPhase < 0 ? UiKit.STATE_OFF : phase < installPhase ? UiKit.STATE_UP : phase == installPhase ? UiKit.STATE_BOOT : UiKit.STATE_OFF;
                body.addView(phaseRow(phases[phase], state));
            }
        } else if (setupFinished) {
            body.addView(w.wide(UiKit.PRIMARY, getString(R.string.wiz_start), () -> {
                setupFinished = false;
                notice = null;
                refreshWizard();
            }));
        } else if (setupFailed) {
            // A phone that cannot run the server gets no "Try again": it would only fail the same way.
            if (errorText == null || !errorText.startsWith(getString(R.string.err_device_abi))) {
                body.addView(w.wide(UiKit.PRIMARY, getString(R.string.ex_retry), () -> {
                    setupFailed = false;
                    errorText = null;
                    requestRuntimeUpdate();
                }));
            }
            body.addView(w.wide(UiKit.OUTLINE, getString(R.string.export_logs), () -> go(Screen.EXPORT)));
        } else {
            if (wizardBase == SetupFlow.Step.TERMUX_BOOTSTRAP) {
                TextView command = w.mono(SetupFlow.BOOTSTRAP_COMMAND, 11, pal.sub);
                command.setPadding(w.dp(12), w.dp(10), w.dp(12), w.dp(10));
                command.setBackground(UiKit.rect(pal.tonal, w.dp(pal.asc ? 2 : 6), 0, 0));
                body.addView(command, w.params(Widgets.MATCH, Widgets.WRAP, 0, 14));
            }
            String label = dependencyBusy ? dependencyStatus
                : wizardBase == SetupFlow.Step.NO_CLIENT ? getString(R.string.wiz_recheck) : stripNumber(getString(wizardStep.labelRes));
            Button primary = w.wide(UiKit.PRIMARY, label, this::onWizard);
            if (dependencyBusy) dependencyButton = primary;
            primary.setEnabled(!dependencyBusy && (wizardStep != SetupFlow.Step.TERMUX_MISSING || canInstallAppUpdate()));
            body.addView(primary);
            if (dependencyBusy) body.addView(thinBar("dependency", dependencyFraction), w.params(Widgets.MATCH, w.dp(6), 0, 10));
            else if (errorText != null) {
                // A failed download or permission step says why right under the button that retries it.
                TextView error = w.paragraph(errorText, pal.bad);
                body.addView(error, w.params(Widgets.MATCH, Widgets.WRAP, 12, 0));
                addErrorFix(body, error);
            }
            if (wizardBase == SetupFlow.Step.TERMUX_CONFIRM) {
                body.addView(w.wide(UiKit.OUTLINE, getString(R.string.wiz_recopy), this::copyBootstrap));
            }
            if (!dependencyBusy) {
                Button skip = w.button(UiKit.LINK, getString(R.string.skip_setup), () -> {
                    if (wizardBase == SetupFlow.Step.NO_CLIENT) noClientDismissed = true;
                    else getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("setupSkipped", true).apply();
                    refreshWizard();
                });
                LinearLayout.LayoutParams skipParams = w.params(Widgets.WRAP, w.dp(48), 6, 0);
                skipParams.gravity = Gravity.CENTER_HORIZONTAL;
                body.addView(skip, skipParams);
            }
        }
        content.addView(body);
    }

    private static String stripNumber(String label) {
        return label.replaceFirst("^\\d+\\s*[·.]\\s*", "");
    }

    private View phaseRow(String label, int state) {
        LinearLayout row = new LinearLayout(this);
        row.setGravity(Gravity.CENTER_VERTICAL);
        row.setMinimumHeight(w.dp(44));
        row.addView(new UiKit.Mark(this, pal, state));
        LinearLayout.LayoutParams params = w.params(Widgets.WRAP, Widgets.WRAP);
        params.leftMargin = w.dp(14);
        row.addView(w.text(label, 15, state == UiKit.STATE_OFF ? pal.sub : pal.ink), params);
        return row;
    }

    private SharedPreferences homeShortcuts() {
        SharedPreferences prefs = getSharedPreferences("home-shortcuts", MODE_PRIVATE);
        String previous = Screen.CLIENT_CDN.name();
        if (prefs.contains(previous)) {
            SharedPreferences.Editor edit = prefs.edit().remove(previous);
            if (prefs.getBoolean(previous, false)) edit.putBoolean(Screen.CLIENT_CHECK.name(), true);
            edit.apply();
        }
        return prefs;
    }

    private void renderPinnedSettings() {
        LinearLayout panel = w.column();
        fillPinnedSettings(panel);
        content.addView(panel);
    }

    private void fillPinnedSettings(LinearLayout panel) {
        panel.removeAllViews();
        SharedPreferences prefs = homeShortcuts();
        for (HomeSetting setting : HomeSetting.values()) {
            if (!prefs.getBoolean(setting.screen.name(), false)) continue;
            View row = w.row(getString(setting.title), null, pal.sub, w.chevronBox(),
                () -> go(setting.screen));
            panel.addView(shortcutSwipe(setting, row, true, () -> fillPinnedSettings(panel)));
            panel.addView(w.divider());
        }
    }

    private View settingShortcut(HomeSetting setting, CharSequence detail) {
        FrameLayout slot = new FrameLayout(this);
        fillSettingShortcut(slot, setting, detail);
        return slot;
    }

    private void fillSettingShortcut(FrameLayout slot, HomeSetting setting, CharSequence detail) {
        boolean pinned = homeShortcuts().getBoolean(setting.screen.name(), false);
        View trailing = pinned ? w.trailingGroup(w.dot(pal.brand), w.chevronBox()) : w.chevronBox();
        View row = w.row(getString(setting.title), detail, pal.sub, trailing, () -> go(setting.screen));
        slot.removeAllViews();
        slot.addView(shortcutSwipe(setting, row, pinned, () -> fillSettingShortcut(slot, setting, detail)),
            new FrameLayout.LayoutParams(Widgets.MATCH, Widgets.WRAP));
    }

    private View shortcutSwipe(HomeSetting setting, View row, boolean pinned, Runnable refresh) {
        return new SwipeRow(this, pal, w, row,
            getString(pinned ? R.string.home_shortcut_remove : R.string.home_shortcut_add), null, () -> {
                homeShortcuts().edit().putBoolean(setting.screen.name(), !pinned).apply();
                row.post(() -> {
                    if (!destroyed && row.isAttachedToWindow()) refresh.run();
                });
            }, true);
    }

    private void renderSettings() {
        addSubScreenBar(getString(R.string.settings));
        content.addView(w.section(getString(R.string.settings_game_group)));
        content.addView(settingShortcut(HomeSetting.FILES, null));
        content.addView(w.divider());
        SharedPreferences mods = getSharedPreferences("client-mods", MODE_PRIVATE);
        List<String> enabled = new ArrayList<>();
        if (mods.getBoolean("gm", false)) enabled.add(getString(R.string.gm_menu));
        if (mods.getBoolean("lua", false)) enabled.add(getString(R.string.lua_mods));
        content.addView(settingShortcut(HomeSetting.MODS, enabled.isEmpty() ? null : String.join(" · ", enabled)));

        content.addView(w.divider());
        content.addView(w.section(getString(R.string.settings_connection_group)));
        String destination = selectedRegion().name;
        if (customServer()) destination += " · " + getSharedPreferences("public-server", MODE_PRIVATE).getString("address", "");
        content.addView(settingShortcut(HomeSetting.CONNECTION, destination));

        content.addView(w.divider());
        content.addView(w.section(getString(R.string.settings_launcher_group)));
        content.addView(settingShortcut(HomeSetting.DISPLAY, themeLabel(Palette.theme(this)) + " · " + languageLabel()));
        content.addView(w.divider());
        content.addView(settingShortcut(HomeSetting.UPDATES, updateSummary()));
        content.addView(w.divider());
        content.addView(settingShortcut(HomeSetting.DIAGNOSTICS, null));
        content.addView(w.divider());
        LinearLayout hint = padded(12);
        hint.addView(w.paragraph(getString(R.string.home_shortcut_hint), pal.sub));
        content.addView(hint);
    }

    private String updateSummary() {
        if (appUpdating) return getString(R.string.downloading);
        if (InstallResultReceiver.pending(this)) return getString(R.string.progress_install);
        if (updatePhase == Phase.INSTALLING) return updateDetail;
        if (runtimeMetadataChecking || updatePhase != Phase.IDLE) return getString(R.string.checking_server);
        if (updateChecking) return getString(R.string.progress_check);
        if (availableTag != null) return getString(R.string.update_available, UpdateChecker.versionOfTag(availableTag), currentVersion());
        if (runtimeOutdated()) return getString(R.string.update_server, currentVersion());
        if (updateCheckFailed) return getString(R.string.update_check_failed);
        return getString(updateChecked ? R.string.up_to_date : R.string.update_unchecked);
    }

    private boolean canInstallAppUpdate() {
        ApkResourceSwap.Job swap = ApkResourceSwap.get(this);
        return !appUpdating && !dependencyBusy && !officialApkWorking && !localApkWorking
            && (swap == null || ApkResourceSwap.RESTORE_FAILED.equals(swap.phase())) && officialApkState().getInt("session", -1) < 0
            && !InstallResultReceiver.pending(this);
    }

    private void renderUpdateActions() {
        if (availableTag != null) {
            int label = appUpdating ? R.string.downloading : InstallResultReceiver.pending(this) ? R.string.progress_install : R.string.update_action;
            Button action = w.small(getString(label), this::installAppUpdate);
            action.setEnabled(canInstallAppUpdate());
            content.addView(w.row(getString(R.string.update_available, UpdateChecker.versionOfTag(availableTag), currentVersion()), null, pal.sub, action, null));
        }
        if (appUpdating) content.addView(thinBar("app", appFraction));
        if (runtimeOutdated() && updatePhase == Phase.IDLE) {
            Button action = w.small(getString(runtimeMetadataChecking ? R.string.checking_server : R.string.update_action), this::requestRuntimeUpdate);
            action.setEnabled(startDeadline == 0 && !runtimeMetadataChecking && unBusy == 0 && !maintenanceRequested && !accountChanging);
            UpdateChecker.ServerBuild build = cachedServerBuild();
            String revision = build == null ? null : getString(R.string.server_revision, build.commit.substring(0, 12));
            content.addView(w.row(getString(R.string.update_server, currentVersion()), revision, pal.sub, action, null));
        }
    }

    private void renderUpdates() {
        addSubScreenBar(getString(R.string.set_update));
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        String runtime = setup.getString("runtimeVersion", "");
        String appVersion = currentVersion();
        String version = runtime.isEmpty() || runtime.equals(appVersion) ? appVersion : appVersion + " · " + runtime;
        String revision = setup.getString("serverRevision", "");
        if (revision.matches("[0-9a-f]{40}")) version += " · " + getString(R.string.server_revision, revision.substring(0, 12));
        LinearLayout panel = padded(20);
        String detail = version;
        if ((availableTag == null && !runtimeOutdated()) || updateChecking || updatePhase != Phase.IDLE || updateCheckFailed) {
            detail += "\n" + (updateCheckFailed && !updateChecking ? getString(R.string.update_check_failed) : updateSummary());
        }
        long lastSuccess = getSharedPreferences("app-update", MODE_PRIVATE).getLong("lastSuccess", 0);
        if (lastSuccess > 0) detail += "\n" + getString(R.string.update_last_success,
            java.text.DateFormat.getDateTimeInstance().format(new Date(lastSuccess)));
        panel.addView(w.paragraph(detail, pal.ink), w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        Button check = w.wide(UiKit.OUTLINE, getString(R.string.settings_check_updates), () -> checkUpdates(true));
        check.setEnabled(!updateChecking && !appUpdating && !runtimeMetadataChecking && updatePhase == Phase.IDLE);
        panel.addView(check);
        content.addView(panel);
        renderUpdateActions();
    }

    private String outboundProxy() {
        return OutboundProxy.normalize(getSharedPreferences("outbound-proxy", MODE_PRIVATE).getString("url", ""));
    }

    /**
     * Whether the running stack was started with the proxy now saved. A changed proxy then counts as not ready, so the
     * next PLAY restarts the server with it instead of the user having to remember a restart.
     */
    private boolean outboundProxyApplied() {
        SharedPreferences saved = getSharedPreferences("outbound-proxy", MODE_PRIVATE);
        if (!saved.contains("applied")) return true;
        return saved.getString("applied", "").equals(outboundProxy());
    }

    private void showOutboundProxyDialog() {
        LinearLayout body = w.column();
        TextView note = w.paragraph(getString(R.string.outbound_proxy_note), pal.sub);
        note.setPadding(0, w.dp(12), 0, w.dp(12));
        body.addView(note);
        EditText field = accountField(getString(R.string.outbound_proxy_hint));
        field.setContentDescription(getString(R.string.outbound_proxy));
        field.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        field.setText(getSharedPreferences("outbound-proxy", MODE_PRIVATE).getString("url", ""));
        body.addView(field);
        showDialog(getString(R.string.outbound_proxy), body, getString(R.string.outbound_save), () -> {
            String value = OutboundProxy.normalize(field.getText().toString());
            if (value == null) {
                field.setError(getString(R.string.outbound_proxy_invalid));
                return false;
            }
            getSharedPreferences("outbound-proxy", MODE_PRIVATE).edit().putString("url", value).apply();
            render();
            return true;
        }, true, pal.ink);
    }

    private String themeLabel(String theme) {
        switch (theme) {
            case Palette.THEME_DARK: return getString(R.string.theme_dark);
            case Palette.THEME_LIGHT: return getString(R.string.theme_light);
            case Palette.THEME_ASC: return getString(R.string.theme_asc);
            default: return getString(R.string.theme_system);
        }
    }

    private String languageLabel() {
        String tag = Palette.prefs(this).getString("lang", "");
        for (int index = 1; index < LANGUAGE_TAGS.length; index++) {
            if (LANGUAGE_TAGS[index].equals(tag)) return LANGUAGE_NAMES[index];
        }
        return getString(R.string.theme_system);
    }

    private record ClientProgress(int label, int done, int total, long received, long bytes, long rate, long eta) { }

    private String clientCdnJob;
    private ClientProgress clientCdnProgress;
    private long clientCdnProgressUpdated;
    private boolean clientCdnRateStale;
    private long clientCdnProgressRequested;
    private final Runnable clientCdnProgressPoll = this::pollClientCdnProgress;
    private String clientCdnWorking;
    private boolean distributionLoading;
    private record ClientNotice(String region, String message, boolean error) { }

    private ClientNotice clientCdnNotice;
    private ClientNotice clientAuditNotice;
    private String clientCdnApplying;
    private String pendingCdnApply;
    private String pendingCdnOperation;
    private String clientCdnOperation;
    private String clientCdnFreshRegion;
    private String clientAuditRegion;
    private String clientAuditPlan;
    private long clientAuditBytes;

    private SharedPreferences clientCdnPrefs() {
        return getSharedPreferences("official-cdn", MODE_PRIVATE);
    }

    private int startupRegion(int saved) {
        String[] names = new String[REGIONS.length];
        for (int index = 0; index < REGIONS.length; index++) names[index] = REGIONS[index].name;
        return ClientPackages.startupRegion(names, installedClients(), saved);
    }

    private void renderClientManagement() {
        addSubScreenBar(getString(R.string.client_manage_title));
        RegionProfile region = selectedRegion();
        boolean installedGame = installed(clientPackage(region));
        boolean busy = clientCdnApplying != null || clientCdnWorking != null;

        content.addView(w.section(getString(R.string.client_manage_files)));
        LinearLayout files = padded(8);
        files.addView(w.paragraph(getString(installedGame ? R.string.client_manage_check_help
            : R.string.client_cdn_install_first), pal.sub), w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        addClientNotice(files, region, true);
        if (installedGame) {
            boolean repair = clientAuditPlan != null && region.name.equals(clientAuditRegion);
            if (repair) {
                String size = android.text.format.Formatter.formatFileSize(this, clientAuditBytes);
                files.addView(w.paragraph(getString(R.string.client_audit_repair_size, size), pal.sub),
                    w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
            }
            Button next = w.wide(UiKit.PRIMARY, getString(repair ? R.string.client_audit_repair : R.string.client_manage_quick),
                () -> runClientCdn(region, repair ? "repair" : "quick"));
            next.setEnabled(!busy);
            files.addView(next);
            if (!busy) {
                files.addView(w.wide(UiKit.LINK, getString(R.string.client_manage_deep),
                    () -> runClientCdn(region, "check")));
            }
        }
        Button download = w.wide(installedGame ? UiKit.LINK : UiKit.PRIMARY,
            distributionLoading ? getString(R.string.progress_check) : getString(R.string.client_cdn_open), () -> openClientDistribution(region));
        download.setEnabled(!distributionLoading);
        files.addView(download);
        content.addView(files);
        content.addView(w.divider());
        Button local = w.wide(UiKit.LINK, getString(localApkWorking
            ? R.string.local_apk_preparing : R.string.local_apk_patch),
            () -> chooseGameApks(clientPackage(region), true));
        ApkResourceSwap.Job swap = ApkResourceSwap.get(this);
        boolean swapBusy = swap != null && !ApkResourceSwap.AWAIT_APK.equals(swap.phase())
            && !ApkResourceSwap.RESTORE_FAILED.equals(swap.phase());
        if (swap != null) {
            int hint = switch (swap.phase()) {
                case ApkResourceSwap.HOLD -> R.string.apk_resources_holding;
                case ApkResourceSwap.AWAIT_APK -> R.string.apk_resources_install_needed;
                case ApkResourceSwap.RESTORE -> R.string.apk_resources_restoring;
                case ApkResourceSwap.RESTORE_FAILED -> R.string.apk_resources_restore_failed;
                default -> R.string.apk_resources_held;
            };
            content.addView(w.paragraph(getString(hint), pal.sub),
                w.params(Widgets.MATCH, Widgets.WRAP, 0, 8));
        }
        boolean canSelectApk = !busy && !swapBusy && !officialApkWorking && !appUpdating && !dependencyBusy
            && !InstallResultReceiver.pending(this);
        local.setEnabled(canSelectApk);
        content.addView(local);
        Button official = w.wide(UiKit.LINK, getString(R.string.official_apk_restore),
            () -> chooseGameApks(clientPackage(region), false));
        official.setEnabled(canSelectApk);
        content.addView(official);

        content.addView(w.divider());
        content.addView(w.section(getString(R.string.client_manage_updates, region.name)));
        LinearLayout updates = padded(8);
        if (!installedGame) {
            updates.addView(w.paragraph(getString(R.string.client_cdn_install_first), pal.sub));
            content.addView(updates);
            return;
        }
        updates.addView(w.paragraph(getString(R.string.client_manage_update_help), pal.sub),
            w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        addClientNotice(updates, region, false);

        SharedPreferences prefs = clientCdnPrefs();
        String prefix = region.name + ".";
        String live = prefs.getString(prefix + "live", "");
        boolean fresh = region.name.equals(clientCdnFreshRegion);
        if (fresh && !live.isEmpty()) {
            String unavailable = getString(R.string.client_cdn_unavailable);
            updates.addView(w.paragraph(getString(R.string.client_cdn_summary, live,
                prefs.getString(prefix + "preload", unavailable), prefs.getString(prefix + "launch", unavailable)),
                pal.sub), w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        }
        int label = region.name.equals(clientCdnWorking)
            ? R.string.client_manage_preload_check : R.string.client_manage_preload_start;
        Button update = w.wide(UiKit.TONAL, getString(label), () -> fetchClientCdn(region));
        update.setEnabled(!busy && swap == null && !officialApkWorking && !modBusy);
        updates.addView(update);
        content.addView(updates);
        scheduleClientCdnProgress();
    }

    private SharedPreferences officialApkState() {
        return getSharedPreferences("official-apk", MODE_PRIVATE);
    }

    private void chooseGameApks(String requestedPackage, boolean localPatch) {
        if (officialApkWorking || appUpdating || dependencyBusy || modBusy || clientCdnApplying != null || InstallResultReceiver.pending(this)) return;
        ApkResourceSwap.Job swap = ApkResourceSwap.get(this);
        String packageName = swap == null ? requestedPackage : swap.packageName();
        if (swap != null) {
            if (!ClientPackages.region(packageName).equals(ClientPackages.region(requestedPackage))) {
                Toast.makeText(this, R.string.apk_resources_other, Toast.LENGTH_LONG).show();
                return;
            }
            if (ApkResourceSwap.RESTORE_FAILED.equals(swap.phase())) {
                startResourceRestore(swap);
                return;
            }
            if (!ApkResourceSwap.AWAIT_APK.equals(swap.phase())) return;
        }
        int waiting = officialApkState().getInt("session", -1);
        if (waiting >= 0) {
            String waitingPackage = officialApkState().getString("package", "");
            if (!waitingPackage.isEmpty() && OfficialApkInstaller.installed(this, waitingPackage) == null &&
                    getPackageManager().getPackageInstaller().getSessionInfo(waiting) != null) {
                try {
                    OfficialApkInstaller.commit(this, waiting, waitingPackage);
                    return;
                } catch (IOException | RuntimeException error) {
                    android.util.Log.w("CradleApkSwap", "Cannot resume prepared APK", error);
                }
            }
            OfficialApkInstaller.abandon(this, waiting);
            officialApkState().edit().clear().apply();
        }
        officialApkState().edit().remove("staged").apply();
        if (!getPackageManager().canRequestPackageInstalls()) {
            Toast.makeText(this, R.string.allow_install_return, Toast.LENGTH_LONG).show();
            getSharedPreferences("setup", MODE_PRIVATE).edit()
                .putString("installAfterAllow", (localPatch ? "local-apk:" : "official-apk:") + requestedPackage).apply();
            openSafely(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + getPackageName())));
            return;
        }
        String signer = OfficialApkInstaller.knownSigner(packageName);
        // No certificate to type when Google Play installed the game (Play only installs the publisher's build),
        // or when this phone already prepared that game with a certificate the user gave once.
        if (signer.isEmpty()) signer = OfficialApkInstaller.storeSigner(this, packageName);
        if (signer.isEmpty()) signer = officialSigners().getString(packageName, "");
        if (!signer.isEmpty()) {
            // The official game is already on the phone: patch its own APK files, nothing to find or pick.
            List<Uri> own = localPatch ? installedOfficialApks(packageName, signer) : List.of();
            if (!own.isEmpty()) {
                record("Local APK from the installed game: " + own.size() + " file(s)");
                stageGameApks(packageName, signer, true, own, true);
                return;
            }
            openOfficialApkPicker(packageName, signer, localPatch);
            return;
        }
        if (localPatch) {
            // A game installed from outside Google Play (an APK site, another store) has no certificate the launcher
            // knows, and nobody can be expected to type one. Patching it in place adds nothing the phone does not
            // already run, so its own certificate is the reference; it is not remembered for official APKs.
            String own = OfficialApkInstaller.installedSigner(this, packageName);
            List<Uri> files = own.isEmpty() ? List.of() : installedOfficialApks(packageName, own);
            if (!files.isEmpty()) {
                record("Local APK from the installed game (not from Google Play): " + files.size() + " file(s)");
                stageGameApks(packageName, own, true, files, false);
                return;
            }
        }
        EditText fingerprint = accountField(getString(R.string.official_apk_fingerprint));
        showDialog(getString(R.string.official_apk_verify_title), fingerprint, getString(R.string.official_apk_select), () -> {
            String value = fingerprint.getText().toString().trim().replace(":", "");
            if (!value.matches("[a-fA-F0-9]{64}")) {
                fingerprint.setError(getString(R.string.official_apk_fingerprint_invalid));
                return false;
            }
            openOfficialApkPicker(packageName, value, localPatch);
            return true;
        }, true, pal.ink);
    }

    private void openOfficialApkPicker(String packageName, String signer, boolean localPatch) {
        officialApkState().edit().putString("package", packageName).putString("signer", signer)
            .putBoolean("localPatch", localPatch).commit();
        Intent picker = new Intent(Intent.ACTION_OPEN_DOCUMENT)
            .addCategory(Intent.CATEGORY_OPENABLE)
            .setType("*/*")
            .putExtra(Intent.EXTRA_ALLOW_MULTIPLE, true);
        try {
            startActivityForResult(picker, OFFICIAL_APK_REQUEST);
        } catch (android.content.ActivityNotFoundException error) {
            officialApkState().edit().clear().apply();
            Toast.makeText(this, R.string.official_apk_prepare_failed, Toast.LENGTH_LONG).show();
        }
    }

    private void prepareOfficialApks(Intent result) {
        SharedPreferences preferences = officialApkState();
        String packageName = preferences.getString("package", "");
        String signer = preferences.getString("signer", "");
        boolean localPatch = preferences.getBoolean("localPatch", false);
        preferences.edit().clear().apply();
        if (result == null || packageName.isEmpty() || signer.isEmpty()) return;
        List<Uri> files = new ArrayList<>();
        android.content.ClipData clip = result.getClipData();
        if (clip != null && clip.getItemCount() <= 64) {
            for (int i = 0; i < clip.getItemCount(); i++) {
                Uri uri = clip.getItemAt(i).getUri();
                if (uri != null && !files.contains(uri)) files.add(uri);
            }
        } else if (clip == null && result.getData() != null) {
            files.add(result.getData());
        }
        if (files.isEmpty()) return;
        stageGameApks(packageName, signer, localPatch, files, true);
    }

    /** The installed game's base and split APK files, when that copy is signed with {@code signer}; else empty. */
    private List<Uri> installedOfficialApks(String packageName, String signer) {
        android.content.pm.PackageInfo current = OfficialApkInstaller.installed(this, packageName);
        try {
            if (current == null || current.applicationInfo == null || !OfficialApkInstaller.hasSigner(current, signer)) {
                return List.of();
            }
        } catch (IOException unreadable) {
            return List.of();
        }
        List<Uri> files = new ArrayList<>();
        android.content.pm.ApplicationInfo app = current.applicationInfo;
        if (app.sourceDir == null || !new java.io.File(app.sourceDir).canRead()) return List.of();
        files.add(Uri.fromFile(new java.io.File(app.sourceDir)));
        if (app.splitSourceDirs != null) {
            for (String split : app.splitSourceDirs) {
                if (split == null || !new java.io.File(split).canRead()) return List.of();
                files.add(Uri.fromFile(new java.io.File(split)));
            }
        }
        return files;
    }

    private void stageGameApks(String packageName, String signer, boolean localPatch, List<Uri> files, boolean remember) {
        officialApkWorking = true;
        localApkWorking = localPatch;
        render();
        executeIfActive(updateExecutor, () -> {
            OfficialApkInstaller.Plan plan;
            try {
                plan = OfficialApkInstaller.stage(getApplicationContext(), packageName, files, signer, localPatch);
            } catch (IOException | RuntimeException error) {
                String detail = ErrorHints.describe(error);
                postIfActive(() -> {
                    officialApkWorking = false;
                    localApkWorking = false;
                    record((localPatch ? "Local APK preparation failed: " : "Official APK preparation failed: ") + detail);
                    int reason = ErrorHints.officialApk(detail);
                    if (reason == R.string.official_apk_prepare_failed && localPatch) reason = R.string.local_apk_prepare_failed;
                    // A dialog, not a toast: the reason is two sentences. The exception is in the log above, for support.
                    showDialog(getString(R.string.official_apk_failed_title), getString(reason),
                        getString(R.string.ok), null, false);
                    render();
                });
                return;
            }
            if (remember) officialSigners().edit().putString(packageName, signer).apply();
            offerOfficialInstall(plan);
        });
    }

    /** The official certificate per game package, kept once an APK set signed with it was prepared. */
    private SharedPreferences officialSigners() {
        return getSharedPreferences("official-apk-signers", MODE_PRIVATE);
    }

    private synchronized void offerOfficialInstall(OfficialApkInstaller.Plan plan) {
        if (destroyed) {
            OfficialApkInstaller.abandon(getApplicationContext(), plan.sessionId());
            return;
        }
        officialPreparedSession = plan.sessionId();
        officialApkState().edit().putInt("staged", plan.sessionId()).apply();
        ui.post(() -> {
            if (!destroyed) confirmOfficialInstall(plan);
        });
    }

    private void confirmOfficialInstall(OfficialApkInstaller.Plan plan) {
        boolean[] accepted = {false};
        localApkWorking = false;
        int body = plan.localPatch()
            ? (plan.needsUninstall() ? R.string.local_apk_remove_warning : R.string.local_apk_install_confirmation)
            : (plan.needsUninstall() ? R.string.official_apk_remove_warning : R.string.official_apk_install_confirmation);
        TextView message = w.paragraph(getString(body, plan.packageName()), pal.sub);
        message.setPadding(0, w.dp(12), 0, w.dp(8));
        if (plan.needsUninstall()) {
            message.setText(getString(R.string.apk_resources_replace_confirm, plan.packageName()));
        }
        Dialog dialog = showDialog(getString(plan.localPatch() ? R.string.local_apk_patch : R.string.official_apk_restore), message,
            getString(plan.needsUninstall() ? R.string.official_apk_remove : R.string.official_apk_install), () -> {
                accepted[0] = startOfficialInstall(plan);
                return true;
            }, true, plan.needsUninstall() ? pal.bad : pal.ink, false);
        dialog.setOnDismissListener(ignored -> {
            if (!accepted[0]) {
                OfficialApkInstaller.abandon(this, plan.sessionId());
                officialPreparedSession = -1;
                officialApkState().edit().remove("staged").apply();
                officialApkWorking = false;
                if (!destroyed) render();
            }
        });
    }

    private boolean startOfficialInstall(OfficialApkInstaller.Plan plan) {
        if (modBusy || clientCdnApplying != null) return false;
        if (!getPackageManager().canRequestPackageInstalls()) {
            Toast.makeText(this, R.string.allow_install, Toast.LENGTH_LONG).show();
            return false;
        }
        if (!plan.matches(OfficialApkInstaller.installed(this, plan.packageName()))) {
            Toast.makeText(this, R.string.official_apk_package_changed, Toast.LENGTH_LONG).show();
            return false;
        }
        ApkResourceSwap.Job existing = ApkResourceSwap.get(this);
        if (existing != null && (!existing.packageName().equals(plan.packageName()) ||
                !ApkResourceSwap.AWAIT_APK.equals(existing.phase()) || plan.needsUninstall())) {
            Toast.makeText(this, R.string.apk_resources_other, Toast.LENGTH_LONG).show();
            return false;
        }
        if (plan.needsUninstall() && checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            Toast.makeText(this, R.string.apk_resources_permission, Toast.LENGTH_LONG).show();
            requestPermissions(new String[] {TERMUX_RUN_PERMISSION}, TERMUX_MOD_PERMISSION_REQUEST);
            return false;
        }
        try {
            if (plan.needsUninstall()) {
                if (!ApkResourceSwap.start(this, plan, ApkResourceSwap.HOLD) ||
                        !ApkResourceSwap.run(this, ApkResourceSwap.get(this), ApkResourceSwap.HOLD)) {
                    ApkResourceSwap.clear(this);
                    Toast.makeText(this, R.string.apk_resources_hold_failed, Toast.LENGTH_LONG).show();
                    return false;
                }
            } else {
                if (existing != null && !ApkResourceSwap.start(this, plan, ApkResourceSwap.INSTALL)) {
                    throw new IOException("Cannot save resource restore state");
                }
                OfficialApkInstaller.commit(this, plan.sessionId(), plan.packageName());
            }
            officialPreparedSession = -1;
            officialApkState().edit().remove("staged").apply();
            officialApkWorking = false;
            ui.removeCallbacks(apkResourcePoll);
            ui.post(apkResourcePoll);
            render();
            return true;
        } catch (IOException | RuntimeException error) {
            if (existing != null) ApkResourceSwap.set(this, existing, ApkResourceSwap.AWAIT_APK, 0);
            Toast.makeText(this, R.string.official_apk_prepare_failed, Toast.LENGTH_LONG).show();
            return false;
        }
    }

    private void beginUninstallAfterHold(ApkResourceSwap.Job job) {
        if (!job.original(OfficialApkInstaller.installed(this, job.packageName())) ||
                !getPackageManager().canRequestPackageInstalls()) {
            OfficialApkInstaller.abandon(this, job.sessionId());
            ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE, 0);
            return;
        }
        try {
            if (!ApkResourceSwap.set(this, job, ApkResourceSwap.UNINSTALL, 0)) {
                throw new IOException("Cannot save uninstall state");
            }
            Intent uninstall = new Intent(Intent.ACTION_UNINSTALL_PACKAGE, Uri.parse("package:" + job.packageName()));
            uninstall.putExtra(Intent.EXTRA_RETURN_RESULT, true);
            uninstallPromptActive = true;
            startActivityForResult(uninstall, OFFICIAL_UNINSTALL_REQUEST);
        } catch (IOException | RuntimeException error) {
            uninstallPromptActive = false;
            OfficialApkInstaller.abandon(this, job.sessionId());
            ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE, 0);
        }
    }

    private void completeOfficialUninstall(int resultCode) {
        uninstallPromptActive = false;
        ApkResourceSwap.Job job = ApkResourceSwap.get(this);
        if (job == null || !ApkResourceSwap.UNINSTALL.equals(job.phase())) return;
        try {
            if (resultCode != RESULT_OK || OfficialApkInstaller.installed(this, job.packageName()) != null) {
                OfficialApkInstaller.abandon(this, job.sessionId());
                ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE, 0);
            } else {
                if (!ApkResourceSwap.set(this, job, ApkResourceSwap.INSTALL, 0)) {
                    throw new IOException("Cannot save install state");
                }
                OfficialApkInstaller.commit(this, job.sessionId(), job.packageName());
            }
        } catch (IOException | RuntimeException error) {
            OfficialApkInstaller.abandon(this, job.sessionId());
            ApkResourceSwap.set(this, job, ApkResourceSwap.AWAIT_APK, 0);
            Toast.makeText(this, R.string.official_apk_prepare_failed, Toast.LENGTH_LONG).show();
        }
        ui.removeCallbacks(apkResourcePoll);
        ui.post(apkResourcePoll);
        render();
    }

    private void resumeApkResources() {
        ApkResourceSwap.Job job = ApkResourceSwap.get(this);
        if (!visible || job == null || ApkResourceSwap.running(this, job)) return;
        if (ApkResourceSwap.HELD.equals(job.phase())) {
            beginUninstallAfterHold(job);
        } else if (ApkResourceSwap.UNINSTALL.equals(job.phase())) {
            boolean installed = OfficialApkInstaller.installed(this, job.packageName()) != null;
            switch (ApkResourceSwap.afterUninstall(installed, uninstallPromptActive, hasWindowFocus())) {
                case INSTALL -> completeOfficialUninstall(RESULT_OK);
                case RESTORE -> completeOfficialUninstall(RESULT_CANCELED);
                case WAIT -> { }
            }
        } else if (ApkResourceSwap.RESTORE.equals(job.phase())) {
            startResourceRestore(job);
        } else if (ApkResourceSwap.HOLD.equals(job.phase())) {
            OfficialApkInstaller.abandon(this, job.sessionId());
            startResourceRestore(job);
        } else if (ApkResourceSwap.INSTALL.equals(job.phase())) {
            try {
                if (job.canRestore(OfficialApkInstaller.installed(this, job.packageName()))) {
                    startResourceRestore(job);
                } else if (getPackageManager().getPackageInstaller().getSessionInfo(job.sessionId()) == null) {
                    ApkResourceSwap.set(this, job, ApkResourceSwap.AWAIT_APK, 0);
                    render();
                }
            } catch (IOException error) {
                ApkResourceSwap.set(this, job, ApkResourceSwap.AWAIT_APK, 0);
                render();
            }
        }
    }

    private void startResourceRestore(ApkResourceSwap.Job job) {
        try {
            if (!job.canRestore(OfficialApkInstaller.installed(this, job.packageName()))) {
                ApkResourceSwap.set(this, job, ApkResourceSwap.AWAIT_APK, 0);
                render();
                return;
            }
            if (ApkResourceSwap.run(this, job, ApkResourceSwap.RESTORE)) {
                ui.removeCallbacks(apkResourcePoll);
                ui.postDelayed(apkResourcePoll, 1500);
                render();
                return;
            }
        } catch (IOException | RuntimeException ignored) { }
        ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE_FAILED, 0);
        Toast.makeText(this, R.string.apk_resources_restore_failed, Toast.LENGTH_LONG).show();
        render();
    }

    private void handleApkResourceResult(Intent intent) {
        ApkResourceSwap.Job job = ApkResourceSwap.get(this);
        String operation = intent.getStringExtra("operation");
        if (job == null || !job.phase().equals(operation) || !job.packageName().equals(intent.getStringExtra("package"))
                || job.sessionId() != intent.getIntExtra("session", -2)) return;
        Bundle result = intent.getBundleExtra("result");
        String marker = ApkResourceSwap.HOLD.equals(operation) ? "CRADLE_APK_RESOURCES_HELD" : "CRADLE_APK_RESOURCES_RESTORED";
        java.util.List<String> output = result == null ? java.util.List.of() :
            java.util.Arrays.asList(result.getString("stdout", "").split("\\r?\\n"));
        boolean ready = result != null && result.getInt("exitCode", -1) == 0 && output.contains(marker);
        if (!ready) {
            android.util.Log.w("CradleApkSwap", operation + " failed " + (result == null ? "without result" :
                result.getInt("exitCode", -1) + " " + result.getString("stdout", "") + " " +
                result.getString("stderr", "") + " " + result.getString("errmsg", "")));
        }
        if (ApkResourceSwap.HOLD.equals(operation)) {
            if (ready) {
                ApkResourceSwap.set(this, job, ApkResourceSwap.HELD, 0);
            } else if (output.contains("CRADLE_APK_RESOURCES_INDEX_MISMATCH")) {
                OfficialApkInstaller.abandon(this, job.sessionId());
                ApkResourceSwap.clear(this);
                Toast.makeText(this, R.string.apk_resources_index_mismatch, Toast.LENGTH_LONG).show();
                record(getString(R.string.apk_resources_index_mismatch));
            } else if (output.contains("CRADLE_APK_RESOURCES_UNSTARTED")) {
                OfficialApkInstaller.abandon(this, job.sessionId());
                ApkResourceSwap.clear(this);
                Toast.makeText(this, R.string.apk_resources_permission, Toast.LENGTH_LONG).show();
            } else {
                OfficialApkInstaller.abandon(this, job.sessionId());
                ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE, 0);
                Toast.makeText(this, R.string.apk_resources_hold_failed, Toast.LENGTH_LONG).show();
            }
        } else if (ready) {
            ApkResourceSwap.clear(this);
            record(getString(R.string.apk_resources_restored));
            Toast.makeText(this, R.string.apk_resources_restored, Toast.LENGTH_LONG).show();

        } else {
            ApkResourceSwap.set(this, job, ApkResourceSwap.RESTORE_FAILED, 0);
            Toast.makeText(this, R.string.apk_resources_restore_failed, Toast.LENGTH_LONG).show();
        }
        officialApkWorking = false;
        ui.removeCallbacks(apkResourcePoll);
        ui.post(apkResourcePoll);
        render();
    }

    private void openClientDistribution(RegionProfile region) {
        if (distributionLoading) return;
        distributionLoading = true;
        render();
        String cached = clientCdnPrefs().getString(region.name + ".source", null);
        executeIfActive(updateExecutor, () -> {
            java.net.URI source = ClientCdn.fetchDownloadPage(region.name, cached);
            postIfActive(() -> {
                distributionLoading = false;
                if (screen != Screen.CLIENT_CDN && screen != Screen.CLIENT_CHECK) return;
                render();
                if (!visible || !region.name.equals(selectedRegion().name)) return;
                try {
                    startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(source.toString())));
                } catch (android.content.ActivityNotFoundException error) {
                    setClientAuditNotice(region.name, getString(R.string.client_cdn_open_failed), true);
                }
            });
        });
    }

    private void addClientNotice(LinearLayout panel, RegionProfile region, boolean audit) {
        boolean running = clientCdnApplying != null && region.name.equals(clientCdnApplying)
            && (clientCdnOperation != null) == audit;
        boolean fetching = !audit && region.name.equals(clientCdnWorking);
        ClientNotice notice = audit ? clientAuditNotice : clientCdnNotice;
        boolean haveNotice = notice != null && region.name.equals(notice.region());
        if (!running && !fetching && !haveNotice) return;
        String status = running ? getString(!audit ? R.string.client_cdn_applying
            : "repair".equals(clientCdnOperation) ? R.string.client_audit_repairing
            : R.string.client_audit_checking, region.name)
            : fetching ? getString(R.string.client_cdn_loading, region.name) : notice.message();
        ClientProgress latest = running ? clientCdnProgress : null;
        if (latest != null) {
            String phase = getString(latest.label());
            status = latest.total() > 0
                ? getString(R.string.client_manage_progress_count, phase, latest.done(), latest.total())
                : phase;
            if (latest.bytes() > 0 && latest.label() == R.string.client_manage_progress_download) {
                String transfer = getString(R.string.client_cdn_transfer_measuring);
                if (latest.rate() > 0 && !clientCdnRateStale) {
                    long remaining = latest.bytes() - latest.received();
                    long seconds = latest.eta() > 0 ? latest.eta() : (remaining + latest.rate() - 1) / latest.rate();
                    transfer = getString(R.string.client_cdn_transfer_rate,
                        android.text.format.Formatter.formatShortFileSize(this, latest.rate()),
                        android.text.format.DateUtils.formatElapsedTime(seconds));
                }
                status += "\n" + transfer;
            }
        }
        TextView message = w.text(status, 16, !running && !fetching && notice.error() ? pal.bad : pal.ink);
        message.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        panel.addView(message, w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        if (running || fetching) {
            android.widget.ProgressBar progress = new android.widget.ProgressBar(
                this, null, android.R.attr.progressBarStyleHorizontal);
            boolean measured = latest != null && latest.total() > 0;
            progress.setIndeterminate(!measured);
            android.content.res.ColorStateList color = android.content.res.ColorStateList.valueOf(pal.brand);
            progress.setIndeterminateTintList(color);
            progress.setProgressTintList(color);
            if (measured) {
                if (latest.bytes() > 0) {
                    progress.setMax(1000);
                    progress.setProgress((int) (1000L * latest.received() / latest.bytes()));
                } else {
                    progress.setMax(latest.total());
                    progress.setProgress(latest.done());
                }
            }
            progress.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
            panel.addView(progress, w.params(Widgets.MATCH, w.dp(4), 0, 12));
        }
    }

    private void scheduleClientCdnProgress() {
        if (clientCdnJob != null && clientCdnApplying != null && !ui.hasCallbacks(clientCdnProgressPoll)) {
            ui.postDelayed(clientCdnProgressPoll, 2200);
        }
    }

    private void pollClientCdnProgress() {
        if (destroyed || clientCdnJob == null || clientCdnApplying == null
                || (screen != Screen.CLIENT_CHECK && screen != Screen.CLIENT_CDN)) return;
        long now = SystemClock.elapsedRealtime();
        if (clientCdnProgressRequested > 0 && now - clientCdnProgressRequested < 6000) {
            scheduleClientCdnProgress();
            return;
        }
        Intent callback = new Intent(CLIENT_CDN_PROGRESS_RESULT).putExtra("cdnJob", clientCdnJob);
        if (ClientCdnCommand.progress(this, clientCdnJob, callback)) clientCdnProgressRequested = now;
        else TermuxResultReceiver.clear(this, CLIENT_CDN_PROGRESS_RESULT);
        scheduleClientCdnProgress();
    }

    private void handleClientCdnProgress(Intent intent) {
        if (clientCdnJob == null || !clientCdnJob.equals(intent.getStringExtra("cdnJob"))) return;
        clientCdnProgressRequested = 0;
        Bundle result = intent.getBundleExtra("result");
        if (result == null || result.getInt("exitCode", -1) != 0) return;
        java.util.regex.Matcher report = java.util.regex.Pattern.compile(
            "(?m)^CRADLE_PROGRESS (connect|scan|download|write) ([0-9]{1,9}) ([0-9]{1,9})"
            + "(?: ([0-9]{1,15}) ([0-9]{1,15}) ([0-9]{1,15})(?: ([0-9]{1,10}))?)?$"
        ).matcher(termuxOutput(result));
        if (!report.find()) return;
        int label = switch (report.group(1)) {
            case "scan" -> R.string.client_manage_progress_scan;
            case "download" -> R.string.client_manage_progress_download;
            case "write" -> R.string.client_manage_progress_write;
            default -> R.string.client_manage_progress_connect;
        };
        int total = Integer.parseInt(report.group(3));
        long bytes = report.group(5) == null ? 0 : Long.parseLong(report.group(5));
        long received = bytes == 0 ? 0 : Math.min(bytes, Long.parseLong(report.group(4)));
        long rate = report.group(6) == null ? 0 : Long.parseLong(report.group(6));
        long eta = report.group(7) == null ? 0 : Long.parseLong(report.group(7));
        ClientProgress progress = new ClientProgress(label, Math.min(Integer.parseInt(report.group(2)), total),
            total, received, bytes, rate, eta);
        long now = SystemClock.elapsedRealtime();
        if (progress.equals(clientCdnProgress)) {
            if (rate == 0 || clientCdnRateStale || now - clientCdnProgressUpdated < 12000) return;
            clientCdnRateStale = true;
        } else {
            clientCdnProgress = progress;
            clientCdnProgressUpdated = now;
            clientCdnRateStale = false;
        }
        if (screen == Screen.CLIENT_CHECK || screen == Screen.CLIENT_CDN) render();
    }

    private void setClientAuditNotice(String region, String message, boolean error) {
        setClientNotice(region, message, error, true);
    }

    private void setClientCdnNotice(String region, String message, boolean error) {
        setClientNotice(region, message, error, false);
    }

    private void setClientNotice(String region, String message, boolean error, boolean audit) {
        ClientNotice notice = message == null ? null : new ClientNotice(region, message, error);
        if (audit) clientAuditNotice = notice;
        else clientCdnNotice = notice;
        if (screen == Screen.CLIENT_CDN || screen == Screen.CLIENT_CHECK) render();
    }

    private void fetchClientCdn(RegionProfile region) {
        if (clientCdnWorking != null || clientCdnApplying != null || officialApkWorking ||
                modBusy || updatePhase != Phase.IDLE || startDeadline != 0) return;
        String gamePackage = clientPackage(region);
        if (resourcesUnavailable(gamePackage)) return;
        android.content.pm.PackageInfo installed;
        try {
            installed = getPackageManager().getPackageInfo(gamePackage, 0);
        } catch (PackageManager.NameNotFoundException missing) {
            setClientCdnNotice(region.name, getString(R.string.client_cdn_install_first), true);
            return;
        }
        clientCdnWorking = region.name;
        clientCdnFreshRegion = null;
        setClientCdnNotice(region.name, null, false);
        executeIfActive(updateExecutor, () -> {
            try {
                ClientCdn.Result result = ClientCdn.fetchMetadata(region.name, installed.versionName);
                String prefix = region.name + ".";
                clientCdnPrefs().edit()
                    .putString(prefix + "live", result.liveBuild)
                    .putString(prefix + "applicationVersion", result.applicationVersion)
                    .putString(prefix + "matrixHash", result.matrixHash)
                    .putString(prefix + "preload", result.preloadBuild)
                    .putString(prefix + "launch", result.launchBuild)
                    .putString(prefix + "source", result.androidSource.toString())
                    .apply();
                postIfActive(() -> {
                    clientCdnWorking = null;
                    clientCdnFreshRegion = region.name;
                    android.content.pm.PackageInfo current = OfficialApkInstaller.installed(this, gamePackage);
                    if (current == null || current.lastUpdateTime != installed.lastUpdateTime ||
                            !gamePackage.equals(clientPackage(region)) || !region.name.equals(selectedRegion().name)) {
                        setClientCdnNotice(region.name, getString(R.string.official_apk_package_changed), true);
                        return;
                    }
                    if (result.preloadBuild == null) {
                        setClientCdnNotice(region.name, getString(R.string.client_cdn_unavailable), true);
                        return;
                    }
                    runClientCdn(region, null);
                });
            } catch (java.io.IOException error) {
                postIfActive(() -> {
                    clientCdnWorking = null;
                    setClientCdnNotice(region.name, getString(R.string.client_cdn_failed, region.name), true);
                });
            }
        });
    }

    private void runClientCdn(RegionProfile region, String operation) {
        if ("repair".equals(operation) && (!region.name.equals(clientAuditRegion) || clientAuditPlan == null)) return;
        if (clientCdnApplying != null || officialApkWorking || modBusy || updatePhase != Phase.IDLE || !termuxReadyForCommand()) return;
        String gamePackage = clientPackage(region);
        if (resourcesUnavailable(gamePackage)) return;
        if (!installed(gamePackage)) {
            setClientNotice(region.name, getString(R.string.client_cdn_install_first), true, operation != null);
            return;
        }
        if (checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            pendingCdnApply = region.name;
            pendingCdnOperation = operation;
            requestPermissions(new String[] {TERMUX_RUN_PERMISSION}, CLIENT_CDN_PERMISSION_REQUEST);
            return;
        }
        SharedPreferences prefs = clientCdnPrefs();
        String prefix = region.name + ".";
        String version = operation == null ? prefs.getString(prefix + "applicationVersion", "") : "";
        String build = prefs.getString(prefix + "preload", "");
        String sha = prefs.getString(prefix + "matrixHash", "");
        if (operation != null && version.isEmpty()) {
            try {
                String name = getPackageManager().getPackageInfo(gamePackage, 0).versionName;
                if (name != null && name.matches("[0-9]{1,3}(?:[.][0-9]{1,3}){2}(?:[.][0-9]+)?")) {
                    version = name.replaceFirst("^([0-9]+[.][0-9]+[.][0-9]+).*", "$1");
                }
            } catch (PackageManager.NameNotFoundException ignored) {
            }
        }
        if (version.isEmpty() || (operation == null && (build.isEmpty() || sha.isEmpty()))) {
            setClientNotice(region.name, getString(R.string.client_cdn_unavailable), true, operation != null);
            return;
        }

        String regionKey = region.name.toLowerCase(java.util.Locale.ROOT);
        String[] args;
        if (operation == null) {
            args = new String[] {"apply", gamePackage, regionKey, version, build, sha};
        } else if ("repair".equals(operation)) {
            args = new String[] {"repair", gamePackage, regionKey, version, clientAuditPlan};
        } else {
            clientAuditPlan = null;
            clientAuditRegion = null;
            args = new String[] {"quick".equals(operation) ? "quick" : "audit", gamePackage, regionKey, version};
        }
        String job = java.util.UUID.randomUUID().toString().replace("-", "");
        Intent result = new Intent(CLIENT_CDN_APPLY_RESULT).putExtra("cdnRegion", region.name)
            .putExtra("cdnOperation", operation).putExtra("cdnBuild", build).putExtra("cdnPackage", gamePackage);
        try {
            if (!ClientCdnCommand.run(this, job, args, result)) throw new IllegalStateException();
            clientCdnApplying = region.name;
            clientCdnOperation = operation;
            clientCdnJob = job;
            clientCdnProgressRequested = 0;
            clientCdnProgress = null;
            setClientNotice(region.name, null, false, operation != null);
            scheduleClientCdnProgress();
        } catch (IOException | IllegalStateException | SecurityException error) {
            TermuxResultReceiver.clear(this, CLIENT_CDN_APPLY_RESULT);
            setClientNotice(region.name, getString(operation == null ? R.string.client_cdn_apply_failed : R.string.client_audit_failed), true, operation != null);
        }
    }


    private void handleClientAuditResult(String region, Bundle result) {
        String output = result == null ? "" : termuxOutput(result);
        if (output.contains("CRADLE_AUDIT_SHIZUKU_UNAVAILABLE")) {
            setClientAuditNotice(region, getString(R.string.client_audit_shizuku_unavailable), true);
            return;
        }
        if (result != null && result.getInt("exitCode", -1) == 0
            && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK) {
            java.util.regex.Matcher quick = java.util.regex.Pattern.compile(
                "(?m)^CRADLE_AUDIT_FAST ([0-9]{1,9}) ([0-9]{1,16}) ([0-9a-f]{64})$"
            ).matcher(output);
            if (quick.find()) {
                int missing = Integer.parseInt(quick.group(1));
                clientAuditRegion = region;
                clientAuditPlan = missing > 0 ? quick.group(3) : null;
                clientAuditBytes = Long.parseLong(quick.group(2));
                setClientAuditNotice(region, getString(missing == 0 ? R.string.client_manage_complete
                    : R.string.client_manage_missing, missing), false);
                return;
            }
            java.util.regex.Matcher audit = java.util.regex.Pattern.compile(
                "(?m)^CRADLE_AUDIT ([0-9]{1,9}) ([0-9]{1,9}) ([0-9]{1,9}) ([0-9]{1,16}) ([0-9a-f]{64})$"
            ).matcher(output);
            if (audit.find()) {
                int missing = Integer.parseInt(audit.group(1));
                clientAuditRegion = region;
                clientAuditPlan = missing > 0 ? audit.group(5) : null;
                clientAuditBytes = Long.parseLong(audit.group(4));
                setClientAuditNotice(region, getString(R.string.client_audit_result, missing,
                    Integer.parseInt(audit.group(2)), Integer.parseInt(audit.group(3))), false);
                return;
            }
            java.util.regex.Matcher repaired = java.util.regex.Pattern.compile(
                "(?m)^CRADLE_REPAIRED ([0-9]{1,9})$").matcher(output);
            if (repaired.find()) {
                clientAuditPlan = null;
                clientAuditRegion = region;
                setClientAuditNotice(region, getString(R.string.client_audit_repaired,
                    Integer.parseInt(repaired.group(1))), false);
                return;
            }
            if (output.contains("CRADLE_AUDIT_GAME_RUNNING")) {
                setClientAuditNotice(region, getString(R.string.client_audit_game_running), true);
                return;
            }
            clientAuditPlan = null;
            if (output.contains("CRADLE_AUDIT_INDEX_DIFFERENT")) {
                setClientAuditNotice(region, getString(R.string.client_audit_index_different), true);
                return;
            }
            if (output.contains("CRADLE_AUDIT_PLAN_DIFFERENT")) {
                setClientAuditNotice(region, getString(R.string.client_audit_plan_different), true);
                return;
            }
        }
        clientAuditPlan = null;
        setClientAuditNotice(region, getString(R.string.client_audit_failed), true);
    }

    private void renderRegion() {
        addSubScreenBar(getString(R.string.settings_game_connection));
        content.addView(w.section(getString(R.string.region)));
        content.addView(w.divider());
        for (int index = 0; index < REGIONS.length; index++) {
            int position = index;
            content.addView(w.radioRow(REGIONS[index].name, null, index == selectedRegionIndex, () -> {
                if (position == selectedRegionIndex) return;
                stopRelayVpn();
                selectedRegionIndex = position;
                getPreferences(MODE_PRIVATE).edit().putString("regionPackage", REGIONS[position].packageName).apply();
                refreshWizard();
                if (typingAddress()) render();
            }));
            content.addView(w.divider());
        }
        SharedPreferences prefs = getSharedPreferences("public-server", MODE_PRIVATE);
        boolean enabled = prefs.getBoolean("enabled", false);
        LinearLayout body = padded(18);
        EditText address = accountField(getString(R.string.public_address_hint));
        address.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        address.setImeOptions(android.view.inputmethod.EditorInfo.IME_ACTION_DONE);
        address.setText(typedAddress());
        TextView hint = w.paragraph(getString(R.string.public_address_invalid), pal.bad);
        hint.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        address.addTextChangedListener(new android.text.TextWatcher() {
            @Override public void beforeTextChanged(CharSequence text, int start, int count, int after) { }
            @Override public void onTextChanged(CharSequence text, int start, int before, int count) { }
            @Override public void afterTextChanged(android.text.Editable text) {
                // Nothing is saved or stopped per keystroke: the address is committed when typing ends.
                addressDraft = text.toString();
                hint.setVisibility(addressHintShown() ? View.VISIBLE : View.GONE);
            }
        });
        address.setOnEditorActionListener((view, action, event) -> {
            if (view == addressField) commitAddress();
            return false;
        });
        address.setOnFocusChangeListener((view, focused) -> {
            if (!focused && view == addressField) commitAddress();
        });
        addressField = address;
        content.addView(w.toggleRow(getString(R.string.custom_server), getString(R.string.custom_server_note), enabled, checked -> {
            commitAddress();
            if (checked && RuntimeState.origin(typedAddress().trim()) == null) {
                // Never on without a usable address: PLAY would only fail. The toggle stays off and the field asks.
                addressInsist = true;
                render();
                EditText field = addressField;
                if (field != null) {
                    field.requestFocus();
                    field.post(() -> ((android.view.inputmethod.InputMethodManager) getSystemService(INPUT_METHOD_SERVICE))
                        .showSoftInput(field, 0));
                }
                return;
            }
            prefs.edit().putBoolean("enabled", checked).apply();
            stopRelayVpn();
            errorText = null;
            render();
        }));
        content.addView(w.divider());
        body.addView(address);
        hint.setVisibility(addressHintShown() ? View.VISIBLE : View.GONE);
        body.addView(hint, w.params(Widgets.MATCH, Widgets.WRAP, 8, 0));
        // An invalid address reported by PLAY is the hint above; anything else shows here.
        boolean addressError = errorFix == ErrorHints.Fix.SERVER_ADDRESS && errorText != null && errorText == errorFixText;
        if (errorText != null && !addressError) body.addView(w.paragraph(errorText, pal.bad), w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
        content.addView(body);
        content.addView(w.divider());
        String proxy = outboundProxy();
        String status = proxy == null ? getString(R.string.outbound_proxy_invalid)
            : proxy.isEmpty() ? getString(R.string.outbound_direct) : proxy;
        content.addView(w.row(getString(R.string.outbound_proxy), status,
            proxy == null ? pal.bad : pal.sub, w.chevronBox(), this::showOutboundProxyDialog));
        content.addView(w.divider());
    }

    private void renderAccount() {
        addSubScreenBar(getString(R.string.set_account));
        content.addView(w.section(getString(R.string.player)));
        boolean databaseUp = runtimeState.mode == RuntimeState.Mode.LOCAL && runtimeState.databasePassword != null;
        boolean canDelete = runtimeStatusInstalled && !accountChanging && !maintenanceRequested;
        SwipeRow.Group group = new SwipeRow.Group();
        content.addView(w.divider());
        for (int index = 0; index < playerNames.size(); index++) {
            String name = playerNames.get(index);
            String label = playerLabels.get(index);
            boolean current = name.equals(playerCurrent);
            LinearLayout row = w.radioRow(label, null, current, () -> {
                if (!current) selectPlayer(name);
            });
            // The account in use cannot be deleted, so its row neither slides nor reacts to a long press.
            content.addView(current || !canDelete ? row
                : new SwipeRow(this, pal, w, row, getString(R.string.un_delete), group, () -> confirmDeleteAccount(name, label)));
            content.addView(w.divider());
        }
        int selected = playerNames.indexOf(playerCurrent);
        if (databaseUp && selected >= 0) {
            content.addView(w.row(getString(R.string.account_edit), playerCurrent, pal.sub, w.chevronBox(), () -> {
                if (!accountChanging && !playerSyncing && !maintenanceRequested) {
                    showEditAccountDialog(playerUids.get(selected), playerNames.get(selected));
                }
            }));
            content.addView(w.divider());
        }
        // With the local server stopped, adding an account starts it: the database comes up with it.
        boolean startable = !databaseUp && !customServer() && !servicesReady();
        content.addView(w.row(getString(R.string.account_add), databaseUp ? null : getString(R.string.account_needs_server), pal.sub, null, () -> {
            if (databaseUp) showAddAccountDialog();
            else if (startable) startServerForAccounts();
        }));
        content.addView(w.divider());
        LinearLayout body = padded(14);
        if (errorText != null) {
            TextView error = w.paragraph(errorText, pal.bad);
            body.addView(error, w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
            addErrorFix(body, error);
        }
        if (startable) {
            boolean idle = startDeadline == 0 && updatePhase == Phase.IDLE && !maintenanceRequested && !accountChanging && !accountDeleting;
            Button start = w.wide(UiKit.PRIMARY, getString(startDeadline != 0 ? (stopping ? R.string.stopping : R.string.starting)
                : R.string.start_server), this::startServerForAccounts);
            start.setEnabled(idle);
            body.addView(start, w.params(Widgets.MATCH, Widgets.WRAP, errorText != null ? 12 : 0, 0));
        }
        if (body.getChildCount() > 0) content.addView(body);
    }

    /** The main screen's Start Server, from the account screen. */
    private void startServerForAccounts() {
        if (startDeadline != 0 || updatePhase != Phase.IDLE || maintenanceRequested || accountChanging || accountDeleting
            || customServer() || servicesReady()) return;
        lastTimedOut = false;
        errorText = null;
        notice = null;
        runTermuxStack(false);
        render();
    }

    private void renderDisplay() {
        addSubScreenBar(getString(R.string.set_display));
        content.addView(w.section(getString(R.string.theme)));
        String current = Palette.theme(this);
        String[] themes = {Palette.THEME_SYSTEM, Palette.THEME_DARK, Palette.THEME_LIGHT, Palette.THEME_ASC};
        for (String theme : themes) {
            content.addView(w.divider());
            LinearLayout row = w.radioRow(themeLabel(theme), null, theme.equals(current), () -> {
                if (theme.equals(Palette.theme(this))) return;
                Palette.prefs(this).edit().putString("theme", theme).apply();
                recreate();
            });
            if (theme.equals(Palette.THEME_ASC) && !pal.asc) {
                ((TextView) ((LinearLayout) row.getChildAt(0)).getChildAt(0)).setTextColor(pal.sub);
            }
            content.addView(row);
        }
        content.addView(w.divider());
        content.addView(w.section(getString(R.string.language)));
        addLanguageOptions();
    }

    private void addLanguageOptions() {
        String current = Palette.prefs(this).getString("lang", "");
        for (int index = 0; index < LANGUAGE_TAGS.length; index++) {
            String tag = LANGUAGE_TAGS[index];
            content.addView(w.divider());
            content.addView(w.radioRow(index == 0 ? getString(R.string.theme_system) : LANGUAGE_NAMES[index], null, tag.equals(current), () -> {
                if (tag.equals(Palette.prefs(this).getString("lang", ""))) return;
                Palette.prefs(this).edit().putString("lang", tag).apply();
                recreate();
            }));
        }
        content.addView(w.divider());
    }

    private void renderMod() {
        addSubScreenBar(getString(R.string.set_mod));
        boolean termuxInstalled = installed(TERMUX_PACKAGE);
        boolean termuxDisabled = termuxInstalled && packageDisabled(TERMUX_PACKAGE);
        boolean termuxPerm = checkSelfPermission(TERMUX_RUN_PERMISSION) == PackageManager.PERMISSION_GRANTED;
        boolean termuxReady = termuxInstalled && !termuxDisabled && termuxPerm && termuxStatusReady && runtimeStatusInstalled;
        boolean shizuku = installed(Dependencies.Kind.SHIZUKU.packageName);

        int[] segStates = new int[3];
        if (!termuxInstalled || termuxDisabled || !termuxPerm || !termuxReady) {
            segStates[0] = termuxDisabled ? UiKit.STATE_BAD : UiKit.STATE_NOW;
            segStates[1] = UiKit.STATE_OFF;
            segStates[2] = UiKit.STATE_OFF;
        } else if (!shizuku || !Boolean.TRUE.equals(shizukuRunning)) {
            segStates[0] = UiKit.STATE_UP;
            segStates[1] = shizukuChecking ? UiKit.STATE_BOOT : (Boolean.FALSE.equals(shizukuRunning) || shizukuUnauthorized) ? UiKit.STATE_BAD : UiKit.STATE_NOW;
            segStates[2] = UiKit.STATE_OFF;
        } else {
            segStates[0] = UiKit.STATE_UP;
            segStates[1] = UiKit.STATE_UP;
            segStates[2] = modBusy ? UiKit.STATE_BOOT : UiKit.STATE_NOW;
        }
        UiKit.Band chainBand = new UiKit.Band(this, pal);
        chainBand.setPadding(w.dp(18), w.dp(14), w.dp(18), w.dp(14));
        UiKit.Chain chain = new UiKit.Chain(this, pal);
        chain.set(new String[] {getString(R.string.mod_seg_termux), getString(R.string.mod_seg_shizuku), getString(R.string.mod_seg_apply)},
            segStates, new float[] {-1f, -1f, -1f});
        chainBand.addView(chain);
        content.addView(chainBand, w.params(Widgets.MATCH, Widgets.WRAP, 0, 0));

        content.addView(w.divider());
        View trailing = null;
        if (!shizuku) {
            Button install = w.small(dependencyBusy ? dependencyStatus : getString(R.string.install), () -> installDependency(Dependencies.Kind.SHIZUKU));
            if (dependencyBusy) dependencyButton = install;
            install.setEnabled(canInstallAppUpdate());
            trailing = install;
        }
        String shizukuSub = !shizuku ? getString(R.string.shizuku_missing)
            : shizukuChecking ? getString(R.string.shizuku_checking)
            : Boolean.TRUE.equals(shizukuRunning) ? getString(R.string.shizuku_running)
            : Boolean.FALSE.equals(shizukuRunning) ? getString(R.string.shizuku_stopped)
            : shizukuUnauthorized ? getString(R.string.shizuku_unauthorized)
            : null;
        int shizukuColor = !shizuku || Boolean.FALSE.equals(shizukuRunning) || shizukuUnauthorized ? pal.boot : Boolean.TRUE.equals(shizukuRunning) ? pal.up : pal.sub;
        content.addView(w.row("Shizuku", shizukuSub, shizukuColor, trailing, shizuku ? () -> { shizukuPrompt = true; checkShizuku(); } : null));
        if (dependencyBusy) content.addView(thinBar("dependency", dependencyFraction));
        content.addView(w.divider());
        SharedPreferences prefs = getSharedPreferences("client-mods", MODE_PRIVATE);
        content.addView(w.toggleRow(getString(R.string.gm_menu), null, prefs.getBoolean("gm", false), checked -> {
            prefs.edit().putBoolean("gm", checked).apply();
            modLabelRes = R.string.apply_mods;
            render();
        }));
        content.addView(w.divider());
        content.addView(w.toggleRow(getString(R.string.lua_mods), null, prefs.getBoolean("lua", false), checked -> {
            prefs.edit().putBoolean("lua", checked).apply();
            modLabelRes = R.string.apply_mods;
            render();
        }));
        content.addView(w.divider());
        content.addView(w.toggleRow(getString(R.string.gate_mod), null, prefs.getBoolean("gate", false), checked -> {
            prefs.edit().putBoolean("gate", checked).apply();
            modLabelRes = R.string.apply_mods;
            render();
        }));
        content.addView(w.divider());
        content.addView(w.row(getString(R.string.open_lua_folder), getString(R.string.mod_folder_where), pal.sub, w.iconBox(UiKit.Icon.FOLDER, pal.sub),
            () -> openFolder("Download/InfiniteLoop/mod-staging")));
        content.addView(w.divider());
        LinearLayout body = padded(18);
        if (errorText != null) {
            TextView error = w.paragraph(errorText, pal.bad);
            body.addView(error, w.params(Widgets.MATCH, Widgets.WRAP, 0, 12));
            addErrorFix(body, error);
        }

        String primaryLabel;
        boolean primaryEnabled = updatePhase == Phase.IDLE && !modBusy && !dependencyBusy && !runtimeMetadataChecking;
        Runnable primaryAction;
        if (!termuxInstalled) {
            primaryLabel = stripNumber(getString(R.string.step_termux_missing));
            primaryEnabled &= canInstallAppUpdate();
            primaryAction = () -> installDependency(Dependencies.Kind.TERMUX);
        } else if (termuxDisabled) {
            primaryLabel = getString(R.string.mod_step_termux_enable);
            primaryAction = () -> openAppSettings(TERMUX_PACKAGE);
        } else if (!termuxPerm) {
            primaryLabel = getString(R.string.mod_step_termux_perm);
            primaryAction = this::requestTermuxPermissionWithFallback;
        } else if (!termuxReady) {
            primaryLabel = getString(R.string.mod_step_finish_setup);
            primaryAction = () -> {
                getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("setupSkipped", false).apply();
                backStack.clear();
                screen = Screen.MAIN;
                refreshWizard();
            };
        } else if (!shizuku) {
            primaryLabel = dependencyBusy ? dependencyStatus : getString(R.string.install_shizuku);
            primaryEnabled &= canInstallAppUpdate();
            primaryAction = () -> installDependency(Dependencies.Kind.SHIZUKU);
        } else if (shizukuChecking) {
            primaryLabel = getString(R.string.shizuku_checking);
            primaryEnabled = false;
            primaryAction = () -> { };
        } else if (!Boolean.TRUE.equals(shizukuRunning)) {
            primaryLabel = getString(Boolean.FALSE.equals(shizukuRunning) ? R.string.mod_step_shizuku_open : R.string.mod_step_shizuku_allow);
            primaryAction = this::launchShizuku;
        } else {
            primaryLabel = getString(modLabelRes);
            primaryAction = () -> {
                String mode = prefs.getBoolean("gate", false) ? (customServer() ? "remote" : "local") : "off";
                String origin = mode.equals("local") ? "http://127.0.0.1:8080" : mode.equals("remote") ? customAddress() : "";
                if (origin == null) { reportError("PUBLIC_ADDRESS", "Custom server address is invalid"); return; }
                runTermuxMods(new ModSelection(prefs.getBoolean("gm", false), prefs.getBoolean("lua", false), mode, origin));
            };
        }
        Button apply = w.wide(UiKit.PRIMARY, primaryLabel, primaryAction);
        apply.setEnabled(primaryEnabled);
        body.addView(apply);
        content.addView(body);
    }

    // The custom server is a layer over the selected region: the region keeps choosing the client, and
    // its login gate is pointed at the address below. When it is on, starting the server runs the relay only.
    private boolean customServer() {
        return getSharedPreferences("public-server", MODE_PRIVATE).getBoolean("enabled", false);
    }

    private String customAddress() {
        String value = getSharedPreferences("public-server", MODE_PRIVATE).getString("address", "").trim();
        return RuntimeState.origin(value);
    }

    /** The address the region screen shows: what is being typed, else the saved one. */
    private String typedAddress() {
        return addressDraft != null ? addressDraft
            : getSharedPreferences("public-server", MODE_PRIVATE).getString("address", "");
    }

    private boolean addressHintShown() {
        String text = typedAddress().trim();
        return RuntimeState.origin(text) == null && (!text.isEmpty() || addressInsist || customServer());
    }

    /**
     * Saves the typed address once typing ends (done, focus leaving, leaving the screen or the app), and only if it is
     * usable, or empty while the custom server is off. A running relay stops only when the address it serves changed.
     */
    private void commitAddress() {
        if (addressDraft == null) return;
        String text = addressDraft.trim();
        SharedPreferences prefs = getSharedPreferences("public-server", MODE_PRIVATE);
        boolean enabled = prefs.getBoolean("enabled", false);
        if (RuntimeState.origin(text) == null && !(text.isEmpty() && !enabled)) return;
        if (text.equals(prefs.getString("address", "").trim())) return;
        String before = customAddress();
        prefs.edit().putString("address", text).apply();
        if (errorFix == ErrorHints.Fix.SERVER_ADDRESS && errorText != null && errorText == errorFixText) errorText = null;
        if (enabled && !java.util.Objects.equals(before, customAddress())) {
            record("Custom server address changed");
            stopRelayVpn();
        }
    }

    // Counts the server as ready when the services this mode needs are up.
    private boolean servicesReady() {
        if (!runtimeState.matches(customServer(), customAddress()) || !outboundProxyApplied()) return false;
        if (customServer()) return serviceUp[SERVICE_PORTS.length - 1];
        return onlineServices == SERVICE_PORTS.length;
    }

    private boolean remoteStopped() {
        return customServer() && onlineServices >= 0
            && runtimeState.stopComplete(true, serviceUp[SERVICE_PORTS.length - 1], onlineServices);
    }

    private boolean playerReady() {
        return playerSynced || customServer();
    }

    private void renderDiagnostics() {
        addSubScreenBar(getString(R.string.diagnostics));
        String[] names = chainNames();
        for (int group = 0; group < names.length; group++) {
            content.addView(w.divider());
            boolean up = groupUp(group);
            TextView status = w.text(onlineServices < 0 ? "…" : getString(up ? R.string.svc_up : R.string.svc_down), 13, up ? pal.up : pal.sub);
            status.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
            content.addView(w.row(names[group], null, pal.sub, status, null));
        }
        content.addView(w.divider());
        LinearLayout body = padded(18);
        body.addView(w.wide(UiKit.OUTLINE, getString(R.string.run_diag), () -> {
            checkServices();
            showDiagnosticsSummary();
        }));
        if (runtimeState.canStop(startDeadline != 0 || updatePhase != Phase.IDLE || accountDeleting || accountChanging || maintenanceRequested,
                playStep != 0, onlineServices)) {
            body.addView(w.wide(UiKit.OUTLINE, getString(R.string.stop_server), () -> runTermuxStack(true)));
        }
        content.addView(body);
        content.addView(w.divider());
        content.addView(w.row(getString(R.string.set_uninstall), null, pal.sub, w.chevronBox(),
            () -> go(Screen.UNINSTALL)));
        content.addView(w.divider());
    }

    /** What works, what does not and the one next step, in plain words; the English details go to the exported logs. */
    private void showDiagnosticsSummary() {
        DiagnosticsSummary.State state = new DiagnosticsSummary.State();
        state.termuxInstalled = installed(TERMUX_PACKAGE);
        state.termuxDisabled = state.termuxInstalled && packageDisabled(TERMUX_PACKAGE);
        state.termuxPermission = checkSelfPermission(TERMUX_RUN_PERMISSION) == PackageManager.PERMISSION_GRANTED;
        state.termuxReady = termuxStatusReady;
        state.runtimeInstalled = termuxStatusReady && runtimeStatusInstalled;
        state.clientInstalled = installed(clientPackage(selectedRegion()));
        state.customServer = customServer();
        state.servicesKnown = onlineServices >= 0;
        for (int part = 0; part < state.partsUp.length; part++) state.partsUp[part] = groupUp(part);
        state.updating = updatePhase != Phase.IDLE;
        state.starting = startDeadline != 0;
        state.stopping = stopping;
        state.ready = servicesReady();
        state.partial = onlineServices > 0 && !state.ready && !remoteStopped();
        state.timedOut = lastTimedOut;
        DiagnosticsSummary summary = DiagnosticsSummary.of(state);
        StringBuilder text = new StringBuilder();
        for (DiagnosticsSummary.Line line : summary.lines) {
            text.append(line.mark == DiagnosticsSummary.Mark.OK ? "✓ " : line.mark == DiagnosticsSummary.Mark.PROBLEM ? "✕ " : "• ");
            text.append(line.part == 0 ? getString(line.text) : getString(line.text, getString(line.part))).append('\n');
        }
        DiagnosticsSummary.Next next = summary.next;
        String step = next.arg == 0 ? getString(next.text) : getString(next.text, getString(next.arg));
        text.append('\n').append(getString(R.string.diag_next, step));
        record("Diagnostics: next " + next + "\n" + diagnosticsText());
        TextView message = w.paragraph(text.toString(), pal.sub);
        message.setPadding(0, w.dp(12), w.dp(8), w.dp(8));
        if (next.action == 0) {
            showDialog(getString(R.string.diagnostics), message, getString(R.string.ok), () -> true, false, pal.ink);
            return;
        }
        ErrorHints.Fix fix = next.fix;
        showDialog(getString(R.string.diagnostics), message, getString(next.action), () -> {
            if (fix != ErrorHints.Fix.NONE) runFix(fix);
            else {
                backStack.clear();
                screen = Screen.MAIN;
                render();
            }
            return true;
        }, true, pal.ink);
    }

    private void openExport() {
        if (exportPhase == 1) return;
        if (exportPhase != 0) exportPhase = 0;
        exportSizes = null;
        Uri folder = savedLogFolder();
        if (folder == null) return;
        String appText = diagnosticsText() + "\n" + recentLogSnapshot();
        executeIfActive(executor, () -> {
            long[] sizes = LogZip.sizes(getContentResolver(), folder, appText);
            postIfActive(() -> {
                exportSizes = sizes;
                if (screen == Screen.EXPORT) render();
            });
        });
    }

    private void renderExport() {
        addSubScreenBar(getString(R.string.ex_title));
        if (exportPhase == 2 && exportResult != null) {
            UiKit.Band band = new UiKit.Band(this, pal);
            band.setPadding(w.dp(20), w.dp(26), w.dp(20), w.dp(40));
            band.addView(w.headline(getString(R.string.ex_done)));
            band.addView(w.mono(exportResult.name, 12, pal.ink), w.params(Widgets.MATCH, Widgets.WRAP, 14, 0));
            if (exportResult.failures > 0) band.addView(w.text(getString(R.string.ex_partial, exportResult.failures), 13, pal.sub));
            band.addView(w.text(LogZip.size(exportResult.size) + " · Download/InfiniteLoop", 13, pal.sub), w.params(Widgets.MATCH, Widgets.WRAP, 6, 0));
            content.addView(band, w.params(Widgets.MATCH, Widgets.WRAP, 8, 0));
            LinearLayout body = padded(14);
            body.addView(w.wide(UiKit.PRIMARY, getString(R.string.ex_share), this::shareZip));
            body.addView(w.wide(UiKit.OUTLINE, getString(R.string.ex_open), () -> openFolder("Download/InfiniteLoop")));
            content.addView(body);
            return;
        }
        String[] names = {getString(R.string.ex_client), getString(R.string.ex_server), getString(R.string.ex_install), getString(R.string.ex_app)};
        if (exportPhase == 1 || exportPhase == 3) {
            String[] steps = {names[0], names[1], names[2], names[3], getString(R.string.ex_zip)};
            content.addView(w.divider());
            for (int row = 0; row < steps.length; row++) {
                int state = exportPhase == 3 && row == exportStep ? UiKit.STATE_BAD
                    : row < exportStep ? UiKit.STATE_UP : row == exportStep ? UiKit.STATE_BOOT : UiKit.STATE_OFF;
                View line = phaseRow(steps[row], state);
                line.setPadding(w.dp(20), 0, w.dp(20), 0);
                content.addView(line);
                content.addView(w.divider());
            }
            LinearLayout body = padded(14);
            if (exportPhase == 1 && exportStep == 0) body.addView(w.paragraph(getString(R.string.collecting_log), pal.sub));
            if (exportPhase == 3) {
                body.addView(w.paragraph(getString(R.string.ex_failed), pal.bad));
                body.addView(w.wide(UiKit.PRIMARY, getString(R.string.ex_retry), this::startExport), w.params(Widgets.MATCH, w.dp(52), 14, 0));
            }
            content.addView(body);
            return;
        }
        TextView lead = w.paragraph(getString(R.string.ex_includes), pal.sub);
        lead.setPadding(w.dp(20), w.dp(8), w.dp(20), w.dp(14));
        content.addView(lead);
        content.addView(w.divider());
        for (int row = 0; row < names.length; row++) {
            String size = exportSizes != null && row > 0 ? LogZip.size(exportSizes[row - 1]) : "";
            content.addView(w.row(names[row], null, pal.sub, w.mono(size, 12, pal.sub), null));
            content.addView(w.divider());
        }
        LinearLayout body = padded(18);
        body.addView(w.wide(UiKit.PRIMARY, getString(R.string.ex_go), this::startExport));
        body.addView(w.paragraph(getString(R.string.ex_where), pal.sub), w.params(Widgets.MATCH, Widgets.WRAP, 4, 0));
        content.addView(body);
    }

    private void renderUninstall() {
        addSubScreenBar(getString(R.string.set_uninstall));
        TextView lead = w.paragraph(getString(R.string.un_lead), pal.sub);
        lead.setPadding(w.dp(20), w.dp(8), w.dp(20), w.dp(14));
        content.addView(lead);
        if (errorText != null) {
            TextView error = w.paragraph(errorText, pal.bad);
            error.setPadding(w.dp(20), 0, w.dp(20), w.dp(12));
            content.addView(error);
        }
        content.addView(w.divider());
        content.addView(unRow(getString(R.string.un_stop), null, onlineServices == 0, getString(R.string.un_run), onlineServices > 0 && startDeadline == 0, () -> runTermuxStack(true)));
        content.addView(w.divider());
        // Restoring MODs needs the server's files, so it cannot run once they are deleted.
        content.addView(unRow(getString(R.string.un_mod), getString(R.string.un_mod_hint), unModDone, getString(R.string.un_run),
            !modBusy && updatePhase == Phase.IDLE && !unDataDone && unBusy == 0, () -> runTermuxMods(new ModSelection(false, false))));
        content.addView(w.divider());
        content.addView(unRow(getString(R.string.un_data), getString(R.string.un_data_hint), unDataDone, getString(R.string.un_delete), serverDataDeletable(), () ->
            showDialog(getString(R.string.un_confirm_title), getString(R.string.un_confirm_body), getString(R.string.un_delete), this::deleteServerData, true)));
        content.addView(w.divider());
        content.addView(unRow(getString(R.string.un_files), "Download/InfiniteLoop", unFilesDone, getString(R.string.un_delete), unBusy == 0 && !modBusy, () ->
            showDialog(getString(R.string.un_files), getString(R.string.un_confirm_files), getString(R.string.un_delete), this::deleteSharedFiles, true)));
        content.addView(w.divider());
        content.addView(unRow(getString(R.string.un_app), getString(R.string.un_app_hint), false, getString(R.string.un_open), true, () ->
            openSafely(new Intent(Intent.ACTION_DELETE, Uri.parse("package:" + getPackageName())))));
        content.addView(w.divider());
        TextView note = w.paragraph(getString(R.string.un_note), pal.sub);
        note.setPadding(w.dp(20), w.dp(16), w.dp(20), w.dp(24));
        content.addView(note);
    }

    private View unRow(String title, String sub, boolean done, String action, boolean enabled, Runnable click) {
        View trailing;
        if (done) {
            TextView mark = w.text(getString(R.string.un_done), 13, pal.up);
            mark.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
            trailing = mark;
        } else {
            Button button = w.small(action, click);
            button.setEnabled(enabled);
            trailing = button;
        }
        return w.row(title, sub, pal.sub, trailing, null);
    }

    private void showDialog(CharSequence title, CharSequence body, CharSequence positive, Runnable yes, boolean cancellable) {
        TextView message = w.paragraph(body, pal.sub);
        message.setPadding(0, w.dp(12), w.dp(8), w.dp(8));
        showDialog(title, message, positive, () -> {
            if (yes != null) yes.run();
            return true;
        }, cancellable, cancellable ? pal.bad : pal.ink);
    }

    /** The app's dialog frame around {@code body}. {@code yes} returns false to keep the dialog open. */
    private Dialog showDialog(CharSequence title, View body, CharSequence positive, java.util.function.BooleanSupplier yes,
                              boolean cancellable, int positiveColor) {
        return showDialog(title, body, positive, yes, cancellable, positiveColor, true);
    }

    private Dialog showDialog(CharSequence title, View body, CharSequence positive, java.util.function.BooleanSupplier yes,
                              boolean cancellable, int positiveColor, boolean showKeyboard) {
        Dialog dialog = new Dialog(this);
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout box = w.column();
        box.setPadding(w.dp(24), w.dp(24), w.dp(16), w.dp(12));
        box.setBackground(UiKit.rect(pal.band, w.dp(pal.asc ? 2 : 10), pal.rule, w.dp(1)));
        TextView heading = w.text(title, 19, pal.ink);
        heading.setTypeface(UiKit.display(pal));
        box.addView(heading);
        box.addView(body);
        LinearLayout buttons = new LinearLayout(this);
        buttons.setGravity(Gravity.END);
        if (cancellable) {
            Button cancel = w.button(UiKit.LINK, getString(R.string.cancel), dialog::dismiss);
            cancel.setTextColor(pal.sub);
            cancel.setPaintFlags(cancel.getPaintFlags() & ~Paint.UNDERLINE_TEXT_FLAG);
            buttons.addView(cancel, w.params(Widgets.WRAP, w.dp(48)));
        }
        Button confirm = w.button(UiKit.LINK, positive, () -> {
            if (yes.getAsBoolean()) dialog.dismiss();
        });
        confirm.setTextColor(positiveColor);
        confirm.setPaintFlags(confirm.getPaintFlags() & ~Paint.UNDERLINE_TEXT_FLAG);
        buttons.addView(confirm, w.params(Widgets.WRAP, w.dp(48)));
        box.addView(buttons);
        dialog.setContentView(box);
        dialog.getWindow().setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        dialog.getWindow().setSoftInputMode(showKeyboard
            ? android.view.WindowManager.LayoutParams.SOFT_INPUT_STATE_VISIBLE
            : android.view.WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_HIDDEN);
        dialog.show();
        fitDialog(dialog);
        shownDialogs.add(new java.lang.ref.WeakReference<>(dialog));
        return dialog;
    }

    private void fitDialog(Dialog dialog) {
        int width = Math.min(getResources().getDisplayMetrics().widthPixels - w.dp(40), w.dp(360));
        dialog.getWindow().setLayout(width, Widgets.WRAP);
    }

    /**
     * Turning the phone or resizing the window keeps this activity (see configChanges in the manifest): a recreated
     * activity would close every open question and drop work that was about to report back, like a prepared APK.
     */
    @Override
    public void onConfigurationChanged(Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        if (destroyed) return;
        shownDialogs.removeIf(reference -> {
            Dialog dialog = reference.get();
            if (dialog == null || !dialog.isShowing()) return true;
            fitDialog(dialog);
            return false;
        });
        // No render(): every screen is laid out by size, not built for one, and rebuilding it would drop what is typed in it.
        host.requestApplyInsets();
    }

    private void onPrimary() {
        if (playStep != 0) {
            togglePlay();
            return;
        }
        if (startDeadline != 0 || updatePhase != Phase.IDLE || maintenanceRequested || accountChanging) return;
        if (servicesReady()) {
            togglePlay();
        } else {
            lastTimedOut = false;
            errorText = null;
            notice = null;
            runTermuxStack(false);
        }
    }

    private void checkServices() {
        ui.removeCallbacks(probe);
        if (!visible || probing) return;
        long now = SystemClock.elapsedRealtime();
        boolean pending = getSharedPreferences("termux-operations", MODE_PRIVATE).contains(RUNTIME_STATE_ACTION);
        // Once every port answers during a start, the runtime state is the last thing to confirm: ask sooner.
        boolean confirming = startDeadline != 0 && !stopping && onlineServices == SERVICE_PORTS.length
            && !runtimeState.matches(customServer(), customAddress());
        if (RuntimeState.probeDue(now, runtimeProbeAt, pending, confirming ? ACTIVE_PROBE_INTERVAL_MS : PROBE_INTERVAL_MS)) {
            runtimeProbeAt = now;
            queryRuntimeState();
        }
        probing = true;
        executeIfActive(executor, () -> {
            boolean[] up = new boolean[SERVICE_PORTS.length];
            int online = 0;
            StringBuilder details = new StringBuilder();
            for (int i = 0; i < SERVICE_PORTS.length; i++) {
                up[i] = reachable("127.0.0.1", SERVICE_PORTS[i]);
                if (up[i]) online++;
                if (i > 0) details.append(';');
                details.append(SERVICE_PORTS[i]).append(up[i] ? " online" : " offline");
            }
            int count = online;
            postIfActive(() -> {
                System.arraycopy(up, 0, serviceUp, 0, up.length);
                showProgress(count, details.toString());
            });
        });
    }

    private void showProgress(int online, String details) {
        probing = false;
        boolean playAsked = playWaitingForProbe;
        playWaitingForProbe = false;
        if (!visible) return;
        lastServiceCheckAt = SystemClock.elapsedRealtime();
        ui.postDelayed(probe, startDeadline != 0 || maintenanceRequested ? ACTIVE_PROBE_INTERVAL_MS : IDLE_PROBE_INTERVAL_MS);
        if (onlineServices != online) record("Services: " + online + "/" + SERVICE_PORTS.length + " online");
        onlineServices = online;
        if (servicesReady()) {
            if (runningSince == 0) runningSince = SystemClock.elapsedRealtime();
        } else {
            runningSince = 0;
        }
        if (!serviceUp[0] && screen != Screen.ACCOUNT) playerSynced = false;
        if (serviceUp[0] && runtimeState.mode == RuntimeState.Mode.LOCAL && !playerSynced && !playerSyncing && !accountChanging) {
            syncPlayers();
        }
        if (maintenanceRequested && SystemClock.elapsedRealtime() >= maintenanceDeadline) {
            maintenanceRequested = accountDeleting = false;
            maintenanceDelete = null;
            reportError("ACCOUNT_DELETE", "Database maintenance did not start");
        }
        if (serviceUp[0] && !accountChanging && (runtimeState.mode == RuntimeState.Mode.RECOVERY
            || maintenanceRequested && runtimeState.mode == RuntimeState.Mode.MAINTENANCE))
            runAccountMaintenance();
        if (screen == Screen.ACCOUNT && termuxStatusReady && runtimeStatusInstalled && online == 0
            && !playerSynced && !maintenanceRequested && !accountChanging && updatePhase == Phase.IDLE && startDeadline == 0
            && !accountMaintenanceAttempted) requestMaintenance(null);
        if (updatePhase == Phase.CHECKING_SERVICES) {
            if (online == 0) { dispatchRuntimeUpdate(); return; }
            updatePhase = Phase.STOPPING;
            runTermuxStack(true);
            if (startDeadline == 0) finishRuntimeUpdate(false, "Could not stop server");
            return;
        }
        if (!stopping) {
            startDeadline = RuntimeState.startDeadline(startDeadline, SystemClock.elapsedRealtime(), startProgress, online, START_TIMEOUT_MS);
            startProgress = Math.max(startProgress, online);
        }
        boolean ready = servicesReady();
        boolean finished = startDeadline != 0 && (stopping ? runtimeState.stopComplete(stoppingRemote, serviceUp[SERVICE_PORTS.length - 1], online) : ready);
        boolean timedOut = startDeadline != 0 && !finished && SystemClock.elapsedRealtime() >= startDeadline;
        if (timedOut) {
            lastTimedOut = true;
            reportError(stopping ? "SERVER_STOP_TIMEOUT" : "SERVER_START_TIMEOUT", details);
            // A start that never became ready may still hold the ports and the runtime lock, and the next PLAY would then
            // fail with "port in use": ask it to stop now, so Try again starts from a clean state.
            if (!stopping && runSetupCommand(new String[] {"stop"}, null)) {
                stopRelayVpn();
                record("Server start timed out; stop requested");
            }
        }
        if (finished) lastTimedOut = false;
        if (finished || timedOut) startDeadline = 0;
        if (finished && stopping) {
            stopRelayVpn();
            if (maintenanceRequested) {
                dispatchMaintenance();
                return;
            }
            if (restartStackAfterStop) {
                restartStackAfterStop = false;
                dispatchStack(false, false);
                return;
            }
        }
        if (timedOut) restartStackAfterStop = false;
        if (updatePhase == Phase.STOPPING && (finished || timedOut)) {
            if (timedOut) finishRuntimeUpdate(false, "Server stop timed out");
            else dispatchRuntimeUpdate();
            return;
        }
        if (updatePhase == Phase.INSTALLING) {
            render();
            return;
        }
        refreshServerButton();
        if (preloadWaitingForProbe) startPreparedPreloadPlay();
        else if (playAsked && playStep == 0) beginPlay();
        else advancePlay();
    }

    private void syncPlayers() {
        final String password = runtimeState.databasePassword;
        if (password == null) return;
        playerSyncing = true;
        executeIfActive(ACCOUNT_EXECUTOR, () -> {
            PlayerAccounts.Listing listing = null;
            String failure = null;
            try {
                listing = PlayerAccounts.list(password, false);
            } catch (IOException | RuntimeException error) {
                failure = String.valueOf(error.getMessage());
            } finally {
                PlayerAccounts.Listing shown = listing;
                String problem = failure;
                postIfActive(() -> {
                    playerSyncing = false;
                    if (shown == null) {
                        playerSynced = false;
                        playStep = 0;
                        reportError("ACCOUNT_SYNC", problem);
                        refreshWizard();
                        return;
                    }
                    showAccounts(shown);
                    advancePlay();
                });
            }
        });
    }

    private void showAccounts(PlayerAccounts.Listing accounts) {
        playerSynced = true;
        playerNames.clear();
        playerLabels.clear();
        playerNames.addAll(accounts.users);
        playerUids.clear();
        playerUids.addAll(accounts.uids);
        for (int position = 0; position < accounts.users.size(); position++) {
            playerLabels.add(PlayerAccounts.label(accounts, position,
                getString(R.string.account_label), getString(R.string.account_label_last)));
        }
        playerCurrent = accounts.current;
        render();
    }

    private void selectPlayer(String username) {
        selectPlayer(username, false);
    }

    private void selectPlayer(String username, boolean newlyCreated) {
        String password = runtimeState.databasePassword;
        if (accountChanging || playerSyncing || password == null || runtimeState.mode != RuntimeState.Mode.LOCAL) return;
        accountChanging = true;
        render();
        executeIfActive(ACCOUNT_EXECUTOR, () -> {
            try {
                PlayerAccounts.select(username, password);
                postIfActive(() -> {
                    accountChanging = false;
                    playerCurrent = username;
                    record("Account selected");
                    syncPlayers();
                });
            } catch (IOException error) {
                postIfActive(() -> {
                    accountChanging = false;
                    playStep = 0;
                    if (newlyCreated) notice = getString(R.string.account_created_select);
                    else reportError("ACCOUNT_SELECT", String.valueOf(error.getMessage()));
                    syncPlayers();
                });
            }
        });
    }

    private void showEditAccountDialog(long uid, String oldLoginId) {
        LinearLayout fields = w.column();
        EditText loginId = accountField(getString(R.string.account_login_id));
        loginId.setText(oldLoginId);
        fields.addView(loginId);
        EditText password = accountField(getString(R.string.account_new_password));
        password.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_PASSWORD);
        password.setSaveEnabled(false);
        fields.addView(password);
        showDialog(getString(R.string.account_edit), fields, getString(R.string.account_save), () -> {
            String name = loginId.getText().toString().trim();
            if (!PlayerAccounts.validLoginId(name)) {
                loginId.setError(getString(R.string.account_invalid_name));
                return false;
            }
            char[] secret = new char[password.length()];
            password.getText().getChars(0, password.length(), secret, 0);
            if (!PlayerAccounts.validLoginPassword(secret)) {
                java.util.Arrays.fill(secret, '\0');
                password.setError(getString(R.string.account_password_invalid));
                return false;
            }
            if (!editAccountCredentials(uid, oldLoginId, name, secret)) {
                java.util.Arrays.fill(secret, '\0');
                return false;
            }
            password.getText().clear();
            return true;
        }, true, pal.ink);
    }

    private boolean editAccountCredentials(long uid, String oldLoginId, String loginId, char[] secret) {
        String databasePassword = runtimeState.databasePassword;
        if (accountChanging || playerSyncing || maintenanceRequested ||
                runtimeState.mode != RuntimeState.Mode.LOCAL || databasePassword == null) return false;
        accountChanging = true;
        render();
        executeIfActive(ACCOUNT_EXECUTOR, () -> {
            int message = R.string.account_edit_saved;
            try {
                PlayerAccounts.editCredentials(databasePassword, uid, oldLoginId, loginId, secret);
            } catch (PlayerAccounts.Refused error) {
                message = error.reason == PlayerAccounts.Refused.NAME_IN_USE
                    ? R.string.account_name_taken : R.string.account_edit_failed;
            } catch (IOException error) {
                message = R.string.account_edit_failed;
            } finally {
                java.util.Arrays.fill(secret, '\0');
            }
            int result = message;
            postIfActive(() -> {
                accountChanging = false;
                Toast.makeText(this, result, Toast.LENGTH_LONG).show();
                syncPlayers();
            });
        });
        return true;
    }

    private void showAddAccountDialog() {
        EditText username = accountField(getString(R.string.account_username));
        showDialog(getString(R.string.account_add_title), username, getString(R.string.account_add_action), () -> {
            String name = username.getText().toString();
            if (!PlayerAccounts.validName(name)) {
                username.setError(getString(R.string.account_invalid_name));
                return false;
            }
            addAccount(name.trim());
            return true;
        }, true, pal.ink);
    }

    private EditText accountField(String hint) {
        EditText field = new EditText(this);
        field.setHint(hint);
        field.setHintTextColor(pal.sub);
        field.setTextColor(pal.ink);
        field.setTextSize(16);
        field.setSingleLine(true);
        field.setInputType(InputType.TYPE_CLASS_TEXT);
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(Widgets.MATCH, Widgets.WRAP);
        params.topMargin = w.dp(12);
        field.setLayoutParams(params);
        return field;
    }

    private void addAccount(String username) {
        if (accountChanging || playerSyncing || runtimeState.mode != RuntimeState.Mode.LOCAL) return;
        Intent result = new Intent(ACCOUNT_CREATE_ACTION).putExtra("username", username);
        long expires = SystemClock.elapsedRealtime() + ACCOUNT_CREATE_TIMEOUT_MS;
        getSharedPreferences("account-operation", MODE_PRIVATE).edit().putLong("createExpires", expires).commit();
        accountChanging = runSetupCommand(new String[] {"account-create", username}, result);
        if (accountChanging) {
            ui.postAtTime(accountCreateTimeout, SystemClock.uptimeMillis() + ACCOUNT_CREATE_TIMEOUT_MS);
        } else {
            finishAccountCreate();
            reportError("ACCOUNT_ADD", "Could not request account creation from Termux");
        }
    }

    private void finishAccountCreate() {
        accountChanging = false;
        ui.removeCallbacks(accountCreateTimeout);
        getSharedPreferences("account-operation", MODE_PRIVATE).edit().remove("createExpires").apply();
        TermuxResultReceiver.clear(this, ACCOUNT_CREATE_ACTION);
    }

    private void restoreAccountCreation() {
        long expires = getSharedPreferences("account-operation", MODE_PRIVATE).getLong("createExpires", 0);
        if (expires == 0 || accountChanging) return;
        accountChanging = true;
        ui.postDelayed(accountCreateTimeout, Math.min(ACCOUNT_CREATE_TIMEOUT_MS,
            Math.max(0, expires - SystemClock.elapsedRealtime())));
    }

    private void confirmDeleteAccount(String username, String label) {
        showDialog(getString(R.string.account_delete_title), getString(R.string.account_delete_body, label),
            getString(R.string.un_delete), () -> deleteAccount(username), true);
    }

    private boolean accountMaintenanceAttempted;

    private void deleteAccount(String username) {
        if (requestMaintenance(username)) return;
        // The row could be swiped while something else ran; say why nothing happened and what to do.
        errorText = getString(R.string.account_delete_busy);
        render();
    }

    private boolean requestMaintenance(String username) {
        if (accountChanging || playerSyncing || maintenanceRequested || startDeadline != 0 || updatePhase != Phase.IDLE
            || !runtimeStatusInstalled || onlineServices < 0) return false;
        maintenanceDelete = username;
        maintenanceRequested = true;
        accountMaintenanceAttempted = true;
        maintenanceDeadline = SystemClock.elapsedRealtime() + 2 * START_TIMEOUT_MS;
        if (onlineServices == 0) dispatchMaintenance();
        else dispatchStack(true, false);
        return true;
    }

    private void dispatchMaintenance() {
        if (!runSetupCommand(new String[] {"maintenance"}, null)) {
            maintenanceRequested = false;
            reportError("ACCOUNT_DELETE", "Could not start database maintenance");
        } else {
            checkServices();
        }
    }

    private void runAccountMaintenance() {
        boolean automaticRecovery = runtimeState.mode == RuntimeState.Mode.RECOVERY;
        String username = automaticRecovery ? null : maintenanceDelete;
        String password = runtimeState.databasePassword;
        if (password == null) return;
        maintenanceDelete = null;
        maintenanceRequested = false;
        accountChanging = accountDeleting = true;
        if (automaticRecovery && startDeadline != 0) startDeadline = SystemClock.elapsedRealtime() + 900_000L;
        executeIfActive(ACCOUNT_EXECUTOR, () -> {
            PlayerAccounts.Listing listing = null;
            Exception failure = null;
            try {
                if (username != null) PlayerAccounts.delete(username, password);
                listing = PlayerAccounts.list(password, true);
            } catch (IOException | RuntimeException error) {
                failure = error;
            }
            PlayerAccounts.Listing shown = listing;
            Exception problem = failure;
            // The stop request must reach Termux even if the activity was replaced.
            runSetupCommand(new String[] {automaticRecovery && problem == null ? "account-recovered" : "stop"}, null);
            postIfActive(() -> {
                runtimeState = RuntimeState.read("");
                accountDeleting = accountChanging = false;
                if (shown != null) showAccounts(shown);
                if (problem instanceof PlayerAccounts.Refused
                    && ((PlayerAccounts.Refused) problem).reason == PlayerAccounts.Refused.PENDING) {
                    Toast.makeText(this, R.string.account_delete_pending, Toast.LENGTH_LONG).show();
                } else if (problem != null) {
                    reportError("ACCOUNT_DELETE", String.valueOf(problem.getMessage()));
                }
                checkServices();
            });
        });
    }

    private void refreshServerButton() {
        refreshWizard();
    }

    private void refreshVpnButton() {
        String failure = GameProxyVpnService.takeError();
        if (playStep != 2 || GameProxyVpnService.isConnectedFor(clientPackage(selectedRegion()))) {
            vpnStartDeadline = 0;
        } else if (failure == null && vpnStartDeadline != 0 && SystemClock.elapsedRealtime() >= vpnStartDeadline) {
            failure = "RELAY_START_TIMEOUT";
        }
        // Another VPN taking over or the VPN consent being gone are the user's choices: never undone behind their back.
        if (failure != null && playStep == 2 && !relayRetried
                && !failure.contains("RELAY_REVOKED") && !failure.contains("RELAY_ESTABLISH")) {
            // One quiet retry first: a relay that failed to come up usually starts on a second try, and asking the user to
            // stop and start the server for it is the one thing they should not have to work out.
            relayRetried = true;
            record("Relay failed (" + failure + "), retrying once");
            vpnStartDeadline = 0;
            stopRelayVpn();
            ui.postDelayed(() -> { if (playStep == 2 && !destroyed) startRelayVpn(); }, 1_000);
            failure = null;
        }
        if (failure != null) {
            vpnStartDeadline = 0;
            relayRetried = false;
            playStep = RuntimeState.playStepAfterVpnFailure(playStep);
            reportError("RELAY", failure);
            refreshWizard();
        }
        boolean connected = GameProxyVpnService.isConnected();
        if (connected) relayRetried = false;
        if (vpnConnected != connected) record(connected ? "Relay connected" : "Relay stopped");
        vpnConnected = connected;
        advancePlay();
        if (visible) ui.postDelayed(updateVpnButton, 500);
    }

    private RegionProfile selectedRegion() {
        return REGIONS[selectedRegionIndex];
    }

    private boolean reachable(String host, int port) {
        try (Socket socket = new Socket()) {
            socket.connect(new InetSocketAddress(host, port), 1200);
            return true;
        } catch (Exception ignored) {
            return false;
        }
    }

    private List<String> installedClients() {
        List<String> found = new ArrayList<>();
        Intent launcher = new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER);
        for (ResolveInfo info : getPackageManager().queryIntentActivities(launcher, 0)) {
            String name = info.activityInfo.packageName;
            if (ClientPackages.region(name) != null && !found.contains(name)) found.add(name);
        }
        for (String build : ClientPackages.KNOWN_BUILDS) {
            if (!found.contains(build) && installed(build)) found.add(build);
        }
        return found;
    }

    private String clientPackage(RegionProfile region) {
        return ClientPackages.choose(region.name, installedClients(), region.packageName);
    }

    private String currentVersion() {
        try {
            String version = getPackageManager().getPackageInfo(getPackageName(), 0).versionName;
            return version == null ? "0" : version;
        } catch (PackageManager.NameNotFoundException ignored) {
            return "0";
        }
    }

    private void showAvailableUpdate() {
        String tag = getSharedPreferences("app-update", MODE_PRIVATE).getString("availableTag", null);
        String version = UpdateChecker.versionOfTag(tag);
        boolean newer = version != null && UpdateChecker.compare(version, currentVersion()) > 0;
        availableTag = newer ? tag : null;
        render();
    }

    private void checkUpdates(boolean manual) {
        if (updateChecking) return;
        SharedPreferences preferences = getSharedPreferences("app-update", MODE_PRIVATE);
        long now = SystemClock.elapsedRealtime();
        long lastSuccess = preferences.getLong("lastAppCheck", preferences.getLong("lastSuccess", 0));
        long age = System.currentTimeMillis() - lastSuccess;
        boolean recentlyChecked = lastUpdateCheckAt != 0 && now - lastUpdateCheckAt < UPDATE_CHECK_INTERVAL_MS;
        boolean fresh = lastSuccess > 0 && age >= 0 && age < UPDATE_CHECK_INTERVAL_MS;
        boolean checkApp = manual || (!recentlyChecked && !fresh);
        if (checkApp) lastUpdateCheckAt = now;
        boolean previousAppFailure = appCheckFailed;
        updateChecking = true;
        render();
        String repository = getString(R.string.update_repository);
        String current = currentVersion();
        executeIfActive(updateExecutor, () -> {
            // The server manifest and the release list are independent requests: fetch them side by side.
            FutureTask<UpdateChecker.ServerBuild> serverCheck = new FutureTask<>(() -> AppUpdater.checkServer(repository));
            if (checkApp) new Thread(serverCheck, "server-update-check").start();
            else serverCheck.run();
            boolean appFailed = previousAppFailure;
            if (checkApp) {
                try {
                    String tag = AppUpdater.check(repository, current);
                    preferences.edit().putString("availableTag", tag).putLong("lastAppCheck", System.currentTimeMillis()).apply();
                    appFailed = false;
                } catch (Exception error) {
                    appFailed = true;
                    record("Update check failed: " + error.getClass().getSimpleName());
                }
            }
            boolean serverFailed = false;
            try {
                cacheServerBuild(serverCheck.get());
            } catch (InterruptedException error) {
                Thread.currentThread().interrupt();
                serverCheck.cancel(true);
                serverFailed = true;
                record("Server update check failed: " + error.getClass().getSimpleName());
            } catch (Exception error) {
                Throwable cause = error instanceof ExecutionException && error.getCause() != null ? error.getCause() : error;
                serverFailed = true;
                record("Server update check failed: " + cause.getClass().getSimpleName());
            }
            boolean appFailure = appFailed;
            boolean success = !appFailure && !serverFailed;
            if (success) preferences.edit().putLong("lastSuccess", preferences.getLong("lastAppCheck", lastSuccess)).apply();
            postIfActive(() -> {
                appCheckFailed = appFailure;
                updateChecking = false;
                updateChecked = success;
                updateCheckFailed = !success;
                showAvailableUpdate();
            });
        });
    }

    private UpdateChecker.ServerBuild cachedServerBuild() {
        SharedPreferences state = getSharedPreferences("server-update", MODE_PRIVATE);
        if (!getString(R.string.update_repository).equals(state.getString("repository", ""))) return null;
        return UpdateChecker.ServerBuild.from(state.getString("commit", ""), state.getString("sha256", ""));
    }

    private void cacheServerBuild(UpdateChecker.ServerBuild build) {
        SharedPreferences.Editor state = getSharedPreferences("server-update", MODE_PRIVATE).edit()
            .putString("repository", getString(R.string.update_repository));
        if (build == null) state.remove("commit").remove("sha256");
        else state.putString("commit", build.commit).putString("sha256", build.sha256);
        state.apply();
    }

    private void selectRuntimeUpdate() {
        if (runtimeMetadataChecking) return;
        runtimeMetadataChecking = true;
        render();
        String repository = getString(R.string.update_repository);
        String installed = getSharedPreferences("setup", MODE_PRIVATE).getString("serverRevision", "");
        UpdateChecker.ServerBuild cached = cachedServerBuild();
        executeIfActive(updateExecutor, () -> {
            UpdateChecker.ServerBuild choice;
            try {
                choice = AppUpdater.checkServer(repository);
                cacheServerBuild(choice);
            } catch (Exception error) {
                choice = cached;
                record("Server update metadata unavailable: " + error.getClass().getSimpleName());
            }
            if (!installed.isEmpty() && choice == null && cached != null && installed.equals(cached.commit)) choice = cached;
            if (!installed.isEmpty() && choice == null) {
                postIfActive(() -> {
                    runtimeMetadataChecking = false;
                    reportError("UPDATE_FAILED", ErrorHints.UPDATE_INFO_UNAVAILABLE);
                });
                return;
            }
            UpdateChecker.ServerBuild selected = choice;
            postIfActive(() -> {
                runtimeMetadataChecking = false;
                if (updatePhase != Phase.IDLE || startDeadline != 0 || unBusy != 0 || maintenanceRequested || accountChanging) return;
                selectedServerBuild = selected;
                updatePhase = Phase.CHECKING_SERVICES;
                installPhase = -1;
                updateFraction = -1f;
                updateStage = -1;
                updateInStage = -1f;
                notice = null;
                errorText = null;
                refreshServerButton();
                checkServices();
            });
        });
    }

    private void installAppUpdate() {
        String tag = availableTag;
        if (tag == null || !canInstallAppUpdate()) return;
        if (!getPackageManager().canRequestPackageInstalls()) {
            Toast.makeText(this, R.string.allow_install_return, Toast.LENGTH_LONG).show();
            getSharedPreferences("setup", MODE_PRIVATE).edit().putString("installAfterAllow", "app-update").apply();
            openSafely(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + getPackageName())));
            return;
        }
        String repository = getString(R.string.update_repository);
        Context app = getApplicationContext();
        // Runs outside this Activity: a rotation or a theme switch meanwhile shows the same download, never a second one.
        BackgroundJobs.start(APP_UPDATE_JOB, tag, job -> {
            int[] shownPercent = {-2};
            File apk = AppUpdater.download(app, repository, tag, (done, total) -> {
                int percent = total > 0 ? (int) (done * 100 / total) : -1;
                if (percent == shownPercent[0]) return;
                shownPercent[0] = percent;
                job.progress(done, total);
            });
            PendingIntent result = PendingIntent.getBroadcast(app, 0, new Intent(app, InstallResultReceiver.class),
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_MUTABLE);
            AppUpdater.install(app, apk, result);
        }, BackgroundJobs.THREAD);
        syncJobs();
    }

    /** Mirrors the background downloads, also those an earlier Activity started, into the flags the screens read. */
    private void readJobs() {
        BackgroundJobs.Job app = BackgroundJobs.find(APP_UPDATE_JOB);
        appUpdating = app != null;
        if (app != null) appFraction = jobFraction(app);
        BackgroundJobs.Job dependency = BackgroundJobs.find(DEPENDENCY_JOB);
        dependencyBusy = dependency != null;
        if (dependency != null) {
            String title = Dependencies.Kind.valueOf(dependency.detail).title;
            dependencyStatus = dependency.done() > 0 ? getString(R.string.downloading_dep_mb, title, dependency.done() >> 20)
                : getString(R.string.downloading_dep, title);
            dependencyFraction = jobFraction(dependency);
        }
    }

    private static float jobFraction(BackgroundJobs.Job job) {
        return job.total() > 0 ? (float) job.done() / job.total() : -1f;
    }

    /** Takes a finished download's result once and shows the current state; runs on the UI thread. */
    private void syncJobs() {
        if (destroyed) return;
        boolean wasUpdating = appUpdating, wasBusy = dependencyBusy;
        BackgroundJobs.Job app = BackgroundJobs.collect(APP_UPDATE_JOB);
        BackgroundJobs.Job dependency = BackgroundJobs.collect(DEPENDENCY_JOB);
        readJobs();
        if (appUpdating && appProgress != null) appProgress.set("app", appFraction);
        if (dependencyBusy) {
            if (dependencyProgress != null) dependencyProgress.set("dependency", dependencyFraction);
            if (dependencyButton != null) dependencyButton.setText(dependencyStatus);
        }
        if (app != null) {
            if (app.error() == null) record("Update " + app.detail + " handed to the installer");
            else reportError("APP_UPDATE", ErrorHints.describe(app.error()));
        }
        if (dependency != null) finishDependency(Dependencies.Kind.valueOf(dependency.detail), dependency.error());
        if (app != null || appUpdating != wasUpdating) showAvailableUpdate();
        if (dependency != null || dependencyBusy != wasBusy) refreshWizard();
    }

    private void finishDependency(Dependencies.Kind kind, Throwable error) {
        if (error == null) {
            record(kind.title + " handed to the installer");
            dependencyFailures = 0;
            errorText = null;
            return;
        }
        String detail = kind.title + ": " + ErrorHints.describe(error);
        reportError("DEPENDENCY", detail);
        // The first failure is retried with the same button. Only a repeat (and not a full phone) opens the
        // release page as the manual way out.
        if (++dependencyFailures >= 2 && ErrorHints.messageFor("DEPENDENCY", detail) != R.string.err_no_space) {
            Toast.makeText(this, getString(R.string.download_failed, kind.title), Toast.LENGTH_LONG).show();
            try {
                startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(kind.releasesPage())));
            } catch (ActivityNotFoundException ignored) {
                // No browser: the error above still says what to do.
            }
        }
    }

    private void refreshWizard() {
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        SetupFlow.State current = new SetupFlow.State();
        current.termuxInstalled = installed(TERMUX_PACKAGE);
        current.termuxPermission = checkSelfPermission(TERMUX_RUN_PERMISSION) == PackageManager.PERMISSION_GRANTED;
        current.termuxReady = termuxStatusReady;
        current.bootstrapOpened = setup.getBoolean("bootstrapOpened", false);
        current.runtimeInstalled = termuxStatusReady && runtimeStatusInstalled;
        current.clientInstalled = installed(clientPackage(selectedRegion()));
        SetupFlow.State base = new SetupFlow.State();
        base.termuxInstalled = current.termuxInstalled;
        base.termuxPermission = current.termuxPermission;
        base.termuxReady = current.termuxReady;
        base.bootstrapOpened = current.bootstrapOpened;
        base.runtimeInstalled = current.runtimeInstalled;
        base.clientInstalled = current.clientInstalled;
        wizardBase = SetupFlow.next(base);
        current.busy = updatePhase != Phase.IDLE || startDeadline != 0;
        current.playing = playStep != 0;
        wizardStep = SetupFlow.next(current);
        boolean pending = SetupFlow.setupPending(current) && !setup.getBoolean("setupSkipped", false);
        boolean noClient = wizardBase == SetupFlow.Step.NO_CLIENT && !noClientDismissed && playStep == 0;
        fullScreenWizard = ApkResourceSwap.get(this) == null && (pending || noClient || setupFinished);
        if (dependencyBusy) wizardStep = SetupFlow.Step.BUSY;
        // Periodic refreshes wait while the custom-server address is being typed, so the field is not rebuilt under the
        // keyboard; taps on that screen still render themselves.
        if (!typingAddress()) render();
    }

    private boolean typingAddress() {
        return screen == Screen.REGION && renderedScreen == Screen.REGION && addressField != null && addressField.hasFocus();
    }

    private void checkTermuxStatus() {
        if (!installed(TERMUX_PACKAGE) || packageDisabled(TERMUX_PACKAGE)
            || checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) return;
        runTermuxCommand(TermuxCommands.status(), new Intent(STATUS_ACTION));
    }

    private void queryRuntimeState() {
        if (!runTermuxCommand(TermuxCommands.state(), new Intent(RUNTIME_STATE_ACTION)))
            TermuxResultReceiver.clear(this, RUNTIME_STATE_ACTION);
    }

    private boolean runSetupCommand(String[] args, Intent result) {
        return runTermuxCommand(TermuxCommands.setup(args), result);
    }

    private boolean runTermuxCommand(String[] args, Intent result) {
        return TermuxCommands.run(this, args, result);
    }

    private void installDependency(Dependencies.Kind kind) {
        if (!canInstallAppUpdate()) return;
        String deviceIssue = Dependencies.deviceIssue(android.os.Build.SUPPORTED_ABIS, freeBytes(getCacheDir()), kind);
        if (deviceIssue != null) {
            reportError("DEPENDENCY", deviceIssue);
            return;
        }
        if (!getPackageManager().canRequestPackageInstalls()) {
            Toast.makeText(this, R.string.allow_install_return, Toast.LENGTH_LONG).show();
            // Coming back with the switch on carries on by itself (onStart); coming back without it asks nothing again.
            getSharedPreferences("setup", MODE_PRIVATE).edit().putString("installAfterAllow", kind.name()).apply();
            openSafely(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + getPackageName())));
            return;
        }
        Context app = getApplicationContext();
        BackgroundJobs.start(DEPENDENCY_JOB, kind.name(), job -> {
            long[] shownStep = {-2};
            File apk = AppUpdater.downloadDependency(app, kind, (done, total) -> {
                long step = total > 0 ? done * 100 / total : done >> 20;
                if (step == shownStep[0]) return;
                shownStep[0] = step;
                job.progress(done, total);
            });
            PendingIntent result = PendingIntent.getBroadcast(app, 0, new Intent(app, InstallResultReceiver.class),
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_MUTABLE);
            AppUpdater.install(app, apk, kind.packageName, result);
        }, BackgroundJobs.THREAD);
        syncJobs();
    }

    /**
     * Space a download can use, counting cached data Android will clear on its own; a phone full of other apps' caches
     * is not "full". Falls back to the plain free space when the storage cannot say.
     */
    private long freeBytes(File directory) {
        try {
            android.os.storage.StorageManager storage = getSystemService(android.os.storage.StorageManager.class);
            if (storage != null) return storage.getAllocatableBytes(storage.getUuidForPath(directory));
        } catch (IOException | RuntimeException ignored) {
            // Unknown volume or a vendor that refuses: the plain figure below is still honest, only more cautious.
        }
        return directory.getUsableSpace();
    }

    /** Back from "Install unknown apps": carry on with the install the user asked for, once, if the switch is now on. */
    private void resumeInstallAfterAllow() {
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        String pending = setup.getString("installAfterAllow", null);
        if (pending == null) return;
        setup.edit().remove("installAfterAllow").apply();
        if (!getPackageManager().canRequestPackageInstalls()) return;
        if (pending.equals("app-update")) {
            installAppUpdate();
            return;
        }
        for (String prefix : new String[] {"local-apk:", "official-apk:"}) {
            if (pending.startsWith(prefix) && ClientPackages.region(pending.substring(prefix.length())) != null) {
                chooseGameApks(pending.substring(prefix.length()), prefix.equals("local-apk:"));
                return;
            }
        }
        for (Dependencies.Kind kind : Dependencies.Kind.values()) {
            if (kind.name().equals(pending) && !installed(kind.packageName)) installDependency(kind);
        }
    }

    private void copyBootstrap() {
        ClipboardManager clipboard = (ClipboardManager) getSystemService(CLIPBOARD_SERVICE);
        clipboard.setPrimaryClip(ClipData.newPlainText("Termux command", SetupFlow.BOOTSTRAP_COMMAND));
        getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("bootstrapOpened", true).apply();
        Toast.makeText(this, R.string.copied_paste, Toast.LENGTH_LONG).show();
        Intent termux = getPackageManager().getLaunchIntentForPackage(TERMUX_PACKAGE);
        if (termux != null) startActivity(termux);
        refreshWizard();
    }

    private void onWizard() {
        switch (wizardStep) {
            case TERMUX_MISSING:
                installDependency(Dependencies.Kind.TERMUX);
                break;
            case TERMUX_PERMISSION:
                requestTermuxPermissionWithFallback();
                break;
            case TERMUX_BOOTSTRAP:
                copyBootstrap();
                break;
            case TERMUX_CONFIRM:
                // Termux only answers once the pasted command has run: ask it first instead of starting an install that
                // Termux would refuse without a word.
                errorText = null;
                installAfterStatus = true;
                ui.removeCallbacks(bootstrapCheckTimeout);
                ui.postDelayed(bootstrapCheckTimeout, BOOTSTRAP_CHECK_MS);
                checkTermuxStatus();
                refreshWizard();
                break;
            case RUNTIME:
                setupFailed = false;
                errorText = null;
                requestRuntimeUpdate();
                break;
            case NO_CLIENT:
                refreshWizard();
                break;
            case PLAY:
            case CANCEL:
                togglePlay();
                break;
            default:
                break;
        }
    }

    private void togglePlay() {
        if (playStep != 0) {
            playStep = 0;
            preloadPlayRegion = null;
            preloadWaitingForProbe = false;
            playWaitingForProbe = false;
            refreshWizard();
            return;
        }
        if (serviceProbeStale()) {
            playWaitingForProbe = true;
            checkServices();
            return;
        }
        beginPlay();
    }

    private boolean serviceProbeStale() {
        return onlineServices < 0 || lastServiceCheckAt == 0
            || SystemClock.elapsedRealtime() - lastServiceCheckAt >= IDLE_PROBE_INTERVAL_MS;
    }

    private boolean beginPlay() {
        if (updatePhase != Phase.IDLE || startDeadline != 0 || accountDeleting || maintenanceRequested || accountChanging) return false;
        if (!servicesReady() && customServer() && customAddress() == null) {
            reportError("PUBLIC_ADDRESS", "Custom server address is invalid");
            return false;
        }
        if (preloadPlayRegion != null && !servicesReady()
                && ((onlineServices > 0 && !remoteStopped())
                    || "legacy".equals(getSharedPreferences("setup", MODE_PRIVATE).getString("runtimeVersion", "")))) {
            return false;
        }
        // Before the server or the VPN starts: a game that would open with stale MOD settings is stopped here.
        if (preloadPlayRegion == null && gateBlocksPlay()) return false;
        playStep = 1;
        playSawStart = false;
        errorText = null;
        if (!servicesReady()) runTermuxStack(false);
        if (serviceUp[0] && !playerSynced && !playerSyncing && !accountChanging) syncPlayers();
        refreshWizard();
        advancePlay();
        return true;
    }

    private void requestPreparedPreloadLaunch(String region) {
        if (!selectedRegion().name.equals(region) || playStep != 0 || startDeadline != 0
                || updatePhase != Phase.IDLE || accountDeleting || maintenanceRequested || accountChanging) {
            setClientCdnNotice(region, getString(R.string.client_manage_preload_relay_pending), true);
            return;
        }
        preloadPlayRegion = region;
        setClientCdnNotice(region, getString(R.string.client_manage_preload_connecting), false);
        if (serviceProbeStale()) {
            preloadWaitingForProbe = true;
            checkServices();
        } else {
            startPreparedPreloadPlay();
        }
    }

    private void startPreparedPreloadPlay() {
        preloadWaitingForProbe = false;
        String region = preloadPlayRegion;
        if (region == null) return;
        if (playStep != 0 || !selectedRegion().name.equals(region) || !beginPlay()) {
            preloadPlayRegion = null;
            setClientCdnNotice(region, getString(R.string.client_manage_preload_relay_pending), true);
        }
    }

    private void advancePlay() {
        if (playStep == 0 || updatePhase != Phase.IDLE) return;
        if (lastServiceCheckAt == 0 || SystemClock.elapsedRealtime() - lastServiceCheckAt >= IDLE_PROBE_INTERVAL_MS) {
            checkServices();
            return;
        }
        if (playStep == 2 && !servicesReady()) {
            playStep = 0;
            refreshWizard();
            return;
        }
        if (startDeadline != 0) {
            playSawStart = true;
            return;
        }
        if (accountChanging || playerSyncing) return;
        if (playStep == 1) {
            if (servicesReady()) {
                if (!playerReady()) return;
                playStep = 2;
                if (!GameProxyVpnService.isConnectedFor(clientPackage(selectedRegion()))) {
                    prepareVpn();
                    return;
                }
            } else if (playSawStart) {
                playStep = 0;
                refreshWizard();
                return;
            } else {
                return;
            }
        }
        if (playStep == 2 && playerReady() && GameProxyVpnService.isConnectedFor(clientPackage(selectedRegion()))) {
            playStep = 0;
            String preloadRegion = preloadPlayRegion;
            preloadPlayRegion = null;
            if (preloadRegion == null) {
                launchGame();
            } else if (selectedRegion().name.equals(preloadRegion)
                    && !resourcesUnavailable(clientPackage(selectedRegion()))
                    && watchPreloadCompatibility(preloadRegion, clientPackage(selectedRegion()))
                    && openInstalledGame(clientPackage(selectedRegion()))) {
                setClientCdnNotice(preloadRegion, getString(R.string.client_manage_preload_launched), false);
            } else {
                setClientCdnNotice(preloadRegion, getString(R.string.client_manage_preload_relay_pending), true);
            }
            refreshWizard();
        }
    }

    private boolean watchPreloadCompatibility(String region, String gamePackage) {
        PreloadCompatibility plan = preloadCompatibility;
        preloadCompatibility = null;
        if (plan == null) return true;
        if (!region.equals(plan.region())) return false;
        Intent callback = new Intent(PRELOAD_COMPAT_RESULT).putExtra("region", region);
        try {
            if (ClientCdnCommand.run(this, java.util.UUID.randomUUID().toString().replace("-", ""),
                    new String[] {"compat", gamePackage, region.toLowerCase(java.util.Locale.ROOT), plan.version(),
                        plan.build(), plan.matrixHash()}, callback)) return true;
        } catch (IOException error) {
            android.util.Log.w("CradleApkSwap", "Could not start preload compatibility", error);
        }
        TermuxResultReceiver.clear(this, PRELOAD_COMPAT_RESULT);
        return false;
    }

    private void launchGame() {
        launchGame(selectedRegion());
    }

    private boolean resourcesUnavailable(String gamePackage) {
        ApkResourceSwap.Job swap = ApkResourceSwap.get(this);
        if (swap == null || !swap.packageName().equals(gamePackage)) return false;
        Toast.makeText(this, R.string.apk_resources_launch_blocked, Toast.LENGTH_LONG).show();
        return true;
    }

    private boolean launchGame(RegionProfile region) {
        String gamePackage = clientPackage(region);
        if (resourcesUnavailable(gamePackage)) return false;
        android.content.pm.PackageInfo info;
        try { info = getPackageManager().getPackageInfo(gamePackage, 0); }
        catch (PackageManager.NameNotFoundException error) { reportError("MOD_CLIENT", "Game package not found: " + gamePackage); return false; }
        if (!gateReady(gamePackage, info)) {
            reportError("MOD_GATE", GATE_STALE);
            return false;
        }
        return openInstalledGame(gamePackage);
    }

    private static final String GATE_STALE = "The applied game server connection does not match this game or server setting";

    /** True, with the error shown, when the selected game is installed but its applied MOD gate no longer matches. */
    private boolean gateBlocksPlay() {
        String gamePackage = clientPackage(selectedRegion());
        android.content.pm.PackageInfo info;
        try { info = getPackageManager().getPackageInfo(gamePackage, 0); }
        catch (PackageManager.NameNotFoundException missing) { return false; }
        if (gateReady(gamePackage, info)) return false;
        reportError("MOD_GATE", GATE_STALE);
        return true;
    }

    private boolean gateReady(String gamePackage, android.content.pm.PackageInfo info) {
        boolean enabled = getSharedPreferences("client-mods", MODE_PRIVATE).getBoolean("gate", false);
        SharedPreferences state = getSharedPreferences("gate-mod-state", MODE_PRIVATE);
        return ModSelection.gateMatches(state.getString(gamePackage, "off|"), enabled, customServer(), customAddress(),
            state.getLong(gamePackage + ".version", -1), info.getLongVersionCode(),
            state.getLong(gamePackage + ".installed", -1), info.firstInstallTime);
    }

    private boolean openInstalledGame(String gamePackage) {
        Intent launch = getPackageManager().getLaunchIntentForPackage(gamePackage);
        if (launch == null) {
            reportError("LAUNCH", "Game cannot be opened");
            return false;
        }
        record("Launching game");
        try {
            startActivity(launch);
        } catch (ActivityNotFoundException | SecurityException error) {
            reportError("LAUNCH", ErrorHints.describe(error));
            return false;
        }
        return true;
    }

    private boolean packageDisabled(String packageName) {
        try {
            return !getPackageManager().getApplicationInfo(packageName, 0).enabled;
        } catch (PackageManager.NameNotFoundException ignored) {
            return false;
        }
    }

    /** When this copy of Termux was installed, or -1 without it: a reinstalled Termux has to be set up again. */
    private long termuxInstallTime() {
        try {
            return getPackageManager().getPackageInfo(TERMUX_PACKAGE, 0).firstInstallTime;
        } catch (PackageManager.NameNotFoundException ignored) {
            return -1;
        }
    }

    /**
     * A new Activity knows nothing until Termux answers the status check, which takes a Termux round trip and longer on a
     * slow phone, or never comes when Termux is kept from starting. Without this a phone that was set up long ago opened on the
     * paste step every time, and "I pasted it" then asked to paste again. What Termux said last time stands until it answers,
     * as long as it is still the same copy of Termux.
     */
    private void assumeLastTermuxStatus(SharedPreferences setup) {
        if (termuxStatusReady || !setup.getBoolean("termuxReady", false)) return;
        long installedAt = termuxInstallTime();
        if (installedAt < 0 || setup.getLong("termuxReadyInstall", -2) != installedAt) return;
        termuxStatusReady = true;
        termuxStatusAssumed = true;
        runtimeStatusInstalled = setup.getBoolean("runtimeInstalled", false);
    }

    private boolean installed(String packageName) {
        try {
            getPackageManager().getApplicationInfo(packageName, 0);
            return true;
        } catch (PackageManager.NameNotFoundException ignored) {
            return false;
        }
    }

    private boolean termuxReadyForCommand() {
        if (packageDisabled(TERMUX_PACKAGE)) {
            reportError("TERMUX_DISABLED", "Termux is disabled");
            return false;
        }
        if (!installed(TERMUX_PACKAGE)) {
            reportError("TERMUX_MISSING", "Termux not installed");
            return false;
        }
        return true;
    }

    private void runTermuxStack(boolean stopRequested) {
        if (startDeadline != 0 || accountDeleting || maintenanceRequested || accountChanging) return;
        if (!stopRequested && "legacy".equals(getSharedPreferences("setup", MODE_PRIVATE).getString("runtimeVersion", ""))) {
            playStep = 0;
            requestRuntimeUpdate();
            return;
        }
        if (!stopRequested && customServer() && customAddress() == null) {
            reportError("PUBLIC_ADDRESS", "Custom server address is invalid");
            return;
        }
        boolean replace = !stopRequested && onlineServices > 0 && !servicesReady() && !remoteStopped();
        dispatchStack(stopRequested || replace, replace);
    }

    /** Stops the server stack and starts it again, the one step that brings back a relay that would not start. */
    private void restartServer() {
        if (startDeadline != 0 || updatePhase != Phase.IDLE || accountDeleting || maintenanceRequested || accountChanging) return;
        lastTimedOut = false;
        errorText = null;
        notice = null;
        playStep = 0;
        dispatchStack(true, true);
        render();
    }

    private void dispatchStack(boolean stopRequested, boolean restart) {
        if (!termuxReadyForCommand()) return;
        if (checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[] {TERMUX_RUN_PERMISSION},
                stopRequested && !restart ? TERMUX_STOP_PERMISSION_REQUEST : TERMUX_PERMISSION_REQUEST);
            return;
        }
        String target = customAddress();
        if (!stopRequested && customServer() && target == null) {
            playStep = 0;
            reportError("PUBLIC_ADDRESS", "Custom server address is invalid");
            return;
        }
        String proxy = outboundProxy();
        if (!stopRequested && proxy == null) {
            errorText = getString(R.string.outbound_proxy_invalid);
            playStep = 0;
            render();
            return;
        }
        String[] args = stopRequested ? new String[] {"stop"}
            : OutboundProxy.arguments(customServer(), target, proxy);
        if (!runSetupCommand(args, stopRequested ? null : new Intent(STACK_START_ACTION))) {
            reportError("TERMUX_SERVICE", "Termux service not found");
            return;
        }
        if (!stopRequested) getSharedPreferences("outbound-proxy", MODE_PRIVATE).edit().putString("applied", proxy).apply();
        restartStackAfterStop = restart;
        startDeadline = SystemClock.elapsedRealtime() + START_TIMEOUT_MS;
        startProgress = onlineServices;
        stopping = stopRequested;
        stoppingRemote = stopRequested && runtimeState.mode == RuntimeState.Mode.REMOTE;
        if (stopping) stopRelayVpn();
        lastTimedOut = false;
        record(stopping ? "Server stop requested" : "Server start requested");
        refreshServerButton();
        checkServices();
    }

    private void requestRuntimeUpdate() {
        if (updatePhase != Phase.IDLE || startDeadline != 0 || unBusy != 0 || maintenanceRequested || accountChanging) return;
        if (!termuxReadyForCommand()) return;
        if (checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[] {TERMUX_RUN_PERMISSION}, TERMUX_UPDATE_PERMISSION_REQUEST);
            return;
        }
        selectRuntimeUpdate();
    }

    private void dispatchRuntimeUpdate() {
        String deviceIssue = Dependencies.serverIssue(android.os.Build.SUPPORTED_ABIS);
        if (deviceIssue != null) {
            updatePhase = Phase.INSTALLING;
            finishRuntimeUpdate(false, deviceIssue);
            return;
        }
        String repository = getString(R.string.update_repository);
        String tag = UpdateChecker.TAG_PREFIX + currentVersion();
        String[] arguments;
        try (InputStream script = getAssets().open("update-runtime.sh")) {
            arguments = runtimeUpdate.prepare(script, repository, tag, selectedServerBuild);
        } catch (IOException exception) {
            updatePhase = Phase.INSTALLING;
            finishRuntimeUpdate(false, exception.getMessage());
            return;
        }
        updatePhase = Phase.INSTALLING;
        startDeadline = 0;
        updateDetail = getString(R.string.updating_runtime_to, currentVersion());
        updateStartedAt = SystemClock.elapsedRealtime();
        updateStatusProbeAt = 0;
        ui.removeCallbacks(updateProgressPoll);
        ui.postDelayed(updateProgressPoll, 2000);
        refreshServerButton();
        if (!runTermuxCommand(arguments, new Intent(UPDATE_ACTION)))
            finishRuntimeUpdate(false, "Termux service not found");
    }

    private void queryUpdateStatus() {
        String operation = runtimeUpdate.operation();
        if (!operation.isEmpty()) runTermuxCommand(runtimeUpdate.statusCommand(),
            new Intent(UPDATE_STATUS_ACTION).putExtra("operation", operation));
    }

    private void finishRuntimeUpdate(boolean success, String detail) {
        boolean wasWizard = fullScreenWizard;
        String installedRevision = runtimeUpdate.serverRevision();
        updatePhase = Phase.IDLE;
        runtimeUpdate.finish();
        TermuxResultReceiver.clear(this, UPDATE_ACTION);
        TermuxResultReceiver.clear(this, UPDATE_STATUS_ACTION);
        startDeadline = 0;
        ui.removeCallbacks(updateProgressPoll);
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        if (success) {
            setup.edit().putBoolean("termuxReady", true).putLong("termuxReadyInstall", termuxInstallTime()).putBoolean("runtimeInstalled", true)
                .putString("runtimeVersion", currentVersion()).putString("serverRevision", installedRevision).apply();
            termuxStatusReady = runtimeStatusInstalled = true;
            setupFailed = false;
            setupFinished = wasWizard;
            errorText = null;
            notice = getString(R.string.runtime_updated);
            record("Runtime update completed");
        } else {
            if (!setup.getBoolean("termuxReady", false)) setup.edit().putBoolean("bootstrapOpened", false).apply();
            setupFailed = wasWizard;
        }
        if (!success) reportError("UPDATE_FAILED", detail);
        checkTermuxStatus();
        refreshServerButton();
        if (ModSelection.restartAfterRuntimeUpdate(success)) runTermuxStack(false);
        else if (success) checkServices();
    }

    private void runTermuxMods(ModSelection selection) {
        if (modBusy) return;
        boolean restoring = selection.restoring();
        RegionProfile region = selectedRegion();
        String gamePackage = clientPackage(region);
        if (resourcesUnavailable(gamePackage)) return;
        if (!installed(gamePackage)) {
            reportError("MOD_CLIENT", region.name + " client not installed");
            return;
        }
        if (!termuxReadyForCommand()) return;
        if (checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            pendingModSelection = selection;
            requestPermissions(new String[] {TERMUX_RUN_PERMISSION}, TERMUX_MOD_PERMISSION_REQUEST);
            return;
        }
        Intent command = new Intent("com.termux.RUN_COMMAND");
        command.setClassName(TERMUX_PACKAGE, "com.termux.app.RunCommandService");
        command.putExtra("com.termux.RUN_COMMAND_PATH", "/data/data/com.termux/files/usr/bin/bash");
        command.putExtra("com.termux.RUN_COMMAND_ARGUMENTS", selection.setupArguments(SETUP_PATH, gamePackage));
        command.putExtra("com.termux.RUN_COMMAND_BACKGROUND", true);
        command.putExtra("com.termux.RUN_COMMAND_COMMAND_LABEL", "Infinite Loop MODs");
        command.putExtra("com.termux.RUN_COMMAND_COMMAND_DESCRIPTION", "Builds and applies the selected client MODs.");
        try {
            android.content.pm.PackageInfo info = getPackageManager().getPackageInfo(gamePackage, 0);
            Intent result = new Intent("jp.cradle.link.MOD_RESULT").putExtra("modCommandPackage", gamePackage)
                .putExtra("modCommandGateState", selection.gateState()).putExtra("modCommandVersion", info.getLongVersionCode())
                .putExtra("modCommandInstallTime", info.firstInstallTime).putExtra("modRestoring", restoring);
            if (!getSharedPreferences("gate-mod-state", MODE_PRIVATE).edit().putString(gamePackage, "pending").commit()) {
                reportError("MOD_GATE", "Could not save the pending MOD state");
                return;
            }
            command.putExtra("com.termux.RUN_COMMAND_PENDING_INTENT", TermuxResultReceiver.pending(this, result));
            if (startForegroundService(command) == null) {
                reportError("TERMUX_SERVICE", "Termux service not found");
                return;
            }
            modBusy = true;
            modRestoring = restoring;
            errorText = null;
            modLabelRes = restoring ? R.string.restoring : R.string.building;
            record("Client MOD command requested");
            render();
        } catch (SecurityException exception) {
            reportError("TERMUX_PERMISSION", ErrorHints.describe(exception));
        } catch (IllegalStateException exception) {
            reportError("TERMUX_START_BLOCKED", ErrorHints.describe(exception));
        } catch (PackageManager.NameNotFoundException exception) {
            reportError("MOD_CLIENT", exception.getClass().getSimpleName());
        }
    }

    private void openAppSettings(String packageName) {
        Intent settings = new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + packageName));
        openSafely(settings);
    }

    /**
     * Opens a system or app screen. Some phones (Android Go, work profiles, vendor builds) leave a screen out or block
     * it: then Android's main Settings opens instead, and failing that the user is told to open it themselves. Never
     * crashes the launcher.
     */
    private boolean openSafely(Intent intent) {
        try {
            startActivity(intent);
            return true;
        } catch (ActivityNotFoundException | SecurityException error) {
            record("Cannot open " + intent.getAction() + ": " + error.getClass().getSimpleName());
        }
        try {
            if (!Settings.ACTION_SETTINGS.equals(intent.getAction())) startActivity(new Intent(Settings.ACTION_SETTINGS));
        } catch (ActivityNotFoundException | SecurityException ignored) {
            // Nothing to open: the message below is all that can be done.
        }
        Toast.makeText(this, R.string.fix_open_failed, Toast.LENGTH_LONG).show();
        return false;
    }

    private void launchShizuku() {
        Intent launch = getPackageManager().getLaunchIntentForPackage(Dependencies.Kind.SHIZUKU.packageName);
        if (launch == null) {
            // Installed but with no home-screen entry (hidden or disabled): its app page is where it can be turned on.
            openAppSettings(Dependencies.Kind.SHIZUKU.packageName);
            return;
        }
        shizukuRecheck = true;
        openSafely(launch);
    }

    /**
     * Adds the one button that fixes the current error, if the user can fix it, under its message. A new error enters
     * with a short shake and the button rises in; re-renders of the same error stay still.
     */
    private void addErrorFix(LinearLayout parent, TextView message) {
        // On the MOD screen the button that applies them is already there.
        ErrorHints.Fix fix = errorText == null || errorText != errorFixText || errorFix == ErrorHints.Fix.MODS && screen == Screen.MOD
            || errorFix == ErrorHints.Fix.SERVER_ADDRESS && screen == Screen.REGION ? ErrorHints.Fix.NONE : errorFix;
        View button = null;
        if (errorText != null && errorText == errorFixText && errorReport != null) {
            String report = errorReport;
            message.setOnLongClickListener(view -> {
                ((ClipboardManager) getSystemService(CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("Infinite Loop error", report));
                Toast.makeText(this, R.string.error_copied, Toast.LENGTH_SHORT).show();
                return true;
            });
        }
        if (fix != ErrorHints.Fix.NONE) {
            int label = fix == ErrorHints.Fix.ALLOW_TERMUX ? R.string.fix_allow
                : fix == ErrorHints.Fix.TERMUX_SETTINGS ? R.string.fix_termux_settings
                : fix == ErrorHints.Fix.OPEN_TERMUX ? R.string.fix_open_termux
                : fix == ErrorHints.Fix.UPGRADE_TERMUX ? R.string.fix_upgrade_termux
                : fix == ErrorHints.Fix.OPEN_SHIZUKU ? R.string.fix_open_shizuku
                : fix == ErrorHints.Fix.STORAGE ? R.string.fix_storage
                : fix == ErrorHints.Fix.VPN_SETTINGS ? R.string.fix_vpn_settings
                : fix == ErrorHints.Fix.TERMUX_BATTERY ? R.string.fix_termux_battery
                : fix == ErrorHints.Fix.RESTART_SERVER ? R.string.fix_restart_server
                : fix == ErrorHints.Fix.MODS ? R.string.fix_open_mods
                : fix == ErrorHints.Fix.SERVER_ADDRESS ? R.string.fix_server_address
                : fix == ErrorHints.Fix.SETUP ? R.string.fix_setup : R.string.export_logs;
            button = w.small(getString(label), () -> runFix(fix));
            LinearLayout.LayoutParams params = w.params(Widgets.WRAP, w.dp(48), 0, 12);
            parent.addView(button, params);
        }
        // By identity: the same failure reported again is a new string and shakes again, a re-render is not.
        if (errorText == null || errorText == errorAnimated) return;
        errorAnimated = errorText;
        // TalkBack users hear a new error once, like sighted users see it shake once.
        String announced = errorText;
        message.post(() -> message.announceForAccessibility(announced));
        if (!UiKit.animationsEnabled(this)) return;
        float shake = w.dp(6);
        message.setTranslationX(shake);
        message.animate().translationX(0f).setDuration(420)
            .setInterpolator(new android.view.animation.OvershootInterpolator(6f)).start();
        if (button != null) {
            button.setAlpha(0f);
            button.setTranslationY(w.dp(8));
            button.animate().alpha(1f).translationY(0f).setStartDelay(140).setDuration(220)
                .setInterpolator(new android.view.animation.DecelerateInterpolator()).start();
        }
    }

    /**
     * The server went away under a running game (the relay stopped answering). The usual cause is Android closing
     * Termux in the background to save battery, so while Termux is still limited this says so once, with the one
     * setting that stops it. After a refusal, or once Termux may run in the background, it is not brought up again.
     */
    private void explainServerDrop(SharedPreferences setupState) {
        if (errorFix == ErrorHints.Fix.TERMUX_BATTERY && errorText != null && errorText == errorFixText
                && !TermuxBattery.limited(this)) {
            errorText = null;
            render();
        }
        SharedPreferences drop = getSharedPreferences(GameProxyVpnService.DROP_PREFS, MODE_PRIVATE);
        if (!drop.getBoolean(GameProxyVpnService.DROPPED_KEY, false)) return;
        drop.edit().remove(GameProxyVpnService.DROPPED_KEY).apply();
        if (setupState.getBoolean("batteryAsked", false) || !TermuxBattery.limited(this)) return;
        reportError("SERVER_DROPPED", "The server stopped answering while the game ran; Termux is limited in the background.");
    }

    private void runFix(ErrorHints.Fix fix) {
        try {
            switch (fix) {
                case ALLOW_TERMUX: requestTermuxPermissionWithFallback(); break;
                case TERMUX_SETTINGS: openAppSettings(TERMUX_PACKAGE); break;
                case UPGRADE_TERMUX:
                    ((ClipboardManager) getSystemService(CLIPBOARD_SERVICE))
                        .setPrimaryClip(ClipData.newPlainText("Termux command", ErrorHints.TERMUX_UPGRADE_COMMAND));
                    Toast.makeText(this, R.string.copied_paste, Toast.LENGTH_LONG).show();
                    // fall through: the copied command is pasted in Termux
                case OPEN_TERMUX: {
                    Intent termux = getPackageManager().getLaunchIntentForPackage(TERMUX_PACKAGE);
                    if (termux == null) throw new ActivityNotFoundException(TERMUX_PACKAGE);
                    startActivity(termux);
                    break;
                }
                case OPEN_SHIZUKU:
                    if (installed(Dependencies.Kind.SHIZUKU.packageName)) launchShizuku();
                    else installDependency(Dependencies.Kind.SHIZUKU);
                    break;
                case STORAGE: startActivity(new Intent(Settings.ACTION_INTERNAL_STORAGE_SETTINGS)); break;
                case VPN_SETTINGS: startActivity(new Intent(Settings.ACTION_VPN_SETTINGS)); break;
                case TERMUX_BATTERY:
                    // Asked once: a "Deny" there is the answer, and this is not offered again.
                    getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("batteryAsked", true).apply();
                    try {
                        startActivity(TermuxBattery.request());
                    } catch (ActivityNotFoundException missing) {
                        startActivity(TermuxBattery.settings());
                    }
                    break;
                case EXPORT_LOGS: go(Screen.EXPORT); break;
                case RESTART_SERVER: restartServer(); break;
                case MODS:
                    errorText = null;
                    go(Screen.MOD);
                    break;
                case SERVER_ADDRESS:
                    errorText = null;
                    go(Screen.REGION);
                    break;
                case SETUP:
                    // Back to the guided setup, even after "Skip setup": it shows the one step that is missing.
                    getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("setupSkipped", false).apply();
                    errorText = null;
                    backStack.clear();
                    screen = Screen.MAIN;
                    refreshWizard();
                    break;
                default: break;
            }
        } catch (ActivityNotFoundException | SecurityException error) {
            record("Fix " + fix + " could not open: " + error.getClass().getSimpleName());
            Toast.makeText(this, R.string.fix_open_failed, Toast.LENGTH_LONG).show();
        }
    }

    /**
     * Android 13+ drops the "tap to finish installing" and relay notifications until they are allowed. Ask once, on a
     * fresh start; the answer never blocks anything, and a refusal is not asked again.
     */
    private void requestNotificationsOnce() {
        if (android.os.Build.VERSION.SDK_INT < 33
            || checkSelfPermission("android.permission.POST_NOTIFICATIONS") == PackageManager.PERMISSION_GRANTED) return;
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        if (setup.getBoolean("notificationsAsked", false)) return;
        setup.edit().putBoolean("notificationsAsked", true).apply();
        requestPermissions(new String[] {"android.permission.POST_NOTIFICATIONS"}, NOTIFICATION_PERMISSION_REQUEST);
    }

    private void requestTermuxPermissionWithFallback() {
        // Remembered across restarts: once Android stops showing the dialog ("Don't ask again"), a request would return
        // at once with nothing on screen, so the tap goes straight to the app's permission settings instead.
        SharedPreferences setup = getSharedPreferences("setup", MODE_PRIVATE);
        if (setup.getBoolean("termuxPermissionRequested", false) && !shouldShowRequestPermissionRationale(TERMUX_RUN_PERMISSION)) {
            Toast.makeText(this, R.string.termux_permission_settings, Toast.LENGTH_LONG).show();
            openAppSettings(getPackageName());
            return;
        }
        setup.edit().putBoolean("termuxPermissionRequested", true).apply();
        requestPermissions(new String[] {TERMUX_RUN_PERMISSION}, WIZARD_PERMISSION_REQUEST);
    }

    private void showShizukuDialog() {
        boolean stopped = Boolean.FALSE.equals(shizukuRunning);
        showDialog("Shizuku", getString(stopped ? R.string.shizuku_dialog_stopped : R.string.shizuku_dialog_unknown), getString(R.string.shizuku_open), this::launchShizuku, true);
    }

    /** Asks Termux whether Shizuku's service is up; the answer arrives as SHIZUKU_ACTION. Silent when it cannot ask. */
    private void checkShizuku() {
        boolean inFlight = shizukuChecking && SystemClock.elapsedRealtime() - shizukuCheckedAt < SHIZUKU_CHECK_TIMEOUT_MS;
        if (inFlight || modBusy || !installed(Dependencies.Kind.SHIZUKU.packageName)) return;
        // Nothing can ask Termux: show no state rather than a "checking" label that never ends.
        if (!installed(TERMUX_PACKAGE) || packageDisabled(TERMUX_PACKAGE)
            || checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            shizukuChecking = false;
            shizukuRunning = null;
            boolean ask = shizukuPrompt;
            shizukuPrompt = false;
            if (screen == Screen.MOD) render();
            if (ask && screen == Screen.MOD && visible) showShizukuDialog();
            return;
        }
        Intent command = new Intent("com.termux.RUN_COMMAND");
        command.setClassName(TERMUX_PACKAGE, "com.termux.app.RunCommandService");
        command.putExtra("com.termux.RUN_COMMAND_PATH", "/data/data/com.termux/files/usr/bin/bash");
        command.putExtra("com.termux.RUN_COMMAND_ARGUMENTS", new String[] {SETUP_PATH, "shizuku-status"});
        command.putExtra("com.termux.RUN_COMMAND_BACKGROUND", true);
        command.putExtra("com.termux.RUN_COMMAND_COMMAND_LABEL", "Infinite Loop Shizuku check");
        Intent result = new Intent();
        result.setAction(SHIZUKU_ACTION);
        long operationId = SystemClock.elapsedRealtimeNanos();
        result.putExtra("operationId", operationId);
        command.putExtra("com.termux.RUN_COMMAND_PENDING_INTENT", TermuxResultReceiver.pending(this, result));
        try {
            if (startForegroundService(command) == null) return;
            shizukuChecking = true;
            shizukuCheckedAt = SystemClock.elapsedRealtime();
            shizukuOperationId = operationId;
            shizukuRunning = null;
            ui.postDelayed(() -> {
                if (shizukuChecking && shizukuOperationId == operationId) {
                    shizukuChecking = false;
                    shizukuRunning = null;
                    if (screen == Screen.MOD) render();
                }
            }, SHIZUKU_CHECK_TIMEOUT_MS);
            if (screen == Screen.MOD) render();
        } catch (RuntimeException ignored) {
            // Not being able to ask is not an error: the MOD button still reports a stopped Shizuku when it is pressed.
        }
    }

    private boolean termuxScript(String script, int step) {
        if (!termuxReadyForCommand()) return false;
        if (checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            reportError("TERMUX_PERMISSION", "Permission not granted");
            return false;
        }
        Intent command = new Intent("com.termux.RUN_COMMAND");
        command.setClassName(TERMUX_PACKAGE, "com.termux.app.RunCommandService");
        command.putExtra("com.termux.RUN_COMMAND_PATH", "/data/data/com.termux/files/usr/bin/bash");
        command.putExtra("com.termux.RUN_COMMAND_ARGUMENTS", new String[] {"-c", script});
        command.putExtra("com.termux.RUN_COMMAND_BACKGROUND", true);
        command.putExtra("com.termux.RUN_COMMAND_COMMAND_LABEL", "Infinite Loop uninstall");
        Intent result = new Intent();
        result.setAction(UNINSTALL_ACTION);
        result.putExtra("step", step);
        command.putExtra("com.termux.RUN_COMMAND_PENDING_INTENT", TermuxResultReceiver.pending(this, result));
        try {
            if (startForegroundService(command) == null) {
                reportError("TERMUX_SERVICE", "Termux service not found");
                return false;
            }
            return true;
        } catch (SecurityException | IllegalStateException exception) {
            reportError("TERMUX_START_BLOCKED", ErrorHints.describe(exception));
            return false;
        }
    }

    /**
     * Deleting the server's files under a running server or a MOD operation would pull them from processes still using
     * them, so the button waits until the row above it (Stop the server) is done and nothing else is running.
     */
    private boolean serverDataDeletable() {
        return unBusy == 0 && updatePhase == Phase.IDLE && onlineServices == 0 && startDeadline == 0 && !modBusy
            && !maintenanceRequested && !accountChanging && !accountDeleting;
    }

    private void deleteServerData() {
        if (!serverDataDeletable()) return;
        errorText = null;
        String script = "command -v flock >/dev/null || pkg install -y util-linux || exit $?; "
            + "mkdir -p -- \"$HOME/.cache\" && exec 8>\"$HOME/.cache/infinite-loop-runtime.lock\" || exit $?; "
            + "flock -n 8 || { echo 'Another runtime operation is active.' >&2; exit 1; }; "
            + "root=\"${TERMUX__PREFIX:-${PREFIX:?}}/var/lib/proot-distro\"; "
            + "legacy=\"$root/installed-rootfs/infinite-loop\"; container=\"$root/containers/infinite-loop\"; "
            + "data=\"$HOME/.local/share/infinite-loop\"; logs=\"$HOME/.cache/infinite-loop-logs\"; "
            + "absent() { [[ ! -e $1 && ! -L $1 ]]; }; "
            + "if ! absent \"$legacy\" || ! absent \"$container\"; then proot-distro remove infinite-loop || exit $?; fi; "
            + "absent \"$legacy\" && absent \"$container\" || { echo 'Container data still exists.' >&2; exit 1; }; "
            + "rm -rf -- \"$data\" \"$logs\" || exit $?; "
            + "absent \"$data\" && absent \"$logs\" || { echo 'Local data still exists.' >&2; exit 1; }; "
            + "printf '%s\\n' server-data-absent";
        if (termuxScript(script, 3)) {
            unBusy = 3;
            record("Server data deletion requested");
            render();
        }
    }

    private void deleteSharedFiles() {
        // MOD staging lives in this folder: never delete it under a MOD operation.
        if (unBusy != 0 || modBusy) return;
        errorText = null;
        if (termuxScript("rm -rf /sdcard/Download/InfiniteLoop", 4)) {
            unBusy = 4;
            record("Shared files deletion requested");
            render();
        }
    }

    private static String termuxOutput(Bundle result) {
        String output = (result.getString("stdout", "") + "\n" + result.getString("stderr", "")).trim();
        return output.length() > 600 ? output.substring(output.length() - 600) : output;
    }

    private static String lastLines(String text, int count) {
        String[] lines = text.split("\\r?\\n");
        StringBuilder kept = new StringBuilder();
        for (int index = Math.max(0, lines.length - count); index < lines.length; index++) {
            if (kept.length() > 0) kept.append('\n');
            kept.append(lines[index]);
        }
        return kept.toString();
    }

    void handleTermuxResult(Intent intent) {
        if (intent == null) return;
        if (ApkResourceSwap.RESULT.equals(intent.getAction())) {
            handleApkResourceResult(intent);
            return;
        }
        if (STACK_START_ACTION.equals(intent.getAction())) {
            if (RuntimeState.startEndedDuringStartup(startDeadline != 0, stopping)) {
                startDeadline = 0;
                lastTimedOut = true;
                restartStackAfterStop = false;
                playStep = 0;
                // The last lines setup.sh printed say why it stopped ("Port 8080 is already in use."), which picks the hint.
                Bundle result = intent.getBundleExtra("result");
                String detail = result == null ? "" : LogRedaction.text(lastLines(termuxOutput(result), 3));
                reportError("SERVER_START_FAILED", detail.isEmpty() ? getString(R.string.st_failed) : detail);
                checkServices();
            }
            return;
        }
        if (RUNTIME_STATE_ACTION.equals(intent.getAction())) {
            Bundle result = intent.getBundleExtra("result");
            RuntimeState previous = runtimeState;
            if (result != null && result.getInt("exitCode", -1) == 0) {
                runtimeState = RuntimeState.read(result.getString("stdout", ""));
                if (visible && (previous.mode != runtimeState.mode
                        || !java.util.Objects.equals(previous.address, runtimeState.address))) {
                    refreshServerButton();
                    // A start or stop waiting on this state finishes now instead of at the next port check.
                    if (startDeadline != 0) checkServices();
                }
            }
            if (serviceUp[0] && !accountChanging && (runtimeState.mode == RuntimeState.Mode.RECOVERY
                || maintenanceRequested && runtimeState.mode == RuntimeState.Mode.MAINTENANCE))
                runAccountMaintenance();
            return;
        }
        if (ACCOUNT_CREATE_ACTION.equals(intent.getAction())) {
            finishAccountCreate();
            Bundle result = intent.getBundleExtra("result");
            int code = result == null ? -1 : result.getInt("exitCode", -1);
            if (code == 0 && runtimeState.databasePassword != null) selectPlayer(intent.getStringExtra("username"), true);
            else if (code == 0) {
                notice = getString(R.string.account_created_select);
                playerSynced = false;
                checkServices();
                render();
            }
            else if (code == 3) Toast.makeText(this, R.string.account_name_taken, Toast.LENGTH_SHORT).show();
            else reportError("ACCOUNT_ADD", "Account could not be created");
            return;
        }
        if (STATUS_ACTION.equals(intent.getAction())) {
            Bundle result = intent.getBundleExtra("result");
            boolean success = result != null && result.getInt("exitCode", -1) == 0
                && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK;
            String output = success ? result.getString("stdout", "").trim() : "";
            boolean answered = false;
            try {
                org.json.JSONObject status = new org.json.JSONObject(output);
                termuxStatusReady = true;
                answered = true;
                runtimeStatusInstalled = status.getBoolean("installed");
                SharedPreferences.Editor setup = getSharedPreferences("setup", MODE_PRIVATE).edit();
                setup.putBoolean("termuxReady", true).putLong("termuxReadyInstall", termuxInstallTime())
                    .putBoolean("runtimeInstalled", runtimeStatusInstalled);
                String version = status.optString("version");
                if (runtimeStatusInstalled && !version.isEmpty())
                    setup.putString("runtimeVersion", version);
                else if (!runtimeStatusInstalled) setup.remove("runtimeVersion");
                String revision = status.optString("serverRevision", "");
                if (runtimeStatusInstalled && revision.matches("[0-9a-f]{40}")) setup.putString("serverRevision", revision);
                else setup.remove("serverRevision");
                setup.apply();
            } catch (org.json.JSONException ignored) { }
            // Termux answered, but not with the status: its setup is gone (its data was cleared, say), so the steps show again.
            if (!answered && termuxStatusAssumed && result != null) termuxStatusReady = runtimeStatusInstalled = false;
            if (result != null) termuxStatusAssumed = false;
            if (installAfterStatus) {
                installAfterStatus = false;
                ui.removeCallbacks(bootstrapCheckTimeout);
                if (!termuxStatusReady) errorText = getString(R.string.err_bootstrap_not_run);
                else if (!runtimeStatusInstalled) {
                    setupFailed = false;
                    errorText = null;
                    requestRuntimeUpdate();
                }
                installWhenTermuxAnswers = false;
            } else if (installWhenTermuxAnswers) {
                installWhenTermuxAnswers = false;
                if (answered && !runtimeStatusInstalled && !setupFailed) {
                    record("Termux answered after the pasted command; starting the server install");
                    errorText = null;
                    requestRuntimeUpdate();
                }
            }
            refreshWizard();
            return;
        }
        if (UPDATE_STATUS_ACTION.equals(intent.getAction())) {
            if (updatePhase != Phase.INSTALLING || !runtimeUpdate.operation().equals(intent.getStringExtra("operation"))) return;
            Bundle result = intent.getBundleExtra("result");
            UpdateStatus status = UpdateStatus.parse(result == null ? "" : result.getString("stdout", ""));
            if (status.result != null) {
                finishRuntimeUpdate(status.result.equals("0"),
                    status.result.equals("interrupted") ? "Runtime update interrupted" : "Runtime update exit " + status.result);
            } else if (status.step != null && savedLogFolder() == null) {
                showUpdateProgress(status.step, status.phases);
            }
            return;
        }
        if (UPDATE_ACTION.equals(intent.getAction()) && updatePhase == Phase.INSTALLING) {
            intent.setAction(null);
            Bundle result = intent.getBundleExtra("result");
            boolean success = result != null && result.getInt("exitCode", -1) == 0
                && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK;
            if (result != null && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK && result.getInt("exitCode", -1) >= 0) {
                getSharedPreferences("setup", MODE_PRIVATE).edit().putBoolean("termuxReady", true)
                    .putLong("termuxReadyInstall", termuxInstallTime()).apply();
            }
            String detail = result == null ? "Termux returned no result" : termuxOutput(result);
            if (detail.isEmpty() && result != null) detail = result.getString("errmsg", "exit " + result.getInt("exitCode", -1));
            finishRuntimeUpdate(success, detail);
            intent.removeExtra("result");
            return;
        }
        if ("jp.cradle.link.CLIENT_LOG_RESULT".equals(intent.getAction())) {
            intent.setAction(null);
            Bundle result = intent.getBundleExtra("result");
            boolean success = result != null && result.getInt("exitCode", -1) == 0
                && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK;
            String detail = "";
            if (!success) {
                String output = result == null ? "" : result.getString("stdout", "");
                if (output.contains("Server is not running")) {
                    detail = "Shizuku is not running; start it and export again";
                } else {
                    detail = result == null ? "no result" : termuxOutput(result);
                    if (detail.isEmpty() && result != null) detail = result.getString("errmsg", "exit " + result.getInt("exitCode", -1));
                    if (detail.length() > 400) detail = detail.substring(0, 160) + " … " + detail.substring(detail.length() - 200);
                }
            }
            if (collectingClientLog) {
                freshClientLog = success;
                finishClientLog(success ? "Client log collected" : "Client log failed: " + detail.replace("\n", " "));
            }
            intent.removeExtra("result");
            return;
        }
        if (SHIZUKU_ACTION.equals(intent.getAction())) {
            if (!shizukuChecking || intent.getLongExtra("operationId", 0) != shizukuOperationId) return;
            intent.setAction(null);
            Bundle result = intent.getBundleExtra("result");
            shizukuChecking = false;
            if (result != null && result.getInt("exitCode", -1) == 0) {
                String answer = result.getString("stdout", "").trim();
                shizukuRunning = answer.equals("running") ? Boolean.TRUE : answer.equals("stopped") ? Boolean.FALSE : null;
                shizukuUnauthorized = answer.equals("unknown");
            } else {
                shizukuRunning = null;
                shizukuUnauthorized = false;
            }
            intent.removeExtra("result");
            boolean ask = shizukuPrompt && !Boolean.TRUE.equals(shizukuRunning);
            shizukuPrompt = false;
            if (screen == Screen.MOD) render();
            if (ask && screen == Screen.MOD && visible) showShizukuDialog();
            return;
        }
        if (UNINSTALL_ACTION.equals(intent.getAction())) {
            intent.setAction(null);
            Bundle result = intent.getBundleExtra("result");
            int step = intent.getIntExtra("step", 0);
            boolean success = result != null && result.getInt("exitCode", -1) == 0
                && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK
                && (step != 3 || lastLines(result.getString("stdout", "").trim(), 1).equals("server-data-absent"));
            unBusy = 0;
            if (success) {
                if (step == 3) {
                    unDataDone = true;
                    getSharedPreferences("setup", MODE_PRIVATE).edit().remove("runtimeInstalled").remove("runtimeVersion").remove("serverRevision").apply();
                    playerNames.clear();
                    playerLabels.clear();
                    playerCurrent = "";
                } else if (step == 4) {
                    unFilesDone = true;
                    getPreferences(MODE_PRIVATE).edit().remove("serverLogFolder").apply();
                }
                record("Uninstall step " + step + " completed");
            } else {
                record("Uninstall step " + step + " failed: " + (result == null ? "no result" : termuxOutput(result)));
                errorText = getString(R.string.un_failed);
            }
            intent.removeExtra("result");
            render();
            return;
        }
        if (CLIENT_CDN_PROGRESS_RESULT.equals(intent.getAction())) {
            handleClientCdnProgress(intent);
            return;
        }
        if (PRELOAD_COMPAT_RESULT.equals(intent.getAction())) {
            Bundle result = intent.getBundleExtra("result");
            String region = intent.getStringExtra("region");
            if (result != null && result.getInt("exitCode", -1) == 0
                    && termuxOutput(result).contains("Verified preload compatibility ")) {
                record(termuxOutput(result));
            } else if (region != null) {
                if (result != null) record(lastLines(termuxOutput(result), 3));
                setClientCdnNotice(region, getString(R.string.client_cdn_apply_failed), true);
            }
            return;
        }
        if (CLIENT_CDN_APPLY_RESULT.equals(intent.getAction())) {
            intent.setAction(null);
            clientCdnJob = null;
            clientCdnProgress = null;
            ui.removeCallbacks(clientCdnProgressPoll);
            TermuxResultReceiver.clear(this, CLIENT_CDN_PROGRESS_RESULT);
            clientCdnApplying = null;
            clientCdnOperation = null;
            Bundle result = intent.getBundleExtra("result");
            String region = intent.getStringExtra("cdnRegion");
            String operation = intent.getStringExtra("cdnOperation");
            if (operation != null && region != null) {
                handleClientAuditResult(region, result);
                return;
            }
            String build = intent.getStringExtra("cdnBuild");
            String preparedPackage = intent.getStringExtra("cdnPackage");
            boolean success = result != null && result.getInt("exitCode", -1) == 0
                && result.getInt("err", Activity.RESULT_OK) == Activity.RESULT_OK
                && build != null && build.matches("[0-9]{1,10}")
                && clientPackage(selectedRegion()).equals(preparedPackage)
                && java.util.regex.Pattern.compile("(?m)^Verified official preload " + build
                    + "; game content (?:already applied|staged for its updater)\\.\\s*$")
                    .matcher(result.getString("stdout", "")).find();
            clientCdnFreshRegion = null;
            if (region != null) {
                if (success) {
                    String prefix = region + ".";
                    String matrixHash = clientCdnPrefs().getString(prefix + "matrixHash", "");
                    String version = clientCdnPrefs().getString(prefix + "applicationVersion", "");
                    preloadCompatibility = matrixHash.matches("[a-f0-9]{40}")
                        && result.getString("stdout", "").contains("CRADLE_COMPAT_PENDING " + matrixHash)
                        ? new PreloadCompatibility(region, version, build, matrixHash) : null;
                    record(getString(R.string.client_manage_preload_start) + " " + build);
                    requestPreparedPreloadLaunch(region);
                } else {
                    String detail = result == null ? "" : lastLines(termuxOutput(result), 3);
                    if (result != null) record("Client preload result " + result.getInt("exitCode", -1)
                        + "/" + result.getInt("err", Activity.RESULT_OK));
                    if (!detail.isEmpty()) record("Client preload: " + detail);
                    setClientCdnNotice(region, getString(R.string.client_cdn_apply_failed), true);
                }
            }
            return;
        }
        if (!"jp.cradle.link.MOD_RESULT".equals(intent.getAction())) return;
        intent.setAction(null);
        modBusy = false;
        Bundle result = intent.getBundleExtra("result");
        if (result == null) {
            modLabelRes = R.string.apply_mods;
            render();
            return;
        }
        int exitCode = result.getInt("exitCode", -1);
        int errorCode = result.getInt("err", Activity.RESULT_OK);
        String stderr = lastLines(termuxOutput(result), 3);
        String errorMessage = result.getString("errmsg", "").trim();
        if (exitCode == 0 && errorCode == Activity.RESULT_OK) {
            boolean committed = false;
            String modCommandPackage = intent.getStringExtra("modCommandPackage");
            String modCommandGateState = intent.getStringExtra("modCommandGateState");
            long modCommandVersion = intent.getLongExtra("modCommandVersion", -1);
            long modCommandInstallTime = intent.getLongExtra("modCommandInstallTime", -1);
            if (modCommandPackage != null && modCommandGateState != null) {
                try {
                    android.content.pm.PackageInfo info = getPackageManager().getPackageInfo(modCommandPackage, 0);
                    if (info.getLongVersionCode() == modCommandVersion && info.firstInstallTime == modCommandInstallTime)
                        committed = getSharedPreferences("gate-mod-state", MODE_PRIVATE).edit().putString(modCommandPackage, modCommandGateState)
                            .putLong(modCommandPackage + ".version", modCommandVersion).putLong(modCommandPackage + ".installed", modCommandInstallTime).commit();
                } catch (PackageManager.NameNotFoundException ignored) { }
            }
            if (!committed) {
                modLabelRes = R.string.apply_mods;
                reportError("MOD_GATE", "Could not save the applied MOD state");
                intent.removeExtra("result");
                return;
            }
            errorText = null;
            modLabelRes = R.string.applied_restart;
            if (intent.getBooleanExtra("modRestoring", false)) unModDone = true;
            record("Client MOD command completed");
            render();
        } else {
            modLabelRes = R.string.apply_mods;
            String detail = !stderr.isEmpty() ? stderr : (!errorMessage.isEmpty() ? errorMessage : "exit " + exitCode);
            // The whole tail, not the last line: that is always the "phase=... failed" trailer, and the reason is above it.
            reportError("MOD_APPLY", detail.length() > 2000 ? detail.substring(detail.length() - 2000) : detail);
        }
        intent.removeExtra("result");
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == NOTIFICATION_PERMISSION_REQUEST) return;
        if (requestCode == WIZARD_PERMISSION_REQUEST) {
            boolean allowed = checkSelfPermission(TERMUX_RUN_PERMISSION) == PackageManager.PERMISSION_GRANTED;
            // The "Allow" fix worked: its error no longer applies.
            if (allowed && errorFix == ErrorHints.Fix.ALLOW_TERMUX && errorText != null && errorText == errorFixText) errorText = null;
            checkTermuxStatus();
            if (screen == Screen.MOD) checkShizuku();
            refreshWizard();
            return;
        }
        boolean granted = grantResults.length == 1 && grantResults[0] == PackageManager.PERMISSION_GRANTED;
        if (requestCode == CLIENT_CDN_PERMISSION_REQUEST) {
            String requested = pendingCdnApply;
            String operation = pendingCdnOperation;
            pendingCdnApply = null;
            pendingCdnOperation = null;
            for (RegionProfile region : REGIONS) if (region.name.equals(requested)) {
                if (granted) runClientCdn(region, operation);
                else setClientNotice(region.name, getString(operation == null ? R.string.client_cdn_apply_failed : R.string.client_audit_failed), true, operation != null);
                break;
            }
            return;
        }
        if (requestCode == TERMUX_PERMISSION_REQUEST || requestCode == TERMUX_STOP_PERMISSION_REQUEST) {
            if (granted) runTermuxStack(requestCode == TERMUX_STOP_PERMISSION_REQUEST);
            else reportError("TERMUX_PERMISSION", "Permission not granted");
        } else if (requestCode == TERMUX_UPDATE_PERMISSION_REQUEST) {
            if (granted) requestRuntimeUpdate();
            else reportError("TERMUX_PERMISSION", "Permission not granted");
        } else if (requestCode == TERMUX_MOD_PERMISSION_REQUEST) {
            ModSelection selection = pendingModSelection;
            pendingModSelection = null;
            if (granted && selection != null) runTermuxMods(selection);
            else reportError("TERMUX_PERMISSION", "Permission not granted");
        }
    }

    private void prepareVpn() {
        RegionProfile region = selectedRegion();
        if (!installed(clientPackage(region))) {
            Toast.makeText(this, getString(R.string.client_not_found, region.name), Toast.LENGTH_SHORT).show();
            playStep = 0;
            refreshWizard();
            return;
        }
        Intent prepare = VpnService.prepare(this);
        if (prepare != null) {
            startActivityForResult(prepare, VPN_REQUEST);
        } else {
            startRelayVpn();
        }
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode == OFFICIAL_APK_REQUEST) {
            prepareOfficialApks(resultCode == RESULT_OK ? data : null);
        } else if (requestCode == OFFICIAL_UNINSTALL_REQUEST) {
            completeOfficialUninstall(resultCode);
        } else if (requestCode == VPN_REQUEST && resultCode == RESULT_OK) {
            if (playStep == 2) startRelayVpn();
        } else if (requestCode == VPN_REQUEST) {
            playStep = 0;
            reportError("VPN_DENIED", "VPN consent not granted");
            refreshWizard();
        } else if (requestCode == LOG_FOLDER_REQUEST) {
            logFolder = resultCode == RESULT_OK && data != null ? data.getData() : null;
            if (logFolder != null) {
                try {
                    getContentResolver().takePersistableUriPermission(logFolder, Intent.FLAG_GRANT_READ_URI_PERMISSION);
                    getPreferences(MODE_PRIVATE).edit().putString("serverLogFolder", logFolder.toString()).apply();
                } catch (SecurityException ignored) { }
            }
            if (restoringExportCapture) exportAfterRestore = true;
            else buildZip();
        }
    }

    private Uri savedLogFolder() {
        String saved = getPreferences(MODE_PRIVATE).getString("serverLogFolder", null);
        return saved == null ? null : Uri.parse(saved);
    }

    private String diagnosticsText() {
        String gamePackage = clientPackage(selectedRegion());
        StringBuilder text = new StringBuilder();
        text.append("App ").append(currentVersion()).append(", server installed ")
            .append(getSharedPreferences("setup", MODE_PRIVATE).getString("runtimeVersion", "unknown"));
        text.append("\nAndroid ").append(android.os.Build.VERSION.RELEASE)
            .append(" (API ").append(android.os.Build.VERSION.SDK_INT).append("), device ")
            .append(android.os.Build.MANUFACTURER).append(" ").append(android.os.Build.MODEL)
            .append(", ABI ").append(String.join(", ", android.os.Build.SUPPORTED_ABIS));
        text.append("\nTermux: ").append(packageDisabled(TERMUX_PACKAGE) ? "disabled" : installed(TERMUX_PACKAGE) ? "installed" : "missing")
            .append(", run permission ").append(checkSelfPermission(TERMUX_RUN_PERMISSION) == PackageManager.PERMISSION_GRANTED ? "granted" : "not granted");
        text.append("\nShizuku: ").append(installed(Dependencies.Kind.SHIZUKU.packageName) ? "installed" : "missing");
        text.append("\nREAD_LOGS (in-app client log): ")
            .append(checkSelfPermission("android.permission.READ_LOGS") == PackageManager.PERMISSION_GRANTED ? "granted" : "not granted");
        text.append("\nGame ").append(gamePackage).append(": ").append(installed(gamePackage) ? "installed" : "missing");
        try {
            android.content.pm.PackageInfo game = getPackageManager().getPackageInfo(gamePackage, 0);
            text.append(", version ").append(game.versionName).append(" (").append(game.getLongVersionCode()).append(")");
        } catch (PackageManager.NameNotFoundException ignored) { }
        text.append("\nLog folder: ").append(savedLogFolder() == null ? "not selected" : "selected");
        text.append("\nServices online: ").append(onlineServices < 0 ? "unknown" : onlineServices + "/" + SERVICE_PORTS.length);
        if (onlineServices >= 0) {
            text.append(" (");
            for (int index = 0; index < SERVICE_PORTS.length; index++) {
                if (index > 0) text.append(", ");
                text.append(SERVICE_PORTS[index]).append(serviceUp[index] ? " up" : " down");
            }
            text.append(customServer() ? "; custom server" : "").append(")");
        }
        return text.toString();
    }

    private String localizedStep(String step) {
        String amount = ProgressSteps.downloadAmount(step);
        if (amount != null) return getString(R.string.progress_download, amount);
        int id = ProgressSteps.stringFor(step);
        return id == 0 ? step : getString(id);
    }

    private void record(String event) {
        synchronized (recentLog) {
            if (recentLog.size() >= 500) recentLog.removeFirst();
            recentLog.addLast(new Date() + "  " + event);
        }
    }

    private String recentLogSnapshot() {
        synchronized (recentLog) {
            return String.join("\n", recentLog);
        }
    }

    /**
     * Shows the localized explanation of an error and nothing else: the code and the raw detail go to the launcher log
     * (exported with Export Logs) and to the report a long press on the message copies.
     */
    private void reportError(String code, String detail) {
        record("ERROR " + code + " · " + ErrorHints.display(code, detail));
        errorText = getString(ErrorHints.messageFor(code, detail), ErrorHints.phase(detail));
        errorFix = ErrorHints.fixFor(code, detail);
        errorFixText = errorText;
        errorReport = ErrorHints.report(code, detail, currentVersion(), android.os.Build.VERSION.SDK_INT);
        render();
    }

    private void startExport() {
        if (exportPhase == 1 || collectingClientLog) return;
        exportPhase = 1;
        exportStep = 0;
        exportResult = null;
        render();
        collectClientLog();
    }

    private void collectClientLog() {
        String gamePackage = clientPackage(selectedRegion());
        inAppLogcat = null;
        freshClientLog = false;
        clientLogCaptureName = null;
        if (checkSelfPermission("android.permission.READ_LOGS") == PackageManager.PERMISSION_GRANTED) {
            collectingClientLog = true;
            executeIfActive(executor, () -> {
                byte[] collected = null;
                try {
                    java.util.LinkedHashSet<String> pids = new java.util.LinkedHashSet<>();
                    for (String name : new String[] {gamePackage, gamePackage + ":WebView", gamePackage + ":KrIndependent"}) {
                        Process lookup = new ProcessBuilder("pidof", name).start();
                        String found;
                        try (InputStream in = lookup.getInputStream()) {
                            found = new String(LogExport.tail(in, 256), StandardCharsets.UTF_8).trim();
                        }
                        if (lookup.waitFor() == 0 && !found.isEmpty())
                            pids.addAll(java.util.Arrays.asList(found.split("\\s+")));
                    }
                    if (pids.isEmpty()) throw new java.io.IOException("Game process not found");
                    java.io.ByteArrayOutputStream combined = new java.io.ByteArrayOutputStream();
                    int count = 0;
                    for (String pid : pids) {
                        if (!pid.matches("[0-9]+") || count++ >= 8) continue;
                        Process process = new ProcessBuilder("logcat", "-d", "-v", "threadtime", "--pid=" + pid, "-t", "20000").redirectErrorStream(true).start();
                        byte[] part;
                        try (InputStream in = process.getInputStream()) {
                            part = LogExport.filterLogcat(new String(LogExport.tailCompleteLines(in, LogExport.MAX_BYTES / 2), StandardCharsets.UTF_8), pid);
                        }
                        int status = process.waitFor();
                        process.destroy();
                        if (status == 0 && part.length > 0) {
                            combined.write(("\n=== logcat pid " + pid + " ===\n").getBytes(StandardCharsets.UTF_8));
                            combined.write(part);
                        }
                    }
                    collected = combined.toByteArray();
                    if (collected.length == 0) throw new java.io.IOException("logcat returned no client entries");
                } catch (Exception exception) {
                    collected = null;
                }
                byte[] result = collected;
                postIfActive(() -> {
                    inAppLogcat = result;
                    record(result == null ? "Client log failed: logcat could not be read" : "Client log collected");
                    if (!startShizukuClientLog(gamePackage)) {
                        collectingClientLog = false;
                        continueExport();
                    }
                });
            });
            return;
        }
        if (!startShizukuClientLog(gamePackage)) continueExport();
    }

    private boolean startShizukuClientLog(String gamePackage) {
        if (termuxStatusReady && !runtimeStatusInstalled) return false;
        if (!installed(TERMUX_PACKAGE) || !installed(gamePackage) || !installed(Dependencies.Kind.SHIZUKU.packageName)
            || checkSelfPermission(TERMUX_RUN_PERMISSION) != PackageManager.PERMISSION_GRANTED) {
            record("Shizuku client log unavailable: check Termux, game, Shizuku and Termux permission");
            return false;
        }
        Intent command = new Intent("com.termux.RUN_COMMAND");
        String captureId = java.util.UUID.randomUUID().toString().replace("-", "");
        clientLogCaptureName = "client-" + captureId + ".log";
        command.setClassName(TERMUX_PACKAGE, "com.termux.app.RunCommandService");
        command.putExtra("com.termux.RUN_COMMAND_PATH", "/data/data/com.termux/files/usr/bin/bash");
        command.putExtra("com.termux.RUN_COMMAND_ARGUMENTS", ModSelection.clientLogArguments(SETUP_PATH, gamePackage, captureId));
        command.putExtra("com.termux.RUN_COMMAND_BACKGROUND", true);
        command.putExtra("com.termux.RUN_COMMAND_COMMAND_LABEL", "Infinite Loop client log");
        Intent result = new Intent();
        result.setAction("jp.cradle.link.CLIENT_LOG_RESULT");
        command.putExtra("com.termux.RUN_COMMAND_PENDING_INTENT", TermuxResultReceiver.pending(this, result));
        try {
            if (startForegroundService(command) == null) {
                TermuxResultReceiver.clear(this, "jp.cradle.link.CLIENT_LOG_RESULT");
                record("Client log skipped: Termux service not found");
                return false;
            }
            collectingClientLog = true;
            ui.postDelayed(clientLogTimeout, CLIENT_LOG_TIMEOUT_MS);
            return true;
        } catch (SecurityException | IllegalStateException exception) {
            TermuxResultReceiver.clear(this, "jp.cradle.link.CLIENT_LOG_RESULT");
            record("Client log skipped: " + exception.getClass().getSimpleName());
            return false;
        }
    }

    private void finishClientLog(String event) {
        ui.removeCallbacks(clientLogTimeout);
        TermuxResultReceiver.clear(this, "jp.cradle.link.CLIENT_LOG_RESULT");
        collectingClientLog = false;
        record(event);
        continueExport();
    }

    private void continueExport() {
        logFolder = savedLogFolder();
        if (logFolder == null) {
            if (inAppLogcat != null && exportCaptureCache == null) {
                byte[] capture = inAppLogcat;
                executeIfActive(executor, () -> {
                    String cacheName = null;
                    try { cacheName = ExportCapture.save(getCacheDir(), capture); }
                    catch (IOException error) { record("Client log save failed: " + error.getClass().getSimpleName()); }
                    String saved = cacheName;
                    postIfActive(() -> {
                        exportCaptureCache = saved;
                        chooseLogFolder();
                    });
                });
            } else chooseLogFolder();
            return;
        }
        buildZip();
    }

    private void chooseLogFolder() {
        Intent choose = new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);
        choose.putExtra(Intent.EXTRA_LOCAL_ONLY, true);
        // Android does not let the launcher read Termux's files without this one grant, but it can open the picker
        // already inside the right folder, so the user only confirms it instead of finding it.
        choose.putExtra(DocumentsContract.EXTRA_INITIAL_URI,
            DocumentsContract.buildDocumentUri("com.android.externalstorage.documents", "primary:Download/InfiniteLoop"));
        choose.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION);
        try {
            startActivityForResult(choose, LOG_FOLDER_REQUEST);
            Toast.makeText(this, R.string.select_log_folder, Toast.LENGTH_LONG).show();
        } catch (ActivityNotFoundException | SecurityException missing) {
            // A phone without the folder picker still gets a zip: the app's own logs and diagnostics, as after a cancel.
            record("Log folder picker unavailable: " + missing.getClass().getSimpleName());
            logFolder = null;
            if (restoringExportCapture) exportAfterRestore = true;
            else buildZip();
        }
    }

    private void buildZip() {
        exportPhase = 1;
        exportStep = 1;
        render();
        Uri folder = logFolder;
        byte[] client = inAppLogcat;
        boolean freshClient = freshClientLog;
        String captureName = clientLogCaptureName;
        String cacheName = exportCaptureCache;
        exportCaptureCache = null;
        String appText = diagnosticsText() + "\n" + recentLogSnapshot();
        executeIfActive(executor, () -> {
            ExportCapture.delete(getCacheDir(), cacheName);
            try {
                LogZip.Result saved = LogZip.save(getContentResolver(), folder, appText, client, freshClient, captureName, group -> postIfActive(() -> {
                    exportStep = group + 2;
                    render();
                }), new Date());
                postIfActive(() -> {
                    exportResult = saved;
                    exportPhase = 2;
                    record("Logs zip written: " + saved.name);
                    render();
                });
            } catch (Exception exception) {
                postIfActive(() -> {
                    exportPhase = 3;
                    record("Logs zip failed: " + exception.getClass().getSimpleName());
                    render();
                });
            }
        });
    }

    private void shareZip() {
        if (exportResult == null) return;
        Intent send = new Intent(Intent.ACTION_SEND);
        send.setType("application/zip");
        send.putExtra(Intent.EXTRA_STREAM, exportResult.uri);
        send.setClipData(ClipData.newRawUri(exportResult.name, exportResult.uri));
        send.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
        startActivity(Intent.createChooser(send, null));
    }

    private void openFolder(String path) {
        Uri directory = DocumentsContract.buildDocumentUri("com.android.externalstorage.documents", "primary:" + path);
        Intent view = new Intent(Intent.ACTION_VIEW);
        view.setDataAndType(directory, DocumentsContract.Document.MIME_TYPE_DIR);
        try {
            startActivity(view);
        } catch (ActivityNotFoundException exception) {
            try {
                startActivity(new Intent(DownloadManager.ACTION_VIEW_DOWNLOADS));
            } catch (ActivityNotFoundException ignored) {
                Toast.makeText(this, path, Toast.LENGTH_LONG).show();
            }
        }
    }

    private void stopRelayVpn() {
        GameProxyVpnService.disconnect();
        stopService(new Intent(this, GameProxyVpnService.class));
    }

    private void startRelayVpn() {
        try {
            Intent service = new Intent(this, GameProxyVpnService.class).putExtra("gamePackage", clientPackage(selectedRegion()));
            if (startForegroundService(service) == null) throw new IllegalStateException("VPN service unavailable");
            vpnStartDeadline = SystemClock.elapsedRealtime() + 30_000;
            record("Relay start requested");
        } catch (RuntimeException exception) {
            playStep = RuntimeState.playStepAfterVpnFailure(playStep);
            reportError("RELAY_DISPATCH", ErrorHints.describe(exception));
            refreshWizard();
        }
    }

    @Override
    protected void onStart() {
        super.onStart();
        visible = true;
        foreground = true;
        TermuxResultReceiver.attach(this);
        BackgroundJobs.watch(jobWatcher);
        syncJobs();
        if (clientCdnApplying != null
                && !getSharedPreferences("termux-operations", MODE_PRIVATE).contains(CLIENT_CDN_APPLY_RESULT)) {
            clientCdnApplying = null;
        }
        if (modBusy && !getSharedPreferences("termux-operations", MODE_PRIVATE).contains("jp.cradle.link.MOD_RESULT")) {
            modBusy = false;
            modLabelRes = R.string.apply_mods;
        }
        restoreAccountCreation();
        resumeInstallAfterAllow();
        SharedPreferences setupState = getSharedPreferences("setup", MODE_PRIVATE);
        // Coming back from Termux after pasting the command: if Termux now answers, the server install starts at once,
        // as "I pasted it" would have started it. If it does not answer yet, nothing is said; the button is still there.
        installWhenTermuxAnswers = setupState.getBoolean("bootstrapOpened", false) && !setupState.getBoolean("termuxReady", false);
        assumeLastTermuxStatus(setupState);
        checkTermuxStatus();
        explainServerDrop(setupState);
        getSharedPreferences("install-session", MODE_PRIVATE).registerOnSharedPreferenceChangeListener(installStateChanged);
        InstallResultReceiver.resumePending(this);
        ui.removeCallbacks(apkResourcePoll);
        ui.post(apkResourcePoll);
        refreshVpnButton();
        refreshWizard();
        checkServices();
        checkUpdates(false);
        if (shizukuRecheck || (screen == Screen.MOD && !Boolean.TRUE.equals(shizukuRunning))) {
            shizukuRecheck = false;
            if (screen == Screen.MOD) checkShizuku();
        }
    }

    @Override
    protected void onStop() {
        commitAddress();
        getSharedPreferences("install-session", MODE_PRIVATE).unregisterOnSharedPreferenceChangeListener(installStateChanged);
        visible = false;
        lastServiceCheckAt = 0;
        foreground = false;
        TermuxResultReceiver.detach(this);
        BackgroundJobs.unwatch(jobWatcher);
        ui.removeCallbacks(apkResourcePoll);
        ui.removeCallbacks(probe);
        ui.removeCallbacks(updateVpnButton);
        super.onStop();
    }

    @Override
    protected void onSaveInstanceState(Bundle outState) {
        outState.putInt("region", selectedRegionIndex);
        outState.putString("pendingCdnApply", pendingCdnApply);
        outState.putString("clientCdnApplying", clientCdnApplying);
        outState.putString("clientCdnJob", clientCdnJob);
        outState.putString("clientCdnFreshRegion", clientCdnFreshRegion);
        outState.putString("pendingCdnOperation", pendingCdnOperation);
        outState.putString("clientCdnOperation", clientCdnOperation);
        outState.putString("clientAuditRegion", clientAuditRegion);
        outState.putString("clientAuditPlan", clientAuditPlan);
        outState.putLong("clientAuditBytes", clientAuditBytes);
        outState.putLong("startDeadline", startDeadline);
        outState.putInt("startProgress", startProgress);
        outState.putBoolean("stopping", stopping);
        outState.putBoolean("stoppingRemote", stoppingRemote);
        outState.putBoolean("restartStackAfterStop", restartStackAfterStop);
        outState.putBoolean("maintenanceRequested", maintenanceRequested);
        outState.putString("maintenanceDelete", maintenanceDelete);
        outState.putLong("maintenanceDeadline", maintenanceDeadline);
        outState.putLong("runtimeProbeAt", runtimeProbeAt);
        outState.putInt("updatePhase", updatePhase.ordinal());
        if (selectedServerBuild != null) {
            outState.putString("selectedServerCommit", selectedServerBuild.commit);
            outState.putString("selectedServerHash", selectedServerBuild.sha256);
        }
        outState.putInt("screen", screen.ordinal());
        int[] stack = new int[backStack.size()];
        int position = 0;
        for (Screen item : backStack) stack[position++] = item.ordinal();
        outState.putIntArray("stack", stack);
        outState.putBoolean("noClientDismissed", noClientDismissed);
        outState.putBoolean("unModDone", unModDone);
        outState.putBoolean("unDataDone", unDataDone);
        outState.putBoolean("unFilesDone", unFilesDone);
        outState.putBoolean("freshClientLog", freshClientLog);
        outState.putString("clientLogCaptureName", clientLogCaptureName);
        outState.putString("exportCaptureCache", exportCaptureCache);
        outState.putInt("playStep", playStep);
        outState.putLong("vpnStartDeadline", vpnStartDeadline);
        outState.putBoolean("playSawStart", playSawStart);
        outState.putBoolean("modBusy", modBusy);
        outState.putBoolean("modRestoring", modRestoring);
        if (pendingModSelection != null) {
            outState.putBoolean("pendingMod", true);
            outState.putBoolean("pendingModGm", pendingModSelection.gm);
            outState.putBoolean("pendingModLua", pendingModSelection.lua);
            outState.putString("pendingModGateMode", pendingModSelection.gateMode);
            outState.putString("pendingModGateOrigin", pendingModSelection.gateOrigin);
        }
        super.onSaveInstanceState(outState);
    }

    private synchronized void executeIfActive(ExecutorService service, Runnable task) {
        if (!destroyed) service.execute(task);
    }

    private synchronized void postIfActive(Runnable task) {
        if (!destroyed) ui.post(() -> {
            if (!destroyed) task.run();
        });
    }

    @Override
    protected synchronized void onDestroy() {
        destroyed = true;
        if (officialPreparedSession >= 0) {
            OfficialApkInstaller.abandon(this, officialPreparedSession);
            officialApkState().edit().remove("staged").apply();
            officialPreparedSession = -1;
        }
        ui.removeCallbacks(updateProgressPoll);
        ui.removeCallbacks(probe);
        ui.removeCallbacks(updateVpnButton);
        ui.removeCallbacks(clientLogTimeout);
        ui.removeCallbacksAndMessages(null);
        executor.shutdownNow();
        updateExecutor.shutdownNow();
        accountExecutor.shutdownNow();
        super.onDestroy();
    }
}
