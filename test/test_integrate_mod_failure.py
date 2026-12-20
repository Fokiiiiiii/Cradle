import importlib.util
import tempfile
import unittest
from pathlib import Path


spec = importlib.util.spec_from_file_location("integrate_mod_failure", Path(__file__).parents[1] / "android/integrate_mod_failure.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class ModFailureIntegrationTest(unittest.TestCase):
    def test_failure_hook_and_repeated_application(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / "Android/launcher/app/src/main/java/jp/cradle/link/MainActivity.java"
            path.parent.mkdir(parents=True)
            anchor = '            reportError("MOD_APPLY", detail.length() > 2000 ? detail.substring(detail.length() - 2000) : detail);'
            path.write_text(anchor + "\n")
            module.integrate(root)
            result = path.read_text()
            self.assertIn('SentryModFailure.capture(result.getString("stdout", "") + "\\n" + result.getString("stderr", ""), exitCode, errorCode, restoringResult);', result)
            self.assertLess(result.index("SentryModFailure.capture"), result.index('reportError("MOD_APPLY"'))
            with self.assertRaises(ValueError):
                module.integrate(root)
            self.assertEqual(result, path.read_text())


if __name__ == "__main__":
    unittest.main()
