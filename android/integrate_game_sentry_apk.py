import sys
from pathlib import Path


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError('APK packaging input does not match expected structure')
    return text.replace(old, new, 1)


def integrate(root):
    path = root / 'Android/launcher/app/src/main/java/jp/cradle/link/OfficialApkInstaller.java'
    text = path.read_text(encoding='utf-8')
    if 'GameSentryApk.write(' in text:
        raise ValueError('APK packaging overlay already applied')
    text = replace_once(text,
        '            byte[] shield = localPatch ? LocalSdkApk.shield(context) : null;\n',
        '''            byte[] shield = localPatch ? LocalSdkApk.shield(context) : null;
            byte[] gameSentry = null;
            if (localPatch) {
                try (InputStream asset = context.getAssets().open("local-router/arm64-v8a/libcradle_sentry.so")) {
                    gameSentry = GameSentryApk.readBounded(asset, 16 * 1024 * 1024);
                }
                if (gameSentry.length < 64 || gameSentry.length > 16 * 1024 * 1024 ||
                        gameSentry[0] != 0x7f || gameSentry[1] != 'E' || gameSentry[2] != 'L' || gameSentry[3] != 'F' ||
                        gameSentry[4] != 2 || gameSentry[5] != 1 || (gameSentry[18] & 0xff) != 183 || gameSentry[19] != 0) {
                    throw new IOException("Invalid game Sentry library");
                }
            }
''')
    text = replace_once(text,
        '                                FreeSpace.require(input.length(), context.getCacheDir().getUsableSpace());\n',
        '''                                if (nativeMain) {
                                    long required = GameSentryApk.temporaryBytes(input.length(), gameSentry.length, FreeSpace.MARGIN);
                                    FreeSpace.require(required, context.getCacheDir().getUsableSpace());
                                } else {
                                    FreeSpace.require(input.length(), context.getCacheDir().getUsableSpace());
                                }
''')
    text = replace_once(text,
        '                                LocalSdkApk.sign(input, signed, localKey);\n',
        '''                                if (nativeMain) {
                                    GameSentryApk.write(input.toPath(), signed.toPath(), null, gameSentry, refresh,
                                        (from, to) -> {
                                            try { LocalSdkApk.sign(from.toFile(), to.toFile(), localKey); }
                                            catch (GeneralSecurityException error) { throw new IOException("Cannot sign APK", error); }
                                        },
                                        apk -> {
                                            Part result = inspect(apk.toFile(), installSigner, Build.VERSION.SDK_INT);
                                            if (!part.packageName().equals(result.packageName()) ||
                                                    !part.split().equals(result.split()) || part.version() != result.version()) {
                                                throw new IOException("APK identity changed during local signing");
                                            }
                                        });
                                } else {
                                    LocalSdkApk.sign(input, signed, localKey);
                                }
''')
    path.write_text(text, encoding='utf-8')


if __name__ == '__main__':
    integrate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
