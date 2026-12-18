"""Ways applying or restoring client MODs can fail, and what setup.sh does about each before the game is touched."""
import os
import re
import shlex
import shutil
import signal
import subprocess
import tempfile
import time
import unittest
from pathlib import Path

from setup_snippets import diagnostics


ANDROID = Path(__file__).parents[1]
SETUP = (ANDROID / "setup.sh").read_text(encoding="utf-8")
BASH = shutil.which("bash")


def function(name):
    return re.search(r"(?ms)^" + name + r"\(\) \{\n.*?^\}", SETUP).group()


def functions(*names):
    return "\n".join(function(name) for name in names) + "\n"


def running(pid):
    try:
        state = Path(f"/proc/{pid}/stat").read_text().rsplit(")", 1)[1].split()[0]
    except (FileNotFoundError, ProcessLookupError, IndexError):
        return False
    return state not in ("Z", "X")


PRELUDE = ("set -Eeuo pipefail\ncurrent_phase=initializing\n" + diagnostics(SETUP) + functions("failure")
           + re.search(r"(?m)^die\(\) \{.*\}$", SETUP).group() + "\n")


@unittest.skipUnless(BASH and shutil.which("flock") and Path("/proc/self/stat").exists(), "needs bash, flock and /proc")
class ModLockTests(unittest.TestCase):
    """One MOD operation at a time, and a run that was killed never blocks the next one."""

    LOCK = functions("mod_lock_record", "mod_lock_holders", "mod_operation_lock")

    def run_lock(self, lock, extra="", env=None, timeout=30):
        script = PRELUDE + self.LOCK + f"mod_operation_lock {shlex.quote(str(lock))}\necho acquired\n" + extra
        return subprocess.run([BASH, "-c", script], capture_output=True, text=True, timeout=timeout,
                              env=dict(os.environ, **(env or {})))

    def start_holder(self, lock, body):
        script = PRELUDE + self.LOCK + f"mod_operation_lock {shlex.quote(str(lock))}\necho held\n" + body
        holder = subprocess.Popen([BASH, "-c", script], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True)
        self.assertEqual("held", holder.stdout.readline().strip())
        return holder

    def test_a_second_run_is_refused_at_once_while_the_first_still_runs(self):
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / "mod.lock"
            holder = self.start_holder(lock, "sleep 30\n")
            try:
                began = time.monotonic()
                result = self.run_lock(lock)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn("Another MOD operation is active.", result.stderr)
                self.assertLess(time.monotonic() - began, 3)
                self.assertIsNone(holder.poll(), "the running operation must not be touched")
                self.assertEqual(str(holder.pid), lock.read_text().split()[0])
            finally:
                holder.kill()
                holder.wait()
                holder.stdout.close()

    def leave_orphan(self, lock, directory):
        """A run that started a program (which inherits the lock) and was then killed, as when Termux closes its session."""
        orphan_pid = Path(directory) / "orphan"
        holder = self.start_holder(lock, f"sleep 60 & echo $! > {shlex.quote(str(orphan_pid))}\nsleep 60\n")
        for _ in range(100):
            if orphan_pid.exists() and orphan_pid.read_text().strip():
                break
            time.sleep(0.05)
        orphan = int(orphan_pid.read_text())
        holder.send_signal(signal.SIGKILL)
        holder.wait()
        holder.stdout.close()
        self.addCleanup(self.kill_quietly, orphan)
        return holder.pid, orphan

    @staticmethod
    def kill_quietly(pid):
        try:
            os.kill(pid, signal.SIGKILL)
        except ProcessLookupError:
            pass

    def test_programs_left_by_a_killed_run_are_stopped_and_the_lock_taken_over(self):
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / "mod.lock"
            holder, orphan = self.leave_orphan(lock, directory)
            self.assertTrue(running(orphan))
            result = self.run_lock(lock, env={"INFINITE_LOOP_MOD_LOCK_GRACE": "1"}, extra="cat " + shlex.quote(str(lock)) + "\n")
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertIn("Stopping the MOD change left behind by a closed Termux session.", result.stderr)
            self.assertFalse(running(orphan), "the program left behind still runs")
            # The lock now names the run that took it over.
            self.assertNotEqual(str(holder), result.stdout.split("acquired\n", 1)[1].split()[0])

    def test_a_process_waiting_for_the_lock_is_never_stopped_by_a_takeover(self):
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / "mod.lock"
            _, orphan = self.leave_orphan(lock, directory)
            # A client-files job queued meanwhile: it has the lock open too, and empties the record once it holds it.
            quoted = shlex.quote(str(lock))
            waiter = subprocess.Popen([BASH, "-c", f'exec 8>>{quoted}; echo open; flock -w 30 8; : > {quoted}; sleep 30'],
                                      stdout=subprocess.PIPE, text=True)
            try:
                self.assertEqual("open", waiter.stdout.readline().strip())
                result = self.run_lock(lock, env={"INFINITE_LOOP_MOD_LOCK_GRACE": "1"}, extra="sleep 0.5\n")
                self.assertIn("Stopping the MOD change left behind by a closed Termux session.", result.stderr)
                self.assertFalse(running(orphan), "the program left behind still runs")
                self.assertTrue(running(waiter.pid), "a process waiting for the lock was stopped")
                # Either this run got the lock, or the waiter got it first once the leftover was gone: then this run is
                # refused like any second operation, and the waiter keeps it.
                if result.returncode == 0:
                    self.assertIn("acquired", result.stdout)
                else:
                    self.assertIn("Another MOD operation is active.", result.stderr)
            finally:
                waiter.kill()
                waiter.wait()
                waiter.stdout.close()

    def test_a_lock_held_by_something_that_does_not_record_itself_is_never_taken_over(self):
        # The client-files job and the uninstall steps empty the record once they hold the lock.
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / "mod.lock"
            lock.write_text("1 1\n")
            quoted = shlex.quote(str(lock))
            other = subprocess.Popen([BASH, "-c", f'exec 6>>{quoted}; flock -n 6; : > {quoted}; echo held; sleep 30'],
                                     stdout=subprocess.PIPE, text=True)
            try:
                self.assertEqual("held", other.stdout.readline().strip())
                result = self.run_lock(lock)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn("Another MOD operation is active.", result.stderr)
                self.assertNotIn("Stopping", result.stderr)
                self.assertIsNone(other.poll())
            finally:
                other.kill()
                other.wait()
                other.stdout.close()

    def test_a_record_left_by_an_ended_run_does_not_matter_once_the_lock_is_free(self):
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / "mod.lock"
            lock.write_text("999999999 1\n")
            result = self.run_lock(lock, extra="cat " + shlex.quote(str(lock)) + "\n")
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertNotIn("Stopping", result.stderr)
            record = result.stdout.split("acquired\n", 1)[1].split()
            self.assertEqual(2, len(record))
            self.assertTrue(all(part.isdigit() for part in record))

    def test_a_mod_change_waits_for_no_update_and_an_update_waits_for_it(self):
        guard = function("mod_update_guard") + "\n"
        with tempfile.TemporaryDirectory() as directory:
            update_lock = Path(directory) / "update-serial.lock"
            update = subprocess.Popen([BASH, "-c", f'exec 5>{shlex.quote(str(update_lock))}; flock -n 5; echo held; sleep 30'],
                                      stdout=subprocess.PIPE, text=True)
            try:
                self.assertEqual("held", update.stdout.readline().strip())
                result = subprocess.run([BASH, "-c", PRELUDE + guard + f"mod_update_guard {shlex.quote(str(update_lock))}"],
                                        capture_output=True, text=True, timeout=10)
                self.assertEqual(1, result.returncode)
                self.assertIn("Another runtime update is still active.", result.stderr)
            finally:
                update.kill()
                update.wait()
                update.stdout.close()
            # While a MOD change holds it, update-runtime.sh's own exclusive attempt (flock -n 5) does not get it.
            result = subprocess.run([BASH, "-c", PRELUDE + guard + f"mod_update_guard {shlex.quote(str(update_lock))}\n"
                                     f"bash -c 'exec 5>{shlex.quote(str(update_lock))}; flock -n 5' 5>&- && echo update-ran || echo update-waits"],
                                    capture_output=True, text=True, timeout=10)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual("update-waits", result.stdout.strip())

    def test_the_mod_commands_take_both_locks_before_the_logged_run_starts(self):
        dispatch = SETUP[SETUP.index("    mod-probe|mod-install|mod-remove|mod-apply|cdn-audit|cdn-apply)\n        mod_operation_lock"):]
        dispatch = dispatch[:dispatch.index("\nesac\n")]
        self.assertIn('mod-install|mod-remove|mod-apply) mod_update_guard "$HOME/.cache/infinite-loop-update-serial.lock"', dispatch)
        self.assertLess(SETUP.index('mod_update_guard "$HOME/.cache'), SETUP.index("if [[ ${INFINITE_LOOP_LOGGED:-0} != 1 ]]; then"))
        update = (ANDROID / "launcher/app/src/main/assets/update-runtime.sh").read_text(encoding="utf-8")
        self.assertIn('exec 5>"$cache/infinite-loop-update-serial.lock"', update)
        # The uninstall steps that delete what a MOD change uses take its lock too.
        activity = (ANDROID / "launcher/app/src/main/java/jp/cradle/link/MainActivity.java").read_text(encoding="utf-8")
        for method in ("private void deleteServerData()", "private void deleteSharedFiles()"):
            body = activity[activity.index(method):]
            body = body[:body.index("\n    }\n")]
            self.assertIn('exec 6>>\\"$HOME/.cache/infinite-loop-mod.lock\\"', body, method)
            self.assertIn("flock -n 6 || { echo 'Another MOD operation is active.' >&2; exit 1; }; : > ", body, method)
        cdn = (ANDROID / "launcher/app/src/main/java/jp/cradle/link/ClientCdnCommand.java").read_text(encoding="utf-8")
        self.assertIn('exec 8>>\\"$HOME/.cache/infinite-loop-mod.lock\\"; flock -w 10 8; : > ', cdn)


