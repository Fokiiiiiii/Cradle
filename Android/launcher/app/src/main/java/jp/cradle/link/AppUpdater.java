package jp.cradle.link;

import android.content.Context;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.content.pm.PackageManager;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.FutureTask;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.function.IntConsumer;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * Checks GitHub Releases for a newer launcher APK, downloads it, verifies it, and hands it to the system installer.
 * All selection and trust rules live in {@link UpdateChecker}; this class only does I/O. Nothing is installed without
 * the system confirmation dialog, and Android refuses an APK signed with a different key than the installed app.
 */
final class AppUpdater {
    private static final int MAX_LIST_BYTES = 4 << 20;
    private static final int RELEASES_PER_PAGE = 30;
    /** GitHub's largest page: the launcher's own release list fits in one request instead of two or more. */
    private static final int APP_RELEASES_PER_PAGE = 100;
    private static final int MAX_RELEASE_PAGES = 5;
    private static final int MAX_SUMS_BYTES = 1 << 16;
    private static final long MAX_APK_BYTES = 64L << 20;
    private static final int MAX_REDIRECTS = 5;
    private static final long MAX_DEPENDENCY_BYTES = 256L << 20;

    private static final AtomicInteger liveGameSession = new AtomicInteger(-1);
    /** Files a download is writing in this process; a second download of the same file must not delete it. */
    private static final java.util.Set<String> writing = java.util.concurrent.ConcurrentHashMap.newKeySet();

    private AppUpdater() { }

    /** The tag of a newer release of {@code repository}, or null when the installed version is current. */
    static String check(String repository, String currentVersion) throws IOException, JSONException {
        if (!UpdateChecker.validRepository(repository)) throw new IOException("Invalid update repository");
        List<UpdateChecker.ReleaseInfo> releases = new ArrayList<>();
        for (int page = 1; page <= MAX_RELEASE_PAGES; page++) {
            String url = "https://api.github.com/repos/" + repository + "/releases?per_page=" + APP_RELEASES_PER_PAGE + "&page=" + page;
            List<UpdateChecker.ReleaseInfo> found = parse(new String(read(url, MAX_LIST_BYTES), StandardCharsets.UTF_8));
            releases.addAll(found);
            if (found.size() < APP_RELEASES_PER_PAGE) break;
        }
        return UpdateChecker.newest(repository, currentVersion, releases);
    }

    static UpdateChecker.ServerBuild checkServer(String repository) throws IOException, JSONException {
        if (!UpdateChecker.validRepository(repository)) throw new IOException("Invalid update repository");
        String url = UpdateChecker.assetUrl(repository, UpdateChecker.SERVER_TAG, "android-server.json");
        byte[] data;
        try {
            data = read(url, 4096);
        } catch (Retry.HttpStatus error) {
            if (error.code == HttpURLConnection.HTTP_NOT_FOUND) return null;
            throw error;
        }
        JSONObject manifest = new JSONObject(new String(data, StandardCharsets.UTF_8));
        UpdateChecker.ServerBuild build = UpdateChecker.ServerBuild.from(manifest.getString("commit"), manifest.getString("sha256"));
        if (build == null) throw new IOException("Invalid Android server manifest");
        return build;
    }

    private static List<UpdateChecker.ReleaseInfo> parse(String json) throws JSONException {
        JSONArray array = new JSONArray(json);
        List<UpdateChecker.ReleaseInfo> releases = new ArrayList<>();
        for (int index = 0; index < array.length(); index++) {
            JSONObject release = array.getJSONObject(index);
            List<UpdateChecker.Asset> assets = new ArrayList<>();
            JSONArray listed = release.optJSONArray("assets");
            for (int asset = 0; listed != null && asset < listed.length(); asset++) {
                JSONObject entry = listed.getJSONObject(asset);
                assets.add(new UpdateChecker.Asset(entry.getString("name"), entry.getString("browser_download_url")));
            }
            releases.add(new UpdateChecker.ReleaseInfo(release.getString("tag_name"),
                release.optBoolean("draft"), release.optBoolean("prerelease"), assets));
        }
        return releases;
    }

    /** Downloads the APK of {@code tag} into the app's cache and verifies its hash, package id and version. */
    interface Progress {
        void update(long done, long total);
    }

