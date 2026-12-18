import importlib.util
import os
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch


spec = importlib.util.spec_from_file_location("generate_native_sentry_config", Path(__file__).parents[1] / "android/generate_native_sentry_config.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class NativeSentryConfigTests(unittest.TestCase):
    def test_config_uses_build_and_overlay_revisions(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "Android/redtide/src").mkdir(parents=True)
            with patch.dict(os.environ, {"SENTRY_DSN_REDTIDE": "https://public@example.invalid/2", "SENTRY_DSN_ANDROID": "https://different@example.invalid/1", "OVERLAY_REF": "overlay"}), \
                 patch.object(module.subprocess, "check_output", side_effect=["a" * 40, "b" * 40]):
                module.generate(root)
            content = (root / "Android/redtide/src/redtide_sentry_config.h").read_text()
            self.assertIn('"https://public@example.invalid/2"', content)
            self.assertIn("redtide@" + "a" * 40 + "+" + "b" * 40, content)
            with patch.dict(os.environ, {"SENTRY_DSN_REDTIDE": "https://public@example.invalid/2"}), \
                 patch.object(module.subprocess, "check_output", side_effect=["a" * 40, "b" * 40]):
                with self.assertRaises(ValueError):
                    module.generate(root)

    def test_invalid_dsn_fails_without_writing(self):
        for dsn in ("", "http://public@example.invalid/2", "https://secret:password@example.invalid/2", "https://public@example.invalid/2?token=1", "https://public@example.invalid/2\nextra"):
            with self.subTest(dsn=dsn), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                (root / "Android/redtide/src").mkdir(parents=True)
                with patch.dict(os.environ, {"SENTRY_DSN_REDTIDE": dsn}):
                    with self.assertRaises(ValueError):
                        module.generate(root)
                self.assertFalse((root / "Android/redtide/src/redtide_sentry_config.h").exists())

    def test_launcher_dsn_is_not_used_for_redtide(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "Android/redtide/src").mkdir(parents=True)
            with patch.dict(os.environ, {"SENTRY_DSN_ANDROID": "https://public@example.invalid/1"}, clear=True):
                with self.assertRaises(ValueError):
                    module.generate(root)
            self.assertFalse((root / "Android/redtide/src/redtide_sentry_config.h").exists())


if __name__ == "__main__":
    unittest.main()
