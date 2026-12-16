package jp.cradle.link;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class ClientCdn {
    private static final int TEXT_LIMIT = 256 * 1024;
    private static final int INDEX_LIMIT = 32 * 1024 * 1024;
    private static final Pattern APP_VERSION = Pattern.compile("^([0-9]{1,3}\\.[0-9]{1,3}\\.[0-9]{1,3})(?:\\.[0-9]+)?$");
    private static final Pattern LAUNCH_VERSION = Pattern.compile("\"LeastLaunchVersion\"\\s*:\\s*\"?([0-9]{1,10})");

    private static final class Region {
        final String host;
        final String identifier;
        final String key;
        final String channel;
        final String playPackage;
        final String apkHost;

        Region(String host, String identifier, String key, String channel, String playPackage, String apkHost) {
            this.host = host;
            this.identifier = identifier;
            this.key = key;
            this.channel = channel;
            this.playPackage = playPackage;
            this.apkHost = apkHost;
        }

        String origin() {
            return "https://" + host + "/prod/";
        }
    }

    private static final Map<String, Region> REGIONS = Map.of(
        "EN", new Region("prod-encdn-ak.pgr-game.com", "com.kurogame.punishing.grayraven.en",
            "clEoudH0zUSDQsQa", "1819", "com.kurogame.gplay.punishing.grayraven.en", ""),
        "JP", new Region("prod-jpcdn-ak.pgr-game.com", "com.kurogame.punishing.grayraven.jp",
            "u6ubWH4wy50y8LDz", "1806", "com.herogame.gplay.punishing.grayraven.jp", ""),
        "CN", new Region("prod-zspnsalicdn.kurogame.com", "com.kurogame.haru.kuro",
            "tAWC541FSRl5WHwq", "18", "", "zspms-txcdn-media.kurogame.com"),
        "KR", new Region("prod-krcdn-ak.pgr-game.com", "com.kurogame.punishing.grayraven.kr",
            "vxUrzyBXEyY1L5T8", "1815", "com.herogame.gplay.punishing.grayraven.kr", ""),
        "TW", new Region("prod-twcdn-ak.pgr-game.com", "com.kurogame.punishing.grayraven.tw",
            "KaWGXt8A8wm5iqm5", "1776", "com.herogame.gplay.punishing.grayraven.tw",
            "media-cdn-zspms.kurogame.net"));

    private static final Map<String, String> MIRRORS = Map.of(
        "prod-encdn-ak.pgr-game.com", "prod-encdn-aliyun.kurogame.net",
        "prod-jpcdn-ak.pgr-game.com", "prod-jpcdn-aliyun.kurogame.net",
        "prod-zspns-txcdn.kurogame.com", "prod-zspnsalicdn.kurogame.com",
        "prod-krcdn-ak.pgr-game.com", "prod-krcdn-aliyun.kurogame.net",
        "prod-twcdn-ak.pgr-game.com", "prod-twcdn-aliyun.kurogame.net");

    @FunctionalInterface
    interface Fetcher {
        byte[] read(String url, int limit) throws IOException;
    }

    static final class Result {
        final String applicationVersion;
        final String liveBuild;
        final String preloadBuild;
        final String matrixHash;
        final String launchBuild;
        final URI androidSource;

        Result(String applicationVersion, String liveBuild, String preloadBuild, String matrixHash, String launchBuild, URI androidSource) {
            this.applicationVersion = applicationVersion;
            this.liveBuild = liveBuild;
            this.preloadBuild = preloadBuild;
            this.matrixHash = matrixHash;
            this.launchBuild = launchBuild;
            this.androidSource = androidSource;
        }
    }

    private ClientCdn() {}

    static URI fetchDownloadPage(String code, String cached) {
        return fetchDownloadPage(code, cached, ClientCdn::readWithMirror);
    }

    static URI fetchDownloadPage(String code, String cached, Fetcher fetcher) {
        Region region = REGIONS.get(code);
        byte[] catalog = optional(fetcher, region.origin() + "client/patch/config.js", TEXT_LIMIT);
        return catalog == null ? validatedDownload(region, cached) : androidSource(region, catalog);
    }

    static Result fetchMetadata(String region, String installedVersion) throws IOException {
        return fetchMetadata(region, installedVersion, ClientCdn::readWithMirror);
    }

    static String fetchLiveMatrixHash(String code, String installedVersion) throws IOException {
        return fetchLiveMatrixHash(code, installedVersion, ClientCdn::readWithMirror);
    }

    static String fetchLiveMatrixHash(String code, String installedVersion, Fetcher fetcher) throws IOException {
        Region region = REGIONS.get(code);
        if (region == null || installedVersion == null) throw new IOException("Unknown Android client");
        Matcher version = APP_VERSION.matcher(installedVersion);
        if (!version.matches()) throw new IOException("Unknown Android client version");
        return fetchLiveMatrixHash(region, version.group(1), fetcher);
    }

    private static String fetchLiveMatrixHash(Region region, String version, Fetcher fetcher) throws IOException {
        for (String candidate : configVersions(version)) {
            String route = region.key + "/" + region.identifier + "/" + candidate + "/android/config.tab";
            byte[] data = optional(fetcher, region.origin() + "client/config/" + route, TEXT_LIMIT);
            if (data == null) continue;
            Map<String, String> config = rows(data);
            String sha = config.get("IndexSha1");
            if (build(config.get("LeastVersionFile")) != null && sha != null && sha.matches("(?i)[a-f0-9]{40}")) {
                return sha.toLowerCase(Locale.ROOT);
            }
        }
        throw new IOException("Official live matrix checksum missing");
    }

    static Result fetchMetadata(String code, String installedVersion, Fetcher fetcher) throws IOException {
        return fetch(code, installedVersion, fetcher, false);
    }

    static Result fetch(String code, String installedVersion, Fetcher fetcher) throws IOException {
        return fetch(code, installedVersion, fetcher, true);
    }

    private static Result fetch(String code, String installedVersion, Fetcher fetcher, boolean verifyIndexes) throws IOException {
        Region region = REGIONS.get(code);
        if (region == null) throw new IOException("Unsupported client region");
        byte[] config = null;
        String route = null;
        String appVersion = null;
        for (String version : configVersions(installedVersion)) {
            String candidate = region.key + "/" + region.identifier + "/" + version + "/android/";
            try {
                byte[] body = fetcher.read(region.origin() + "client/config/" + candidate + "config.tab", TEXT_LIMIT);
                if (build(rows(body).get("LeastVersionFile")) == null) continue;
                config = body;
                appVersion = version;
                route = region.origin() + "client/patch/" + candidate + "Release/";
                break;
            } catch (IOException ignored) {
            }
        }
        if (config == null) throw new IOException("Official Android configuration could not be read");

        Map<String, String> fields = rows(config);
        String live = build(fields.get("LeastVersionFile"));
        String target = build(fields.get("PreloadSvnVersion"));
        boolean preloading = "1".equals(fields.get("PreloadEnable")) && target != null
            && Long.parseLong(target) > Long.parseLong(live);
        String matrixBuild = preloading ? target : live;
        String sha = fields.get(preloading ? "PreloadSha" : "IndexSha1");
        if (sha == null || !sha.matches("(?i)[a-f0-9]{40}")) throw new IOException("Matrix SHA-1 missing");
        sha = sha.toLowerCase(Locale.ROOT);
        int size = preloading ? positiveSize(fields.get("PreloadSize")) : INDEX_LIMIT;
        if (verifyIndexes) {
            byte[] matrix = fetcher.read(route + matrixBuild + "/matrix/index", size);
            if (!sha.equals(sha1(matrix)) || (preloading && size != matrix.length)) {
                throw new IOException("Matrix index failed official integrity verification");
            }
        }

        byte[] store = optional(fetcher, region.origin() + "client/patch/config.js", TEXT_LIMIT);

        String launchBuild = build(fields.get("LeastLaunchVersion"));
        if (preloading) {
            byte[] prerelease = optional(fetcher, route + target + "/LastBuildVersion.json", TEXT_LIMIT);
            if (prerelease != null) {
                Matcher launch = LAUNCH_VERSION.matcher(new String(prerelease, StandardCharsets.UTF_8));
                if (launch.find()) launchBuild = build(launch.group(1));
            }
        }
        if (launchBuild == null) {
            byte[] updates = optional(fetcher, route + "LastBuildVersion.json", TEXT_LIMIT);
            if (updates != null) {
                Matcher launch = LAUNCH_VERSION.matcher(new String(updates, StandardCharsets.UTF_8));
                if (launch.find()) launchBuild = build(launch.group(1));
            }
        }
        if (launchBuild != null && verifyIndexes) {
            byte[] launch = optional(fetcher, route + launchBuild + "/launch/index", TEXT_LIMIT);
            if (launch == null || !new String(launch, StandardCharsets.US_ASCII).startsWith("UnityFS\0")) {
                launchBuild = null;
            }
        }

        return new Result(appVersion, live, preloading ? target : null, sha, launchBuild, androidSource(region, store));
    }

    private static Set<String> configVersions(String installedVersion) {
        if (installedVersion == null) return Set.of("4.9.0");
        Matcher match = APP_VERSION.matcher(installedVersion);
        if (!match.matches()) return Set.of();
        String version = match.group(1);
        Set<String> candidates = new LinkedHashSet<>();
        candidates.add(version);
        candidates.add(version.substring(0, version.lastIndexOf('.') + 1) + "0");
        return candidates;
    }

    private static Map<String, String> rows(byte[] body) {
        Map<String, String> out = new LinkedHashMap<>();
        for (String line : new String(body, StandardCharsets.UTF_8).split("\\r?\\n")) {
            String[] cols = line.split("\\t", -1);
            if (cols.length >= 3) out.put(cols[0], cols[2].trim());
        }
        return out;
    }

    private static String build(String value) {
        return value != null && value.matches("[0-9]{1,10}") ? value : null;
    }

    private static int positiveSize(String value) throws IOException {
        try {
            int size = Integer.parseInt(value);
            if (size > 0 && size <= INDEX_LIMIT) return size;
        } catch (NumberFormatException ignored) {
        }
        throw new IOException("Invalid official preload index size");
    }

    private static URI androidSource(Region region, byte[] catalog) {
        if (catalog != null) {
            String text = new String(catalog, StandardCharsets.UTF_8);
            Matcher entry = Pattern.compile("\"A?" + region.channel + "\"\\s*:\\s*\"(https?://[^\"\\s]+)\"").matcher(text);
            if (entry.find()) {
                return validatedDownload(region, entry.group(1));
            }
        }
        return validatedDownload(region, null);
    }

    private static URI validatedDownload(Region region, String offeredUrl) {
        if (offeredUrl != null) {
            try {
                URI offered = URI.create(offeredUrl.replaceFirst("^http:", "https:"));
                if ("https".equals(offered.getScheme()) && offered.getUserInfo() == null && offered.getPort() == -1) {
                    if (!region.apkHost.isEmpty() && region.apkHost.equals(offered.getHost())
                            && offered.getPath().toLowerCase(Locale.ROOT).endsWith(".apk")) return offered;
                    if ("play.google.com".equals(offered.getHost())
                            && "/store/apps/details".equals(offered.getPath())
                            && offered.getRawQuery() != null
                            && Set.of(offered.getRawQuery().split("&")).contains("id=" + region.playPackage)) return offered;
                }
            } catch (IllegalArgumentException ignored) {
            }
        }
        if (region.playPackage.isEmpty()) return URI.create("https://pns.kurogame.com/");
        return URI.create("https://play.google.com/store/apps/details?id=" + region.playPackage);
    }

    private static byte[] optional(Fetcher fetcher, String url, int limit) {
        try {
            return fetcher.read(url, limit);
        } catch (IOException ignored) {
            return null;
        }
    }

    private static byte[] readWithMirror(String url, int limit) throws IOException {
        try {
            return read(url, limit);
        } catch (IOException primary) {
            URI source = URI.create(url);
            String mirror = MIRRORS.get(source.getHost());
            if (mirror == null) throw primary;
            try {
                return read("https://" + mirror + source.getRawPath(), limit);
            } catch (IOException alternate) {
                alternate.addSuppressed(primary);
                throw alternate;
            }
        }
    }

    private static byte[] read(String url, int limit) throws IOException {
        HttpURLConnection connection = (HttpURLConnection) URI.create(url).toURL().openConnection();
        connection.setInstanceFollowRedirects(false);
        connection.setConnectTimeout(5000);
        connection.setReadTimeout(12000);
        try {
            int status = connection.getResponseCode();
            if (status != 200) throw new IOException("CDN HTTP " + status);
            if (connection.getContentLengthLong() > limit) throw new IOException("CDN response too large");
            try (InputStream in = connection.getInputStream(); ByteArrayOutputStream result = new ByteArrayOutputStream()) {
                byte[] block = new byte[16384];
                for (int count; (count = in.read(block)) != -1;) {
                    if (count > limit - result.size()) throw new IOException("CDN response too large");
                    result.write(block, 0, count);
                }
                return result.toByteArray();
            }
        } finally {
            connection.disconnect();
        }
    }

    private static String sha1(byte[] bytes) throws IOException {
        try {
            byte[] digest = MessageDigest.getInstance("SHA-1").digest(bytes);
            StringBuilder text = new StringBuilder(digest.length * 2);
            for (byte value : digest) {
                text.append(Character.forDigit((value >>> 4) & 15, 16));
                text.append(Character.forDigit(value & 15, 16));
            }
            return text.toString();
        } catch (NoSuchAlgorithmException error) {
            throw new IOException(error);
        }
    }

}
