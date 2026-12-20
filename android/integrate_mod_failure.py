import sys
from pathlib import Path


def integrate(root):
    path = root / "Android/launcher/app/src/main/java/jp/cradle/link/MainActivity.java"
    text = path.read_text(encoding="utf-8")
    anchor = '            reportError("MOD_APPLY", detail.length() > 2000 ? detail.substring(detail.length() - 2000) : detail);'
    if text.count(anchor) != 1 or "SentryModFailure.capture(" in text:
        raise ValueError("MOD failure reporting input does not match expected structure")
    text = text.replace(anchor, '            SentryModFailure.capture(result.getString("stdout", "") + "\\n" + result.getString("stderr", ""), exitCode, errorCode, restoringResult);\n' + anchor, 1)
    path.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    integrate(Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd())