    static File download(Context context, String repository, String tag, Progress progress) throws IOException {
        if (!UpdateChecker.validRepository(repository) || UpdateChecker.versionOfTag(tag) == null) throw new IOException("Invalid update release");
        File directory = new File(context.getCacheDir(), "update");
        if (!directory.isDirectory() && !directory.mkdirs()) throw new IOException("Cannot create update folder");
        File apk = new File(directory, UpdateChecker.APK);
        claim(apk);
        try {
            // The checksum list downloads beside the APK; nothing is trusted until the two are compared below.
            String sumsUrl = UpdateChecker.assetUrl(repository, tag, UpdateChecker.SUMS);
            FutureTask<byte[]> sums = new FutureTask<>(() -> read(sumsUrl, MAX_SUMS_BYTES));
            new Thread(sums, "update-checksums").start();
            try {
                String url = UpdateChecker.assetUrl(repository, tag, UpdateChecker.APK);
                String actual = downloadTo(url, apk, MAX_APK_BYTES, "Update is too large", 64 << 10, progress);
                String expected = UpdateChecker.expectedHash(new String(await(sums), StandardCharsets.UTF_8), UpdateChecker.APK);
                if (expected == null) throw new IOException("Release has no checksum for " + UpdateChecker.APK);
                if (!actual.equals(expected)) throw new IOException("Checksum mismatch");
                verifyPackage(context, apk);
                return apk;
            } catch (IOException | RuntimeException exception) {
                sums.cancel(true);
                apk.delete();
                throw exception;
            }
        } finally {
            release(apk);
        }
    }

    private static byte[] await(FutureTask<byte[]> task) throws IOException {
        try {
            return task.get();
        } catch (InterruptedException exception) {
            Thread.currentThread().interrupt();
            throw new java.io.InterruptedIOException("Interrupted");
        } catch (ExecutionException exception) {
            Throwable cause = exception.getCause();
            if (cause instanceof IOException) throw (IOException) cause;
            if (cause instanceof RuntimeException) throw (RuntimeException) cause;
            throw new IOException(cause);
        }
    }

    /**
     * Downloads the latest published APK of a dependency (Termux, Shizuku) from its own GitHub repository.
     * Guards: fixed repository and asset name, trusted hosts only, the release's published SHA-256 when it has one
     * (Termux does, Shizuku does not), the APK's package id, and the system installer's confirmation.
     */
    static File downloadDependency(Context context, Dependencies.Kind kind, Progress progress) throws IOException {
        List<UpdateChecker.ReleaseInfo> releases;
        try {
            releases = new ArrayList<>();
            for (int page = 1; page <= MAX_RELEASE_PAGES; page++) {
                String url = "https://api.github.com/repos/" + kind.repository + "/releases?per_page=" + RELEASES_PER_PAGE + "&page=" + page;
                List<UpdateChecker.ReleaseInfo> found = parse(new String(read(url, MAX_LIST_BYTES), StandardCharsets.UTF_8));
                releases.addAll(found);
                if (found.size() < RELEASES_PER_PAGE) break;
                if (Dependencies.pick(kind, releases) != null) break;
            }
        } catch (JSONException exception) {
            throw new IOException(exception);
        }
        Dependencies.Download choice = Dependencies.pick(kind, releases);
        if (choice == null) throw new IOException("No download found for " + kind.title);
        UpdateChecker.Asset asset = choice.apk;
        // A published checksum list downloads beside the APK and is compared before the APK is used.
        FutureTask<byte[]> sums = null;
        if (choice.checksum != null) {
            String sumsUrl = choice.checksum.url;
            sums = new FutureTask<>(() -> read(sumsUrl, MAX_SUMS_BYTES));
            new Thread(sums, "dependency-checksums").start();
        }

        File directory = new File(context.getCacheDir(), "update");
        if (!directory.isDirectory() && !directory.mkdirs()) throw new IOException("Cannot create update folder");
        File apk = new File(directory, kind.name().toLowerCase(Locale.ROOT) + ".apk");
        claim(apk);
        try {
            String actual;
            String expected = null;
            try {
                actual = downloadTo(asset.url, apk, MAX_DEPENDENCY_BYTES, "Download is too large", 128 << 10, progress);
                if (sums != null) {
                    expected = UpdateChecker.expectedHash(new String(await(sums), StandardCharsets.UTF_8), asset.name);
                    if (expected == null) throw new IOException(kind.title + " release has no checksum for its APK");
                }
            } catch (IOException | RuntimeException exception) {
                if (sums != null) sums.cancel(true);
                apk.delete();
                throw exception;
            }
            if (expected != null && !actual.equals(expected)) {
                apk.delete();
                throw new IOException("Checksum mismatch");
            }
            PackageInfo archive = context.getPackageManager().getPackageArchiveInfo(apk.getPath(), 0);
            if (archive == null || !kind.packageName.equals(archive.packageName)) {
                apk.delete();
                throw new IOException("Download is not " + kind.title);
            }
            return apk;
        } finally {
            release(apk);
        }
    }

