from __future__ import annotations

import json
import os
import re
import sys
from urllib.parse import parse_qsl
from mitmproxy import http

# The region comes from the package id in the config path, not from a fixed package list: store builds of the same
# region (Google Play adds ".gplay.", JP's uses the herogame publisher) differ only in the id's prefix, and an
# exact match silently left those clients on the official servers. The host only has to be a Kuro CDN domain.
DOMAINS = ("pgr-game.com", "kurogame.com")
PATCH_DOMAINS = ("pgr-game.com", "kurogame.com", "kurogame.net")
PACKAGE = (
    r"com\.(?:kurogame|herogame)\.(?:gplay\.)?"
    r"(?:punishing\.grayraven\.(?P<region>en|jp|tw|kr)|haru\.(?P<cn>kuro|hero))"
)
VERSION = r"\d+(?:\.\d+)+"
PATH = re.compile(
    rf"^/prod/client/config/(?:[A-Za-z0-9_-]+/)?(?P<package>{PACKAGE})/{VERSION}/android/config\.tab$"
)
# Same request shape with any package id: lets us report clients we did not recognise instead of ignoring them.
CONFIG_PATH = re.compile(
    rf"^/prod/client/config/(?:[A-Za-z0-9_-]+/)?(?P<package>[^/]+)/{VERSION}/android/config\.tab$"
)
JP_PRELOAD_PATCH_PATH = re.compile(
    r"^/prod/client/patch/(?:[A-Za-z0-9_-]+/)?"
    r"com\.(?:kurogame|herogame)\.(?:gplay\.)?punishing\.grayraven\.jp/4\.9\.0/android/Release/"
    r"(?P<file>LastBuildVersion|Client2Cdn)\.json$"
)
JP_PRELOAD_BASE_SVN = "1824259"
JP_PRELOAD_TARGET_SVN = "1829549"
JP_PRELOAD_VERSION = "7.0.3"
JP_PRELOAD_EXTRA_SVNS = ("1786902", "1790090", "1822914", "1829549")
KEY = re.compile(r"^(?:Channel)?ServerListStr(?:[._-]\d+(?:[._]\d+)*)?$")
URL = re.compile(r"https?://[^\s#|;\t\r\n]+")
reported: set[str] = set()

SDK_PACKAGES = {
    "com.kurogame.haru.hero": ("cn", "and"),
    "com.kurogame.haru.kuro": ("cn", "and"),
    "com.kurogame.gplay.punishing.grayraven.en": ("global", "android"),
    "com.kurogame.punishing.grayraven.en": ("global", "android"),
    "com.herogame.gplay.punishing.grayraven.jp": ("global", "android"),
    "com.kurogame.punishing.grayraven.jp": ("global", "android"),
    "com.herogame.gplay.punishing.grayraven.tw": ("global", "android"),
    "com.kurogame.punishing.grayraven.tw": ("global", "android"),
    "com.herogame.gplay.punishing.grayraven.kr": ("global", "android"),
    "com.kurogame.punishing.grayraven.kr": ("global", "android"),
}
SDK_HOSTS = {
    "sdkapi.kurogame.com": "cn", "sdkapi.kurogame.xyz": "cn",
    "sdkapi.kurogame-service.com": "global", "sdkapi.kurogame-service.xyz": "global",
}
SDK_PATHS = {
    "/sdkcom/v2/sys/conf.lg",
    "/sdkcom/v2/login/accLogin.lg", "/sdkcom/v2/login/emailPwd.lg",
    "/sdkcom/v2/login/auto.lg", "/sdkcom/v2/auth/getToken.lg",
}


