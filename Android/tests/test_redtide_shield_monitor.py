import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SHIELD = ROOT / "Android/redtide/src/shield.cpp"


class RedTideShieldMonitorTests(unittest.TestCase):
    def test_signal_guard_does_not_intercept_other_threads(self):
        source = SHIELD.read_text(encoding="utf-8")
        self.assertIn("0x528010c0u", source)
        self.assertIn("0xf90003e8u", source)
        self.assertIn("if (match) return nullptr;", source)
        self.assertIn("__atomic_store_n(target, 0x52800000u", source)
        self.assertNotIn("0xd65f03c0u", source)
        self.assertIn("patch_anort_signal_initializer();", source)
        self.assertIn("attempt < 5000", source)
        self.assertNotIn("install_inline_hook", source)
        self.assertNotIn("my_syscall", source)
        self.assertNotIn("g_vm_tid", source)
        self.assertNotIn("g_f6_tid", source)


if __name__ == "__main__":
    unittest.main()
