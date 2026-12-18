import importlib.util
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('integration', ROOT / 'android/integrate_game_sentry_apk.py')
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


class IntegrationTest(unittest.TestCase):
    def test_exact_anchor_and_repeated_application(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            target = root / 'Android/launcher/app/src/main/java/jp/cradle/link/OfficialApkInstaller.java'
            target.parent.mkdir(parents=True)
            target.write_text('            byte[] shield = localPatch ? LocalSdkApk.shield(context) : null;\n'
                              '                                FreeSpace.require(input.length(), context.getCacheDir().getUsableSpace());\n'
                              '                                LocalSdkApk.sign(input, signed, localKey);\n', encoding='utf-8')
            mod.integrate(root)
            result = target.read_text(encoding='utf-8')
            self.assertEqual(1, result.count('GameSentryApk.write('))
            self.assertIn('local-router/arm64-v8a/libcradle_sentry.so', result)
            self.assertIn('GameSentryApk.readBounded(asset, 16 * 1024 * 1024)', result)
            self.assertNotIn('readNBytes', result)
            self.assertIn('GameSentryApk.temporaryBytes(input.length(), gameSentry.length, FreeSpace.MARGIN)', result)
            with self.assertRaises(ValueError):
                mod.integrate(root)
            self.assertEqual(result, target.read_text(encoding='utf-8'))


if __name__ == '__main__':
    unittest.main()
