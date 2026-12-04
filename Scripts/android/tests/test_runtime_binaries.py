import hashlib
import unittest
from pathlib import Path


ANDROID = Path(__file__).parents[1]
RUNTIME = ANDROID / "runtime"
MANIFEST = RUNTIME / "binaries.sha256"
EXPECTED = {
    "moddetect-aarch64",
    "rish/rish_shizuku.dex",
    "wheels/unitypy-1.25.2-cp312-cp312-linux_aarch64.whl",
}
REBUILD = ("Prebuilt runtime binary changed. Rebuild it from source (moddetect/ for moddetect-aarch64) "
           "and update Scripts/android/runtime/binaries.sha256 deliberately, only when the change is intended.")


def manifest_entries():
    entries = {}
    for line in MANIFEST.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        digest, path = line.split("  ", 1)
        entries[path] = digest
    return entries


class RuntimeBinaryTests(unittest.TestCase):
    def test_manifest_lists_exactly_the_pinned_binaries(self):
        self.assertEqual(EXPECTED, set(manifest_entries()), REBUILD)

    def test_binaries_match_their_pinned_sha256(self):
        for path, digest in manifest_entries().items():
            with self.subTest(path=path):
                actual = hashlib.sha256((RUNTIME / path).read_bytes()).hexdigest()
                self.assertEqual(digest, actual, f"{path}: {REBUILD}")


if __name__ == "__main__":
    unittest.main()
