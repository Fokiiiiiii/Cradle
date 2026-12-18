import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SHIELD = ROOT / "Android/redtide/src/shield.cpp"


class RedTideShieldMonitorTests(unittest.TestCase):
    def test_shield_preserves_initialization_without_stopping_threads(self):
        source = SHIELD.read_text(encoding="utf-8")
        self.assertIn("patch_anort_signal_initializer();", source)
        self.assertIn("patch_anort_apk_signature_probe();", source)
        self.assertIn("FWD(AnoSDKInit)", source)
        self.assertNotIn("nop_thread_entry", source)
        self.assertNotIn("for (;;) sleep(3600)", source)
        self.assertNotIn("hook_pcreate", source)


if __name__ == "__main__":
    unittest.main()