    /** The APK must be this app, and newer than what is installed. */
    private static void verifyPackage(Context context, File apk) throws IOException {
        PackageManager packages = context.getPackageManager();
        PackageInfo archive = packages.getPackageArchiveInfo(apk.getPath(), 0);
        if (archive == null || !context.getPackageName().equals(archive.packageName)) throw new IOException("Update is not this app");
        try {
            if (archive.getLongVersionCode() <= packages.getPackageInfo(context.getPackageName(), 0).getLongVersionCode()) {
                throw new IOException("Update is not newer");
            }
        } catch (PackageManager.NameNotFoundException exception) {
            throw new IOException(exception);
        }
    }

    /** Streams the APK into a package-installer session; the system then asks the user to confirm. */
    static void install(Context context, File apk, android.app.PendingIntent result) throws IOException {
        install(context, apk, context.getPackageName(), result);
    }

    static void releaseGameSession(int id) {
        liveGameSession.compareAndSet(id, -1);
    }

    private static final java.util.concurrent.atomic.AtomicBoolean sessionsSwept = new java.util.concurrent.atomic.AtomicBoolean();

    /**
     * Once per process, gives back the space of install sessions an earlier process left half written or prepared but never
     * offered (the launcher was closed or killed meanwhile). A game APK copy is gigabytes, and Android only drops such
     * sessions itself after days. Kept: a session sent to the installer, one an APK replacement holds across the uninstall
     * of the old game, and one still being written in this process.
     */
    static void sweepOrphanSessions(Context context) {
        if (!sessionsSwept.compareAndSet(false, true)) return;
        try {
            PackageInstaller installer = context.getPackageManager().getPackageInstaller();
            SharedPreferences official = context.getSharedPreferences("official-apk", Context.MODE_PRIVATE);
            ApkResourceSwap.Job swap = ApkResourceSwap.get(context);
            int saved = official.getInt("session", -1), held = swap == null ? -1 : swap.sessionId();
            for (PackageInstaller.SessionInfo info : installer.getMySessions()) {
                if (!orphanSession(info.getSessionId(), info.isSealed(), liveGameSession.get(), saved, held)) continue;
                try {
                    installer.abandonSession(info.getSessionId());
                } catch (SecurityException | IllegalStateException ignored) { }
            }
            official.edit().remove("staged").apply();
        } catch (RuntimeException error) {
            android.util.Log.w("CradleApkSwap", "Cannot check leftover install sessions", error);
        }
    }

    static boolean orphanSession(int id, boolean sealed, int live, int saved, int held) {
        return !sealed && id != live && id != saved && id != held;
    }

    static void recoverInstallSession(int id, boolean sealed, int live, int saved, int retired, IntConsumer abandon) throws IOException {
        if (sealed || (id != retired && (id == live || id == saved))) throw new IOException("An installation is already pending");
        abandon.accept(id);
    }

