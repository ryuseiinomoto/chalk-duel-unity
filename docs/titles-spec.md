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
| `Assets/ChalkDuel/Game/Titles/WinRecord.cs` | 通算の勝ち数の読み口（`ProfileStore.Current.Wins`）と、前の版の `chalkduel-wins` を写す `MigrateLegacy` |
| `Assets/ChalkDuel/Game/GameRoot.cs` | `MatchEnd` で `ProfileStore.RecordMatch` の前と後の勝ち数から `Titles.Earned` で新しい称号を決める。`WinCounted`・`NewTitle` を結果の画面が読む。起動したときに `WinRecord.MigrateLegacy()` |
| `Assets/ChalkDuel/Game/Ui/GameGui.cs` | タイトルと結果の文字 |
| `Assets/ChalkDuel/Tests/TitleTests.cs` | 称号の表のテスト（EditMode） |

## 勝ち数の保存（セーブの土台とそろえた）

- 勝ち数はポイント・セーブの土台（`ProfileStore`、`docs/progress-spec.md` 4章）の `wins` を使う。数えるのは `ProfileStore.RecordMatch` だけで、称号のほうでは数えない（二重に持たない）
- 称号と画面は勝ち数を `WinRecord.Wins`（= `ProfileStore.Current.Wins`）からしか読まない
- 新しい称号は `GameRoot` の `MatchEnd` で「`RecordMatch` の前と後の勝ち数」から `Titles.Earned` で決める
- 前の版（PR #6 だけが入っていたころ）は勝ち数を PlayerPrefs の `chalkduel-wins` に入れていた。起動したときに `WinRecord.MigrateLegacy()` が1回だけ `wins` に写して（大きいほうを残す）、`chalkduel-wins` を消す

## まだやっていないこと

- 2v2 やネット対戦の勝ちをどう数えるか（いまは1人用だけ）
- 称号を相手に見せる（名前の横など）
- 保存は端末の中だけ。アプリを消すと勝ち数も消える（ProfileStore と同じ）
