from __future__ import annotations

import hashlib
import json
import os
import re
import shlex
import shutil
import tempfile
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path
from urllib.parse import urlsplit
from urllib.request import urlopen

REGIONS = {
    "en": ("com.kurogame.punishing.grayraven.en", "clEoudH0zUSDQsQa",
           "prod-encdn-ak.pgr-game.com", "prod-encdn-aliyun.kurogame.net"),
    "jp": ("com.kurogame.punishing.grayraven.jp", "u6ubWH4wy50y8LDz",
           "prod-jpcdn-ak.pgr-game.com", "prod-jpcdn-aliyun.kurogame.net"),
    "cn": ("com.kurogame.haru.kuro", "tAWC541FSRl5WHwq",
           "prod-zspnsalicdn.kurogame.com", "prod-zspns-txcdn.kurogame.com"),
    "kr": ("com.kurogame.punishing.grayraven.kr", "vxUrzyBXEyY1L5T8",
           "prod-krcdn-ak.pgr-game.com", "prod-krcdn-aliyun.kurogame.net"),
    "tw": ("com.kurogame.punishing.grayraven.tw", "KaWGXt8A8wm5iqm5",
           "prod-twcdn-ak.pgr-game.com", "prod-twcdn-aliyun.kurogame.net"),
}
INDEX_LIMIT = 32 * 1024 * 1024
WORK_LIMIT = 20_000_000_000
DOWNLOAD_WORKERS = 24
SHARE = Path("/sdcard/Download/InfiniteLoop/cdn-stage")
FILE = re.compile(r"[A-Za-z0-9_-]+(?:\.[A-Za-z0-9_-]+)*")
SHA1 = re.compile(r"[a-fA-F0-9]{40}")


def report_progress(phase: str, done: int = 0, total: int = 0) -> None:
    line = f"CRADLE_PROGRESS {phase} {done} {total}"
    print(line, flush=True)
    job = os.environ.get("CRADLE_CDN_JOB", "")
    if not re.fullmatch(r"[0-9a-f]{32}", job):
        return
    path = Path.home() / ".cache" / "infinite-loop-logs" / f".cdn-{job}.progress"
    pending = path.with_suffix(".tmp")
    path.parent.mkdir(parents=True, exist_ok=True)
    pending.write_text(line + "\n", encoding="utf-8")
    os.replace(pending, path)


