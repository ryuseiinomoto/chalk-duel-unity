#!/usr/bin/env bash
# Unity 版をまとめて確かめる（コンパイル・EditMode テスト・PlayMode の場面の絵）。
# 使い方: tools/unity-check.sh [出力フォルダ]
#   - エディタでこのプロジェクトを開いているときは動かない（Unity は1つのプロジェクトを1つしか開けない）
#   - 同時に何人かが動かしたときは、順番を待つ（Logs/unity-check.lock）
#   - 環境変数 UNITY で Unity の場所を変えられる
#   - 音は出ない（-batchmode のときは GameRoot が音量を 0 にする）
set -u
P="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}"
OUT="${1:-$P/Logs/unity-check}"
mkdir -p "$OUT" "$P/Logs"
LOCK="$P/Logs/unity-check.lock"

# 順番を待つ（30 分で あきらめる）
waited=0
until mkdir "$LOCK" 2>/dev/null; do
  if [ $waited -eq 0 ]; then echo "ほかの確かめが終わるのを待っている…"; fi
  sleep 5; waited=$((waited + 5))
  if [ $waited -ge 1800 ]; then echo "待ちきれなかった（$LOCK が残っていたら消す）"; exit 2; fi
done
trap 'rmdir "$LOCK" 2>/dev/null' EXIT

if pgrep -f "Unity.app/Contents/MacOS/Unity .*-projectPath $P\$" >/dev/null 2>&1 || pgrep -f "Unity.app/Contents/MacOS/Unity -projectPath $P " >/dev/null 2>&1; then
  echo "エディタでこのプロジェクトが開いている。閉じてからもう一度。"; exit 2
fi

summ() { # $1 = 結果の xml
  python3 - "$1" <<'PY'
import sys, xml.etree.ElementTree as E
try:
    r = E.parse(sys.argv[1]).getroot()
except Exception as e:
    print("  結果のファイルがない（コンパイルエラーなどで動かなかった）"); sys.exit(0)
print("  %s / %s 通過（失敗 %s）" % (r.get('passed'), r.get('total'), r.get('failed')))
for tc in r.iter('test-case'):
    if tc.get('result') != 'Passed':
        m = tc.find('.//message')
        print("  失敗:", tc.get('fullname'))
        if m is not None and m.text: print("    " + m.text.strip()[:600].replace("\n", "\n    "))
PY
}

rc=0
echo "== EditMode（コンパイルとルールのテスト）"
rm -f "$OUT/editmode.xml"
"$UNITY" -batchmode -projectPath "$P" -runTests -testPlatform EditMode -testResults "$OUT/editmode.xml" -logFile "$OUT/editmode.log" >/dev/null 2>&1 || rc=1
grep -E 'error CS[0-9]+' "$OUT/editmode.log" | sed -E 's#^.*(Assets/)#\1#' | sort -u | head -40
grep -E 'Shader error' "$OUT/editmode.log" | sort -u | head -10
summ "$OUT/editmode.xml"

echo "== PlayMode（場面の絵。保存先 $OUT/shots）"
rm -rf "$OUT/shots" "$OUT/playmode.xml"; mkdir -p "$OUT/shots"
CHALKDUEL_SHOTS="$OUT/shots" "$UNITY" -batchmode -projectPath "$P" -runTests -testPlatform PlayMode -testResults "$OUT/playmode.xml" -logFile "$OUT/playmode.log" >/dev/null 2>&1 || rc=1
summ "$OUT/playmode.xml"
grep -E '^(NullReferenceException|.*Exception:|\[ChalkDuel\].*(ない|エラー))' "$OUT/playmode.log" | sort -u | head -15
ls "$OUT/shots" 2>/dev/null | sed "s#^#  $OUT/shots/#"
exit $rc
