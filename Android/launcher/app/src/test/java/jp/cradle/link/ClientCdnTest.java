package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Map;
import java.util.zip.ZipFile;

import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

public class ClientCdnTest {
    @Rule public TemporaryFolder temporary = new TemporaryFolder();

    private static byte[] bytes(String text) {
        return text.getBytes(StandardCharsets.UTF_8);
    }

    private static ClientCdn.Fetcher officialFixture(String host, String target, String catalog, String contents) {
        return (url, limit) -> {
            assertTrue(url.startsWith("https://" + host + "/prod/"));
            if (url.endsWith("/config.tab")) return bytes(
                "LeastVersionFile\tstring\t111\nLeastLaunchVersion\tstring\t110\n"
                + "PreloadEnable\tint\t1\nPreloadSvnVersion\tstring\t" + target + "\n"
                + "PreloadSha\tstring\ta9993e364706816aba3e25717850c26c9cd0d89d\nPreloadSize\tint\t3\n");
            if (url.endsWith("/config.js")) return bytes(catalog);
            if (url.endsWith("/" + target + "/LastBuildVersion.json")) return bytes(
                "{\"LeastLaunchVersion\":\"" + target + "\"}");
            if (url.endsWith("/" + target + "/matrix/index")) return bytes(contents);
            if (url.endsWith("/" + target + "/launch/index")) return bytes("UnityFS\0");
            if (url.endsWith(".json")) return bytes("{}");
            throw new IOException("Unexpected test URL " + url);
        };
    }

    @Test public void downloadsEachRegionsVerifiedPreloadAndLaunchIndex() throws Exception {
        File folder = temporary.newFolder("cdn");
        Map<String, String> hosts = Map.of("EN", "prod-encdn-ak.pgr-game.com",
            "CN", "prod-zspnsalicdn.kurogame.com", "KR", "prod-krcdn-ak.pgr-game.com",
            "TW", "prod-twcdn-ak.pgr-game.com");
        int revision = 200;
        for (var region : hosts.entrySet()) {
            String target = Integer.toString(++revision);
            ClientCdn.Result result = ClientCdn.fetch(region.getKey(), null, folder,
                officialFixture(region.getValue(), target, "{}", "abc"));
            assertEquals(target, result.preloadBuild);
            assertEquals(target, result.launchBuild);
            assertEquals(region.getKey() + "-official-cdn.zip", result.archive.getName());
            try (var archive = new ZipFile(result.archive)) {
                assertNotNull(archive.getEntry("matrix/" + target + "/index"));
                assertNotNull(archive.getEntry("launch/" + target + "/index"));
                assertFalse(archive.stream().anyMatch(entry -> entry.getName().endsWith(".apk")));
            }
        }
    }

    @Test public void readsOfficialApkLinksAndIgnoresUnapprovedHosts() throws Exception {
        File folder = temporary.newFolder("catalog");
        ClientCdn.Result cn = ClientCdn.fetch("CN", null, folder,
            officialFixture("prod-zspnsalicdn.kurogame.com", "202",
                "{\"18\":\"http://zspms-txcdn-media.kurogame.com/sdk/official.apk\"}", "abc"));
        assertEquals("https://zspms-txcdn-media.kurogame.com/sdk/official.apk", cn.androidSource.toString());
        ClientCdn.Result tw = ClientCdn.fetch("TW", null, folder,
            officialFixture("prod-twcdn-ak.pgr-game.com", "203",
                "{\"1776\":\"https://unrelated.example/unknown.apk\"}", "abc"));
        assertEquals("play.google.com", tw.androidSource.getHost());
        ClientCdn.Result twDirect = ClientCdn.fetch("TW", null, folder,
            officialFixture("prod-twcdn-ak.pgr-game.com", "203",
                "{\"A1776\":\"https://media-cdn-zspms.kurogame.net/install/tw/official.apk\"}", "abc"));
        assertEquals("media-cdn-zspms.kurogame.net", twDirect.androidSource.getHost());
        ClientCdn.Result krStore = ClientCdn.fetch("KR", null, folder,
            officialFixture("prod-krcdn-ak.pgr-game.com", "204",
                "{\"A1815\":\"https://play.google.com/store/apps/details?id=com.herogame.gplay.punishing.grayraven.kr\"}", "abc"));
        assertTrue(krStore.androidSource.toString().endsWith("id=com.herogame.gplay.punishing.grayraven.kr"));

    }

    @Test public void aMismatchedIndexDoesNotReplaceAnExistingDownload() throws Exception {
        File folder = temporary.newFolder("checked");
        ClientCdn.Result old = ClientCdn.fetch("EN", null, folder,
            officialFixture("prod-encdn-ak.pgr-game.com", "202", "{}", "abc"));
        byte[] previous = Files.readAllBytes(old.archive.toPath());
        assertThrows(IOException.class, () -> ClientCdn.fetch("EN", null, folder,
            officialFixture("prod-encdn-ak.pgr-game.com", "203", "{}", "xyz")));
        org.junit.Assert.assertArrayEquals(previous, Files.readAllBytes(old.archive.toPath()));
    }
}