def report_count(phase: str, done: int, total: int) -> None:
    if done == total or done % max(1, total // 20) == 0:
        report_progress(phase, done, total)


@dataclass(frozen=True)
class Row:
    name: str
    sha: str
    size: int
    build: str
    flag: int


def index_rows(partner, detector: str, path: Path) -> dict[str, Row]:
    q = shlex.quote
    report = path.with_suffix(".rows")
    try:
        partner.run(f"{q(detector)} --index-rows {q(str(path))} > {q(str(report))}", verify_exit=True)
        if report.stat().st_size > INDEX_LIMIT:
            raise ValueError("Resource index report is too large")
        result = parse_rows(report.read_text(encoding="utf-8").splitlines())
        if not result:
            raise ValueError("Empty resource index")
        return result
    finally:
        report.unlink(missing_ok=True)


def parse_rows(lines: list[str]) -> dict[str, Row]:
    result = {}
    for line in lines:
        fields = line.split("\t")
        if len(fields) != 5:
            raise ValueError("Incomplete resource index report")
        name, sha, size, build, flag = fields
        if (not FILE.fullmatch(name) or not SHA1.fullmatch(sha)
                or not re.fullmatch(r"[0-9]{1,10}", build)
                or not size.isascii() or not size.isdecimal() or name in result):
            raise ValueError("Invalid resource index entry")
        result[name] = Row(name, sha.lower(), int(size), build, int(flag))
    return result


def sha_matches(path: Path, size: int, expected: str) -> bool:
    if not path.is_file() or path.stat().st_size != size:
        return False
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha1").hexdigest() == expected


def fetch(hosts: tuple[str, ...], path: str, bound: int, *,
          destination: Path | None = None, sha: str | None = None) -> bytes:
    failures = []
    if destination and sha and sha_matches(destination, bound, sha):
        return b""
    part = destination.with_suffix(destination.suffix + ".part") if destination else None
    for host in hosts:
        try:
            with urlopen(f"https://{host}/prod/{path}", timeout=18) as reply:
                if urlsplit(reply.geturl()).hostname not in hosts:
                    raise ValueError("CDN redirect is outside the official hosts")
                if part is None:
                    body = reply.read(bound + 1)
                    if len(body) > bound:
                        raise ValueError("CDN metadata is too large")
                    if sha and hashlib.sha1(body).hexdigest() != sha:
                        raise ValueError("CDN metadata SHA-1 mismatch")
                    return body
                digest = hashlib.sha1()
                written = 0
                with part.open("wb") as stream:
                    while chunk := reply.read(65536):
                        written += len(chunk)
                        if written > bound:
                            raise ValueError("CDN file exceeds the indexed size")
                        digest.update(chunk)
                        stream.write(chunk)
                if written != bound or digest.hexdigest() != sha:
                    raise ValueError("CDN resource SHA-1 or size mismatch")
                os.replace(part, destination)
                return b""
        except (OSError, ValueError) as error:
            failures.append(f"{host}: {error}")
        finally:
            if part is not None:
                part.unlink(missing_ok=True)
    raise OSError("; ".join(failures))


def select_files(old: dict[str, Row], target: dict[str, Row], existing: set[str]) -> list[Row]:
    return [entry for entry in target.values()
            if entry.name not in existing
            and (entry.name not in old or entry.sha != old[entry.name].sha)]


def build_path(release: str, versions: dict, row: Row, tree: str) -> str:
    entry = versions.get(row.build)
    if entry:
        key, version = entry.get("key", ""), entry.get("version", "")
        if not re.fullmatch(r"[A-Za-z0-9_-]+", key) or not re.fullmatch(r"[0-9]+(?:\.[0-9]+)+", version):
            raise ValueError("Invalid CDN route in official metadata")
        package = release.split("/")[3]
        release = f"client/patch/{key}/{package}/{version}/android/Release"
    return f"{release}/{row.build}/{tree}/{row.name}"



def verify_ready_launch(partner, detector: str, package: str, launch_build: str,
                        game: str, official: Path, installed: Path) -> None:
    official_hash = hashlib.sha1(official.read_bytes()).hexdigest()
    installed_hash = hashlib.sha1(installed.read_bytes()).hexdigest()
    expected = {row.name: row.sha for row in index_rows(partner, detector, official).values()}
    if installed_hash == official_hash:
        profile_name = "official"
    else:
        profile_path = Path(__file__).with_name("launch-compatibility") / f"{package}.json"
        try:
            profile = json.loads(profile_path.read_text(encoding="utf-8"))
        except FileNotFoundError:
            raise ValueError("Installed startup index differs from the official build and has no verified compatibility profile") from None
        hashes = profile.get("files", {})
        if (profile.get("launchBuild") != launch_build or profile.get("officialIndex") != official_hash
                or profile.get("installedIndex") != installed_hash or not isinstance(hashes, dict)
                or hashes.keys() != expected.keys()
                or any(not isinstance(value, str) or not SHA1.fullmatch(value) for value in hashes.values())):
            raise ValueError("Installed startup index does not match its verified compatibility profile")
        expected = hashes
        profile_name = "compatible"

    q = shlex.quote
    directory = game + "/document/launch"

    files = {"index": installed_hash, **expected}
    lines = [f"{digest}  {name}" for name, digest in files.items()]
    checks = "\n".join(lines)
    partner.run(f"set -eu; cd {q(directory)}; printf '%s\\n' {q(checks)} | sha1sum -c",
                verify_exit=True)
    print(f"Verified startup {launch_build}: {len(expected)} files ({profile_name})", flush=True)

def apply(partner, detector: str, package: str, region: str, version: str, target: str, matrix_sha: str) -> None:
    report_progress("connect")
    config_package, key, *hosts_list = REGIONS[region]
    hosts = tuple(hosts_list)
    release = f"client/patch/{key}/{config_package}/{version}/android/Release"
    config_path = f"client/config/{key}/{config_package}/{version}/android/config.tab"
    raw = fetch(hosts, config_path, 256 * 1024).decode("utf-8")
    config = {row[0]: row[2] for line in raw.splitlines() if len(row := line.split("\t", 3)) >= 3}
    if (config.get("PreloadEnable") != "1" or config.get("PreloadSvnVersion") != target
            or config.get("PreloadSha", "").lower() != matrix_sha):
        raise ValueError("The official preload has changed. Refresh the CDN information first.")
    old_sha = config.get("IndexSha1", "").lower()
    if not SHA1.fullmatch(old_sha):
        raise ValueError("The current official matrix index has no verified SHA-1")
    target_size = int(config.get("PreloadSize", "0"))
    if not 0 < target_size <= 32 * 1024 * 1024:
        raise ValueError("Invalid official preload index size")
    q = shlex.quote
    game = f"/sdcard/Android/data/{package}/files"
    installed = f"{game}/document/matrix/index"
    pre = f"{game}/preload/matrix"
    launch = f"{game}/download/launch"
    partner.run(f"test -f {q(installed)}", verify_exit=True)
    old_digest = partner.run(f"sha1sum {q(installed)}", verify_exit=True).split()[0].lower()
    if old_digest not in (old_sha, matrix_sha):
        raise ValueError("Open the game with its current official data once before applying a preload.")

    ready = partner.run(
        f"if [ -e {q(pre + '/end_index')} ]; then sha1sum {q(pre + '/end_index')}; fi",
        verify_exit=True).split()
    if ready and ready[0].lower() != matrix_sha:
        raise ValueError("The game already has another preload. Finish that update first.")
    metadata = json.loads(fetch(hosts, f"{release}/{target}/LastBuildVersion.json", 256 * 1024))
    launch_build = str(metadata["LeastLaunchVersion"])
    if not re.fullmatch(r"[0-9]{1,10}", launch_build):
        raise ValueError("Invalid official launch revision")
    if str(metadata["LeastVersionFile"]) != target or target not in metadata["VersionOrder"]:
        raise ValueError("The official prerelease metadata does not match the requested revision")
    versions = metadata["VersionPath"]

    SHARE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=SHARE, prefix=f"{region}-{target}-") as temporary:
        stage = Path(temporary)
        launch_index = stage / "launch-index"
        launch_index.write_bytes(fetch(hosts, f"{release}/{launch_build}/launch/index", 1024 * 1024))
        launch_current = stage / "launch-current-index"
        partner.run(f"if [ -f {q(game + '/document/launch/index')} ]; then "
                    f"cp {q(game + '/document/launch/index')} {q(str(launch_current))}; fi", verify_exit=True)
        if old_digest == matrix_sha and launch_current.is_file():
            report_progress("scan")
            verify_ready_launch(partner, detector, package, launch_build, game, launch_index, launch_current)
            if partner.run(f"if pidof {q(package)} >/dev/null; then printf running; fi", verify_exit=True).strip() == "running":
                partner.run(f"set -eu; am force-stop {q(package)}; ! pidof {q(package)} >/dev/null", verify_exit=True)
            print(f"Verified official preload {target}; game content already applied.", flush=True)
            return

        matrix_pending = not ready and old_digest != matrix_sha
        target_index = stage / "end_index"
        start_index = stage / "start_index"
        matrix = []
        if matrix_pending:
            target_index.write_bytes(fetch(hosts, f"{release}/{target}/matrix/index", target_size, sha=matrix_sha))
            if target_index.stat().st_size != target_size:
                raise ValueError("Official matrix index size mismatch")
            partner.run(f"cp {q(installed)} {q(str(start_index))}", verify_exit=True)
            if not sha_matches(start_index, start_index.stat().st_size, old_digest):
                raise ValueError("The installed client changed during preparation")
            matrix = select_files(index_rows(partner, detector, start_index),
                                  index_rows(partner, detector, target_index), set())
        existing = set()
        if not ready:
            existing = set(partner.run(
                f"if [ -d {q(pre + '/Cache')} ]; then ls -1 {q(pre + '/Cache')}; fi",
                verify_exit=True).splitlines())
        marker = f"{old_sha}:{matrix_sha}"
        owned = partner.run(f"if [ -f {q(pre + '/.cradle-target')} ]; then cat {q(pre + '/.cradle-target')}; fi",
                            verify_exit=True).strip()
        if existing and owned != marker:
            raise ValueError("The game is already downloading a preload. Resume it in the game first.")
        if matrix:
            packaged = stage / "apk-matrix-index"
            extract = (
                f"for candidate in $(pm path {q(package)}); do "
                f"if unzip -p \"${{candidate#package:}}\" assets/resource/matrix/InPkgIndex > {q(str(packaged))} 2>/dev/null "
                f"&& [ -s {q(str(packaged))} ]; then break; fi; done"
            )
            partner.run(extract, verify_exit=True)
            if packaged.exists() and packaged.stat().st_size:
                package_rows = index_rows(partner, detector, packaged)
                matrix = [row for row in matrix if row.flag != 0 or row.name not in package_rows
                          or package_rows[row.name].sha != row.sha]
        reused = {}
        if matrix and existing and owned == marker:
            expected = {row.name: row.sha for row in matrix if row.name in existing}
            for name, digest in expected.items():
                actual = partner.run(f"sha1sum {q(pre + '/Cache/' + name)}", verify_exit=True).split()[0].lower()
                if actual == digest:
                    reused[name] = digest
            matrix = [row for row in matrix if row.name not in reused]

        launch_rows = list(index_rows(partner, detector, launch_index).values())
        launch_pending = not launch_current.is_file() or launch_current.read_bytes() != launch_index.read_bytes()
        if not launch_pending:
            launch_rows = []
        elif launch_current.is_file():
            launch_rows = select_files(index_rows(partner, detector, launch_current),
                                      {row.name: row for row in launch_rows}, set())

        required = sum(r.size for r in matrix + launch_rows)
        reserve = 64 * 1024 * 1024
        if required * 2 + reserve > min(WORK_LIMIT, shutil.disk_usage(stage).free):
            raise ValueError("Not enough storage to stage and verify the client update")
        print(f"Official client preload: {len(matrix)} matrix files, {len(launch_rows)} launch files", flush=True)
        total = len(matrix) + len(launch_rows)
        downloaded = 0
        report_progress("download", 0, total)
        for tree, rows in (("matrix", matrix), ("launch", launch_rows)):
            work = stage / tree
            work.mkdir()
            def retrieve(row: Row) -> None:
                fetch(hosts, build_path(release, versions, row, tree), row.size,
                      destination=work / row.name, sha=row.sha)
            with ThreadPoolExecutor(max_workers=DOWNLOAD_WORKERS) as pool:
                for _ in pool.map(retrieve, rows):
                    downloaded += 1
                    report_count("download", downloaded, total)

        launch_document = game + "/document/launch/index"
        launch_check = (
            f"test \"$(sha1sum {q(launch_document)} | cut -d ' ' -f1)\" = "
            f"{q(hashlib.sha1(launch_current.read_bytes()).hexdigest())}"
            if launch_current.is_file() else f"test ! -e {q(launch_document)}"
        )
        partner.run(f"set -eu; am force-stop {q(package)}; ! pidof {q(package)} >/dev/null;"
                    f" test \"$(sha1sum {q(installed)} | cut -d ' ' -f1)\" = {q(old_digest)};"
                    f" {launch_check}", verify_exit=True)
        if launch_pending:
            partner.run(f"set -- {q(launch)}/index_*; test ! -e \"$1\"", verify_exit=True)
        if matrix_pending:
            partner.run(f"test ! -e {q(pre + '/end_index')}", verify_exit=True)
        operations = []
        if matrix_pending:
            operations.extend((f"mkdir -p {q(pre)}", f"printf %s {q(marker)} > {q(pre + '/.cradle-target')}"))
        for tree, rows, destination in (("matrix", matrix, pre + "/Cache"),
                                        ("launch", launch_rows, launch + "/Cache")):
            if not rows:
                continue
            operations.append(f"mkdir -p {q(destination)}")
            for row in rows:
                dest = f"{destination}/{row.name}"
                temporary_name = dest + ".cradle-new"
                operations.extend((
                    f"cp {q(str(stage / tree / row.name))} {q(temporary_name)}",
                    f"test \"$(sha1sum {q(temporary_name)} | cut -d ' ' -f1)\" = {q(row.sha)}",
                    f"mv -f {q(temporary_name)} {q(dest)}",
                ))
        def publish(source: Path, destination: str) -> None:
            operations.extend((f"cp {q(str(source))} {q(destination + '.cradle-new')}",
                               f"mv -f {q(destination + '.cradle-new')} {q(destination)}"))
        if launch_pending:
            operations.append(f"mkdir -p {q(launch)}")
            publish(launch_index, f"{launch}/index_{launch_build}")
        if matrix_pending:
            operations.append(f"mkdir -p {q(pre + '/Patch')} {q(pre + '/Cache')}")
            for name, digest in reused.items():
                operations.append(
                    f"test \"$(sha1sum {q(pre + '/Cache/' + name)} | cut -d ' ' -f1)\" = {q(digest)}"
                )
            publish(start_index, pre + "/start_index")
            publish(target_index, pre + "/end_index")
        if operations:
            report_progress("write")
            script = stage / "install.sh"
            script.write_text(f"set -eu\n! pidof {q(package)} >/dev/null || exit 20\n" + "\n".join(operations) + "\n",
                              encoding="utf-8")
            partner.run(f"sh {q(str(script))}", verify_exit=True)
        print(f"Verified official preload {target}; game content staged for its updater.", flush=True)


