import os
import shutil
import subprocess
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class Receiver(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_POST(self):
        self.server.messages.append(self.rfile.read(int(self.headers["Content-Length"])))
        self.send_response(429)
        self.send_header("Retry-After", "3")
        self.send_header("X-Sentry-Rate-Limits", "4:error:organization")
        self.end_headers()


class NativeHttpTest(unittest.TestCase):
    def test_jni_transport_forwards_body_headers_and_failure(self):
        jdk = Path(os.environ.get("JAVA_HOME", "/workspace/tools/jdk17"))
        compiler = shutil.which("c++")
        header = Path(os.environ.get("SENTRY_NATIVE_INCLUDE", "/tmp/redtide-native-stage/include"))
        if not (compiler and (jdk / "bin/javac").is_file() and (header / "sentry.h").is_file()):
            self.skipTest("JDK, C++ compiler, and Sentry native header required")
        with tempfile.TemporaryDirectory() as directory, ThreadingHTTPServer(("127.0.0.1", 0), Receiver) as server:
            root = Path(directory)
            server.messages = []
            worker = threading.Thread(target=server.serve_forever)
            worker.start()
            try:
                java = root / "test/NativeHttpTest.java"
                java.parent.mkdir()
                java.write_text('package test; import java.nio.file.*; public class NativeHttpTest { static {System.loadLibrary("httpfixture");} static native int send(String u, byte[] b, String f); public static void main(String[] a) throws Exception { byte[] b = new byte[]{0,1,2,0,99}; Path p = Files.createTempFile("body", ".bin"); Files.write(p,b); if (send(a[0], b, null) != 429 || send(a[0], b, p.toString()) != 429 || send("http://127.0.0.1:1/",b,null) != 0 || send("http://localhost/",b,null) != 0) throw new AssertionError(); Files.delete(p); } }')
                subprocess.run([str(jdk / "bin/javac"), "-d", str(root), str(java)], check=True)
                subprocess.run([compiler, "-std=c++20", "-shared", "-fPIC", "-pthread", "-DREDTIDE_SENTRY_TEST_HTTP", "-I", str(jdk / "include"), "-I", str(jdk / "include/linux"), "-I", str(header), "-I", str(ROOT / "android"), str(ROOT / "android/redtide_sentry_http.cpp"), str(ROOT / "test/native_http_fixture.cpp"), "-o", str(root / "libhttpfixture.so")], check=True)
                subprocess.run([str(jdk / "bin/java"), "-Djava.library.path=" + str(root), "-cp", str(root), "test.NativeHttpTest", f"http://127.0.0.1:{server.server_port}/envelope"], check=True, timeout=20)
                self.assertEqual(server.messages, [bytes([0, 1, 2, 0, 99])] * 2)
            finally:
                server.shutdown()
                worker.join()


if __name__ == "__main__":
    unittest.main()
