import gzip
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
        body = self.rfile.read(int(self.headers["Content-Length"]))
        if self.headers.get("Content-Encoding") == "gzip":
            body = gzip.decompress(body)
        self.server.messages.append(body)
        self.send_response(200)
        self.end_headers()


class NativeSentryReplayTest(unittest.TestCase):
    def test_sigbus_is_replayed_to_custom_http_transport(self):
        jdk = Path(os.environ.get("JAVA_HOME", "/workspace/tools/jdk17"))
        header = Path(os.environ.get("SENTRY_NATIVE_INCLUDE", "/tmp/redtide-native-stage/include"))
        sdk = Path(os.environ.get("SENTRY_NATIVE_HOST_LIB", "/tmp/cradle-sdk-delivery/build"))
        compiler = shutil.which("c++")
        if not (compiler and (jdk / "bin/javac").is_file() and (header / "sentry.h").is_file() and (sdk / "libsentry.so").is_file()):
            self.skipTest("JDK, C++ compiler, and Sentry native SDK required")
        with tempfile.TemporaryDirectory() as directory, ThreadingHTTPServer(("127.0.0.1", 0), Receiver, bind_and_activate=False) as server:
            root = Path(directory)
            sources = {
                "android/app/Application.java": "package android.app; import java.io.File; public class Application { public File getFilesDir() { return new File(System.getenv(\"REDTIDE_TEST_DIR\")); } }",
                "android/app/ActivityThread.java": "package android.app; public class ActivityThread { public static Application currentApplication() { return new Application(); } }",
                "test/NativeSentryFixture.java": "package test; public class NativeSentryFixture { static { System.loadLibrary(\"nativefixture\"); } static native boolean initialize(); static native void crash(); public static void main(String[] args) throws Exception { if (!initialize()) throw new AssertionError(\"initialize\"); if (args[0].equals(\"crash\")) crash(); Thread.sleep(2500); } }",
            }
            for name, content in sources.items():
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(content, encoding="utf-8")
            subprocess.run([str(jdk / "bin/javac"), "-d", str(root), *(str(root / name) for name in sources)], check=True)
            subprocess.run([compiler, "-std=c++20", "-shared", "-fPIC", "-pthread", "-DREDTIDE_SENTRY_TEST_CONFIG", "-DREDTIDE_SENTRY_TEST_HTTP", "-I", str(jdk / "include"), "-I", str(jdk / "include/linux"), "-I", str(header), "-I", str(ROOT / "android"), str(ROOT / "android/redtide_sentry_http.cpp"), str(ROOT / "android/redtide_sentry_jni.cpp"), str(ROOT / "test/native_sentry_fixture.cpp"), "-ldl", "-o", str(root / "libnativefixture.so")], check=True)
            server.server_bind()
            server.messages = []
            env = dict(os.environ, LD_LIBRARY_PATH=str(sdk), REDTIDE_TEST_DIR=str(root), REDTIDE_SENTRY_TEST_DSN=f"http://fixture@127.0.0.1:{server.server_port}/1", REDTIDE_SENTRY_TEST_RELEASE="redtide-test", NO_PROXY="127.0.0.1", no_proxy="127.0.0.1")
            command = [str(jdk / "bin/java"), "-XX:-CreateCoredumpOnCrash", "-XX:ErrorFile=" + str(root / "hs_err.log"), "-Djava.library.path=" + str(root), "-cp", str(root), "test.NativeSentryFixture"]
            crash = subprocess.run(command + ["crash"], env=env, cwd=root, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=20)
            self.assertNotEqual(crash.returncode, 0)
            server.server_activate()
            worker = threading.Thread(target=server.serve_forever)
            worker.start()
            try:
                subprocess.run(command + ["recover"], env=env, cwd=root, check=True, timeout=20, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
                self.assertTrue(any(b"SIGBUS" in body and b"redtide-test" in body for body in server.messages), "SIGBUS event was not replayed")
            finally:
                server.shutdown()
                worker.join()


if __name__ == "__main__":
    unittest.main()
