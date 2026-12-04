import hashlib
import os
import shutil
import stat
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path


SCRIPT = Path(__file__).parents[1] / "launcher/app/src/main/assets/update-runtime.sh"
REPO = "owner/repo"
TAG = "android-v0.3.0"
ARCHIVE = "Infinite-Loop-Android.zip"

# A stand-in curl: serves files from $FAKE_RELEASE by the URL's last segment and logs every URL it is asked for.
FAKE_CURL = """#!/usr/bin/env bash
out=
url=
while [[ $# -gt 0 ]]; do
    case $1 in
        -o) out=$2; shift 2 ;;
        --proto|--proto-redir|--max-redirs|--retry) shift 2 ;;
        -*) shift ;;
        *) url=$1; shift ;;
    esac
done
printf '%s\\n' "$url" >> "$FAKE_LOG"
src="$FAKE_RELEASE/${url##*/}"
[[ -f $src ]] || exit 22
cp "$src" "$out"
"""


class UpdateRuntimeScriptTests(unittest.TestCase):
    def setUp(self):
        for tool in ("bash", "unzip", "sha256sum", "awk"):
            if shutil.which(tool) is None:
                self.skipTest(f"{tool} is unavailable")
        self.root = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.root, ignore_errors=True)
        self.release = self.root / "release"
        self.bin = self.root / "bin"
        self.home = self.root / "home"
        self.marker = self.root / "setup-ran"
        for folder in (self.release, self.bin, self.home):
            folder.mkdir()
        curl = self.bin / "curl"
        curl.write_text(FAKE_CURL, encoding="utf-8")
        curl.chmod(curl.stat().st_mode | stat.S_IEXEC)

    def publish(self, sums_hash=None, with_sums=True, files=("setup.sh", "server-arm64.tar.gz"), newline="\n",
                extra=None, tamper=None, manifest=True):
        archive = self.release / ARCHIVE
        contents = {}
        if "setup.sh" in files:
            contents["setup.sh"] = f'#!/usr/bin/env bash\nprintf "%s\\n" "$*" > "{self.marker}"\n'
        if "server-arm64.tar.gz" in files:
            contents["server-arm64.tar.gz"] = "archive"
        contents.update(extra or {})
        # runtime.sha256 is what the signed app vouches for: it lists every file except the APK and the manifests.
        listing = "".join(f"{hashlib.sha256(data.encode()).hexdigest()}  {name}\n" for name, data in sorted(contents.items()))
        self.manifest_hash = hashlib.sha256(listing.encode()).hexdigest()
        contents.update(tamper or {})
        with zipfile.ZipFile(archive, "w") as bundle:
            for name, data in contents.items():
                bundle.writestr(name, data)
            if manifest:
                bundle.writestr("runtime.sha256", listing)
        digest = sums_hash or hashlib.sha256(archive.read_bytes()).hexdigest()
        if with_sums:
            (self.release / "SHA256SUMS").write_bytes(
                f"{'f' * 64}  Infinite-Loop.apk{newline}{digest.upper()}  {ARCHIVE}{newline}".encode("utf-8"))

    def run_script(self, repo=REPO, tag=TAG, manifest_hash=None):
        environment = dict(os.environ, PATH=f"{self.bin}:{os.environ['PATH']}", HOME=str(self.home),
                           FAKE_RELEASE=str(self.release), FAKE_LOG=str(self.root / "curl.log"))
        return subprocess.run(["bash", "-c", SCRIPT.read_text(encoding="utf-8"), "update-runtime", repo, tag,
                               getattr(self, "manifest_hash", "0" * 64) if manifest_hash is None else manifest_hash],
                              capture_output=True, text=True, env=environment, timeout=30)

    def urls(self):
        log = self.root / "curl.log"
        return log.read_text(encoding="utf-8").split() if log.exists() else []

    def test_verified_release_is_installed_with_the_manual_install_command(self):
        self.publish()
        result = self.run_script()
        self.assertEqual(0, result.returncode, result.stderr)
        base = f"https://github.com/{REPO}/releases/download/{TAG}"
        self.assertEqual([f"{base}/SHA256SUMS", f"{base}/{ARCHIVE}"], self.urls())
        ran = self.marker.read_text(encoding="utf-8").split()
        self.assertEqual("install", ran[0])
        self.assertTrue(ran[1].endswith("/package/server-arm64.tar.gz"))
        self.assertFalse((self.home / ".cache/infinite-loop-update").exists(), "work folder is cleaned up")

    def test_a_windows_made_manifest_with_crlf_line_ends_is_read(self):
        # pack.ps1 writes SHA256SUMS with the platform newline, which is CRLF when the release is built on Windows.
        self.publish(newline="\r\n")
        result = self.run_script()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertTrue(self.marker.exists())

    def test_checksum_mismatch_installs_nothing(self):
        self.publish(sums_hash="0" * 64)
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("Checksum mismatch", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_release_without_a_checksum_for_the_archive_installs_nothing(self):
        self.publish(with_sums=False)
        (self.release / "SHA256SUMS").write_text(f"{'a' * 64}  Infinite-Loop.apk\n", encoding="utf-8")
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("no checksum", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_incomplete_archive_installs_nothing(self):
        self.publish(files=("server-arm64.tar.gz",))
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("incomplete", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_archive_that_does_not_match_the_apks_manifest_hash_installs_nothing(self):
        self.publish()
        result = self.run_script(manifest_hash="1" * 64)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("does not match this app", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_a_file_changed_after_the_manifest_was_made_installs_nothing(self):
        # SHA256SUMS is regenerated by whoever uploads the zip; only the manifest hash comes from the signed app.
        self.publish(tamper={"server-arm64.tar.gz": "evil"})
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("checksum mismatch", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_a_file_the_manifest_does_not_list_installs_nothing(self):
        self.publish(tamper={"extra.sh": "echo owned"})
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("does not list", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_archive_without_a_manifest_installs_nothing(self):
        self.publish(manifest=False)
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertIn("incomplete", result.stderr)
        self.assertFalse(self.marker.exists())

    def test_missing_or_malformed_manifest_hash_is_rejected_before_any_download(self):
        self.publish()
        for value in ("", "abc", "G" * 64, "A" * 64, "a" * 63):
            with self.subTest(value=value):
                result = self.run_script(manifest_hash=value)
                self.assertNotEqual(0, result.returncode)
                self.assertEqual([], self.urls())
                self.assertFalse(self.marker.exists())

    def test_missing_release_fails(self):
        result = self.run_script()
        self.assertNotEqual(0, result.returncode)
        self.assertFalse(self.marker.exists())

    def test_bad_arguments_are_rejected_before_any_download(self):
        self.publish()
        for repo, tag in (
            ("../x", TAG), ("owner", TAG), ("owner/repo extra", TAG), ("owner/..", TAG), ("owner/repo;rm -rf ~", TAG),
            (REPO, "4.9.1"), (REPO, "android-v"), (REPO, "android-v0.3.0/../../x"), (REPO, "android-v0.3.0;id"), ("", ""),
        ):
            with self.subTest(repo=repo, tag=tag):
                result = self.run_script(repo, tag)
                self.assertNotEqual(0, result.returncode)
                self.assertEqual([], self.urls())
                self.assertFalse(self.marker.exists())


if __name__ == "__main__":
    unittest.main()
