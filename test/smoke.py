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
environment = dict(os.environ, SENTRY_DSN_SERVER=f"http://key@127.0.0.1:{server.server_port}/1")
run = subprocess.run(["dotnet", "run", "--project", str(pathlib.Path(__file__).parent)],
                     env=environment, capture_output=True, text=True, timeout=600)
sent = b"".join(received)
assert "smoke-error-line" in run.stdout, run.stdout + run.stderr
assert b"smoke-error-line" in sent, "the logged error was not sent"
assert b"smoke-crash" in sent, "the unhandled exception was not sent"
assert b"smoke-info-line" not in sent, "an INFO line was sent"
print("ok")
