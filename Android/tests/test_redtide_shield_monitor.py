import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SHIELD = ROOT / "Android/redtide/src/shield.cpp"


class RedTideShieldMonitorTests(unittest.TestCase):
    def test_signal_guard_does_not_intercept_other_threads(self):
        source = SHIELD.read_text(encoding="utf-8")
        jni = source.split("extern \"C\" jint JNI_OnLoad", 1)[1].split("#define FWD", 1)[0]
        self.assertNotIn("patch_anort_signal_initializer();", jni)
        self.assertNotIn("watch_anort_load", jni)
        self.assertNotIn("pthread_create", jni)
        self.assertNotIn("install_inline_hook", source)
        self.assertNotIn("my_syscall", source)
        self.assertNotIn("install_inline_hook", source)
        self.assertNotIn("my_syscall", source)
        self.assertNotIn("g_vm_tid", source)
        self.assertNotIn("g_f6_tid", source)


if __name__ == "__main__":
    unittest.main()
