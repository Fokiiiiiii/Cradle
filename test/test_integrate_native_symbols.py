import importlib.util
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("integrate_native_symbols", Path(__file__).parents[1] / "android/integrate_native_symbols.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class IntegrateNativeSymbolsTests(unittest.TestCase):
    def files(self, root):
        cmake = root / "Android/redtide/CMakeLists.txt"
        gradle = root / "Android/launcher/app/build.gradle.kts"
        cmake.parent.mkdir(parents=True)
        gradle.parent.mkdir(parents=True)
        lines = []
        for target, exports in (("red_tide", "exports.map"), ("red_tide_shield", "shield_exports.map")):
            lines.extend([module.COMPILE.format(target=target), module.LINK.format(target=target, exports=exports)])
        cmake.write_text("\n".join(lines), encoding="utf-8")
        gradle.write_text(module.GRADLE, encoding="utf-8")
        return cmake, gradle

    def test_integration_changes_only_expected_targets(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            cmake, gradle = self.files(root)
            module.integrate(root)
            content = cmake.read_text()
            self.assertEqual(content.count("-O2 -g"), 2)
            self.assertNotIn("--strip-all", content)
            self.assertIn('symbols.resolve("libred_tide.so").copyTo', gradle.read_text())
            self.assertIn('symbols.resolve("libred_tide_shield.so").copyTo', gradle.read_text())
            with self.assertRaises(ValueError):
                module.integrate(root)

    def test_rejects_drift_without_changing_either_file(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            cmake, gradle = self.files(root)
            gradle.write_text("changed", encoding="utf-8")
            original = cmake.read_bytes()
            with self.assertRaises(ValueError):
                module.integrate(root)
            self.assertEqual(original, cmake.read_bytes())
            self.assertEqual("changed", gradle.read_text())


if __name__ == "__main__":
    unittest.main()
