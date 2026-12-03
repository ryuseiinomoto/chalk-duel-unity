#!/usr/bin/env bash
# つながっている iPhone から、アプリのプレイログ（Documents/logs）を Mac にコピーする。
# 使い方:
#   tools/ios-pull-logs.sh
# 環境変数:
#   CHALKDUEL_IOS_DEVICE  ログを取る iPhone（devicectl の identifier か名前）。なければ、つながっている iPhone の1台目
#   CHALKDUEL_IOS_BUNDLE  アプリの bundle identifier（なければ jp.chalkduel.game）
#   CHALKDUEL_LOG_DIR     コピー先（なければ ~/chalk-duel-logs/device）
# iPhone の上のログは消さない。同じコピー先に何度コピーしても、同じファイルが上書きされるだけ。
# 集計は python3 tools/touch-log-report.py --all <コピー先>
set -u
BUNDLE="${CHALKDUEL_IOS_BUNDLE:-jp.chalkduel.game}"
DST="${CHALKDUEL_LOG_DIR:-$HOME/chalk-duel-logs/device}"
say() { echo "[ios-pull-logs] $*"; }

if ! xcrun devicectl --version >/dev/null 2>&1; then
  say "devicectl が使えない（Xcode 15 以降が要る。xcode-select -p が Command Line Tools を指していないか見る）"; exit 2
fi

# 作業用のファイルはリポジトリの外（一時フォルダ）に置き、終わったら消す
TMP="$(mktemp -d "${TMPDIR:-/tmp}/chalkduel-pull.XXXXXX")" || { say "一時フォルダが作れない"; exit 2; }
trap 'rm -rf "$TMP"' EXIT

# ---- 1. iPhone を決める（tools/ios-build.sh の 3. と同じ選び方）----
DEV="${CHALKDUEL_IOS_DEVICE:-}"
if [ -z "$DEV" ]; then
  J="$TMP/devices.json"
  xcrun devicectl list devices --json-output "$J" >/dev/null 2>&1
  DEV="$(python3 - "$J" <<'PY'
import json, sys
try:
    ds = json.load(open(sys.argv[1]))["result"]["devices"]
except Exception:
    ds = []
for d in ds:
    hw = d.get("hardwareProperties", {}); cp = d.get("connectionProperties", {})
    if hw.get("platform") == "iOS" and hw.get("deviceType") == "iPhone" and cp.get("pairingState") == "paired" and cp.get("tunnelState") in ("connected", "available"):
        print(d.get("identifier")); break
PY
)"
fi
if [ -z "$DEV" ]; then
  say "iPhone がつながっていない（または信頼・ペアリングがまだ）。USB でつないで、iPhone で「このコンピュータを信頼」を押してから、もう一度。"; exit 3
fi

# ---- 2. アプリが入っているか見る ----
A="$TMP/apps.json"
if ! xcrun devicectl device info apps --device "$DEV" --bundle-id "$BUNDLE" --json-output "$A" > "$TMP/apps.log" 2>&1; then
  say "iPhone のアプリの一覧が取れない（CHALKDUEL_IOS_DEVICE がちがうか、iPhone がつながっていないかもしれない。ロックを外して、もう一度）"; exit 3
fi
HAS="$(python3 - "$A" "$BUNDLE" <<'PY'
import json, sys
try:
    apps = json.load(open(sys.argv[1]))["result"]["apps"]
except Exception:
    apps = []
print("1" if any(a.get("bundleIdentifier") == sys.argv[2] for a in apps) else "")
PY
)"
if [ -z "$HAS" ]; then
  say "アプリ（$BUNDLE）が iPhone に入っていない。tools/ios-build.sh device --install で入れる"; exit 4
fi

# ---- 3. コピーする ----
count() {  # セッションのフォルダ（events.jsonl があるフォルダ）の数
  find "$DST" -type f -name events.jsonl 2>/dev/null | wc -l | tr -d ' '
}
mkdir -p "$DST" || { say "コピー先が作れない: $DST"; exit 2; }
BEFORE=$(count)
say "iPhone からログをコピーする（$BUNDLE の Documents/logs → $DST）…"
if ! xcrun devicectl device copy from --device "$DEV" --domain-type appDataContainer --domain-identifier "$BUNDLE" \
    --source Documents/logs --destination "$DST" --remove-existing-content false > "$TMP/copy.log" 2>&1; then
  say "コピーに失敗した。アプリをまだ一度も起動していない（ログがない）か、iPhone がロックされているかもしれない"
  # 端末の ID などが出ないように、エラーの行だけを伏せて出す
  grep -iE "error|fail|not found|no such" "$TMP/copy.log" | sed -E 's/[0-9A-Fa-f]{8}-[0-9A-Fa-f-]{20,}/<id>/g; s/[0-9A-Fa-f]{8}-[0-9A-Fa-f]{16}/<id>/g' | head -10
  exit 1
fi
AFTER=$(count)
DIRS=$(find "$DST" -type f -name events.jsonl -exec dirname {} \; 2>/dev/null | sort -u | wc -l | tr -d ' ')
say "コピーした。セッションのフォルダ $DIRS 個、events.jsonl $AFTER 個（前は $BEFORE 個、増えたのは $((AFTER - BEFORE)) 個）"
say "集計: python3 tools/touch-log-report.py --all $DST"
