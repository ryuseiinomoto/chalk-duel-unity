#!/usr/bin/env bash
# 自動対戦でキャラ・CPU の強さを測る（docs/cpu-lab-design.md）。Unity の画面は開かない。
# Unity に入っている .NET（dotnet）と C# のコンパイラ（csc）で、Core と測る道具（Assets/ChalkDuel/Lab）だけをコンパイルして動かす。
# 使い方の例:
#   tools/balance-run.sh --entries cpu0:ken,cpu1:ken,cpu2:ken --games 200
#   tools/balance-run.sh --pairs "strong0:ken~cpu2:ken;strong12:ken~cpu2:ken" --games 200
# 指定の一覧は Assets/ChalkDuel/Lab/BalanceMain.cs のはじめ。結果は Builds/balance/<日時>/（git に入れない）。
#   - 環境変数 UNITY_SCRIPTING で Unity の Scripting フォルダの場所を変えられる
set -eu
P="$(cd "$(dirname "$0")/.." && pwd)"
S="${UNITY_SCRIPTING:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/Resources/Scripting}"
DOTNET="$S/NetCoreRuntime/dotnet"
CSC="$S/DotNetSdkRoslyn/csc.dll"
FW="$(ls -d "$S/NetCoreRuntime/shared/Microsoft.NETCore.App/"* | sort | tail -1)"
FWV="$(basename "$FW")"
[ -x "$DOTNET" ] || { echo "dotnet が見つからない: $DOTNET"; exit 2; }

BIN="$P/Builds/balance/bin"
mkdir -p "$BIN"
SRC=()
while IFS= read -r f; do SRC+=("$f"); done < <(find "$P/Assets/ChalkDuel/Core" "$P/Assets/ChalkDuel/Lab" -name '*.cs' -not -path '*/Tests/*' | sort)
REFS=()
for d in System.Runtime System.Private.CoreLib System.Collections System.Console System.Linq System.Threading System.Threading.Tasks System.Threading.Tasks.Parallel System.Runtime.Extensions System.IO.FileSystem System.Text.Encoding.Extensions netstandard; do
  [ -f "$FW/$d.dll" ] && REFS+=("-r:$FW/$d.dll")
done
"$DOTNET" "$CSC" -nologo -t:exe -langversion:9 -optimize+ -nostdlib -nowarn:CS1591 "${REFS[@]}" -main:ChalkDuel.Lab.BalanceMain -out:"$BIN/BalanceLab.dll" "${SRC[@]}"
cat > "$BIN/BalanceLab.runtimeconfig.json" <<JSON
{ "runtimeOptions": { "tfm": "net6.0", "framework": { "name": "Microsoft.NETCore.App", "version": "$FWV" }, "configProperties": { "System.GC.Server": true } } }
JSON

OUT="$P/Builds/balance/$(date +%Y%m%d-%H%M%S)"
LABEL="$(git -C "$P" rev-parse --short HEAD 2>/dev/null || echo '?')"
if ! git -C "$P" diff --quiet HEAD -- Assets 2>/dev/null; then LABEL="$LABEL（コミットしていない変更あり）"; fi
"$DOTNET" "$BIN/BalanceLab.dll" --out "$OUT" --label "$LABEL" "$@"
