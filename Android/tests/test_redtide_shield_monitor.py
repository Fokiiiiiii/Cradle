import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SHIELD = ROOT / "Android/redtide/src/shield.cpp"


class RedTideShieldMonitorTests(unittest.TestCase):
    def test_recovery_preserves_required_shield_bootstrap(self):
        source = SHIELD.read_text(encoding="utf-8")
        bootstrap = source.split('extern "C" jint JNI_OnLoad', 1)[1].split('#define FWD', 1)[0]
        self.assertIn("patch_anort_fault_initializer();", bootstrap)
        self.assertIn("install_inline_hook", bootstrap)
        self.assertIn("watch_thread", bootstrap)
        self.assertIn("wrapped_thread_entry", source)
        self.assertIn("g_vm_tid", source)
        self.assertIn("g_f6_tid", source)
        self.assertIn("g_raw_sys(nr, a1, a2, a3, a4, a5, a6)", source)


if __name__ == "__main__":
    unittest.main()
