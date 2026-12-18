import importlib.util
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("native_symbols", Path(__file__).parents[1] / "android/native_symbols.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)


@unittest.skipUnless(all(shutil.which(tool) for tool in ("cc", "objcopy", "readelf", "addr2line")), "ELF tools unavailable")
class NativeSymbolsTests(unittest.TestCase):
    def test_generate_and_symbolize(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "fixture.c"
            source.write_text("int fixture(int value) { return value + 3; }\n")
            library = root / "fixture.so"
            subprocess.run(["cc", "-g", "-fPIC", "-shared", "-Wl,--build-id", str(source), "-o", str(library)], check=True)
            output = root / "output"
            native.generate([library], output, "objcopy", "readelf", "commit", "x86_64", "fixture")
            debug = output / "fixture.so.debug"
            binary = output / "fixture.so"
            manifest = json.loads((output / "manifest.json").read_text())
            self.assertEqual(native.build_id("readelf", library), native.verify_pair("readelf", binary, debug))
            self.assertEqual(native.digest(binary), manifest["libraries"][0]["binary_sha256"])
            self.assertEqual(native.digest(debug), manifest["libraries"][0]["debug_sha256"])
            symbols = subprocess.check_output(["nm", "-D", str(binary)], text=True)
            address = next(line.split()[0] for line in symbols.splitlines() if line.endswith(" fixture"))
            location = subprocess.check_output(["addr2line", "-e", str(debug), address], text=True)
            self.assertIn("fixture.c:1", location)
            with self.assertRaises(ValueError):
                native.generate([library], output, "objcopy", "readelf", "commit", "x86_64", "fixture")

    def test_mismatched_ids_and_missing_debug_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "fixture.c"
            libs = []
            for index in range(2):
                source.write_text(f"int fixture(void) {{ return {index}; }}\n")
                lib = root / f"fixture{index}.so"
                subprocess.run(["cc", "-g", "-fPIC", "-shared", "-Wl,--build-id", str(source), "-o", str(lib)], check=True)
                libs.append(lib)
            debug = root / "fixture.debug"
            subprocess.run(["objcopy", "--only-keep-debug", str(libs[0]), str(debug)], check=True)
            with self.assertRaisesRegex(ValueError, "do not match"):
                native.verify_pair("readelf", libs[1], debug)
            stripped = root / "stripped.so"
            subprocess.run(["objcopy", "--strip-all", str(libs[0]), str(stripped)], check=True)
            with self.assertRaisesRegex(ValueError, "debug information"):
                native.generate([stripped], root / "output", "objcopy", "readelf", "commit", "x86_64", "fixture")
            self.assertFalse((root / "output").exists())


if __name__ == "__main__":
    unittest.main()
