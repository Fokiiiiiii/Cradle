import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

from setup_snippets import diagnostics

ANDROID = Path(__file__).resolve().parents[1]
SETUP = (ANDROID / "setup.sh").read_text(encoding="utf-8")
LINE = re.compile(r"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}[+-]\d{4} \[(termux|guest)/[a-z]+\] ")


def function(name):
    return re.search(r"(?ms)^" + name + r"\(\) \{\n.*?^\}", SETUP).group()


@unittest.skipUnless(shutil.which("bash") and Path("/proc/self/stat").exists(), "needs bash and /proc")
class DiagnosticsTests(unittest.TestCase):
    def run_bash(self, body, env=None, prefix=""):
        script = "set -Eeuo pipefail\n" + prefix + diagnostics(SETUP) + body
        return subprocess.run(["bash", "-c", script], capture_output=True, text=True, timeout=30,
                              env=dict(os.environ, **(env or {})))

    def test_a_trace_line_has_a_millisecond_timestamp_with_its_zone_and_one_line(self):
        result = self.run_bash("trace_on=1\ntrace step $'first\\nsecond'\ntrace_on=0\ntrace step hidden\n"
                               "trace_on=1 trace_side=guest\ntrace port ok\n")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("", result.stdout)
        lines = result.stderr.splitlines()
        self.assertEqual(2, len(lines), result.stderr)
        self.assertRegex(lines[0], LINE.pattern + r"first \| second$")
        self.assertIn("[termux/step]", lines[0])
        self.assertIn("[guest/port] ok", lines[1])
        # The pattern the wrapper filters with matches every line, and no ordinary output.
        check = self.run_bash('for line in "$@"; do [[ $line =~ $trace_pattern ]] && echo match || echo plain; done',
                              prefix="set -- " + " ".join("'%s'" % l for l in lines + ["phase=x status=running", '{"a":1}']) + "\n")
        self.assertEqual(["match", "match", "plain", "plain"], check.stdout.split())

    def test_trace_is_off_unless_the_logged_run_turns_it_on(self):
        self.assertEqual("", self.run_bash("trace step quiet\n").stderr)
        self.assertIn("[termux/step] loud", self.run_bash("trace step loud\n", env={"INFINITE_LOOP_TRACE": "1"}).stderr)
        self.assertEqual("", self.run_bash("trace step quiet\n", env={"INFINITE_LOOP_TRACE": "0"}).stderr)

    def test_exit_codes_are_named(self):
        result = self.run_bash("for code in 0 1 124 127 137 143 139; do describe_exit $code; echo \"$exit_text\"; done\n")
        self.assertEqual(["exit 0", "exit 1", "exit 124 (timed out)",
                          "exit 127 (program not found, or the process was already reaped)",
                          "exit 137 (SIGKILL: often Android killing it for memory, or for the phantom process limit)",
                          "exit 143 (killed by SIGTERM)", "exit 139 (killed by SIGSEGV)"], result.stdout.splitlines())

    def test_urls_lose_their_password_query_and_fragment(self):
        result = self.run_bash("redact_url 'http://user:secret@proxy.example:3128/path?token=abc#frag'; echo \"$redacted\"\n"
                               "redact_url plain; echo \"$redacted\"\n")
        self.assertEqual(["http://<user>@proxy.example:3128/path?<removed>", "plain"], result.stdout.splitlines())

    def test_timed_logs_the_command_its_exit_and_duration_and_keeps_the_status(self):
        result = self.run_bash("trace_on=1\ntimed 'work' bash -c 'exit 3' || echo \"status=$? failed=$timed_failed\"\n")
        self.assertIn("status=3 failed=work: bash -c exit 3", result.stdout)
        self.assertRegex(result.stderr, r"\[termux/run\] work: exit 3 after \d+ ms")

    def test_a_log_over_its_limit_moves_to_one_older_copy(self):
        with tempfile.TemporaryDirectory() as directory:
            log = Path(directory) / "relay.log"
            older = Path(directory) / "relay.log.1"
            older.write_text("oldest")
            log.write_bytes(b"x" * 2048)
            result = self.run_bash(f"trace_on=1\nrotate_log '{log}' 4096\n")
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual(2048, log.stat().st_size)
            self.assertEqual("oldest", older.read_text())
            result = self.run_bash(f"trace_on=1\nrotate_log '{log}' 1024\nrotate_log '{log}.missing'\n")
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertFalse(log.exists())
            self.assertEqual(2048, older.stat().st_size)
            self.assertIn("relay.log had grown to 2 KiB: moved to relay.log.1", result.stderr)
        # The services' logs are rotated at 5 MiB before every start, on the Termux side, and in the guest when it keeps them.
        self.assertIn("limit=${2:-5242880}", function("rotate_log"))
        self.assertIn('for service_log in mongodb.log relay.log outbound-proxy.log; do rotate_log "$log_dir/$service_log"', SETUP)

    def test_a_service_log_that_grows_past_its_cap_while_running_starts_again(self):
        with tempfile.TemporaryDirectory() as directory:
            log = Path(directory) / "relay.log"
            result = self.run_bash(f"""
trace_on=1 logs='{directory}' service_log_cap=1000
( exec >> "$logs/relay.log"; head -c 5000 /dev/zero; exec sleep 30 ) &
relay_pid=$!
for _ in $(seq 50); do [[ -s $logs/relay.log ]] && break; sleep .1; done
cap_service_logs
cap_service_logs
kill $relay_pid
""")
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual(0, log.stat().st_size)
            self.assertEqual(5000, (Path(directory) / "relay.log.1").stat().st_size)
            # Once only: a service that wrote nothing since still shows the old offset.
            self.assertEqual(1, result.stderr.count("started again"), result.stderr)

    def test_the_supervisor_health_check_starts_no_process(self):
        idle = ["supervisor_tick", "health_report", "mem_info", "count_processes", "services_snapshot", "service_line",
                "proc_info", "trace", "trace_clock", "cap_service_logs"]
        diag = diagnostics(SETUP)
        for name in idle:
            body = re.search(r"(?ms)^" + name + r"\(\) \{.*?^\}", diag).group()
            with self.subTest(function=name):
                # No command substitution, process substitution or pipe ($(( )) is arithmetic, "||" a list).
                self.assertNotRegex(body, r"\$\((?!\()|<\(|`|(?<!\|)\|(?!\|)\s*[A-Za-z]")
        # Run with no PATH: any program it started would fail as not found.
        result = self.run_bash("""
trace_on=1 logs=/nonexistent
sleep 30 & db_pid=$! relay_pid=$!
PATH=
tick_seen=$SECONDS health_due=0
supervisor_tick
SECONDS=700
supervisor_tick
kill $db_pid
""")
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertNotIn("not found", result.stderr)
        self.assertRegex(result.stderr, r"\[termux/health\] supervisor up \d+s; load ")
        self.assertRegex(result.stderr, r"\[termux/health\] MongoDB pid \d+: state [RSD], up \d+s, cpu [\d.]+s, rss \d+ kB")
        self.assertIn("the supervisor did not run for", result.stderr)
        self.assertEqual(2, result.stderr.count("supervisor up"))
        strace = shutil.which("strace")
        if strace:
            with tempfile.TemporaryDirectory() as directory:
                trace_file = Path(directory) / "calls"
                script = "set -Eeuo pipefail\n" + diagnostics(SETUP) + """
trace_on=1 logs=/nonexistent
sleep 30 & db_pid=$!
tick_seen=$SECONDS health_due=0
read -r _ < /proc/uptime
for _ in 1 2 3; do supervisor_tick; SECONDS=$(( SECONDS + 700 )); done
kill $db_pid
"""
                # Only the process traced from the read on: the background sleep is started before it.
                run = subprocess.run([strace, "-f", "-qq", "-e", "trace=execve,clone,clone3,fork,vfork", "-o", str(trace_file),
                                      "bash", "-c", script], capture_output=True, text=True, timeout=30)
                if run.returncode != 0 and "ptrace" in run.stderr:
                    return
                calls = trace_file.read_text().splitlines()
                # bash itself and the one background sleep; nothing for the three ticks.
                self.assertEqual(1, sum("clone" in line or "fork" in line for line in calls), "\n".join(calls))

    def test_a_failure_logs_where_it_happened_and_ends_with_the_lines_the_launcher_reads(self):
        with tempfile.TemporaryDirectory() as directory:
            Path(directory, "relay.log").write_text(
                "ok line\nfetch https://cdn.example/a?token=abc123 done\npassword=hunter2 cookie: c=1\n"
                "proxy http://bob:pw@proxy:3128\n")
            prefix = "current_phase=starting\n" + SETUP[SETUP.index("failure() {"):SETUP.index("# --- diagnostics: begin ---")]
            result = self.run_bash(f"""
trace_on=1 logs='{directory}'
sleep 30 & relay_pid=$!
trap 'kill $relay_pid' EXIT
inner() {{ die 'Relay exited unexpectedly (exit 3).'; }}
outer() {{ inner; }}
outer
""", prefix=prefix)
            self.assertEqual(1, result.returncode)
            lines = result.stderr.splitlines()
            # The launcher's error hint reads the last lines: they stay the message and the phase line.
            self.assertEqual("Relay exited unexpectedly (exit 3).", lines[-2])
            self.assertTrue(lines[-1].startswith("phase=starting status=failed exit=1 line="), lines[-1])
            report = "\n".join(lines[:-2])
            self.assertTrue(all(LINE.match(line) for line in lines[:-2]), report)
            self.assertIn("functions: < die (called at line", report)
            self.assertIn("< inner (called at line", report)
            self.assertIn("< outer (called at line", report)
            self.assertRegex(report, r"Relay pid \d+: state [RSD]")
            self.assertIn("ports on 127.0.0.1:", report)
            self.assertIn("relay.log| ok line", report)
            for secret in ("abc123", "hunter2", "c=1", "bob:pw", ":pw@"):
                self.assertNotIn(secret, report)
            self.assertEqual(1, report.count("[termux/fail] exit 1 at line"))

    def test_the_launcher_output_has_no_diagnostic_lines_and_the_log_keeps_them(self):
        filter_ = "trace_pattern=" + re.search(r"(?m)^trace_pattern=(.*)$", SETUP).group(1) + "\n" + function("trace_filter")
        text = ('phase=Starting status=running\n2026-01-31T12:34:56.789+0900 [termux/step] begins\n{"json": 1}\n'
                '2026-01-31T12:34:56.790-0130 [guest/fail] exit 1\nRelay exited unexpectedly (exit 3).\n')
        kept = subprocess.run(["bash", "-c", filter_ + "\ntrace_filter"], input=text, capture_output=True, text=True, timeout=10)
        self.assertEqual('phase=Starting status=running\n{"json": 1}\nRelay exited unexpectedly (exit 3).\n', kept.stdout)
        # Without a working grep every line is passed on rather than lost.
        with tempfile.TemporaryDirectory() as directory:
            Path(directory, "grep").write_text("#!/bin/sh\nexit 2\n")
            Path(directory, "grep").chmod(0o755)
            passed = subprocess.run(["bash", "-c", filter_ + "\ntrace_filter"], input=text, capture_output=True, text=True,
                                    timeout=10, env=dict(os.environ, PATH=directory + os.pathsep + os.environ["PATH"]))
        self.assertEqual(text, passed.stdout)
        wrapper = SETUP[SETUP.index('if [[ ${INFINITE_LOOP_LOGGED:-0} != 1 ]]; then'):SETUP.index("apply_mods() {")]
        self.assertIn('INFINITE_LOOP_TRACE=${trace_requested:-1} bash "$0" "$@" 2>&1 | tee -a "$work_log" | trace_filter 6>&- 7>&- 8>&-',
                      wrapper)
        self.assertIn('termux_banner "$@" 2>> "$work_log" || true', wrapper)
        self.assertIn('publish() { cap_command_log; cp -f -- "$work_log" "$share/$1" 2>/dev/null || true; }', wrapper)

    def test_a_long_command_log_keeps_its_beginning_and_moves_the_rest_aside(self):
        with tempfile.TemporaryDirectory() as directory:
            log = Path(directory) / "start-cradle.log"
            log.write_bytes(b"banner\n" + b"y" * 200_000)
            result = self.run_bash(function("cap_command_log") + f"\nwork_log='{log}' command_log_cap=100000\ncap_command_log\n")
            self.assertEqual(0, result.returncode, result.stderr)
            kept = log.read_bytes()
            self.assertTrue(kept.startswith(b"banner\n"))
            self.assertLess(len(kept), 66_000)
            self.assertIn(b"[termux/log] this log reached 195 KiB and was trimmed", kept)
            self.assertEqual(200_007, (Path(directory) / "start-cradle.log.1").stat().st_size)
            # Under the cap nothing changes.
            before = log.read_bytes()
            self.run_bash(function("cap_command_log") + f"\nwork_log='{log}' command_log_cap=100000\ncap_command_log\n")
            self.assertEqual(before, log.read_bytes())

    def test_the_environment_banners_run_anywhere_and_hide_credentials(self):
        body = (function("termux_banner") + "\n" + function("guest_banner") + "\n"
                + "trace_on=1 active=/nonexistent script_dir=/nonexistent app=/nonexistent\n"
                + "termux_banner relay-only 'https://user:pw@example.com/?key=secret'\nguest_banner start\n")
        result = self.run_bash(body)
        self.assertEqual(0, result.returncode, result.stderr)
        lines = result.stderr.splitlines()
        self.assertTrue(all(LINE.match(line) for line in lines), result.stderr)
        for expected in ("[termux/env] setup.sh relay-only https://<user>@example.com/?<removed>", "[termux/env] Android:",
                         "[termux/env] kernel:", "[termux/env] CPU:", "[termux/env] memory:", "[termux/env] storage:",
                         "[termux/env] limits:", "[termux/env] PATH=", "[termux/env] guest command: start"):
            self.assertIn(expected, result.stderr)
        self.assertNotIn("pw@", result.stderr)
        self.assertNotIn("secret", result.stderr)
        # The guest banner reads files only: under proot every program start is slow.
        self.assertNotRegex(function("guest_banner"), r"\$\((?!\s*\[\[)(?!ulimit)(?!umask)")


if __name__ == "__main__":
    unittest.main()
