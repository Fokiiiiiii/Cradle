import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SHIELD = ROOT / "Android/redtide/src/shield.cpp"


class RedTideShieldMonitorTests(unittest.TestCase):
    def test_only_the_dynamic_poll_worker_signature_is_suppressed(self):
        source = SHIELD.read_text(encoding="utf-8")
        matcher = source.split("static bool is_anort_status_monitor_vfn", 1)[1].split(
            "static int hook_pcreate", 1
        )[0]
        hook = source.split("static int hook_pcreate", 1)[1].split("static int phdr_cb", 1)[0]

        self.assertIn('strstr(image.dli_fname, "libanort.so")', matcher)
        self.assertIn("reinterpret_cast<uintptr_t>(image.dli_fbase) != base", matcher)
        self.assertIn("branch_words", matcher)
        self.assertIn("polling_worker_prologue", matcher)
        self.assertIn("if (is_anort_status_monitor_vfn(vfn))", hook)
        self.assertEqual(1, hook.count("suppressed_poll_worker"))
        self.assertIn("static void* suppressed_poll_worker(void*) {\n    return nullptr;\n}", source)
        self.assertIn("return g_orig_pcreate(t, a, fn, arg);", hook)
        self.assertNotIn("my_syscall", source)
        self.assertIn("patch_anort_signal_initializer();", source)
        self.assertIn("mmap_setup", source)
        self.assertIn("attempt < 5000", source)
        self.assertNotIn("g_vm_tid", source)
        self.assertNotIn("g_f6_tid", source)


if __name__ == "__main__":
    unittest.main()
