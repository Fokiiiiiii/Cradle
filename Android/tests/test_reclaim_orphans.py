import os
import re
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path

from setup_snippets import diagnostics

ANDROID = Path(__file__).resolve().parents[1]


@unittest.skipUnless(Path("/proc/self/cmdline").exists(), "needs /proc")
class ReclaimOrphansTests(unittest.TestCase):
    def test_only_this_runtimes_services_are_stopped(self):
        setup = (ANDROID / "setup.sh").read_text(encoding="utf-8")
        function = re.search(r"^reclaim_orphans\(\) \{\n.*?^\}\n", setup, re.S | re.M).group(0)
        sleeper = "import time; time.sleep(60)"
        with tempfile.TemporaryDirectory() as base:
            def spawn(*args, env=None):
                return subprocess.Popen([sys.executable, "-c", sleeper, *args], env=env,
                                        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            local = dict(os.environ, ASCNET_ANDROID_LOCAL_MODE="1")
            stopped = [
                spawn("--dbpath", f"{base}/db", "--nounixsocket"),
                spawn("--quiet", "--listen-port", "18084", "--scripts", f"{base}/relay.py"),
                spawn("outbound_proxy.py", "http://proxy:1", "18087"),
                spawn("./AscNet.dll", "--urls", "http://127.0.0.1:8080", env=local),
                spawn("runtime/ascnet-p2p-aarch64", "--port", "2336", "--data-dir", f"{base}/p2p"),
            ]
            kept = [
                spawn("--dbpath", f"{base}/other", "--nounixsocket"),
                spawn("./AscNet.dll", "--urls", "http://127.0.0.1:8080"),
                spawn("runtime/ascnet-p2p-aarch64", "--port", "2336", "--data-dir", f"{base}/other"),
            ]
            try:
                time.sleep(0.3)
                result = subprocess.run(["bash", "-c", diagnostics(setup) + function + "reclaim_orphans"], env=dict(os.environ, base=base),
                                        capture_output=True, text=True, timeout=30)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertIn("Stopping 5 service process(es)", result.stderr)
                for process in stopped:
                    self.assertIsNotNone(process.wait(timeout=5))
                for process in kept:
                    self.assertIsNone(process.poll())
            finally:
                for process in stopped + kept:
                    process.kill()
                    process.wait()

    def test_the_scan_starts_no_program(self):
        # It runs before every start, through every process the app can see, and under proot each program start is slow.
        setup = (ANDROID / "setup.sh").read_text(encoding="utf-8")
        function = re.search(r"^reclaim_orphans\(\) \{\n.*?^\}\n", setup, re.S | re.M).group(0)
        with tempfile.TemporaryDirectory() as base:
            spies = "".join(f"{name}() {{ echo {name} >> \"$base/started\"; command {name} \"$@\"; }}\n" for name in ("tr", "cat", "sleep"))
            ascnet = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(60)", "./AscNet.dll", "--urls",
                                       "http://127.0.0.1:8080"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            try:
                time.sleep(0.3)
                result = subprocess.run(["bash", "-c", "set -euo pipefail\n" + diagnostics(setup) + spies + function + "reclaim_orphans\necho scanned"],
                                        env=dict(os.environ, base=base), capture_output=True, text=True, timeout=30)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertIn("scanned", result.stdout)
                self.assertFalse(Path(base, "started").exists(), Path(base, "started").read_text() if Path(base, "started").exists() else "")
                # Not this runtime's server (no ASCNET_ANDROID_LOCAL_MODE): read, and left alone.
                self.assertIsNone(ascnet.poll())
            finally:
                ascnet.kill()
                ascnet.wait()



class StaleCommandPipeTests(unittest.TestCase):
    def test_a_start_removes_the_command_pipes_of_killed_supervisors(self):
        # A supervisor killed by Android runs no EXIT trap, so the folder of its command pipe ($base/.run.XXXXXXXX) stayed,
        # one more after every such kill.
        setup = (ANDROID / "setup.sh").read_text(encoding="utf-8").replace("\r\n", "\n")
        start = setup[setup.index("guest_start() {"):setup.index("guest_relay_only() (")]
        self.assertIn("remove_stale_fifos\n", start)
        self.assertLess(start.index("runtime_control\n"), start.index("remove_stale_fifos\n"))
        self.assertLess(start.index("remove_stale_fifos\n"), start.index('fifo=$(mktemp -d "$base/.run.XXXXXXXX")'))
        function = re.search(r"^remove_stale_fifos\(\) \{\n.*?^\}\n", setup, re.S | re.M).group(0)
        with tempfile.TemporaryDirectory() as base:
            root = Path(base)
            for name in (".run.Ab3dE6gH", ".run.zz9yy8xx"):
                (root / name).mkdir()
                os.mkfifo(root / name / "commands", 0o600)
            kept = [root / "run.lock", root / "db" / "WiredTiger", root / ".running"]
            for path in kept:
                path.parent.mkdir(exist_ok=True)
                path.write_text("x")
            (root / "elsewhere").mkdir()
            (root / ".run.LinkLink").symlink_to(root / "elsewhere")
            result = subprocess.run(["bash", "-c", "set -Eeuo pipefail\n" + function + "remove_stale_fifos"],
                                    env=dict(os.environ, base=base), capture_output=True, text=True, timeout=10)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual([], sorted(path.name for path in root.glob(".run.????????") if not path.is_symlink()))
            for path in kept:
                self.assertTrue(path.is_file(), path)
            self.assertTrue((root / "elsewhere").is_dir())
            result = subprocess.run(["bash", "-c", "set -Eeuo pipefail\n" + function + "remove_stale_fifos"],
                                    env=dict(os.environ, base=base), capture_output=True, text=True, timeout=10)
            self.assertEqual(0, result.returncode, "nothing left to remove: " + result.stderr)


if __name__ == "__main__":
    unittest.main()
