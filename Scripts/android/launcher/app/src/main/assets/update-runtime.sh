set -Eeuo pipefail
# Run by the launcher inside Termux: update-runtime <owner/repo> <android-v tag> <runtime manifest sha256>
# Downloads the release's Infinite-Loop-Android.zip, checks it against the release's SHA256SUMS, unpacks it and
# runs the same `setup.sh install` that a manual update runs. setup.sh needs the files next to it
# (runtime/, Mods/, pgr_*.py), which is why the whole archive is fetched rather than single files.
#
# SHA256SUMS comes from the same release as the archive, so it only catches corruption. The real trust anchor is
# the third argument: the SHA-256 of the archive's runtime.sha256 manifest, baked into the signed launcher APK at
# build time. The manifest lists every file that setup.sh may use, so an archive that was swapped on the release
# page cannot run code here unless it matches what the signed app expects.
die() { printf '%s\n' "$*" >&2; exit 1; }

repo=${1:-} tag=${2:-} manifest_hash=${3:-}
[[ $repo =~ ^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$ && $repo != *..* && $repo != ./* && $repo != */. ]] || die 'Invalid update repository.'
[[ $tag =~ ^android-v[0-9]{1,6}(\.[0-9]{1,6}){0,3}$ ]] || die 'Invalid update release.'
[[ $manifest_hash =~ ^[0-9a-f]{64}$ ]] || die 'This app build cannot verify the runtime; install the release APK.'
command -v curl >/dev/null || die 'curl is required.'
command -v unzip >/dev/null || pkg install -y unzip
command -v sha256sum >/dev/null || die 'sha256sum is required.'

archive=Infinite-Loop-Android.zip
base=https://github.com/$repo/releases/download/$tag
work=${HOME:?}/.cache/infinite-loop-update
rm -rf -- "$work"
mkdir -p "$work"
trap 'rm -rf -- "$work"' EXIT

fetch() {
    curl --proto '=https' --proto-redir '=https' --max-redirs 5 --retry 3 --retry-all-errors -fsSL -o "$2" "$base/$1"
}

fetch SHA256SUMS "$work/SHA256SUMS"
# pack.ps1 writes SHA256SUMS on Windows with CRLF line ends: drop the CR or no file name would match.
expected=$(tr -d '\r' < "$work/SHA256SUMS" | awk -v name="$archive" '$2 == name && $1 ~ /^[0-9a-fA-F]{64}$/ { print tolower($1); exit }')
[[ -n $expected ]] || die "Release has no checksum for $archive."
fetch "$archive" "$work/$archive"
actual=$(sha256sum "$work/$archive" | awk '{ print tolower($1) }')
[[ $actual == "$expected" ]] || die 'Checksum mismatch; the update was not installed.'

mkdir "$work/package"
unzip -q "$work/$archive" -d "$work/package"
[[ -f $work/package/setup.sh && -f $work/package/server-arm64.tar.gz && -f $work/package/runtime.sha256 ]] \
    || die 'Release archive is incomplete.'

# Trust anchor: the manifest must be the one the signed app was built with, and it must cover every file.
actual=$(sha256sum "$work/package/runtime.sha256" | awk '{ print tolower($1) }')
[[ $actual == "$manifest_hash" ]] || die 'Runtime does not match this app version; the update was not installed.'
listed=$(tr -d '\r' < "$work/package/runtime.sha256" | awk '{ sub(/^[0-9a-f]+  /, ""); print }' | LC_ALL=C sort)
! grep -qE '(^|/)\.\.(/|$)|^/' <<< "$listed" || die 'Runtime manifest has an unsafe path.'
present=$(cd "$work/package" && find . ! -type d ! -path ./Infinite-Loop.apk ! -path ./SHA256SUMS ! -path ./runtime.sha256 \
    | sed 's|^\./||' | LC_ALL=C sort)
[[ $listed == "$present" ]] || die 'Release archive has files the runtime manifest does not list.'
(cd "$work/package" && tr -d '\r' < runtime.sha256 | sha256sum -c --quiet -) \
    || die 'Runtime file checksum mismatch; the update was not installed.'
bash "$work/package/setup.sh" install "$work/package/server-arm64.tar.gz"
