import hashlib
import os
from pathlib import Path
import shutil
import stat
import subprocess
import tempfile
import unittest


ASSET = Path(__file__).resolve().parents[1] / "launcher/app/src/main/assets/apk-resource-swap.sh"
PACKAGE = "com.herogame.gplay.punishing.grayraven.jp"


@unittest.skipUnless(os.name == "posix" and shutil.which("bash"), "Requires a POSIX shell")
class ApkResourceSwapTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.source = self.root / "files/document/matrix"
        self.source.mkdir(parents=True)
        self.hold = self.root / "held" / PACKAGE
        self.stops = self.root / "stops"

        source = ASSET.read_text(encoding="utf-8")
        source = source.replace("root=/sdcard/Android/data/$package/files", 'root="$fixture/files"')
        source = source.replace("parent=/sdcard/Download/InfiniteLoop/.apk-resource-swap", 'parent="$fixture/held"')
        source = source.replace("lock=/data/local/tmp/.cradle-apk-resource-$package.lock", 'lock="$fixture/lock"')
        source = source.replace("-user shell ", '-user "$(id -un)" ')
        self.script = self.root / "swap.sh"
        self.script.write_text(
            'am() { touch "$fixture/stops"; }\npidof() { return 1; }\n' + source, encoding="utf-8"
        )
        self.index = self.source / "index"
        self.index.write_bytes(b"live index")
        self.bundle = self.source / "bundle"
        self.bundle.write_bytes(b"existing asset")
        self.bundle.chmod(0o660)
        self.live = hashlib.sha1(self.index.read_bytes()).hexdigest()

    def swap(self, operation, expected):
        return subprocess.run(
            ["bash", str(self.script), PACKAGE, operation, expected],
            env={**os.environ, "fixture": str(self.root)},
            capture_output=True,
            text=True,
            check=False,
        )

    def test_rejects_mismatched_index_before_stopping_game_or_moving_data(self):
        result = self.swap("hold", "0" * 40)
        self.assertEqual(result.returncode, 6)
        self.assertIn("CRADLE_APK_RESOURCES_INDEX_MISMATCH", result.stdout)
        self.assertEqual(self.bundle.read_bytes(), b"existing asset")
        self.assertFalse(self.stops.exists())
        self.assertFalse(self.hold.exists())

    def test_rejects_populated_matrix_without_index(self):
        self.index.unlink()
        result = self.swap("hold", self.live)
        self.assertEqual(result.returncode, 6)
        self.assertTrue(self.bundle.exists())
        self.assertFalse(self.stops.exists())

    def test_matching_index_restores_asset_and_allows_game_access(self):
        self.assertEqual(self.swap("hold", self.live).returncode, 0)
        self.assertFalse(self.bundle.exists())
        self.assertEqual(self.swap("restore", self.live).returncode, 0)
        self.assertFalse(self.hold.exists())
        self.assertEqual(self.bundle.read_bytes(), b"existing asset")
        self.assertEqual(self.bundle.stat().st_mode & (stat.S_IROTH | stat.S_IWOTH), 0o006)

    def test_refuses_to_restore_into_apk_with_different_live_index(self):
        self.assertEqual(self.swap("hold", self.live).returncode, 0)
        result = self.swap("restore", "0" * 40)
        self.assertEqual(result.returncode, 6)
        self.assertTrue((self.hold / "document/matrix/bundle").is_file())
        self.assertFalse(self.bundle.exists())


if __name__ == "__main__":
    unittest.main()