@unittest.skipUnless(BASH, "needs bash")
class ModApplyTests(unittest.TestCase):
    """apply_mods with Shizuku (modctl) and the guest (proot) replaced by recorders."""

    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.root = Path(self.directory.name)
        self.trace = self.root / "trace"
        self.staging = self.root / "share/mod-staging"
        self.release = self.root / "termux/releases/runtime.1"
        for path in ("runtime/modctl.py", "runtime/moddetect-aarch64", "rish/rish", "rish/rish_shizuku.dex", "builder/pgr_gm_bundle.py",
                     "builder/pgr_bundles.py", "server/.runtime-verified"):
            (self.release / path).parent.mkdir(parents=True, exist_ok=True)
            (self.release / path).write_text("x\n")
        (self.release / "server/.venv").mkdir()

    def tearDown(self):
        self.directory.cleanup()

    def run_apply(self, arguments, build="ok", env=None, before=""):
        stubs = r'''
phase() { current_phase=$1; printf 'phase=%s status=%s\n' "$1" "${2:-ok}"; }
python3() {
    if [[ $1 == - || $1 == -c ]]; then command python3 "$@"; return; fi
    printf 'modctl %s\n' "$*" >> "$TRACE"
    case " $* " in
        *" discover "*) printf '%s\n' e6b53fac297abd1a.uab ;;
        *" stage "*) printf 'original\n' > "$mod_staging/source/e6b53fac297abd1a.uab" ;;
        *" install "*) [[ -s $mod_staging/bundles/e6b53fac297abd1a.uab ]] || return 1
            printf 'installed %s\n' "$(cat "$mod_staging/bundles/e6b53fac297abd1a.uab")" >> "$TRACE" ;;
    esac
}
proot-distro() {
    printf 'proot\n' >> "$TRACE"
    case $BUILD in
        ok) printf 'built\n' > "$mod_staging/bundles/e6b53fac297abd1a.uab" ;;
        killed) printf 'partial' > "$mod_staging/bundles/e6b53fac297abd1a.uab"; return 137 ;;
        nothing) ;;
    esac
}
'''
        setup = f'''
release={shlex.quote(str(self.root / "termux/current"))}
active={shlex.quote(str(self.release))}
termux_dir={shlex.quote(str(self.root / "termux"))}
mod_staging={shlex.quote(str(self.staging))}
guest_app=/mnt/infinite-loop-release/server
distro=infinite-loop
release_bind=()
system_bind=()
'''
        script = (PRELUDE + functions("mod_free_space", "mod_preflight", "mod_finish", "apply_mods") + stubs + setup + before
                  + "trap mod_finish EXIT\ntrap 'exit 143' TERM\n"
                  + "apply_mods " + " ".join(shlex.quote(argument) for argument in arguments) + "\n")
        (self.root / "termux/current").parent.mkdir(parents=True, exist_ok=True)
        if not (self.root / "termux/current").is_symlink():
            (self.root / "termux/current").symlink_to(self.release)
        environment = dict(os.environ, TRACE=str(self.trace), BUILD=build, HOME=str(self.root), **(env or {}))
        environment.pop("INFINITE_LOOP_MOD_FREE_MB", None)
        environment.update(env or {})
        result = subprocess.run([BASH, "-c", script], capture_output=True, text=True, timeout=60, env=environment)
        calls = self.trace.read_text() if self.trace.exists() else ""
        return result, calls

    def assertFailedWith(self, result, reason):
        self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
        lines = [line for line in result.stderr.splitlines() if line.strip()]
        # The reason is the last readable line, just above the phase trailer the launcher parses.
        self.assertEqual(reason, lines[-2], result.stderr)
        self.assertRegex(lines[-1], r"^phase=.* status=failed exit=[1-9]")

    def test_invalid_requests_are_refused_before_the_game_is_stopped(self):
        en = "com.kurogame.gplay.punishing.grayraven.en"
        for arguments, reason in (
            (["com.example.game", "0", "0", "remote", "https://example.org"], "Unsupported client package."),
            ([en, "0", "1", "local", "http://example.org:8080"], "Invalid gate mode."),
            ([en, "0", "1", "sideways", "https://example.org"], "Invalid gate mode."),
            ([en, "2", "0"], "Invalid gate mode."),
            (["bad package; reboot", "1", "0"], "Invalid game package name."),
        ):
            with self.subTest(arguments=arguments):
                self.trace.unlink(missing_ok=True)
                result, calls = self.run_apply(arguments)
                self.assertFailedWith(result, reason)
                self.assertEqual("", calls)
                self.assertFalse(self.staging.exists())
        # A refused request leaves the last good bundle (shown in the MOD screen's folder) alone.
        (self.staging / "bundles").mkdir(parents=True)
        (self.staging / "bundles/e6b53fac297abd1a.uab").write_text("last good\n")
        result, calls = self.run_apply([en, "0", "1", "remote", "https://user@example.org"])
        self.assertTrue((self.staging / "bundles/e6b53fac297abd1a.uab").exists())
        self.assertNotEqual(0, result.returncode)
        self.assertIn("Invalid gate address", result.stderr)
        self.assertEqual("", calls)

    def test_a_missing_runtime_is_reported_before_the_game_is_stopped(self):
        en = "com.kurogame.gplay.punishing.grayraven.en"
        cases = (
            ("builder/pgr_gm_bundle.py", ["1", "0"], "Server runtime is incomplete."),
            ("server/.runtime-verified", ["1", "0"], "Server runtime is incomplete."),
            ("server/.venv", ["0", "1"], "Server runtime is incomplete."),
            ("runtime/modctl.py", ["0", "0"], "Server runtime is incomplete."),
            ("rish/rish", ["0", "0"], "Server runtime is incomplete."),
            # Without its dex, rish says so and stops: that is missing files, not Shizuku.
            ("rish/rish_shizuku.dex", ["1", "0"], "Server runtime is incomplete."),
        )
        for missing, flags, reason in cases:
            with self.subTest(missing=missing):
                self.tearDown()
                self.setUp()
                target = self.release / missing
                shutil.rmtree(target) if target.is_dir() else target.unlink()
                result, calls = self.run_apply([en, *flags], env={"PATH": self.fake_proot_path()})
                self.assertFailedWith(result, reason)
                self.assertEqual("", calls)
        # Nothing installed at all (or the server files deleted).
        shutil.rmtree(self.release)
        result, calls = self.run_apply([en, "1", "0"])
        self.assertFailedWith(result, "Run install first.")
        self.assertEqual("", calls)

    def test_termux_in_another_android_user_is_refused_before_the_game_is_stopped(self):
        en = "com.kurogame.gplay.punishing.grayraven.en"
        result, calls = self.run_apply([en, "1", "0"], env={"PATH": self.fake_proot_path()},
                                       before='id() { [ "$1" = -u ] && echo 1010123; }\n')
        self.assertFailedWith(result, "MODs can only be changed when Termux runs in the phone's main user "
                                      "(not a work profile, second space or dual app).")
        self.assertEqual("", calls)

    def test_a_writable_rish_dex_is_made_read_only_before_rish_runs(self):
        dex = self.release / "rish/rish_shizuku.dex"
        dex.chmod(0o600)
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"],
                                       env={"PATH": self.fake_proot_path()})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(0o400, dex.stat().st_mode & 0o777)

    def fake_proot_path(self):
        bin_dir = self.root / "bin"
        bin_dir.mkdir(exist_ok=True)
        (bin_dir / "proot-distro").write_text("#!/bin/sh\nexit 0\n")
        (bin_dir / "proot-distro").chmod(0o755)
        return str(bin_dir) + os.pathsep + os.environ["PATH"]

    def test_too_little_storage_is_reported_before_the_game_is_stopped(self):
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"],
                                       env={"INFINITE_LOOP_MOD_FREE_MB": "999999999", "PATH": self.fake_proot_path()})
        self.assertEqual("", calls)
        self.assertNotEqual(0, result.returncode)
        reason = [line for line in result.stderr.splitlines() if line.strip()][-2]
        self.assertRegex(reason, r"^No space left on device: [0-9]+ MB free in .*mod-staging, 999999999 MB needed to change MODs\.$")

    @unittest.skipIf(hasattr(os, "geteuid") and os.geteuid() == 0, "root can write to a read-only folder")
    def test_a_shared_folder_termux_cannot_write_is_reported_before_the_game_is_stopped(self):
        self.staging.parent.mkdir(parents=True)
        self.staging.parent.chmod(0o500)
        try:
            result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"], env={"PATH": self.fake_proot_path()})
        finally:
            self.staging.parent.chmod(0o700)
        self.assertFailedWith(result, f"Cannot write to {self.staging.parent}. Allow Termux to use storage, then try again.")
        self.assertEqual("", calls)

    def test_a_stale_bundle_is_never_installed_and_a_good_run_leaves_only_its_own_bundle(self):
        (self.staging / "bundles").mkdir(parents=True)
        (self.staging / "source").mkdir()
        (self.staging / "bundles/e6b53fac297abd1a.uab").write_text("stale from an older game version\n")
        (self.staging / "bundles/0000000000000000.uab").write_text("stale\n")
        (self.staging / "source/0000000000000000.uab").write_text("stale\n")
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"], env={"PATH": self.fake_proot_path()})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("installed built", calls)
        self.assertNotIn("stale", calls)
        self.assertEqual(["e6b53fac297abd1a.uab"], sorted(path.name for path in (self.staging / "bundles").iterdir()))
        # The copy of the original game file is not kept.
        self.assertFalse((self.staging / "source").exists())

    def test_a_build_killed_half_way_leaves_no_partial_bundle_and_installs_nothing(self):
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"], build="killed",
                                       env={"PATH": self.fake_proot_path()})
        self.assertFailedWith(result, "Building the selected MODs failed (exit 137 (SIGKILL: often Android killing it for "
                                      "memory, or for the phantom process limit)).")
        self.assertIn("phase=Building selected MODs status=failed", result.stderr)
        self.assertNotIn(" install ", calls)
        self.assertFalse((self.staging / "bundles").exists())
        self.assertFalse((self.staging / "source").exists())

    def test_a_build_that_writes_nothing_installs_nothing(self):
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"], build="nothing",
                                       env={"PATH": self.fake_proot_path()})
        self.assertFailedWith(result, "Building the selected MODs produced no bundle.")
        self.assertNotIn(" install ", calls)

    def test_restoring_needs_no_builder_and_stops_the_game_only_after_the_checks(self):
        (self.release / "builder/pgr_gm_bundle.py").unlink()
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "0", "0"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["stop", "discover", "remove"],
                         [re.search(r" (stop|discover|remove) ", line).group(1) for line in calls.splitlines()])

    def test_a_run_stopped_by_a_signal_ends_with_a_reason_and_cleans_up(self):
        before = 'proot-distro() { printf "partial" > "$mod_staging/bundles/e6b53fac297abd1a.uab"; kill -TERM $$; }\n'
        result, calls = self.run_apply(["com.kurogame.gplay.punishing.grayraven.en", "1", "0"], before=before,
                                       env={"PATH": self.fake_proot_path()})
        self.assertEqual(143, result.returncode, result.stderr)
        self.assertFailedWith(result, "The MOD change was interrupted (exit 143 (killed by SIGTERM)).")
        self.assertIn("phase=Building selected MODs status=failed exit=143", result.stderr)
        self.assertNotIn(" install ", calls)
        self.assertFalse((self.staging / "bundles").exists())


