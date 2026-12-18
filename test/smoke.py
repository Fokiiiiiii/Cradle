"""Runs Smoke against a local fake ingest and checks what the server overlay sends."""
import gzip
import http.server
import os
import pathlib
import subprocess
import threading

received = []


class Ingest(http.server.BaseHTTPRequestHandler):
    def do_POST(self):
        body = self.rfile.read(int(self.headers["Content-Length"]))
        received.append(gzip.decompress(body) if self.headers.get("Content-Encoding") == "gzip" else body)
        self.send_response(200)
        self.end_headers()

    def log_message(self, *args):
        pass


server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Ingest)
threading.Thread(target=server.serve_forever, daemon=True).start()
environment = dict(os.environ, SENTRY_DSN_SERVER=f"http://key@127.0.0.1:{server.server_port}/1",
                   SENTRY_RELEASE="smoke-release", SENTRY_ENVIRONMENT="smoke-env")
project = pathlib.Path(__file__).parent
build = subprocess.run(["dotnet", "build", str(project)], env=environment, capture_output=True, text=True, timeout=600)
assert build.returncode == 0, build.stdout + build.stderr
revision_file = project / "bin/Debug/net8.0/server-revision"
revision = "a1" * 20
revision_file.write_text(revision + "\n", encoding="ascii")
run = subprocess.run(["dotnet", "run", "--project", str(project), "--no-build"],
                     env=environment, capture_output=True, text=True, timeout=600)
sent = b"".join(received)
assert run.returncode == 0, run.stdout + run.stderr
assert revision.encode() in sent and b"smoke-release" not in sent, sent
assert b"InvalidOperationException" in sent and b"ArgumentOutOfRangeException" in sent, sent
assert b"LoginRequest" in sent and b"payload_length" in sent, sent
source = (project / "Smoke.cs").read_text().splitlines()
inner_line = next(i for i, line in enumerate(source, 1) if 'throw new ArgumentOutOfRangeException("private-inner-payload")' in line)
outer_line = next(i for i, line in enumerate(source, 1) if 'throw new InvalidOperationException("private-password-payload", inner)' in line)
assert b"Smoke.cs" in sent and f'"lineno":{inner_line}'.encode() in sent and f'"lineno":{outer_line}'.encode() in sent, sent
assert sent.count(b"Server logged an error") == 1, sent
assert b"private-password-payload" not in sent and b"private-inner-payload" not in sent and b"secret-log-payload" not in sent, sent
for secret in (b"private-user-scope", b"private-extra-scope", b"private-tag-scope", b"private-breadcrumb-scope", b"private-packet-scope", b"private-request-scope"):
    assert secret not in sent, sent
received.clear()
payload = subprocess.run(["dotnet", "run", "--project", str(project), "--no-build"],
                         env=dict(environment, SMOKE_PAYLOAD_EVENT="1"), capture_output=True, text=True, timeout=600)
payload_sent = b"".join(received)
assert payload.returncode == 0, payload.stdout + payload.stderr
assert b"recent_packets" in payload_sent and b"StageId" in payload_sent and b"StageRequest" in payload_sent, payload_sent
assert b"private-payload-token" not in payload_sent and b"private-payload-error" not in payload_sent, payload_sent
received.clear()
selftest = subprocess.run(["dotnet", "run", "--project", str(project), "--no-build"],
                          env=dict(environment, SMOKE_PAYLOAD_TEST="1"), capture_output=True, text=True, timeout=600)
assert selftest.returncode == 0, selftest.stdout + selftest.stderr
assert not received
received.clear()
deep = subprocess.run(["dotnet", "run", "--project", str(pathlib.Path(__file__).parent), "--no-build"],
                      env=dict(environment, SMOKE_DEEP="1"), capture_output=True, text=True, timeout=600)
deep_sent = b"".join(received)
assert deep.returncode == 0, deep.stdout + deep.stderr
assert deep_sent.count(b'"type":"System.Exception"') == 8, deep_sent
assert b"private-deep-payload" not in deep_sent, deep_sent
received.clear()
crash = subprocess.run(["dotnet", "run", "--project", str(pathlib.Path(__file__).parent), "--no-build"],
                       env=dict(environment, SMOKE_CRASH="1"), capture_output=True, text=True, timeout=600)
crash_sent = b"".join(received)
assert crash.returncode != 0, crash.stdout + crash.stderr
assert b"ArgumentException" in crash_sent and b"Smoke.cs" in crash_sent, crash_sent
assert b"private-crash-payload" not in crash_sent, crash_sent
assert revision.encode() in crash_sent and b"smoke-env" in crash_sent, crash_sent
revision_file.write_text("private-invalid-revision", encoding="ascii")
received.clear()
invalid = subprocess.run(["dotnet", "run", "--project", str(project), "--no-build"],
                         env=environment, capture_output=True, text=True, timeout=600)
invalid_sent = b"".join(received)
assert invalid.returncode == 0, invalid.stdout + invalid.stderr
assert b"private-invalid-revision" not in invalid_sent and b"smoke-release" in invalid_sent, invalid_sent
revision_file.unlink()
print("ok")
