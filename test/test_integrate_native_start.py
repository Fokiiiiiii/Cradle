import importlib.util
import tempfile
import unittest
from pathlib import Path


spec = importlib.util.spec_from_file_location("integrate_native_start", Path(__file__).parents[1] / "android/integrate_native_start.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class NativeStartIntegrationTests(unittest.TestCase):
    def files(self, root):
        cmake = root / "Android/redtide/CMakeLists.txt"
        entry = root / "Android/redtide/src/entry.cpp"
        entry.parent.mkdir(parents=True)
        cmake.write_text("add_library(red_tide SHARED\n        src/entry.cpp\n    )\n")
        entry.write_text('#include "routing.hpp"\nint f() {\n    return orig_on_load(vm, reserved);\n}\n')
        return cmake, entry

    def test_integrates_after_original_load_and_does_not_touch_failure_result(self):
        with tempfile.TemporaryDirectory() as directory:
            cmake, entry = self.files(Path(directory))
            module.integrate(Path(directory))
            self.assertIn("src/redtide_sentry_jni.cpp", cmake.read_text())
            self.assertIn("src/redtide_sentry_http.cpp", cmake.read_text())
            self.assertIn("${SENTRY_NATIVE_INCLUDE}", cmake.read_text())
            text = entry.read_text()
            self.assertLess(text.index("orig_on_load"), text.index("redtide_sentry_initialize(vm)"))
            self.assertIn("if (result != JNI_ERR)", text)
            self.assertIn("return result;", text)
            with self.assertRaises(ValueError):
                module.integrate(Path(directory))

    def test_drift_does_not_write_files(self):
        with tempfile.TemporaryDirectory() as directory:
            cmake, entry = self.files(Path(directory))
            entry.write_text("unexpected")
            before = cmake.read_bytes()
            with self.assertRaises(ValueError):
                module.integrate(Path(directory))
            self.assertEqual(cmake.read_bytes(), before)
            self.assertEqual(entry.read_text(), "unexpected")


if __name__ == "__main__":
    unittest.main()