    static synchronized int createInstallSession(Context context, String packageName, boolean game) throws IOException {
        ApkResourceSwap.Job swap = ApkResourceSwap.get(context);
        boolean replacing = game && swap != null && ApkResourceSwap.AWAIT_APK.equals(swap.phase()) && packageName.equals(swap.packageName());
        if (swap != null && !replacing && (game || !ApkResourceSwap.RESTORE_FAILED.equals(swap.phase()))) {
            throw new IOException("An APK replacement is pending");
        }
        PackageInstaller installer = context.getPackageManager().getPackageInstaller();
        int saved = context.getSharedPreferences("official-apk", Context.MODE_PRIVATE).getInt("session", -1);
        for (PackageInstaller.SessionInfo previous : installer.getMySessions()) {
            recoverInstallSession(previous.getSessionId(), previous.isSealed(), liveGameSession.get(), saved,
                replacing ? swap.sessionId() : -1, installer::abandonSession);
        }
        PackageInstaller.SessionParams params = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        params.setAppPackageName(packageName);
        int id = installer.createSession(params);
        if (game) liveGameSession.set(id);
        return id;
    }

    static synchronized void install(Context context, File apk, String packageName, android.app.PendingIntent result) throws IOException {
        PackageInstaller installer = context.getPackageManager().getPackageInstaller();
        int id = createInstallSession(context, packageName, false);
        try (PackageInstaller.Session session = installer.openSession(id)) {
            try (InputStream in = new FileInputStream(apk); OutputStream out = session.openWrite("base.apk", 0, apk.length())) {
                byte[] buffer = new byte[16 * 1024];
                for (int count; (count = in.read(buffer)) > 0; ) out.write(buffer, 0, count);
                session.fsync(out);
            }
            if (!InstallResultReceiver.recordSession(context, id)) throw new IOException("Cannot save installation state");
            session.commit(result.getIntentSender());
        } catch (IOException | RuntimeException exception) {
            installer.abandonSession(id);
            InstallResultReceiver.clearSession(context, id);
            throw exception;
        }
    }

    /**
     * Downloads {@code url} into {@code target} and returns the SHA-256 of the whole file. The first attempt starts from
     * nothing; a retry after a dropped connection asks for the rest of the file and hashes the bytes already written, so
     * the returned hash always covers every byte of {@code target}, and the caller still compares it with the release's.
     */
    private static String downloadTo(String url, File target, long limit, String tooLarge, int step, Progress progress) throws IOException {
        if (target.exists() && !target.delete()) throw new IOException("Cannot replace " + target.getName());
        boolean[] started = {false};
        return Retry.run(3, 2_000, () -> {
            long resumeFrom = started[0] ? target.length() : 0;
            started[0] = true;
            return fetch(url, target, resumeFrom, limit, tooLarge, step, progress);
        });
    }

    /** Claims {@code file} for one download in this process; a second claim fails before anything touches the file. */
    private static void claim(File file) throws IOException {
        if (!writing.add(file.getAbsolutePath())) throw new IOException("Download already running");
    }

    private static void release(File file) {
        writing.remove(file.getAbsolutePath());
    }

    private static String fetch(String url, File target, long resumeFrom, long limit, String tooLarge, int step, Progress progress)
            throws IOException {
        MessageDigest digest;
        try {
            digest = MessageDigest.getInstance("SHA-256");
        } catch (NoSuchAlgorithmException exception) {
            throw new IOException(exception);
        }
        long offset = 0;
        HttpURLConnection connection = null;
        if (resumeFrom > 0 && resumeFrom < limit) {
            connection = open(url, resumeFrom);
            if (connection.getResponseCode() == HttpURLConnection.HTTP_PARTIAL) {
                if (partialStart(connection.getHeaderField("Content-Range")) == resumeFrom) {
                    offset = resumeFrom;
                } else {
                    connection.disconnect();
                    connection = null;
                }
            }
        }
        if (connection == null) connection = open(url, 0);
        if (offset > 0) hashPrefix(target, offset, digest);
        try (InputStream in = connection.getInputStream(); OutputStream out = new FileOutputStream(target, offset > 0)) {
            byte[] buffer = new byte[64 * 1024];
            long total = offset;
            long reported = offset;
            long body = connection.getContentLengthLong();
            long length = body < 0 ? -1 : offset + body;
            File folder = target.getAbsoluteFile().getParentFile();
            FreeSpace.require(body, folder == null ? -1 : folder.getUsableSpace());
            for (int count; (count = in.read(buffer)) > 0; ) {
                if (Thread.currentThread().isInterrupted()) throw new java.io.InterruptedIOException("Interrupted");
                total += count;
                if (total > limit) throw new IOException(tooLarge);
                digest.update(buffer, 0, count);
                out.write(buffer, 0, count);
                if (total - reported >= step) {
                    reported = total;
                    progress.update(total, length);
                }
            }
            // A connection closed early can end the body without an error; resume it rather than hash a short file.
            if (length >= 0 && total < length) throw new java.io.EOFException("Download ended at " + total + " of " + length + " bytes");
        } finally {
            connection.disconnect();
        }
        return hex(digest.digest());
    }

