import importlib.util
import os
from pathlib import Path
import shutil
import tempfile
import unittest

ROOT = Path(__file__).parents[1]


def load(name):
    spec = importlib.util.spec_from_file_location(name, ROOT / 'android' / (name + '.py'))
    result = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(result)
    return result


class DeliveryTest(unittest.TestCase):
    def test_symbols_then_delivery(self):
        with tempfile.TemporaryDirectory() as tmp:
            target = Path(tmp)
            source = Path(os.environ.get('CRADLE_SOURCE', '../Cradle'))
            if not (source / 'Android/redtide/CMakeLists.txt').exists():
                self.skipTest('CRADLE_SOURCE is unavailable')
            for path in ('Android/redtide/CMakeLists.txt', 'Android/redtide/src/entry.cpp', 'Android/launcher/app/build.gradle.kts'):
                (target / path).parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(source / path, target / path)
            load('integrate_native_symbols').integrate(target)
            load('integrate_native_start').integrate(target)
            load('integrate_native_delivery').integrate(target)
            gradle = (target / 'Android/launcher/app/build.gradle.kts').read_text()
            cmake = (target / 'Android/redtide/CMakeLists.txt').read_text()
            for text in ('dependsOn(extractRedTideNative)', 'sentry-native-ndk:0.17.7@aar', 'libcradle_sentry.so', 'SENTRY_NATIVE_INCLUDE', 'native_symbols.py'):
                self.assertIn(text, gradle)
            self.assertIn('target_include_directories(red_tide PRIVATE "${SENTRY_NATIVE_INCLUDE}")', cmake)
            old = gradle
            with self.assertRaises(ValueError):
                load('integrate_native_delivery').integrate(target)
            self.assertEqual(old, (target / 'Android/launcher/app/build.gradle.kts').read_text())


if __name__ == '__main__':
    unittest.main()