def request(flow: http.HTTPFlow) -> None:
    req = flow.request
    if os.environ.get("CRADLE_RELAY_MODE") != "local" or os.environ.get("CRADLE_PUBLIC_SERVER", ""):
        return
    if req.scheme.lower() != "http" or req.host.lower() not in SDK_HOSTS:
        return
    path, _, query = req.path.partition("?")
    if path not in SDK_PATHS:
        return
    try:
        if req.port != 80 or req.method.upper() not in ("GET", "POST"):
            raise ValueError()
        if path != "/sdkcom/v2/sys/conf.lg" and req.method.upper() != "POST":
            raise ValueError()
        if any(re.search(r"authorization|cookie|token|secret|credential|api[-_]?key|session|password", key, re.I) for key in req.headers):
            raise ValueError()
        body = req.raw_content or b""
        if len(body) > 16384 or len(query) > 16384:
            raise ValueError()
        if req.method.upper() == "GET" and body:
            raise ValueError()
        content_type = req.headers.get("content-type", "")
        if req.method.upper() == "POST" and content_type.split(";", 1)[0].strip().lower() != "application/x-www-form-urlencoded":
            raise ValueError()
        encoded = [query, body.decode("utf-8", "strict")]
        values = {}
        for part in encoded:
            if re.search(r"%(?![0-9a-fA-F]{2})", part):
                raise ValueError()
            for key, value in parse_qsl(part, keep_blank_values=True, strict_parsing=True, encoding="utf-8", errors="strict", max_num_fields=128):
                if key in values or any(ord(ch) < 32 or ord(ch) == 127 for ch in key + value):
                    raise ValueError()
                values[key] = value
        client = SDK_PACKAGES.get(values.get("pkg"))
        if client is None or client[0] != SDK_HOSTS[req.host.lower()] or values.get("os", "").lower() != client[1]:
            raise ValueError()
        if (path.endswith("/accLogin.lg") and client[0] != "cn"
                or path.endswith("/emailPwd.lg") and client[0] != "global"):
            raise ValueError()
    except (ValueError, UnicodeError):
        return
    req.host = "127.0.0.1"
    req.port = 8080
    req.headers["host"] = "127.0.0.1:8080"


def _config_request(request: http.Request) -> re.Match[str] | None:
    if request.scheme.lower() != "http" or request.method.upper() != "GET":
        return None
    host = request.host.rstrip(".").lower()
    if not any(host == domain or host.endswith("." + domain) for domain in DOMAINS):
        return None
    return CONFIG_PATH.fullmatch(request.path.split("?", 1)[0])


def gate_base() -> str:
    return os.environ.get("CRADLE_PUBLIC_SERVER", "").rstrip("/") or "http://127.0.0.1:8080"


def region(request: http.Request) -> str | None:
    if _config_request(request) is None:
        return None
    match = PATH.fullmatch(request.path.split("?", 1)[0])
    if match is None:
        return None
    return match.group("region") or "cn"


def report_unrecognised(request: http.Request) -> None:
    """A PGR config request whose package id is not a known region: log it once so relay.log shows why nothing was redirected."""
    match = _config_request(request)
    if match is None or region(request) is not None or match.group("package") in reported:
        return
    reported.add(match.group("package"))
    print(f"relay: unrecognised client package {match.group('package')!r} on {request.host}; not redirected", file=sys.stderr, flush=True)


def _jp_preload_patch_file(request: http.Request) -> str | None:
    if request.scheme.lower() != "http" or request.method.upper() != "GET":
        return None
    host = request.host.rstrip(".").lower()
    if not any(host == domain or host.endswith("." + domain) for domain in PATCH_DOMAINS):
        return None
    match = JP_PRELOAD_PATCH_PATH.fullmatch(request.path.split("?", 1)[0])
    return match.group("file") if match else None


def _rewrite_jp_preload_patch_json(kind: str, body: bytes) -> bytes | None:
    try:
        data = json.loads(body.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError):
        return None
    if not isinstance(data, dict):
        return None
    if kind == "LastBuildVersion":
        order = data.get("VersionOrder")
        paths = data.get("VersionPath")
        if not isinstance(order, list) or not isinstance(paths, dict) or JP_PRELOAD_TARGET_SVN in order:
            return None
        base_entry = paths.get(JP_PRELOAD_BASE_SVN) or next(iter(paths.values()), None)
        if not isinstance(base_entry, dict):
            return None
        data["LeastVersionFile"] = JP_PRELOAD_TARGET_SVN
        for svn in JP_PRELOAD_EXTRA_SVNS:
            if svn not in order:
                order.append(svn)
            paths.setdefault(svn, dict(base_entry))
        return json.dumps(data, ensure_ascii=False, indent=2).encode("utf-8")
    if kind == "Client2Cdn":
        if JP_PRELOAD_TARGET_SVN in data:
            return None
        base_entry = data.get(JP_PRELOAD_BASE_SVN)
        if not isinstance(base_entry, dict):
            return None
        for svn in JP_PRELOAD_EXTRA_SVNS:
            if svn not in data:
                entry = dict(base_entry)
                entry["SvnVersion"] = svn
                entry["PatchVersion"] = JP_PRELOAD_VERSION
                data[svn] = entry
        return json.dumps(data, ensure_ascii=False, indent=2).encode("utf-8")
    return None