    /** The first byte of a {@code bytes first-last/total} range, or -1 when the header is missing or malformed. */
    static long partialStart(String contentRange) {
        if (contentRange == null) return -1;
        java.util.regex.Matcher match = java.util.regex.Pattern.compile("^bytes (\\d+)-(\\d+)/(\\d+|\\*)$")
            .matcher(contentRange.trim());
        if (!match.matches()) return -1;
        try {
            long first = Long.parseLong(match.group(1));
            return first <= Long.parseLong(match.group(2)) ? first : -1;
        } catch (NumberFormatException exception) {
            return -1;
        }
    }

    private static void hashPrefix(File file, long length, MessageDigest digest) throws IOException {
        try (InputStream in = new FileInputStream(file)) {
            byte[] buffer = new byte[64 * 1024];
            long left = length;
            while (left > 0) {
                int count = in.read(buffer, 0, (int) Math.min(buffer.length, left));
                if (count < 0) throw new IOException("Partial download changed");
                digest.update(buffer, 0, count);
                left -= count;
            }
        }
    }

    private static byte[] read(String url, int limit) throws IOException {
        return Retry.run(3, 1_500, () -> readOnce(url, limit));
    }

    private static byte[] readOnce(String url, int limit) throws IOException {
        HttpURLConnection connection = open(url);
        try (InputStream in = connection.getInputStream()) {
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            byte[] buffer = new byte[8 * 1024];
            for (int count; (count = in.read(buffer)) > 0; ) {
                if (Thread.currentThread().isInterrupted()) throw new java.io.InterruptedIOException("Interrupted");
                if (out.size() + count > limit) throw new IOException("Response is too large");
                out.write(buffer, 0, count);
            }
            return out.toByteArray();
        } finally {
            connection.disconnect();
        }
    }

    /** GET with redirects followed by hand, so every hop is checked against the trusted GitHub hosts. */
    private static HttpURLConnection open(String url) throws IOException {
        return open(url, 0);
    }

    /** As {@link #open(String)}; with {@code rangeStart > 0} it asks for the file from that byte and also accepts 206. */
    private static HttpURLConnection open(String url, long rangeStart) throws IOException {
        for (int hop = 0; hop <= MAX_REDIRECTS; hop++) {
            if (!UpdateChecker.isTrustedUrl(url)) throw new IOException("Untrusted update URL");
            HttpURLConnection connection = (HttpURLConnection) new URL(url).openConnection();
            connection.setInstanceFollowRedirects(false);
            connection.setConnectTimeout(8_000);
            connection.setReadTimeout(15_000);
            connection.setRequestProperty("Accept", "application/vnd.github+json, application/octet-stream");
            connection.setRequestProperty("User-Agent", "InfiniteLoopLauncher");
            if (rangeStart > 0) {
                connection.setRequestProperty("Range", "bytes=" + rangeStart + "-");
                connection.setRequestProperty("Accept-Encoding", "identity");
            }
            int code = connection.getResponseCode();
            if (code == HttpURLConnection.HTTP_OK || rangeStart > 0 && code == HttpURLConnection.HTTP_PARTIAL) return connection;
            String location = connection.getHeaderField("Location");
            connection.disconnect();
            if (code >= 301 && code <= 308 && code != 304 && location != null) {
                url = new URL(new URL(url), location).toString();
                continue;
            }
            throw new Retry.HttpStatus(code);
        }
        throw new IOException("Too many redirects");
    }

    private static String hex(byte[] bytes) {
        StringBuilder text = new StringBuilder(bytes.length * 2);
        for (byte value : bytes) text.append(String.format(Locale.ROOT, "%02x", value));
        return text.toString();
    }
}
