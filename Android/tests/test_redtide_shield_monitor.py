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
        self.assertIn("hook_pcreate", source)
        self.assertIn("find_anort_sleep", source)
        self.assertIn("is_f6_scheduler", source)
        self.assertIn("if (f6 && mode == 1)", source)
        self.assertNotIn("NOP thread", source)


if __name__ == "__main__":
    unittest.main()
