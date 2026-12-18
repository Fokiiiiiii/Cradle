package jp.cradle.link;

import java.nio.file.*;
import java.util.*;
import java.util.zip.*;
import java.io.*;

public final class GameSentryApkTest {
    private static final GameSentryApk.Signer SIGN = (in, out) -> Files.copy(in, out, StandardCopyOption.REPLACE_EXISTING);
    private static final GameSentryApk.Verifier VERIFY = apk -> { try (ZipFile ignored = new ZipFile(apk.toFile())) { } };
    private static byte[] read(ZipFile zip, String name) throws Exception { try (InputStream in = zip.getInputStream(zip.getEntry(name))) { return in.readAllBytes(); } }
    public static void main(String[] args) throws Exception {
        if (GameSentryApk.temporaryBytes(100, 10, 64) != 220) throw new AssertionError();
        for (long[] sizes : new long[][] {{Long.MAX_VALUE, 1, 0}, {1, Long.MAX_VALUE, 0}, {1, 1, Long.MAX_VALUE}, {-1, 1, 0}}) {
            try { GameSentryApk.temporaryBytes(sizes[0], sizes[1], sizes[2]); throw new AssertionError(); } catch (IOException expected) { }
        }
        for (int size : new int[] {0, 8191, 8192, 16384}) {
            byte[] data = new byte[size];
            Arrays.fill(data, (byte) 7);
            if (!Arrays.equals(data, GameSentryApk.readBounded(new ByteArrayInputStream(data), size))) throw new AssertionError();
            if (size > 0) {
                try { GameSentryApk.readBounded(new ByteArrayInputStream(data), size - 1); throw new AssertionError(); } catch (IOException expected) { }
            }
        }
        Path dir = Files.createTempDirectory("game-sentry-test");
        Path source = dir.resolve("source.apk"), out = dir.resolve("out.apk"), updated = dir.resolve("updated.apk");
        try {
            try (ZipOutputStream zip = new ZipOutputStream(Files.newOutputStream(source))) {
                for (String name : List.of("classes.dex", "classes2.dex", "assets/data")) { zip.putNextEntry(new ZipEntry(name)); zip.write(name.getBytes()); zip.closeEntry(); }
            }
            GameSentryApk.write(source, out, new byte[]{1}, null, false, SIGN, VERIFY);
            try (ZipFile zip = new ZipFile(out.toFile())) {
                if (!Arrays.equals(read(zip, "classes2.dex"), "classes2.dex".getBytes()) || !Arrays.equals(read(zip, "assets/cradle-sentry/config.properties"), new byte[]{1})) throw new AssertionError();
                if (zip.getEntry("classes3.dex") != null) throw new AssertionError();
            }
            try { GameSentryApk.write(out, updated, new byte[]{2}, null, false, SIGN, VERIFY); throw new AssertionError(); } catch (IOException expected) { }
            GameSentryApk.write(out, updated, new byte[]{2}, null, true, SIGN, VERIFY);
            try (ZipFile zip = new ZipFile(updated.toFile())) { if (!Arrays.equals(read(zip, "assets/cradle-sentry/config.properties"), new byte[]{2})) throw new AssertionError(); }
            GameSentryApk.write(source, updated, null, new byte[]{3}, false, SIGN, VERIFY);
            try (ZipFile zip = new ZipFile(updated.toFile())) { if (zip.getEntry("lib/arm64-v8a/libcradle_sentry.so").getMethod() != ZipEntry.STORED || !Arrays.equals(read(zip, "classes.dex"), "classes.dex".getBytes())) throw new AssertionError(); }
            try { GameSentryApk.write(source, source, new byte[]{1}, null, false, SIGN, VERIFY); throw new AssertionError(); } catch (IOException expected) { }
            byte[] before = Files.readAllBytes(out);
            try { GameSentryApk.write(source, out, new byte[]{1}, null, false, SIGN, apk -> { throw new IOException(); }); throw new AssertionError(); } catch (IOException expected) { }
            if (!Arrays.equals(before, Files.readAllBytes(out))) throw new AssertionError();
            try { GameSentryApk.write(source, out, new byte[]{1}, null, false, null, VERIFY); throw new AssertionError(); } catch (IOException expected) { }
        } finally { try (var paths = Files.walk(dir)) { paths.sorted(Comparator.reverseOrder()).forEach(p -> { try { Files.delete(p); } catch (IOException e) { throw new RuntimeException(e); } }); } }
    }
}
