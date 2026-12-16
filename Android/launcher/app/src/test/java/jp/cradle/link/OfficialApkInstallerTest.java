package jp.cradle.link;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertThrows;

import java.io.File;
import java.io.IOException;
import java.util.List;
import java.util.Set;
import org.junit.Test;

public final class OfficialApkInstallerTest {
    private static final String JP = "com.herogame.gplay.punishing.grayraven.jp";

    private static OfficialApkInstaller.Part part(String split, long version, Set<String> provides,
                                                   Set<String> requires, Set<String> parents) {
        return new OfficialApkInstaller.Part(new File("fixture.apk"), JP, split, version, false,
            provides, requires, parents);
    }

    @Test
    public void acceptsEverySupportedRegionAndRejectsUnrelatedPackage() throws IOException {
        String[] packages = {
            "com.herogame.gplay.punishing.grayraven.jp",
            "com.kurogame.punishing.grayraven.en",
            "com.kurogame.haru.kuro",
            "com.kurogame.punishing.grayraven.kr",
            "com.kurogame.punishing.grayraven.tw"
        };
        for (String name : packages) {
            var base = new OfficialApkInstaller.Part(new File("fixture.apk"), name, "", 1, false,
                Set.of(), Set.of(), Set.of());
            assertEquals(base, OfficialApkInstaller.verifySet(List.of(base), name));
        }
        String unrelated = "com.example.unrelated";
        var bad = new OfficialApkInstaller.Part(new File("fixture.apk"), unrelated, "", 1, false,
            Set.of(), Set.of(), Set.of());
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(bad), unrelated));
    }

    @Test
    public void acceptsCompleteSignedPackageComposition() throws IOException {
        var base = part("", 7, Set.of(), Set.of("base__abi"), Set.of());
        var abi = part("config.arm64_v8a", 7, Set.of("base__abi"), Set.of(), Set.of());
        assertEquals(base, OfficialApkInstaller.verifySet(List.of(abi, base), JP));
    }

    @Test
    public void rejectsIncompleteAndInconsistentPackageBeforeUninstall() {
        var base = part("", 7, Set.of(), Set.of("base__abi"), Set.of());
        var abi = part("config.arm64_v8a", 7, Set.of("base__abi"), Set.of(), Set.of());
        var olderAbi = part("config.arm64_v8a", 6, Set.of("base__abi"), Set.of(), Set.of());
        var orphan = part("feature.config", 7, Set.of(), Set.of(), Set.of("missing"));
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(base), JP));
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(base, abi, abi), JP));
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(base, olderAbi), JP));
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(base, abi, orphan), JP));
        assertThrows(IOException.class, () -> OfficialApkInstaller.verifySet(List.of(base, abi), "other.package"));
    }
}
