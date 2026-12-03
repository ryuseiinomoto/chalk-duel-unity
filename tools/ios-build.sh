#!/usr/bin/env bash
# iPhone 向けにビルドする（Unity で Xcode プロジェクトを書き出す → xcodebuild でビルド → 入れて起動）。
# 使い方:
#   tools/ios-build.sh device              実機用にビルドする（入れない）
#   tools/ios-build.sh device --install    実機用にビルドして、つながっている iPhone に入れる
#   tools/ios-build.sh device --run        実機用にビルドして、入れて、起動する
#   tools/ios-build.sh sim [--install|--run]   シミュレータ用（シミュレータのランタイムが要る）
#   --skip-export                           Unity の書き出しをとばして、前に書き出した Xcode プロジェクトをビルドする
#   実機に --install・--run で入れるときは、入れる前に iPhone のプレイログを Mac にコピーする（tools/ios-pull-logs.sh）
# 環境変数:
#   CHALKDUEL_IOS_TEAM    署名のチームの ID（リポジトリには書かない）。なければ Xcode に登録してあるチームが1つならそれを使う
#   CHALKDUEL_IOS_DEVICE  入れる iPhone（devicectl の identifier か名前）。なければ、つながっている iPhone の1台目
#   CHALKDUEL_IOS_SIM     シミュレータの名前（なければ iPhone のどれか）
#   CHALKDUEL_IOS_BUNDLE  bundle identifier を変えたいとき（Assets/ChalkDuel/Editor/IosBuild.cs）
#   CHALKDUEL_LOG_DIR     iPhone からコピーしたログの置き場所（なければ ~/chalk-duel-logs/device）
#   UNITY                 Unity の場所
# 書き出し先は Builds/ios-<device|sim>/（git に入らない）。ログもそこに残す（unity-export.log・xcodebuild.log）。
set -u
P="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}"

KIND="${1:-}"
shift || true
INSTALL=0; RUN=0; EXPORT=1
for a in "$@"; do
  case "$a" in
    --install) INSTALL=1 ;;
    --run) INSTALL=1; RUN=1 ;;
    --skip-export) EXPORT=0 ;;
    *) echo "知らない引数: $a"; exit 2 ;;
  esac
done
case "$KIND" in
  device) SDK=iphoneos; DEST="generic/platform=iOS"; USDK=device ;;
  sim) SDK=iphonesimulator; DEST="generic/platform=iOS Simulator"; USDK=simulator ;;
  *) sed -n '2,17p' "$0" | sed 's/^# \{0,1\}//'; exit 2 ;;
esac

OUT="$P/Builds/ios-$KIND"
XC="$OUT/xcode"
mkdir -p "$OUT" "$P/Logs"
T0=$(date +%s)
say() { echo "[ios-build] $*"; }

if ! xcodebuild -version >/dev/null 2>&1; then
  say "Xcode が見つからない（xcode-select -p が Command Line Tools を指していないか見る）"; exit 2
fi

# ---- 1. Unity で Xcode プロジェクトを書き出す ----
if [ $EXPORT -eq 1 ]; then
  if [ ! -d "$(dirname "$UNITY")/../../../PlaybackEngines/iOSSupport" ]; then
    say "Unity の iOS 用モジュールが入っていない（Unity Hub で iOS Build Support を足す）"; exit 2
  fi
  # unity-check.sh と同じ順番待ち（Unity は1つのプロジェクトを1つしか開けない）
  LOCK="$P/Logs/unity-check.lock"; waited=0
  until mkdir "$LOCK" 2>/dev/null; do
    if [ $waited -eq 0 ]; then say "ほかの Unity の作業が終わるのを待っている…"; fi
    sleep 5; waited=$((waited + 5))
    if [ $waited -ge 1800 ]; then say "待ちきれなかった（$LOCK が残っていたら消す）"; exit 2; fi
  done
  trap 'rmdir "$LOCK" 2>/dev/null' EXIT
  if pgrep -f "Unity.app/Contents/MacOS/Unity .*-projectPath $P\$" >/dev/null 2>&1 || pgrep -f "Unity.app/Contents/MacOS/Unity -projectPath $P " >/dev/null 2>&1; then
    say "エディタでこのプロジェクトが開いている。閉じてからもう一度。"; exit 2
  fi
  say "Unity で Xcode プロジェクトを書き出す（$USDK）…"
  rm -rf "$XC"
  CHALKDUEL_IOS_OUT="$XC" CHALKDUEL_IOS_SDK="$USDK" "$UNITY" -batchmode -projectPath "$P" -buildTarget iOS \
    -executeMethod ChalkDuel.EditorTools.IosBuild.Export -quit -logFile "$OUT/unity-export.log" >/dev/null 2>&1
  rc=$?
  rmdir "$LOCK" 2>/dev/null; trap - EXIT
  grep -h "\[ChalkDuel\] iPhone 向け" "$OUT/unity-export.log" | tail -1
  if [ $rc -ne 0 ] || [ ! -d "$XC/Unity-iPhone.xcodeproj" ]; then
    say "書き出しに失敗した（$OUT/unity-export.log）"
    grep -E "error CS|Error building|BuildFailedException|Exception" "$OUT/unity-export.log" | head -20
    exit 1
  fi
  T1=$(date +%s); say "書き出し: $((T1 - T0)) 秒"
