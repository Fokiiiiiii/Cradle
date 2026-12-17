#!/usr/bin/env bash
# Adds Sentry to ONE build of main. Run from the repository root after fetching this branch:
#   git fetch --depth 1 origin sentry-overlay && git show FETCH_HEAD:apply.sh | bash
# A part whose DSN is empty is left out, so a build without the secrets is the plain build.
set -euo pipefail
src=${OVERLAY_REF:-FETCH_HEAD}

# Never overwrite: if main grows one of these files, the release must stop and be merged by hand.
take() {
  [[ ! -e $2 ]] || { echo "sentry-overlay: $2 already exists on this branch" >&2; exit 1; }
  mkdir -p "$(dirname "$2")"
  git show "$src:$1" > "$2"
}

server=$(printf %s "${SENTRY_DSN_SERVER:-}" | tr -d '[:space:]')
android=$(printf %s "${SENTRY_DSN_ANDROID:-}" | tr -d '[:space:]')

if [[ -n $server ]]; then
  take server/Directory.Build.props AscNet/Directory.Build.props
  take server/SentryOverlay.cs AscNet/SentryOverlay.cs
  take server/SentryDispatchHook.cs AscNet.GameServer/SentryDispatchHook.cs
  if [[ ${RUNNER_OS:-} == Windows ]]; then python_cmd=python; else python_cmd=python3; fi
  "$python_cmd" - <<'PYCODE'
from pathlib import Path
path = Path("AscNet.GameServer/Session.cs")
text = path.read_text(encoding="utf-8-sig")
needle = '                                    string safeName = IsSafeRpcIdentifier(dispatchRequestName) ? dispatchRequestName! : "<invalid>";'
if text.count(needle) != 1:
    raise SystemExit("sentry-overlay: dispatcher hook target not unique")
text = text.replace(needle, needle + '\n                                    SentryDispatchHook.Capture?.Invoke(ex, IsSafeRpcIdentifier(dispatchRequestName) && PacketFactory.GetRequestPacketHandler(dispatchRequestName!) is not null ? dispatchRequestName! : "<unknown>", dispatchRequestId, packet.EffectiveContentLength);')
path.write_text(text, encoding="utf-8")
PYCODE
  echo "Sentry added to the server"
fi
if [[ -n $android ]]; then
  take android/AndroidManifest.xml Android/launcher/app/src/release/AndroidManifest.xml
  git show "$src:android/sentry.gradle.kts" >> Android/launcher/app/build.gradle.kts
  echo "Sentry added to the Android app (release builds)"
fi
if [[ -n ${GITHUB_ENV:-} ]]; then
  printf 'SENTRY_DSN_SERVER=%s\nSENTRY_DSN_ANDROID=%s\n' "$server" "$android" >> "$GITHUB_ENV"
fi
