package jp.cradle.link;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.zip.*;

public final class GameSentryApk {
    private static final String MARKER = "assets/cradle-sentry/overlay.marker";
    private static final String CONFIG = "assets/cradle-sentry/config.properties";
    private static final String LIB = "lib/arm64-v8a/";
    private GameSentryApk() { }

    public interface Signer { void sign(Path input, Path output) throws IOException; }
    public interface Verifier { void verify(Path apk) throws IOException; }

    static long temporaryBytes(long inputSize, long librarySize, long margin) throws IOException {
        if (inputSize < 0 || librarySize < 0 || margin < 0) throw new IOException("Invalid size");
        try {
            long result = Math.addExact(Math.multiplyExact(inputSize, 2L), Math.multiplyExact(librarySize, 2L));
            if (result > Long.MAX_VALUE - margin) throw new ArithmeticException();
            return result;
        } catch (ArithmeticException overflow) {
            throw new IOException("APK temporary size overflow", overflow);
        }
    }

    static byte[] readBounded(InputStream input, int maximum) throws IOException {
        if (maximum < 0) throw new IOException("Invalid size limit");
        ByteArrayOutputStream output = new ByteArrayOutputStream();
        byte[] buffer = new byte[8192];
        for (int count; (count = input.read(buffer)) != -1;) {
            if (count > maximum - output.size()) throw new IOException("Input too large");
            output.write(buffer, 0, count);
        }
        return output.toByteArray();
    }

    public static void write(Path source, Path target, byte[] config, byte[] nativeLibrary, boolean trustedMarker, Signer signer, Verifier verifier) throws IOException {
        if (source.toAbsolutePath().normalize().equals(target.toAbsolutePath().normalize()) || Files.exists(target) && Files.isSameFile(source, target)) throw new IOException("Input and output must differ");
        if (signer == null || verifier == null) throw new IOException("Signer and verifier required");
        boolean base = config != null;
        if (base == (nativeLibrary != null) || base && config.length == 0 || !base && nativeLibrary.length == 0) throw new IOException("Invalid payload");
        Map<String, byte[]> additions = new TreeMap<>();
        additions.put(base ? CONFIG : LIB + "libcradle_sentry.so", base ? config : nativeLibrary);
        Path parent = target.toAbsolutePath().getParent();
        Path temp = Files.createTempFile(parent, ".sentry-", ".apk");
        Path signed = Files.createTempFile(parent, ".sentry-signed-", ".apk");
        try {
            try (ZipFile zip = new ZipFile(source.toFile())) {
                Set<String> names = new HashSet<>();
                var entries = zip.entries();
                while (entries.hasMoreElements()) if (!names.add(entries.nextElement().getName())) throw new IOException("Duplicate APK entry");
                Set<String> old = new HashSet<>();
                if (names.contains(MARKER)) {
                    if (!trustedMarker) throw new IOException("Untrusted overlay marker");
                    try (InputStream in = zip.getInputStream(zip.getEntry(MARKER))) {
                        byte[] marker = readBounded(in, 8192);
                        String[] lines = new String(marker, StandardCharsets.UTF_8).split("\\n", -1);
                        if (lines.length < 3 || !"cradle-sentry-v1".equals(lines[0]) || !lines[lines.length - 1].isEmpty()) throw new IOException("Invalid marker");
                        for (int i = 1; i < lines.length - 1; i++) {
                            String name = lines[i];
                            if (!(CONFIG.equals(name) || (LIB + "libcradle_sentry.so").equals(name)) || !old.add(name) || !names.contains(name)) throw new IOException("Invalid marker");
                        }
                    }
                }
                for (String name : old) if (!additions.containsKey(name)) throw new IOException("Wrong APK role");
                for (String name : additions.keySet()) if (names.contains(name) && !old.contains(name)) throw new IOException("APK entry collision");
                StringBuilder marker = new StringBuilder("cradle-sentry-v1\n");
                for (String name : additions.keySet()) marker.append(name).append('\n');
                try (ZipOutputStream out = new ZipOutputStream(Files.newOutputStream(temp))) {
                    entries = zip.entries();
                    byte[] buffer = new byte[65536];
                    while (entries.hasMoreElements()) {
                        ZipEntry entry = entries.nextElement();
                        if (MARKER.equals(entry.getName()) || old.contains(entry.getName())) continue;
                        ZipEntry copy = new ZipEntry(entry.getName());
                        if (entry.getMethod() == ZipEntry.STORED) { copy.setMethod(ZipEntry.STORED); copy.setSize(entry.getSize()); copy.setCompressedSize(entry.getSize()); copy.setCrc(entry.getCrc()); }
                        out.putNextEntry(copy);
                        try (InputStream in = zip.getInputStream(entry)) { for (int n; (n = in.read(buffer)) != -1;) out.write(buffer, 0, n); }
                        out.closeEntry();
                    }
                    additions.put(MARKER, marker.toString().getBytes(StandardCharsets.UTF_8));
                    for (var item : additions.entrySet()) {
                        ZipEntry entry = new ZipEntry(item.getKey());
                        if (item.getKey().startsWith(LIB)) { CRC32 crc = new CRC32(); crc.update(item.getValue()); entry.setMethod(ZipEntry.STORED); entry.setSize(item.getValue().length); entry.setCompressedSize(item.getValue().length); entry.setCrc(crc.getValue()); }
                        out.putNextEntry(entry); out.write(item.getValue()); out.closeEntry();
                    }
                }
            }
            try (ZipFile check = new ZipFile(temp.toFile())) { if (check.getEntry(MARKER) == null) throw new IOException("Incomplete output"); }
            signer.sign(temp, signed);
            verifier.verify(signed);
            Files.move(signed, target, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        } finally { Files.deleteIfExists(temp); Files.deleteIfExists(signed); }
    }
}