fi
if [ ! -d "$XC/Unity-iPhone.xcodeproj" ]; then say "Xcode プロジェクトがない: $XC"; exit 1; fi

# ---- 2. xcodebuild ----
SIGN=()
if [ "$KIND" = device ]; then
  TEAM="${CHALKDUEL_IOS_TEAM:-}"
  if [ -z "$TEAM" ]; then
    # Xcode に登録してあるチームが1つだけならそれを使う（値は表示しない）
    TEAM="$(defaults export com.apple.dt.Xcode - 2>/dev/null | python3 -c '
import plistlib, sys
try:
    d = plistlib.loads(sys.stdin.buffer.read()).get("IDEProvisioningTeamByIdentifier", {})
except Exception:
    d = {}
ids = sorted({t.get("teamID") for ts in d.values() for t in ts if t.get("teamID")})
print(ids[0] if len(ids) == 1 else "")
')"
  fi
  if [ -z "$TEAM" ]; then
    say "署名のチームが決まらない。CHALKDUEL_IOS_TEAM にチームの ID を入れる（Xcode の Settings > Accounts で見られる）"; exit 2
  fi
  SIGN=(CODE_SIGN_STYLE=Automatic "DEVELOPMENT_TEAM=$TEAM" -allowProvisioningUpdates)
else
  SIGN=(CODE_SIGNING_ALLOWED=NO)
fi
say "xcodebuild（$SDK）…"
T2=$(date +%s)
xcodebuild -project "$XC/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Release \
  -sdk "$SDK" -destination "$DEST" -derivedDataPath "$OUT/dd" "${SIGN[@]}" build > "$OUT/xcodebuild.log" 2>&1
rc=$?
T3=$(date +%s)
WARN=$(grep -c " warning: " "$OUT/xcodebuild.log" || true)
say "xcodebuild: $((T3 - T2)) 秒、警告 $WARN 件（$OUT/xcodebuild.log）"
if [ $rc -ne 0 ]; then
  say "ビルドに失敗した"
  grep -E " error: |\*\* BUILD FAILED" "$OUT/xcodebuild.log" | sed "s/${TEAM:-NO_TEAM_SET}/<team>/g" | head -30
  exit 1
fi
APP="$(find "$OUT/dd/Build/Products" -maxdepth 2 -name "*.app" -type d | head -1)"
BUNDLE="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist" 2>/dev/null)"
say "できた: $APP（$BUNDLE）"
[ $INSTALL -eq 1 ] || { say "合計: $(( $(date +%s) - T0 )) 秒"; exit 0; }

# ---- 3. 入れて起動する ----
if [ "$KIND" = device ]; then
  DEV="${CHALKDUEL_IOS_DEVICE:-}"
  if [ -z "$DEV" ]; then
    J="$OUT/devices.json"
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
    say "iPhone がつながっていない（または信頼・ペアリングがまだ）。USB でつないで、iPhone で「このコンピュータを信頼」を押し、デベロッパモードを ON にしてから、もう一度。"; exit 3
  fi
  # 入れる前に、前の版が書いたプレイログを Mac にコピーしておく（失敗しても入れるのは続ける）
  if ! CHALKDUEL_IOS_DEVICE="$DEV" CHALKDUEL_IOS_BUNDLE="$BUNDLE" "$P/tools/ios-pull-logs.sh"; then
    say "ログの吸い出しに失敗した（入れるのは続ける）"
  fi
  say "iPhone に入れる…"
  if ! xcrun devicectl device install app --device "$DEV" "$APP" > "$OUT/install.log" 2>&1; then
    say "入れるのに失敗した（$OUT/install.log）"; tail -20 "$OUT/install.log"; exit 1
  fi
  say "入れた"
  if [ $RUN -eq 1 ]; then
    if xcrun devicectl device process launch --device "$DEV" "$BUNDLE" > "$OUT/launch.log" 2>&1; then
      say "起動した"
    else
      say "起動に失敗した（$OUT/launch.log）。入ってはいるので、iPhone のアイコンをタップすれば起動できるかもしれない"; tail -20 "$OUT/launch.log"; exit 1
    fi
  fi
else
  if [ -z "$(xcrun simctl list runtimes 2>/dev/null | grep -i '^iOS')" ]; then
    say "iOS シミュレータのランタイムが入っていない（xcodebuild -downloadPlatform iOS で入れる）"; exit 3
  fi
  SIMNAME="${CHALKDUEL_IOS_SIM:-}"
  if [ -z "$SIMNAME" ]; then
    SIMNAME="$(xcrun simctl list devices available | grep -E '^[[:space:]]+iPhone' | head -1 | sed -E 's/^[[:space:]]+//; s/ \(.*$//')"
  fi
  if [ -z "$SIMNAME" ]; then say "iPhone のシミュレータが見つからない"; exit 3; fi
  say "シミュレータ「$SIMNAME」を起こす…"
  xcrun simctl boot "$SIMNAME" >/dev/null 2>&1 || true
  xcrun simctl bootstatus "$SIMNAME" -b >/dev/null 2>&1
  xcrun simctl install "$SIMNAME" "$APP" || { say "シミュレータに入れるのに失敗した"; exit 1; }
  say "入れた"
  if [ $RUN -eq 1 ]; then
    xcrun simctl launch "$SIMNAME" "$BUNDLE" && say "起動した" || { say "起動に失敗した"; exit 1; }
  fi
fi
say "合計: $(( $(date +%s) - T0 )) 秒"
