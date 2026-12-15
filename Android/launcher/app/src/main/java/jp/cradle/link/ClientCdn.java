package jp.cradle.link;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.AtomicMoveNotSupportedException;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.zip.ZipEntry;
import java.util.zip.ZipOutputStream;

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
        final File archive;
        final String liveBuild;
        final String preloadBuild;
        final String matrixHash;
        final String launchBuild;
        final URI androidSource;

        Result(File archive, String liveBuild, String preloadBuild, String matrixHash, String launchBuild, URI androidSource) {
            this.archive = archive;
            this.liveBuild = liveBuild;
            this.preloadBuild = preloadBuild;
            this.matrixHash = matrixHash;
            this.launchBuild = launchBuild;
            this.androidSource = androidSource;
        }
    }

    private ClientCdn() {}

    static Result fetch(String region, String installedVersion, File directory) throws IOException {
        return fetch(region, installedVersion, directory, ClientCdn::readWithMirror);
    }

    static Result fetch(String code, String installedVersion, File directory, Fetcher fetcher) throws IOException {
        Region region = REGIONS.get(code);
        if (region == null) throw new IOException("Unsupported client region");
        byte[] config = null;
        String route = null;
        Set<String> versions = new LinkedHashSet<>();
        if (installedVersion != null) {
            Matcher version = APP_VERSION.matcher(installedVersion);
            if (version.matches()) versions.add(version.group(1));
        }
        versions.add("4.9.0");

        for (String version : versions) {
            String candidate = region.key + "/" + region.identifier + "/" + version + "/android/";
            try {
                byte[] body = fetcher.read(region.origin() + "client/config/" + candidate + "config.tab", TEXT_LIMIT);
                if (build(rows(body).get("LeastVersionFile")) == null) continue;
                config = body;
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
        byte[] matrix = fetcher.read(route + matrixBuild + "/matrix/index", size);
        if (!sha.equals(sha1(matrix)) || (preloading && size != matrix.length)) {
            throw new IOException("Matrix index failed official integrity verification");
        }

        Map<String, byte[]> archive = new LinkedHashMap<>();
        archive.put("config.tab", config);
        archive.put("matrix/" + matrixBuild + "/index", matrix);
        byte[] updates = optional(fetcher, route + "LastBuildVersion.json", TEXT_LIMIT);
        if (updates != null) archive.put("LastBuildVersion.json", updates);
        byte[] cdn = optional(fetcher, route + "Client2Cdn.json", TEXT_LIMIT);
        if (cdn != null) archive.put("Client2Cdn.json", cdn);
        byte[] store = optional(fetcher, region.origin() + "client/patch/config.js", TEXT_LIMIT);
        if (store != null) archive.put("config.js", store);

        String launchBuild = build(fields.get("LeastLaunchVersion"));
        if (preloading) {
            byte[] prerelease = optional(fetcher, route + target + "/LastBuildVersion.json", TEXT_LIMIT);
            if (prerelease != null) {
                archive.put(target + "/LastBuildVersion.json", prerelease);
                Matcher launch = LAUNCH_VERSION.matcher(new String(prerelease, StandardCharsets.UTF_8));
                if (launch.find()) launchBuild = build(launch.group(1));
            }
            byte[] prereleaseCdn = optional(fetcher, route + target + "/Client2Cdn.json", TEXT_LIMIT);
            if (prereleaseCdn != null) archive.put(target + "/Client2Cdn.json", prereleaseCdn);
        }
        if (launchBuild == null && updates != null) {
            Matcher launch = LAUNCH_VERSION.matcher(new String(updates, StandardCharsets.UTF_8));
            if (launch.find()) launchBuild = build(launch.group(1));
        }
        if (launchBuild != null) {
            byte[] launch = optional(fetcher, route + launchBuild + "/launch/index", TEXT_LIMIT);
            if (launch != null && new String(launch, StandardCharsets.US_ASCII).startsWith("UnityFS\0")) {
                archive.put("launch/" + launchBuild + "/index", launch);
            } else launchBuild = null;
        }

        if (!directory.isDirectory() && !directory.mkdirs()) throw new IOException("Could not create CDN folder");
        File file = new File(directory, code + "-official-cdn.zip");
        writeArchive(file, archive);
        return new Result(file, live, preloading ? target : null, sha, launchBuild, androidSource(region, store));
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
                try {
                    URI offered = URI.create(entry.group(1).replaceFirst("^http:", "https:"));
                    if (offered.getUserInfo() == null && offered.getPort() == -1) {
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

    private static void writeArchive(File destination, Map<String, byte[]> files) throws IOException {
        File temporary = File.createTempFile("official-cdn-", ".tmp", destination.getParentFile());
        try {
            try (ZipOutputStream zip = new ZipOutputStream(new FileOutputStream(temporary))) {
                for (Map.Entry<String, byte[]> item : files.entrySet()) {
                    zip.putNextEntry(new ZipEntry(item.getKey()));
                    zip.write(item.getValue());
                    zip.closeEntry();
                }
            }
            try {
                Files.move(temporary.toPath(), destination.toPath(), StandardCopyOption.ATOMIC_MOVE,
                    StandardCopyOption.REPLACE_EXISTING);
            } catch (AtomicMoveNotSupportedException ignored) {
                Files.move(temporary.toPath(), destination.toPath(), StandardCopyOption.REPLACE_EXISTING);
            }
        } finally {
            Files.deleteIfExists(temporary.toPath());
        }
    }
}