def _apply_jp_preload_config(lines: list[str]) -> tuple[list[str], bool]:
    values: dict[str, str] = {}
    for line in lines:
        cols = line.rstrip("\r\n").split("\t", 3)
        if len(cols) >= 3:
            values[cols[0]] = cols[2]
    if (
        values.get("ApplicationVersion") != "4.9.0"
        or values.get("PreloadEnable") != "1"
        or values.get("PreloadSvnVersion") != JP_PRELOAD_TARGET_SVN
        or values.get("LeastVersionFile") == JP_PRELOAD_TARGET_SVN
    ):
        return lines, False
    preload_ver = values.get("PreloadVersion") or JP_PRELOAD_VERSION
    preload_sha = values.get("PreloadSha") or ""
    preload_size = values.get("PreloadSize") or ""
    if not preload_sha:
        return lines, False
    overrides = {
        "DocumentVersion": preload_ver,
        "LeastVersionFile": JP_PRELOAD_TARGET_SVN,
        "IndexSha1": preload_sha,
        "PrimaryCdns": f"{gate_base()}/prod",
        "SecondaryCdns": "http://prod-jpcdn-ak.pgr-game.com/prod",
    }
    if preload_size:
        overrides["IndexSize"] = preload_size
    seen: set[str] = set()
    output: list[str] = []
    eol = "\r\n" if any(line.endswith("\r\n") for line in lines) else "\n"
    for line in lines:
        content = line.rstrip("\r\n")
        suffix = line[len(content):]
        cols = content.split("\t", 3)
        if len(cols) >= 3 and cols[0] == "PreloadSha":
            continue
        if len(cols) >= 3 and cols[0] in overrides:
            cols[2] = overrides[cols[0]]
            seen.add(cols[0])
            line = "\t".join(cols) + suffix
        output.append(line)
    if preload_size and "IndexSize" not in seen:
        if output and not output[-1].endswith(("\r\n", "\n")):
            output[-1] += eol
        output.append(f"IndexSize\tint\t{preload_size}{eol}")
    return output, True


def response(flow: http.HTTPFlow) -> None:
    if flow.response is None or not 200 <= flow.response.status_code < 300:
        return
    patch_kind = _jp_preload_patch_file(flow.request)
    if patch_kind is not None:
        rewritten = _rewrite_jp_preload_patch_json(patch_kind, flow.response.get_content(strict=True))
        if rewritten is not None:
            flow.response.content = rewritten
        return
    name = region(flow.request)
    if name is None:
        report_unrecognised(flow.request)
        return
    try:
        lines = flow.response.get_content(strict=True).decode("utf-8").splitlines(keepends=True)
    except UnicodeDecodeError:
        return
    gate = f"{gate_base()}/api/Login/Login-{name}-android"
    changed = False
    output: list[str] = []
    for line in lines:
        content = line.rstrip("\r\n")
        suffix = line[len(content):]
        columns = content.split("\t", 3)
        if len(columns) >= 3 and KEY.fullmatch(columns[0]) and URL.search(columns[2]):
            columns[2] = URL.sub(gate, columns[2])
            line = "\t".join(columns) + suffix
            changed = True
        output.append(line)
    if name == "jp":
        output, preload_changed = _apply_jp_preload_config(output)
        changed = changed or preload_changed
    if changed:
        flow.response.content = "".join(output).encode("utf-8")
