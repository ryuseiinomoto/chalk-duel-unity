# 称号（通算の勝ち数）

Unity 版で足したもの（Web 版にはない）。2026-12-03。

## ルール

| 通算の勝ち数 | 称号 |
|---|---|
| 10 勝 | チョークの新星 |
| 100 勝 | 黒板の達人 |
| 1000 勝 | 伝説のチョークマスター |

- 数えるのは、自分で遊んだ試合（3本先取）に勝ったとき。難しさ・キャラ・スキンは問わない
- 数えないもの：負けた試合、途中で「やめてタイトルへ」を押した試合、自分も CPU にした試合（`Sim.CpuP1`。見本・自動撮影用）
- 称号はいちばん上のもの1つだけを出す。勝ち数は減らないので、称号がなくなることはない
- 称号をもらっても、強さは変わらない（見せるだけ）

## 見えるところ

- タイトル：「称号 〇〇　通算 N 勝（次の称号まであと M 勝）」。まだ 10 勝していないときは「称号 まだなし　通算 N 勝（あと M 勝で称号がもらえるで）」
- 結果：勝ったとき、点数の下に「通算 N 勝（次の称号まであと M 勝）」。その1勝で称号に届いたら、その上に「称号「〇〇」をもらったで！」

## 作り

| 場所 | 中身 |
|---|---|
| `Assets/ChalkDuel/Core/Titles/Titles.cs` | 何勝で何の称号か（`WINS`・`NAMES`）。素の C# |
| `Assets/ChalkDuel/Game/Titles/WinRecord.cs` | 通算の勝ち数の保存。PlayerPrefs の `chalkduel-wins`（整数1つ）。ほかの保存とはキーを分けてある |
| `Assets/ChalkDuel/Game/GameRoot.cs` | `MatchEnd` で自分が勝っていたら `WinRecord.AddWin()`。前と後の勝ち数から `Titles.Earned` で新しい称号を決める。`WinCounted`・`NewTitle` を結果の画面が読む |
| `Assets/ChalkDuel/Game/Ui/GameGui.cs` | タイトルと結果の文字 |
| `Assets/ChalkDuel/Tests/TitleTests.cs` | 称号の表のテスト（EditMode） |

## セーブの土台とそろえる（どちらが先に main に入ってもよい）

ポイント・武器のレベルの PR は、セーブの土台（`ProfileStore`、`docs/progress-spec.md` 4章）を足し、その中でも勝ち数（`ProfileStore.Current.Wins`）を数える。
この PR はそれがなくても動くよう、勝ち数を自分のキー `chalkduel-wins` に持っている。両方が main に入ったら、**あとから入るほうの PR** で次のようにそろえる（勝ち数を二重に持たない）。

1. `WinRecord.Wins` を `ProfileStore.Current.Wins` を返すだけにし、`AddWin`・`PrefKey`・`cached`・`Reload` を消す
2. `GameRoot` の `MatchEnd` は、`int winsBefore = WinRecord.Wins;` → `ProfileStore.RecordMatch(...)`（勝ち数はここで増える）→ `NewTitle = Titles.Earned(winsBefore, WinRecord.Wins); WinCounted = WinRecord.Wins > winsBefore;`
3. `GameGui` はそのまま（勝ち数は `WinRecord.Wins`、称号は `Titles` からしか読んでいない）
4. `chalkduel-wins` の中身は引きつがない（この PR が main に入る前は、だれも勝ち数を持っていない）

数える条件（勝った試合だけ、途中でやめた試合と `Sim.CpuP1` の試合は数えない）は、土台のほうも同じ。

## まだやっていないこと

- 2v2 やネット対戦の勝ちをどう数えるか（いまは1人用だけ）
- 称号を相手に見せる（名前の横など）
- 保存は端末の中だけ。アプリを消すと勝ち数も消える
