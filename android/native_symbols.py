import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import tempfile
from pathlib import Path


def run(*args):
    return subprocess.run(args, check=True, capture_output=True, text=True).stdout


def build_id(readelf, path):
    output = run(readelf, "-n", str(path))
    matches = re.findall(r"Build ID:\s*([0-9a-fA-F]+)", output)
    if len(matches) != 1:
        raise ValueError("ELF build ID is missing or ambiguous")
    return matches[0].lower()


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def verify_pair(readelf, binary, debug):
    identity = build_id(readelf, binary)
    if build_id(readelf, debug) != identity:
        raise ValueError("ELF build IDs do not match")
    sections = run(readelf, "-S", str(debug))
    if not re.search(r"\.debug_info(?:\s|$)", sections):
        raise ValueError("debug information is missing")
    return identity


def generate(inputs, output, objcopy, readelf, commit, abi, toolchain):
    if output.exists():
        raise ValueError("output already exists")
    if len({item.name for item in inputs}) != len(inputs):
        raise ValueError("duplicate ELF names")
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as folder:
        stage = Path(folder) / "symbols"
        stage.mkdir()
        entries = []
        for source in inputs:
            binary = stage / source.name
            debug = stage / (source.name + ".debug")
            shutil.copyfile(source, binary)
            original_id = build_id(readelf, source)
            run(objcopy, "--only-keep-debug", str(source), str(debug))
            run(objcopy, "--strip-all", str(binary))
            identity = verify_pair(readelf, binary, debug)
            if identity != original_id:
                raise ValueError("ELF build ID changed during processing")
            entries.append({"name": source.name, "build_id": identity,
                            "binary_sha256": digest(binary), "debug_sha256": digest(debug)})
        (stage / "manifest.json").write_text(json.dumps({"commit": commit, "abi": abi,
            "toolchain": toolchain, "libraries": entries}, sort_keys=True, indent=2) + "\n", encoding="utf-8")
        os.rename(stage, output)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--objcopy", required=True)
    parser.add_argument("--readelf", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--abi", required=True)
    parser.add_argument("--toolchain", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("inputs", nargs="+", type=Path)
    args = parser.parse_args()
    generate(args.inputs, args.output, args.objcopy, args.readelf, args.commit, args.abi, args.toolchain)


if __name__ == "__main__":
    main()
