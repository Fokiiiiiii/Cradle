import json
import os
import re
import subprocess
import sys
from pathlib import Path
from urllib.parse import urlsplit


def generate(root):
    dsn = os.environ.get("SENTRY_DSN_REDTIDE", "").strip()
    ref = os.environ.get("OVERLAY_REF", "FETCH_HEAD")
    parsed = urlsplit(dsn)
    if (parsed.scheme != "https" or not parsed.hostname or not parsed.username or parsed.password
            or parsed.query or parsed.fragment or not re.fullmatch(r"/[A-Za-z0-9_./-]+/[0-9]+|/[0-9]+", parsed.path)
            or any(ord(ch) < 33 or ord(ch) > 126 for ch in dsn)):
        raise ValueError("invalid native Sentry configuration")
    main = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
    overlay = subprocess.check_output(["git", "rev-parse", ref], cwd=root, text=True).strip()
    if not all(re.fullmatch(r"[0-9a-f]{40}", value) for value in (main, overlay)):
        raise ValueError("invalid build revision")
    output = root / "Android/redtide/src/redtide_sentry_config.h"
    if output.exists():
        raise ValueError("native Sentry configuration already exists")
    release = "redtide@" + main + "+" + overlay
    output.write_text("#pragma once\n#define REDTIDE_SENTRY_DSN " + json.dumps(dsn) + "\n#define REDTIDE_SENTRY_RELEASE " + json.dumps(release) + "\n", encoding="ascii")


if __name__ == "__main__":
    generate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
