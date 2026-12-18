import argparse
import hashlib
import os
from pathlib import Path
import shutil
import struct
import tempfile
import zipfile

AAR_SHA256 = '8ed87887aeee3fc4288f495177771111bd95071d36ab5903c64846d9b413020f'
HEADER_SHA256 = 'd2d55db53a3c2f1e475106d23199abe25ad9dda58de5c88d3b3f538c22c41489'
LIBRARY_SHA256 = '7357059c219d42e6f0a28c2ba2c0564abbeefcd791031d289d343bc40804469e'


def digest(data):
    return hashlib.sha256(data).hexdigest()


def extract(aar, output, hashes=(AAR_SHA256, HEADER_SHA256, LIBRARY_SHA256)):
    aar = Path(aar)
    output = Path(output)
    if output.exists():
        raise ValueError('output already exists')
    if aar.stat().st_size > 32 * 1024 * 1024:
        raise ValueError('AAR too large')
    data = aar.read_bytes()
    if digest(data) != hashes[0]:
        raise ValueError('AAR SHA-256 mismatch')
    with zipfile.ZipFile(aar) as archive:
        files = []
        for name, maximum in [('jni/include/sentry.h', 1024 * 1024), ('jni/arm64-v8a/libsentry.so', 16 * 1024 * 1024)]:
            matches = [x for x in archive.infolist() if x.filename == name]
            if len(matches) != 1 or matches[0].file_size == 0 or matches[0].file_size > maximum:
                raise ValueError('invalid artifact entry')
            files.append(archive.read(matches[0]))
    header, library = files
    if digest(header) != hashes[1] or digest(library) != hashes[2]:
        raise ValueError('artifact SHA-256 mismatch')
    if len(library) < 64 or library[:7] != b'\x7fELF\x02\x01\x01' or struct.unpack_from('<HH', library, 16) != (3, 183):
        raise ValueError('invalid arm64 ELF')
    phoff = struct.unpack_from('<Q', library, 32)[0]
    phentsize, phnum = struct.unpack_from('<HH', library, 54)
    if phentsize < 56 or not phnum or phoff + phentsize * phnum > len(library):
        raise ValueError('truncated ELF')
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        stage = Path(tmp) / 'stage'
        (stage / 'include').mkdir(parents=True)
        (stage / 'lib/arm64-v8a').mkdir(parents=True)
        (stage / 'include/sentry.h').write_bytes(header)
        (stage / 'lib/arm64-v8a/libsentry.so').write_bytes(library)
        shutil.move(str(stage), output)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--aar', required=True)
    parser.add_argument('--output', required=True)
    args = parser.parse_args()
    extract(args.aar, args.output)


if __name__ == '__main__':
    main()
