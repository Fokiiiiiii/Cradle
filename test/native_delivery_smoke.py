import argparse
import gzip
import json
import os
import signal
import subprocess
import tempfile
import threading
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path


FIXTURE = """
#include <sentry.h>
#include <signal.h>
#include <stdio.h>
#include <string.h>
#include <sys/resource.h>

int main(int argc, char **argv) {
    if (argc != 4 || strcmp(SENTRY_SDK_VERSION, "0.17.8") != 0) return 2;
    struct rlimit limit = {0, 0};
    if (setrlimit(RLIMIT_CORE, &limit) != 0) return 3;
    char dsn[128];
    snprintf(dsn, sizeof(dsn), "http://fixture@127.0.0.1:%s/1", argv[2]);
    sentry_options_t *opts = sentry_options_new();
    sentry_options_set_dsn(opts, dsn);
    sentry_options_set_database_path(opts, argv[1]);
    sentry_options_set_auto_session_tracking(opts, 0);
    if (sentry_init(opts) != 0) return 4;
    if (strcmp(argv[3], "crash") == 0) raise(SIGBUS);
    return sentry_close();
}
"""


class Receiver(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
        body = self.rfile.read(int(self.headers['Content-Length']))
        if self.headers.get('Content-Encoding') == 'gzip':
            body = gzip.decompress(body)
        for line in body.splitlines():
            try:
                item = json.loads(line)
            except (UnicodeDecodeError, ValueError):
                continue
            if isinstance(item, dict) and any(
                error.get('type') == 'SIGBUS' for error in item.get('exception', {}).get('values', [])
            ):
                self.server.received.set()
        self.send_response(200)
        self.end_headers()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('include', type=Path)
    parser.add_argument('library', type=Path)
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as temporary, HTTPServer(('127.0.0.1', 0), Receiver,
                                                                bind_and_activate=False) as receiver:
        root = Path(temporary)
        source = root / 'fixture.c'
        source.write_text(FIXTURE)
        library = args.library.resolve()
        program = root / 'fixture'
        subprocess.run(['cc', '-I', str(args.include), str(source), '-L', str(library), '-lsentry',
                        f'-Wl,-rpath,{library}', '-o', str(program)], check=True)
        receiver.server_bind()
        receiver.received = threading.Event()
        command = [str(program), str(root / 'database'), str(receiver.server_address[1])]
        env = dict(os.environ, NO_PROXY='127.0.0.1', no_proxy='127.0.0.1')
        crash = subprocess.run([*command, 'crash'], cwd=root, env=env, timeout=20)
        if crash.returncode != -signal.SIGBUS:
            raise RuntimeError(f'Expected SIGBUS, got {crash.returncode}')
        receiver.server_activate()
        worker = threading.Thread(target=receiver.serve_forever)
        worker.start()
        try:
            subprocess.run([*command, 'recover'], cwd=root, env=env, timeout=20, check=True)
            if not receiver.received.wait(5):
                raise RuntimeError('No SIGBUS event received after restart')
        finally:
            receiver.shutdown()
            worker.join()


if __name__ == '__main__':
    main()
