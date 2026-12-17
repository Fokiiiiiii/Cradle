import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import termuxbundle  # noqa: E402
from debbundle import BundleError, Index, parse_packages  # noqa: E402

INDEX = """Package: python
Version: 3.12.8
Depends: libandroid-support, libffi | libffi-static, openssl (>= 3)
Filename: pool/main/p/python/python.deb

Package: libandroid-support
Version: 29
Filename: pool/a.deb

Package: libffi
Version: 3.4
Filename: pool/b.deb

Package: openssl
Version: 3.3
Depends: ca-certificates
Filename: pool/c.deb

Package: ca-certificates
Version: 1
Filename: pool/d.deb
"""


class TermuxBundleTests(unittest.TestCase):
    def test_closure_takes_every_dependency_and_the_first_available_alternative(self):
        chosen = termuxbundle.closure(Index(parse_packages(INDEX, termuxbundle.TERMUX)), ["python"])
        self.assertEqual(sorted(chosen), ["ca-certificates", "libandroid-support", "libffi", "openssl", "python"])
        with self.assertRaises(BundleError):
            termuxbundle.closure(Index(parse_packages(INDEX, termuxbundle.TERMUX)), ["nonexistent"])

    def test_reads_the_image_proot_distro_downloads(self):
        digest = "ab" * 32
        plugin = f"TARBALL_URL['aarch64']=\"https://example.org/ubuntu-noble-aarch64-pd.tar.xz\"\nTARBALL_SHA256['aarch64']=\"{digest}\"\n"
        self.assertEqual(termuxbundle.image_from_plugin(plugin), ("https://example.org/ubuntu-noble-aarch64-pd.tar.xz", digest))
        with self.assertRaises(BundleError):
            termuxbundle.image_from_plugin(plugin.replace("https://", "http://"))

    def test_check_finds_a_damaged_file(self):
        with tempfile.TemporaryDirectory() as directory:
            out = Path(directory)
            (out / "rootfs").mkdir()
            (out / "python.deb").write_bytes(b"deb")
            (out / "rootfs/ubuntu.tar.xz").write_bytes(b"image")
            (out / "Packages").write_text("Package: python\nFilename: ./python.deb\n", encoding="utf-8")
            manifest = {"roots": ["python"],
                        "packages": {"python.deb": {"package": "python", "version": "1", "sha256": hashlib.sha256(b"deb").hexdigest()}},
                        "rootfs": {"file": "rootfs/ubuntu.tar.xz", "sha256": hashlib.sha256(b"image").hexdigest()}}
            (out / "MANIFEST.json").write_text(json.dumps(manifest), encoding="utf-8")
            termuxbundle.check(out)
            (out / "rootfs/ubuntu.tar.xz").write_bytes(b"other")
            with self.assertRaises(BundleError):
                termuxbundle.check(out)


if __name__ == "__main__":
    unittest.main()