@unittest.skipUnless(BASH and shutil.which("flock"), "needs bash and flock")
class ModCommandTests(unittest.TestCase):
    """The whole command as the launcher runs it: a failure always exits non-zero with its reason on the last lines."""

    def run_setup(self, home, *arguments):
        return subprocess.run([BASH, str(ANDROID / "setup.sh"), *arguments], capture_output=True, text=True, timeout=60,
                              env=dict(os.environ, HOME=str(home)))

    def test_without_an_installed_server_nothing_is_touched(self):
        with tempfile.TemporaryDirectory() as directory:
            result = self.run_setup(directory, "mod-apply", "com.kurogame.gplay.punishing.grayraven.en", "1", "0")
            self.assertEqual(1, result.returncode, result.stdout + result.stderr)
            output = [line for line in (result.stdout + result.stderr).splitlines() if line.strip()]
            self.assertIn("Run install first.", output)
            self.assertRegex(output[-1], r"^phase=initializing status=failed exit=1 ")

    def test_a_second_command_is_refused_while_one_runs(self):
        with tempfile.TemporaryDirectory() as directory:
            lock = Path(directory) / ".cache/infinite-loop-mod.lock"
            lock.parent.mkdir(parents=True)
            holder = subprocess.Popen([BASH, "-c", PRELUDE + functions("mod_lock_record", "mod_lock_holders", "mod_operation_lock")
                                       + f"mod_operation_lock {shlex.quote(str(lock))}\necho held\nsleep 30"],
                                      stdout=subprocess.PIPE, text=True)
            try:
                self.assertEqual("held", holder.stdout.readline().strip())
                result = self.run_setup(directory, "mod-apply", "com.kurogame.gplay.punishing.grayraven.en", "0", "0")
                self.assertEqual(1, result.returncode)
                self.assertIn("Another MOD operation is active.", result.stderr)
            finally:
                holder.kill()
                holder.wait()
                holder.stdout.close()


if __name__ == "__main__":
    unittest.main()
