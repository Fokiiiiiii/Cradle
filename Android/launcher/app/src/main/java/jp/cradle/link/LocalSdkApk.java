package jp.cradle.link;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import com.android.apksig.ApkSigner;
import com.android.apksig.apk.ApkFormatException;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.io.InterruptedIOException;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.GeneralSecurityException;
import java.security.KeyPairGenerator;
import java.security.KeyStore;
import java.security.cert.X509Certificate;
import java.util.List;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;
import java.util.zip.ZipOutputStream;
import javax.security.auth.x500.X500Principal;
import org.json.JSONException;
import org.json.JSONObject;

final class LocalSdkApk {
    static final String SDK_CONFIG = "assets/kr_sdk_config.json";
    private static final String KEY_ALIAS = "cradle-local-game-apk";
    private static final String LOCAL_ORIGIN = "http://127.0.0.1:8080";

    private LocalSdkApk() { }

    static synchronized KeyStore.PrivateKeyEntry key() throws IOException, GeneralSecurityException {
        KeyStore store = KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        if (!store.containsAlias(KEY_ALIAS)) {
            KeyPairGenerator generator = KeyPairGenerator.getInstance(KeyProperties.KEY_ALGORITHM_RSA, "AndroidKeyStore");
            generator.initialize(new KeyGenParameterSpec.Builder(KEY_ALIAS,
                    KeyProperties.PURPOSE_SIGN | KeyProperties.PURPOSE_VERIFY)
                .setKeySize(2048)
                .setCertificateSubject(new X500Principal("CN=Cradle local game"))
                .setDigests(KeyProperties.DIGEST_SHA256, KeyProperties.DIGEST_SHA512)
                .setSignaturePaddings(KeyProperties.SIGNATURE_PADDING_RSA_PKCS1, KeyProperties.SIGNATURE_PADDING_RSA_PSS)
                .build());
            generator.generateKeyPair();
        }
        var entry = store.getEntry(KEY_ALIAS, null);
        if (!(entry instanceof KeyStore.PrivateKeyEntry)) throw new GeneralSecurityException("Local APK signing key is unavailable");
        return (KeyStore.PrivateKeyEntry) entry;
    }

    static void patchBase(File source, File target) throws IOException {
        try (ZipFile zip = new ZipFile(source)) {
            byte[] config = revisedConfig(zip);
            rewriteBase(zip, target, config);
        }
    }

    private static byte[] revisedConfig(ZipFile archive) throws IOException {
        ZipEntry entry = archive.getEntry(SDK_CONFIG);
        if (entry == null || entry.getSize() <= 0 || entry.getSize() > 256 * 1024) {
            throw new IOException("SDK configuration is missing or invalid");
        }
        try (InputStream raw = archive.getInputStream(entry);
             java.io.DataInputStream input = new java.io.DataInputStream(raw)) {
            byte[] bytes = new byte[(int) entry.getSize()];
            input.readFully(bytes);
            JSONObject config = new JSONObject(new String(bytes, StandardCharsets.UTF_8));
            for (String hostKey : List.of("KR_HOST", "KR_HOST_STANDBY")) {
                if (!config.has(hostKey) && hostKey.equals("KR_HOST_STANDBY")) continue;
                URI original = URI.create(config.getString(hostKey));
                if (!("http".equalsIgnoreCase(original.getScheme()) || "https".equalsIgnoreCase(original.getScheme()))
                    || original.getHost() == null || original.getRawUserInfo() != null) {
                    throw new IOException("Invalid original SDK URL");
                }
                config.put(hostKey, LOCAL_ORIGIN + original.getRawPath());
            }
            return config.toString().getBytes(StandardCharsets.UTF_8);
        } catch (JSONException | IllegalArgumentException invalid) {
            throw new IOException("Invalid SDK configuration", invalid);
        }
    }

    static void rewriteBase(ZipFile source, File target, byte[] config) throws IOException {
        if (source.getEntry(SDK_CONFIG) == null) throw new IOException("Base APK has no SDK configuration");
        byte[] buffer = new byte[64 * 1024];
        try (ZipOutputStream output = new ZipOutputStream(Files.newOutputStream(target.toPath()))) {
            var entries = source.entries();
            while (entries.hasMoreElements()) {
                ZipEntry original = entries.nextElement();
                String name = original.getName();
                ZipEntry entry = new ZipEntry(name);
                if (SDK_CONFIG.equals(name)) {
                    output.putNextEntry(entry);
                    output.write(config);
                } else {
                    if (original.getMethod() == ZipEntry.STORED || name.startsWith("res/raw/") ||
                        (name.startsWith("res/raw-") && name.indexOf('/', 8) >= 0)) {
                        entry.setMethod(ZipEntry.STORED);
                        entry.setSize(original.getSize());
                        entry.setCompressedSize(original.getSize());
                        entry.setCrc(original.getCrc());
                    }
                    output.putNextEntry(entry);
                    if (!original.isDirectory()) {
                        try (InputStream input = source.getInputStream(original)) {
                            for (int count; (count = input.read(buffer)) != -1; ) {
                                if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException();
                                output.write(buffer, 0, count);
                            }
                        }
                    }
                }
                output.closeEntry();
            }
        }
    }

    static X509Certificate certificate(KeyStore.PrivateKeyEntry key) {
        return (X509Certificate) key.getCertificate();
    }

    static void sign(File source, File target, KeyStore.PrivateKeyEntry key) throws IOException, GeneralSecurityException {
        var config = new ApkSigner.SignerConfig.Builder("Cradle", key.getPrivateKey(), List.of(certificate(key))).build();
        try {
            new ApkSigner.Builder(List.of(config))
                .setInputApk(source).setOutputApk(target)
                .setMinSdkVersion(29)
                .setV1SigningEnabled(false).setV2SigningEnabled(true)
                .setV3SigningEnabled(true).setV4SigningEnabled(false)
                .setAlignmentPreserved(false).setLibraryPageAlignmentBytes(16384)
                .build().sign();
        } catch (ApkFormatException error) {
            throw new IOException("Cannot sign APK", error);
        }
    }
}
