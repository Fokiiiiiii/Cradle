set -Eeuo pipefail
die() { printf '%s\n' "$*" >&2; exit 1; }

repo=${1:-} tag=${2:-} operation=${3:-}
[[ $repo =~ ^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$ && $repo != *..* && $repo != ./* && $repo != */. ]] || die 'Invalid update repository.'
[[ $tag =~ ^android-v[0-9]{1,6}(\.[0-9]{1,6}){0,3}$ ]] || die 'Invalid update release.'
[[ -z $operation || $operation =~ ^[0-9a-f-]{36}$ ]] || die 'Invalid update operation.'
revision=${4:-} digest=${5:-}
if (( $# > 3 )); then
    [[ $# == 5 && $revision =~ ^[0-9a-f]{40}$ && $digest =~ ^[0-9a-f]{64}$ ]] || die 'Invalid server build.'
fi
# The server runs only on 64-bit ARM. The phone's own list of ABIs can name arm64-v8a where only a translation layer
# runs it, so what counts is the machine this Termux runs on, known here before anything is downloaded.
machine=$(uname -m)
[[ $machine == aarch64 ]] || die "Install requires an ARM64 device. This Termux runs on $machine."
command -v curl >/dev/null || die 'curl is required.'
command -v flock >/dev/null || pkg install -y util-linux
command -v timeout >/dev/null || pkg install -y coreutils
cache=${HOME:?}/.cache
operations=$cache/infinite-loop-updates
mkdir -p "$operations"
progress=/sdcard/Download/InfiniteLoop/update-progress.txt
owns_progress=0
work=
journal() {
    [[ -n $operation ]] || return 0
    (umask 077; printf '%s %s %s\n' "$1" "$(date +%s)" "${2:--}" > "$operations/$operation.tmp")
    mv -Tf -- "$operations/$operation.tmp" "$operations/$operation"
}
cleanup() {
    local code=$?
    # Downloads, checksums and the runtime cache run as background jobs: none may outlive the update or write into the
    # work folder after it is removed.
    local running
    running=$(jobs -pr) || true
    if [[ -n $running ]]; then
        kill $running 2>/dev/null || true
        wait $running 2>/dev/null || true
    fi
    journal finished "$code" || true
    [[ -z $work ]] || rm -rf -- "$work"
    if (( owns_progress )); then rm -f -- "$progress" 2>/dev/null || true; fi
    exit "$code"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
trap 'exit 129' HUP
journal running
current=$HOME/.local/share/infinite-loop/current
target="$repo $tag${revision:+ $revision $digest}"
receipt=$operations/last-install
previous=$(readlink "$current" 2>/dev/null || true)
exec 5>"$cache/infinite-loop-update-serial.lock"
if ! flock -n 5; then
    flock -w 2400 5 || die 'Another runtime update is still active.'
    installed=$(readlink "$current" 2>/dev/null || true)
    if [[ -n $installed && $installed != "$previous" && -s $current/server/.runtime-verified && -r $receipt ]] \
        && [[ $(<"$receipt") == "$target $installed" ]]; then
        exit 0
    fi
fi
exec 8>"$cache/infinite-loop-runtime.lock"
flock -w 10 8 || die 'Another runtime operation is active.'
owns_progress=1
find "$operations" -maxdepth 1 -type f -mtime +7 -delete 2>/dev/null || true
for abandoned in "$cache"/infinite-loop-{update,runtime-cache,server-parts}.????????; do
    if [[ -d $abandoned && ! -L $abandoned && ${abandoned##*.} =~ ^[a-zA-Z0-9]{8}$ ]]; then
        rm -rf -- "$abandoned"
    fi
done
work=$(mktemp -d "$cache/infinite-loop-update.XXXXXXXX")
# The update downloads about 0.5 GB, unpacks it and stages a second copy of the server beside the working one. Running out of
# space half-way ends in an unreadable tar or dpkg error: check first, before any download, and say how much is missing.
min_free_mb=${INFINITE_LOOP_MIN_FREE_MB:-1536}
free_mb=$(df -Pk "$cache" 2>/dev/null | awk 'NR == 2 && $4 ~ /^[0-9]+$/ { print int($4 / 1024) }')
if [[ $free_mb =~ ^[0-9]+$ ]] && (( free_mb < min_free_mb )); then
    die "No space left on device: ${free_mb} MB free, ${min_free_mb} MB needed for the update."
fi
note() {
    journal running
    { mkdir -p "${progress%/*}" && printf '%s\n' "$1" > "$progress"; } 2>/dev/null || true
}
# An install cut off earlier (Termux swiped away, the phone restarted) leaves dpkg half done, and every `pkg install` below
# would then fail until `dpkg --configure -a` has been run by hand: finish it first, keeping configuration files.
if [[ -n $(dpkg --audit 2>/dev/null) ]]; then
    note 'Repairing Termux packages'
    DEBIAN_FRONTEND=noninteractive dpkg --force-confdef --force-confold --configure -a || true
fi
# A half-upgraded Termux can leave curl unable to start ("CANNOT LINK EXECUTABLE ... libcurl.so"): upgrade its packages once.
if ! curl --version >/dev/null 2>&1; then
    note 'Repairing Termux packages'
    # Not `pkg`: it checks mirrors with curl and refuses to run while curl is broken. apt does not need curl.
    export DEBIAN_FRONTEND=noninteractive
    { apt-get update && apt-get -y -o Dpkg::Options::=--force-confold -o Dpkg::Options::=--force-confdef full-upgrade; } || true
    curl --version >/dev/null 2>&1 || die 'curl does not work. Open Termux and run: apt update && apt full-upgrade -y'
fi

command -v unzip >/dev/null || pkg install -y unzip
# Some Termux installs lack sha256sum (it ships in coreutils): install it, and fall back to openssl or python3.
command -v sha256sum >/dev/null || pkg install -y coreutils >/dev/null 2>&1 || true
sha256() {
    if command -v sha256sum >/dev/null; then sha256sum "$1" | awk '{ print tolower($1) }'
    elif command -v openssl >/dev/null; then openssl dgst -sha256 "$1" | awk '{ print tolower($NF) }'
    elif command -v python3 >/dev/null; then python3 -c 'import hashlib, sys; print(hashlib.sha256(open(sys.argv[1], "rb").read()).hexdigest())' "$1"
    else die 'No tool to check the download was found (sha256sum, openssl or python3). In Termux run: pkg install coreutils'
    fi
}

archive=Infinite-Loop-Android.zip
server_archive=Infinite-Loop-Server.zip
setup_archive=Infinite-Loop-Setup.zip
runtime_archive=Infinite-Loop-Runtime.zip
runtime_id_file=Infinite-Loop-Runtime.id
runtime_cache=$cache/infinite-loop-runtime-cache
base=https://github.com/$repo/releases/download/$tag
rolling=server-$revision.tar.gz
# The server archive is also published as parts that add up to it byte for byte (server_parts.py). The parts of the last
# install are kept, so an update downloads only the parts that changed (usually the server build, not the notices or
# tables) and the whole archive is still checked against its checksum. Anything wrong with the parts and the whole archive
# is downloaded as before.
parts_cache=$cache/infinite-loop-server-parts
parts_list=Infinite-Loop-Server.parts
if [[ -n $revision ]]; then parts_list=server-$revision.parts; fi
asset_url() {
    if [[ -n $revision && ( $1 == "$rolling" || $1 == "$parts_list" || $1 == server-part-* ) ]]; then
        printf 'https://github.com/%s/releases/download/android-server-latest/%s' "$repo" "$1"
    else
        printf '%s/%s' "$base" "$1"
    fi
}
fetch() {
    timeout -k 5 900 curl --proto '=https' --proto-redir '=https' --max-redirs 5 \
        --connect-timeout 15 --speed-limit 1024 --speed-time 45 --max-time 900 \
        --retry 3 --retry-all-errors --retry-max-time 900 -C - -fsSL -o "$2" "$(asset_url "$1")"
}
# One attempt, no retries: for a file that may not exist (an older release has no runtime id). fetch is the fallback.
fetch_once() {
    timeout -k 5 60 curl --proto '=https' --proto-redir '=https' --max-redirs 5 \
        --connect-timeout 15 --max-time 60 -fsSL -o "$2" "$(asset_url "$1")"
}
listed() { tr -d '\r' < "$work/SHA256SUMS" | awk -v name="$1" '$2 == name && $1 ~ /^[0-9a-fA-F]{64}$/ { print tolower($1); exit }'; }
size_of() { curl --proto '=https' --proto-redir '=https' --max-redirs 5 --connect-timeout 15 --max-time 30 -fsSLI "$(asset_url "$1")" 2>/dev/null | tr -d '\r' | awk 'tolower($1) == "content-length:" { n = $2 } END { print n + 0 }'; }
link_or_copy() { cp -al -- "$1" "$2" 2>/dev/null || cp -a -- "$1" "$2"; }
# The files are hashed on every core (hashlib releases the GIL); the digest itself is the same as hashing them one by one.
runtime_digest() {
    python3 - "$1" <<'PY'
import hashlib
import os
import sys
from concurrent.futures import ThreadPoolExecutor

root = sys.argv[1]
paths = []
for current, dirs, files in os.walk(root, followlinks=False):
    dirs.sort()
    files.sort()
    for name in dirs:
        if os.path.islink(os.path.join(current, name)):
            raise SystemExit(1)
    for name in files:
        path = os.path.join(current, name)
        if os.path.islink(path) or not os.path.isfile(path):
            raise SystemExit(1)
        paths.append(path)

def file_hash(path):
    with open(path, "rb") as source:
        return hashlib.file_digest(source, "sha256").digest()

with ThreadPoolExecutor(max_workers=min(8, os.cpu_count() or 1)) as pool:
    hashes = list(pool.map(file_hash, paths))
digest = hashlib.sha256()
for path, file_digest in zip(paths, hashes):
    relative = os.path.relpath(path, root).replace(os.sep, "/").encode("utf-8")
    digest.update(len(relative).to_bytes(8, "big"))
    digest.update(relative)
    digest.update(file_digest)
print(digest.hexdigest())
PY
}
part_names=() part_sums=() part_sizes=()
read_parts() {
    local sha size name extra count=0
    part_names=() part_sums=() part_sizes=()
    while read -r sha size name extra; do
        [[ $sha =~ ^[0-9a-f]{64}$ && $size =~ ^[1-9][0-9]{0,11}$ && $name == "server-part-$sha.tar.gz" && -z $extra ]] || return 1
        count=$(( count + 1 ))
        (( count <= 64 )) || return 1
        part_names+=("$name") part_sums+=("$sha") part_sizes+=("$size")
    done < <(tr -d '\r' < "$1")
    (( count > 0 ))
}
part_source() { if [[ -f $work/$1 ]]; then printf '%s' "$work/$1"; else printf '%s' "$parts_cache/$1"; fi; }
# Puts the parts together as $1 and checks it against $2. The parts are kept for the next update only when it matches.
assemble_parts() {
    local index name keep
    for index in "${!part_names[@]}"; do
        name=${part_names[$index]}
        if [[ -f $work/$name ]]; then
            [[ -s $work/.sum.$name && $(<"$work/.sum.$name") == "${part_sums[$index]}" ]] || return 1
        else
            [[ -f $parts_cache/$name && $(stat -c %s "$parts_cache/$name") == "${part_sizes[$index]}" ]] || return 1
        fi
    done
    for name in "${part_names[@]}"; do part_source "$name"; printf '\0'; done | xargs -0 cat -- > "$1" || return 1
    [[ $(sha256 "$1") == "$2" ]] || return 1
    keep=$(mktemp -d "$cache/infinite-loop-server-parts.XXXXXXXX") || return 0
    for name in "${part_names[@]}"; do
        link_or_copy "$(part_source "$name")" "$keep/$name" || { rm -rf -- "$keep"; return 0; }
    done
    rm -rf -- "$parts_cache"
    mv -T -- "$keep" "$parts_cache" || rm -rf -- "$keep"
}

# Moves everything in $1 into $2, merging folders both archives have (the server and runtime archives share runtime/).
merge_into() {
    local entry name
    for entry in "$1"/* "$1"/.[!.]* "$1"/..?*; do
        [[ -e $entry || -L $entry ]] || continue
        name=${entry##*/}
        if [[ -d $entry && ! -L $entry && -d $2/$name && ! -L $2/$name ]]; then
            merge_into "$entry" "$2/$name"
        elif [[ -e $2/$name || -L $2/$name ]]; then
            die 'Release archive is incomplete.'
        else
            mv -- "$entry" "$2/"
        fi
    done
}

# Every download runs at the same time as the others, and each file is hashed as soon as it has arrived, while the rest
# are still coming in. The size request (for the progress) runs beside it and is not waited for.
declare -A sizes=()
download_pids=() download_names=()
start_download() {
    local name=$1
    ( fetch "$name" "$work/$name" && sha256 "$work/$name" > "$work/.sum.$name" ) 5>&- 8>&- &
    download_pids+=("$!")
    download_names+=("$name")
    ( size_of "$name" > "$work/.size.$name" ) 5>&- 8>&- 2>/dev/null &
}
downloaded_size() {
    local name total=0 part
    for name in "${download_names[@]}"; do
        part=$(stat -c %s "$work/$name" 2>/dev/null) || part=0
        total=$(( total + part ))
    done
    printf '%s' "$total"
}
expected_size() {
    local name total=0 part
    for name in "${download_names[@]}"; do
        part=$(cat "$work/.size.$name" 2>/dev/null) || part=
        [[ $part =~ ^[1-9][0-9]*$ ]] || { printf 0; return; }
        total=$(( total + part ))
    done
    printf '%s' "$total"
}
download_note() {
    local size total
    size=$(downloaded_size)
    total=$(expected_size)
    if (( total > 0 )); then shown="Downloading $(( (size > total ? total : size) * 100 / total ))%"; else shown="Downloading $(( size / 1048576 )) MB"; fi
    [[ $shown == "${last_note:-}" ]] || { note "$shown"; last_note=$shown; }
}

note 'Checking release'
# The runtime id is asked for together with the checksums, because a split release needs it next. On an older release
# the request simply fails and nothing waits for it.
( fetch_once "$runtime_id_file" "$work/.early.$runtime_id_file" ) 5>&- 8>&- >/dev/null 2>&1 &
early_id=$!
# A rolling build's parts list is asked for beside the checksums; a release lists its own in SHA256SUMS.
early_parts=
if [[ -n $revision ]]; then
    ( fetch_once "$parts_list" "$work/.early.parts" ) 5>&- 8>&- >/dev/null 2>&1 &
    early_parts=$!
fi
fetch SHA256SUMS "$work/SHA256SUMS"
files=("$archive") split=0 reuse=0 runtime_id= runtime_check= base_check=
if [[ -n $(listed "$server_archive") && -n $(listed "$runtime_archive") && -n $(listed "$runtime_id_file") ]]; then
    split=1
    if wait "$early_id" && [[ -s $work/.early.$runtime_id_file ]]; then
        mv -- "$work/.early.$runtime_id_file" "$work/$runtime_id_file"
    else
        rm -f -- "$work/.early.$runtime_id_file"
        fetch "$runtime_id_file" "$work/$runtime_id_file"
    fi
    [[ $(sha256 "$work/$runtime_id_file") == "$(listed "$runtime_id_file")" ]] || die 'Checksum mismatch; the update was not installed.'
    runtime_id=$(tr -d '\r\n ' < "$work/$runtime_id_file")
    [[ $runtime_id =~ ^[0-9a-f]{64}$ ]] || die 'Release runtime id is invalid.'
    files=("$server_archive")
    if [[ -n $revision && -n $(listed "$setup_archive") ]]; then files=("$setup_archive"); fi
    if [[ -f $runtime_cache/complete && $(cat "$runtime_cache/id" 2>/dev/null) == "$runtime_id" \
        && -s $runtime_cache/runtime/debs/Packages && -s $runtime_cache/runtime/requirements.lock && -d $runtime_cache/runtime/wheels \
        && -s $runtime_cache/digest ]] \
        && { [[ -s $runtime_cache/runtime/termux/Packages ]] || [[ -f $runtime_cache/no-termux ]]; }; then
        # Checked while the server downloads: it only decides whether the runtime archive is needed too.
        ( runtime_digest "$runtime_cache/runtime" > "$work/.runtime-digest" ) 5>&- 8>&- 2>/dev/null &
        runtime_check=$!
    fi
else
    kill "$early_id" 2>/dev/null || true
    wait "$early_id" 2>/dev/null || true
    rm -f -- "$work/.early.$runtime_id_file"
fi
use_parts=0 parts_failed=0 parts_expected= parts_target=
if [[ -n $revision ]]; then
    parts_expected=$digest parts_target=$work/$rolling
elif (( split )) && [[ -n $(listed "$setup_archive") && -n $(listed server-arm64.tar.gz) && -n $(listed "$parts_list") ]]; then
    parts_expected=$(listed server-arm64.tar.gz) parts_target=$work/server-arm64.tar.gz
    if ! { fetch_once "$parts_list" "$work/.early.parts" && [[ $(sha256 "$work/.early.parts") == "$(listed "$parts_list")" ]]; }; then
        rm -f -- "$work/.early.parts"
    fi
fi
if [[ -n $parts_expected ]] && { [[ -z $early_parts ]] || wait "$early_parts"; } && [[ -s $work/.early.parts ]] \
    && read_parts "$work/.early.parts"; then
    use_parts=1
    # The setup files without the server archive: the parts make the archive.
    if [[ -z $revision ]]; then files=("$setup_archive"); fi
elif [[ -n $early_parts ]]; then
    kill "$early_parts" 2>/dev/null || true
    wait "$early_parts" 2>/dev/null || true
fi
archives=("${files[@]}")
base_archive=${archives[0]}
cached_base=$cache/infinite-loop-server-base.zip
if [[ $base_archive == "$setup_archive" ]]; then cached_base=$cache/infinite-loop-setup-base.zip; fi
for name in "${files[@]}"; do
    [[ -n $(listed "$name") ]] || die "Release has no checksum for $name."
done
if [[ -n $revision && -f $cached_base ]]; then
    ( sha256 "$cached_base" > "$work/.base-sum" ) 5>&- 8>&- 2>/dev/null &
    base_check=$!
fi
note 'Downloading 0%'
last_note='Downloading 0%'
if (( use_parts )); then
    for index in "${!part_names[@]}"; do
        name=${part_names[$index]}
        [[ -f $parts_cache/$name && $(stat -c %s "$parts_cache/$name") == "${part_sizes[$index]}" ]] || start_download "$name"
    done
elif [[ -n $revision ]]; then
    start_download "$rolling"
fi
[[ -n $base_check ]] || start_download "$base_archive"
if (( split )) && [[ -z $runtime_check ]]; then start_download "$runtime_archive"; archives+=("$runtime_archive"); fi
if [[ -n $base_check ]]; then
    if wait "$base_check" && [[ $(<"$work/.base-sum") == "$(listed "$base_archive")" ]] && ln -- "$cached_base" "$work/$base_archive"; then
        cp -- "$work/.base-sum" "$work/.sum.$base_archive"
    else
        start_download "$base_archive"
    fi
fi
if [[ -n $runtime_check ]]; then
    if wait "$runtime_check" && [[ -s $work/.runtime-digest && $(<"$work/.runtime-digest") == "$(<"$runtime_cache/digest")" ]]; then
        reuse=1
    else
        start_download "$runtime_archive"
        archives+=("$runtime_archive")
    fi
fi
if (( split )) && ! (( reuse )); then files+=("$runtime_archive"); fi
if [[ -n $revision ]]; then files+=("$rolling"); fi
for index in "${!download_pids[@]}"; do
    while kill -0 "${download_pids[$index]}" 2>/dev/null; do
        download_note
        sleep .25
    done
    if ! wait "${download_pids[$index]}"; then
        [[ ${download_names[$index]} == server-part-* ]] || die "Download failed: ${download_names[$index]}"
        parts_failed=1
    fi
done
if (( use_parts )); then
    note 'Verifying'
    if ! (( parts_failed )) && assemble_parts "$parts_target" "$parts_expected"; then
        printf '%s\n' "$parts_expected" > "$work/.sum.${parts_target##*/}"
    else
        # Not the archive the release lists: forget the kept parts and download the whole archive instead.
        rm -rf -- "$parts_cache" "$parts_target"
        for name in "${part_names[@]}"; do rm -f -- "$work/$name"; done
        fallback=$rolling
        if [[ -z $revision ]]; then
            fallback=$server_archive
            for index in "${!archives[@]}"; do [[ ${archives[$index]} != "$setup_archive" ]] || archives[index]=$server_archive; done
            for index in "${!files[@]}"; do [[ ${files[$index]} != "$setup_archive" ]] || files[index]=$server_archive; done
        fi
        [[ -n $(listed "$fallback") || -n $revision ]] || die "Release has no checksum for $fallback."
        download_pids=() download_names=()
        last_note=
        start_download "$fallback"
        while kill -0 "${download_pids[0]}" 2>/dev/null; do download_note; sleep .25; done
        wait "${download_pids[0]}" || die "Download failed: $fallback"
    fi
    for name in "${part_names[@]}"; do rm -f -- "$work/$name"; done
fi
download_note
note 'Verifying'
for name in "${files[@]}"; do
    if [[ $name == "$rolling" ]]; then expected=$digest; else expected=$(listed "$name"); fi
    [[ -s $work/.sum.$name && $(<"$work/.sum.$name") == "$expected" ]] || die 'Checksum mismatch; the update was not installed.'
done

note 'Unpacking'
mkdir "$work/package"
# Each archive is unpacked into a folder of its own at the same time, then moved into one package.
unpack_pids=() unpack_dirs=()
for name in "${archives[@]}"; do
    unpack_dir=$work/unpack.${#unpack_dirs[@]}
    mkdir "$unpack_dir"
    if [[ -n $revision && $name != "$runtime_archive" && $name != "$setup_archive" ]]; then
        unzip -q "$work/$name" -d "$unpack_dir" -x server-arm64.tar.gz 5>&- 8>&- &
    else
        unzip -q "$work/$name" -d "$unpack_dir" 5>&- 8>&- &
    fi
    unpack_pids+=("$!")
    unpack_dirs+=("$unpack_dir")
done
for index in "${!unpack_pids[@]}"; do
    wait "${unpack_pids[$index]}" || die 'Release archive is incomplete.'
done
for unpack_dir in "${unpack_dirs[@]}"; do
    merge_into "$unpack_dir" "$work/package"
    rm -rf -- "$unpack_dir"
done
if [[ -n $revision ]]; then
    embedded=$(tar -xzOf "$work/$rolling" ./server-revision 2>/dev/null || tar -xzOf "$work/$rolling" server-revision) || die 'Server revision is missing.'
    [[ $embedded == "$revision" ]] || die 'Server revision mismatch.'
    mv -- "$work/$rolling" "$work/package/server-arm64.tar.gz"
    if (( split )) && [[ ! "$work/$base_archive" -ef $cached_base ]]; then
        mv -Tf -- "$work/$base_archive" "$cached_base"
    fi
fi
if [[ -z $revision && -f $work/server-arm64.tar.gz ]]; then
    [[ ! -e $work/package/server-arm64.tar.gz ]] || die 'Release archive is incomplete.'
    mv -- "$work/server-arm64.tar.gz" "$work/package/server-arm64.tar.gz"
fi
keeper=
if (( split && reuse )); then
    mkdir -p "$work/package/runtime"
    link_or_copy "$runtime_cache/runtime/." "$work/package/runtime/"
elif (( split )); then
    [[ -s $work/package/runtime/debs/Packages && -s $work/package/runtime/requirements.lock && -d $work/package/runtime/wheels ]] \
        || die 'Release archive is incomplete.'
    keep=$(mktemp -d "$cache/infinite-loop-runtime-cache.XXXXXXXX")
    mkdir "$keep/runtime"
    for part in debs wheels requirements.lock; do link_or_copy "$work/package/runtime/$part" "$keep/runtime/"; done
    # The Termux packages and the Ubuntu image are kept too: a reinstall from the kept runtime (after the server data was
    # deleted, say) still needs no network. A runtime that has none says so; an older cache that says neither is not reused.
    if [[ -d $work/package/runtime/termux ]]; then link_or_copy "$work/package/runtime/termux" "$keep/runtime/"; else : > "$keep/no-termux"; fi
    # The kept copy is hashed while the server installs; nothing in the install waits for it.
    (
        if cached_digest=$(runtime_digest "$keep/runtime" 2>/dev/null); then
            printf '%s\n' "$runtime_id" > "$keep/id"
            printf '%s\n' "$cached_digest" > "$keep/digest"
            : > "$keep/complete"
            rm -rf -- "$runtime_cache"
            mv -T -- "$keep" "$runtime_cache" || rm -rf -- "$keep"
        else
            rm -rf -- "$keep"
        fi
    ) 5>&- 8>&- &
    keeper=$!
fi
[[ -f $work/package/setup.sh && -f $work/package/server-arm64.tar.gz ]] || die 'Release archive is incomplete.'
note 'Installing'
timeout -k 15 1050 bash "$work/package/setup.sh" install "$work/package/server-arm64.tar.gz" "${tag#android-v}" 5>&-
if [[ -n $keeper ]]; then wait "$keeper" || true; fi
installed=$(readlink "$current" 2>/dev/null || true)
if [[ -n $installed ]]; then
    (umask 077; printf '%s %s\n' "$target" "$installed" > "$receipt.tmp" && mv -Tf -- "$receipt.tmp" "$receipt") || true
fi
