import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


class JniBootstrapTest(unittest.TestCase):
    def test_xlua_lookup_monitor_uses_symbols_and_is_rate_limited(self):
        source = (ROOT / "android/redtide_sentry_jni.cpp").read_text(encoding="utf-8")
        self.assertIn('dlsym(handle, "obj_indexer")', source)
        self.assertIn('dlsym(handle, "lua_type")', source)
        self.assertIn('dlsym(handle, "lua_tolstring")', source)
        self.assertIn("redtide::install_inline_hook(target", source)
        self.assertIn("XLua obj_indexer lookup", source)
        self.assertIn("250000000ULL", source)
        self.assertIn("XLua lookup monitoring unavailable; game continues", source)

    def test_jni_failures_do_not_escape_to_game(self):
        java_home = Path(os.environ.get("JAVA_HOME", "/workspace/tools/jdk17"))
        java = java_home / "bin/java"
        javac = java_home / "bin/javac"
        compiler = shutil.which("c++")
        if not (java.is_file() and javac.is_file() and compiler):
            self.skipTest("JDK and C++ compiler are required")
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            sources = {
                "android/app/Application.java": "package android.app; public class Application {}",
                "android/app/ActivityThread.java": "package android.app; public class ActivityThread { public static Application app; public static Application currentApplication() { return app; } }",
                "test/NativeTest.java": "package test; import android.app.*; public class NativeTest { static { System.loadLibrary(\"bootstraptest\"); } static native boolean run(); public static void main(String[] args) { if (run()) throw new AssertionError(); ActivityThread.app = new Application(); if (run()) throw new AssertionError(); if (run()) throw new AssertionError(); } }",
            }
            for name, body in sources.items():
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(body, encoding="utf-8")
            bridge = root / "bridge.cpp"
            bridge.write_text('#include <jni.h>\n#include "redtide_sentry_jni.hpp"\nextern "C" JNIEXPORT jboolean JNICALL Java_test_NativeTest_run(JNIEnv* env, jclass) { JavaVM* vm = nullptr; return env->GetJavaVM(&vm) == JNI_OK && redtide_sentry_initialize(vm) ? JNI_TRUE : JNI_FALSE; }\n')
            subprocess.run([str(javac), "-d", str(root), *(str(root / name) for name in sources)], check=True)
            sentry_include = Path(os.environ.get("SENTRY_NATIVE_INCLUDE", "/tmp/redtide-native-stage/include"))
            if not (sentry_include / "sentry.h").is_file():
                self.skipTest("Sentry native header required")
            subprocess.run([compiler, "-std=c++20", "-fPIC", "-shared", "-DREDTIDE_SENTRY_TEST_CONFIG", "-I", str(java_home / "include"), "-I", str(java_home / "include/linux"), "-I", str(sentry_include), "-I", str(ROOT / "android"), str(bridge), str(ROOT / "android/redtide_sentry_jni.cpp"), str(ROOT / "android/redtide_sentry_http.cpp"), "-ldl", "-o", str(root / "libbootstraptest.so")], check=True)
            subprocess.run([str(java), "-Djava.library.path=" + str(root), "-cp", str(root), "test.NativeTest"], check=True)


if __name__ == "__main__":
    unittest.main()