def repair_plan(index_sha: str, rows: dict[str, Row]) -> str:
    data = [(r.name, r.sha, r.size, r.build) for r in sorted(rows.values(), key=lambda row: row.name)]
    return hashlib.sha256(json.dumps([index_sha, data], separators=(",", ":")).encode()).hexdigest()


def audit(partner, detector: str, package: str, region: str, version: str, plan: str | None, selected: str | None = None, missing_only: bool = False,
          close_game: bool = False) -> None:
    report_progress("connect")
    config_package, key, *host_names = REGIONS[region]
    hosts = tuple(host_names)
    q = shlex.quote
    root = f"/sdcard/Android/data/{package}/files/document/matrix"
    installed = f"{root}/index"
    digest = partner.run(f"sha1sum {q(installed)}", verify_exit=True).split()[0].lower()
    if not SHA1.fullmatch(digest):
        raise ValueError("Invalid installed matrix SHA-1")
    found_config = False
    for candidate in dict.fromkeys((version, "4.9.0")):
        config_path = f"client/config/{key}/{config_package}/{candidate}/android/config.tab"
        try:
            raw = fetch(hosts, config_path, 256 * 1024).decode("utf-8")
        except OSError:
            if candidate == "4.9.0" and not found_config:
                raise
            continue
        config = {row[0]: row[2].strip() for line in raw.splitlines() if len(row := line.split("\t", 3)) >= 3}
        found_config = found_config or bool(config.get("IndexSha1"))
        official = {config.get("IndexSha1", "").lower(): config.get("LeastVersionFile", "")}
        if config.get("PreloadEnable") == "1":
            official[config.get("PreloadSha", "").lower()] = config.get("PreloadSvnVersion", "")
        revision = official.get(digest, "")
        if re.fullmatch(r"[0-9]{1,10}", revision):
            release = f"client/patch/{key}/{config_package}/{candidate}/android/Release"
            break
    else:
        if not found_config:
            raise ValueError("No verified official matrix metadata")
        print("CRADLE_AUDIT_INDEX_DIFFERENT", flush=True)
        return

    SHARE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=SHARE, prefix="matrix-audit-") as temporary:
        stage = Path(temporary)
        index = stage / "index"
        packaged = stage / "InPkgIndex"
        check_index = f'test "$(sha1sum {q(installed)} | cut -d " " -f1)" = {q(digest)}'
        partner.run(
            f"set -eu; cp {q(installed)} {q(str(index))}; "
            f"for candidate in $(pm path {q(package)}); do "
            f'if unzip -p "${{candidate#package:}}" assets/resource/matrix/InPkgIndex > {q(str(packaged))} 2>/dev/null '
            f"&& [ -s {q(str(packaged))} ]; then exit 0; fi; done; exit 21",
            verify_exit=True)
        if not sha_matches(index, index.stat().st_size, digest):
            raise ValueError("The active matrix index changed during the integrity check")

        mode = "missing" if missing_only or plan is not None else "full"
        report = stage / "report.tsv"
        report_progress("scan")
        scan_progress = stage / "scan"
        command = (f"{q(detector)} --audit-matrix {q(str(index))} {q(str(packaged))} "
                   f"{q(root)} {mode} {q(str(scan_progress))} > {q(str(report))}")
        if mode == "missing":
            partner.run(command, verify_exit=True, timeout=1800)
        else:
            previous = ""
            with ThreadPoolExecutor(max_workers=1) as pool:
                scan = pool.submit(partner.run, command, verify_exit=True, timeout=1800)
                while not scan.done():
                    try:
                        scan.result(timeout=3)
                    except TimeoutError:
                        text = scan_progress.read_text(encoding="utf-8") if scan_progress.exists() else ""
                        if text != previous and re.fullmatch(r"[0-9]+ [0-9]+", text):
                            done, total = map(int, text.split())
                            report_progress("scan", done, total)
                            previous = text
                scan.result()
        if report.stat().st_size > INDEX_LIMIT:
            raise ValueError("Matrix integrity report is too large")
        lines = report.read_text(encoding="utf-8").strip().splitlines()
        if not lines or not re.fullmatch(r"audit\t[0-9]+\t[0-9]+", lines[-1]):
            raise ValueError("Incomplete matrix integrity check")
        _, matched, changed = lines.pop().split("\t")
        missing = parse_rows(lines)
        size = sum(row.size for row in missing.values())
        receipt = repair_plan(digest, missing)
        partner.run(check_index, verify_exit=True)
        if plan is None:
            if missing_only:
                print(f"CRADLE_AUDIT_FAST {len(missing)} {size} {receipt}", flush=True)
            else:
                print(f"CRADLE_AUDIT {len(missing)} {matched} {changed} {size} {receipt}", flush=True)
            return
        if receipt != plan:
            print("CRADLE_AUDIT_PLAN_DIFFERENT", flush=True)
            return
        if selected is not None:
            if selected not in missing:
                print("CRADLE_AUDIT_FILE_NOT_MISSING", flush=True)
                return
            missing = {selected: missing[selected]}
            size = missing[selected].size
        if size * 2 + 64 * 1024 * 1024 > min(WORK_LIMIT, shutil.disk_usage(stage).free):
            raise ValueError("Insufficient space for the verified repair")
        if missing:
            stopped = f"! pidof {q(package)} >/dev/null"
            if not close_game and partner.run(
                    f"if {stopped}; then printf stopped; fi", verify_exit=True).strip() != "stopped":
                print("CRADLE_AUDIT_GAME_RUNNING", flush=True)
                return
            metadata = json.loads(fetch(hosts, f"{release}/{revision}/LastBuildVersion.json", 256 * 1024))
            if str(metadata["LeastVersionFile"]) != revision or revision not in metadata["VersionOrder"]:
                raise ValueError("Repair metadata does not match the applied build")
            versions = metadata["VersionPath"]
            def retrieve(row: Row) -> None:
                fetch(hosts, build_path(release, versions, row, "matrix"), row.size,
                      destination=stage / row.name, sha=row.sha)

            report_progress("download", 0, len(missing))
            with ThreadPoolExecutor(max_workers=DOWNLOAD_WORKERS) as pool:
                for done, _ in enumerate(pool.map(retrieve, missing.values()), 1):
                    report_count("download", done, len(missing))
            if close_game:
                partner.run(f"set -eu; {check_index}; if pidof {q(package)} >/dev/null; then "
                            f"am force-stop {q(package)}; fi; {stopped}", verify_exit=True)
        restored = 0
        rows = list(missing.values())
        if rows:
            report_progress("write", 0, len(rows))
        for start in range(0, len(rows), 24):
            operations = ["set -eu", stopped, check_index]
            for row in rows[start:start + 24]:
                destination = f"{root}/{row.name}"
                operations.extend((
                    f"if [ ! -e {q(destination)} ] && [ ! -L {q(destination)} ]; then",
                    f"  {stopped}",
                    f"  {q(detector)} --publish-missing {q(str(stage / row.name))} "
                    f"{q(destination)} {row.size} {q(row.sha)}",
                    "fi",
                ))
            command = "\n".join(operations)
            partner.run(f"sh -c {q(command)} > {q(str(report))}", verify_exit=True, timeout=1800)
            restored += report.read_text(encoding="utf-8").splitlines().count("restored")
            report_progress("write", min(start + 24, len(rows)), len(rows))
        print(f"CRADLE_REPAIRED {restored}", flush=True)
