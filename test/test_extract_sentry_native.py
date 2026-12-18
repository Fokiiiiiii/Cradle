import importlib.util
from pathlib import Path
import struct
import tempfile
import unittest
import warnings
import zipfile

spec = importlib.util.spec_from_file_location('native_extract', Path(__file__).parents[1] / 'android/extract_sentry_native.py')
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)


class ExtractTest(unittest.TestCase):
    def run_case(self, elf=None, duplicate=False, missing=False, mismatch=False, success=False):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            header = b'header'
            if elf is None:
                elf = bytearray(120)
                elf[:7] = b'\x7fELF\x02\x01\x01'
                struct.pack_into('<HH', elf, 16, 3, 183)
                struct.pack_into('<Q', elf, 32, 64)
                struct.pack_into('<HH', elf, 54, 56, 1)
                elf = bytes(elf)
            aar = root / 'sdk.aar'
            with warnings.catch_warnings():
                warnings.simplefilter('ignore')
                with zipfile.ZipFile(aar, 'w') as z:
                    z.writestr('jni/include/sentry.h', header)
                    if duplicate:
                        z.writestr('jni/include/sentry.h', header)
                    if not missing:
                        z.writestr('jni/arm64-v8a/libsentry.so', elf)
            hashes = (module.digest(aar.read_bytes()), module.digest(header), module.digest(elf))
            if mismatch:
                hashes = ('0' * 64, *hashes[1:])
            if success:
                module.extract(aar, root / 'out', hashes)
                self.assertEqual((root / 'out/include/sentry.h').read_bytes(), header)
                self.assertEqual((root / 'out/lib/arm64-v8a/libsentry.so').read_bytes(), elf)
            else:
                with self.assertRaises(ValueError):
                    module.extract(aar, root / 'out', hashes)
                self.assertFalse((root / 'out').exists())

    def test_valid(self): self.run_case(success=True)
    def test_duplicate(self): self.run_case(duplicate=True)
    def test_missing(self): self.run_case(missing=True)
    def test_hash(self): self.run_case(mismatch=True)
    def test_truncated(self): self.run_case(elf=b'\x7fELF\x02\x01\x01')
    def test_wrong_abi(self):
        data = bytearray(120)
        data[:7] = b'\x7fELF\x02\x01\x01'
        struct.pack_into('<HH', data, 16, 3, 62)
        self.run_case(elf=bytes(data))


if __name__ == '__main__':
    unittest.main()
