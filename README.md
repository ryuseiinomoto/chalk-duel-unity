# チョーク決闘 Unity 版（CHALK DUEL）

黒板の中で戦う1対1のアクションゲームを、Unity で作り直すためのリポジトリ。先に3本とった方の勝ち。

- Web 版（three.js、今遊べるもの）は [ryuseiinomoto/chalk-duel](https://github.com/ryuseiinomoto/chalk-duel) にある。このリポジトリには入れない
- 写したルールは、chalk-duel の main `5043a8c`（Web 版 v0.12.6：気・ため・3本先取、剣士と弓使い）。そのあと chalk-duel に入ったもの（v0.12.7 の瞬閃など）は、まだ入っていない

## いまの状態（2026-12-03）

- Unity 6.3 LTS（6000.3.29f1）・URP で、タイトルから試合・結果まで遊べる。ルールは Web 版 v0.12.6 と同じになるのを、JS と並べて動かして確かめた（EditMode 38 テスト）
- 見た目は Web 版を超えて、本物らしい教室と黒板・チョークの人形にした。当てたところ（床と体）に当てた側の色の塗料が残る
- 試合のあとに、ごくまれにレア武器（黄金・鬼火・虹。武器の見た目だけ）が手に入る。手に入れたものはタイトルで付けられる（Unity 版だけ。くわしくは Assets/ChalkDuel/README.md）
- スマホのタッチ操作と、作り直した効果音は書いたが、iPhone の実機ではまだ確かめていない
- 写したもの・まだのもの：[Assets/ChalkDuel/README.md](Assets/ChalkDuel/README.md)

## 開き方

1. Unity Hub と **Unity 6.3 LTS（6000.3.29f1）**（iPhone で動かすなら iOS Build Support も）を入れる。版をそろえる（ほかの版で開くと、プロジェクトがその版向けに書きかわる）
2. Unity Hub の「Add」→「Add project from disk」で、このリポジトリのフォルダを選ぶ（版を聞かれたら 6000.3.29f1 を選ぶ）
3. `Assets/Main.unity` を開いて（どのシーンでもよい）再生（▶）を押すと、タイトル画面が出る
4. エラーが出たら、Console の内容をそのまま伝えてほしい

## フォルダ

| 場所 | 中身 |
|---|---|
| `Assets/ChalkDuel/Core/` | ルール。素の C#（`UnityEngine` を使わない）。1秒に60回、決まった間かくで進む |
| `Assets/ChalkDuel/Game/` | Unity 側。見た目・入力・カメラ・画面 |
| `Assets/ChalkDuel/Tests/` | Core のテスト（Window > General > Test Runner > EditMode） |
| `Packages/manifest.json` | 使うパッケージ（Input System、Test Framework など） |
| `docs/` | 設計書 |

## 設計書（docs/）

- [docs/unity-migration-plan.md](docs/unity-migration-plan.md)：Unity 移行の進め方。7章が、Unity 版だけのリポジトリにしたときの決めごと
- [docs/unity-porting-map.md](docs/unity-porting-map.md)：Web 版のどこが Unity 版のどこになるかの対応表と、数値の一覧
- [docs/team-battle-spec.md](docs/team-battle-spec.md)：2対2 のチーム戦（Unity 版だけ）の仕様
- [docs/ranged-character-spec.md](docs/ranged-character-spec.md)：弓使い（遠距離キャラ）の設計書
- [docs/titles-spec.md](docs/titles-spec.md)：称号（通算 10・100・1000 勝）の決まり
- [docs/progress-spec.md](docs/progress-spec.md)：ポイント・セーブ・武器のレベル（Unity 版だけの機能）の設計書
- [docs/ios-device-build.md](docs/ios-device-build.md)：ほかの Mac から iPhone に入れる手順（Xcode のサインイン、取ってくる枝、`tools/ios-build.sh device --run`、よくある失敗）
- [docs/logging-design.md](docs/logging-design.md)：Web 版のプレイログで何を取っているか（Unity 版の記録を作るときの参考）

## ブランチの流れ

- **`dev` が作業の本線**。新しいブランチは `dev` から切って、PR も `dev` に向けて出す
- `main` は「ある程度まとまって遊べる版」。`dev` に変更がたまったら、`dev` → `main` の PR でまとめて入れる
- `main` に直接 PR を出したり push したりはしない

## 確認のしかた（PR を出す前）

```
git fetch
node tools/check.mjs --unity   # Unity を使わない確認＋コンパイル・EditMode・PlayMode（数分）
node tools/check.mjs           # Unity を使わない確認だけ（数秒）
```

差分の書式・`.meta` の組・Core が UnityEngine を使っていないか・Unity の版・テストの増減を確かめ、`--unity` のときは `tools/unity-check.sh`（コンパイル・EditMode テスト・PlayMode テストと場面の絵）も走らせて、PR に貼れる表を出します。結果は `Logs/checks/` と `Logs/unity-check/` に残ります（git には入りません）。エディタでこのプロジェクトを開いているときは、Unity の確認は走りません。

PR には、この表と「手で確かめたこと」（エディタで Play・場面の絵・iPhone 実機のどこまで見たか）を必ず書きます。決まりは [`.claude/rules/checks-and-pr.md`](.claude/rules/checks-and-pr.md)、本文の形は [`.github/pull_request_template.md`](.github/pull_request_template.md) です。

## クレジット

- フォント：M PLUS Rounded 1c（Copyright 2016 The Rounded M+ Project Authors）。[SIL Open Font License 1.1](Assets/ChalkDuel/Resources/Fonts/OFL.txt)。`Assets/ChalkDuel/Resources/Fonts/` に入れてある
- スキン「ねこ耳パーカー」のモデル：`VRM1_Constraint_Twist_Sample` (c) 2022 pixiv Inc.、[VRM Public License 1.0](https://vrm.dev/licenses/1.0/)。配布元は [vrm-c/vrm-specification](https://github.com/vrm-c/vrm-specification/tree/master/samples/VRM1_Constraint_Twist_Sample)。Web 版と同じファイル（絵を小さくしたもの）を `Assets/ChalkDuel/Art/Avatar/Resources/Avatar/girl.vrm` に入れてある。髪と目の色はゲームの中で変えている
- [UniVRM](https://github.com/vrm-c/UniVRM) v0.131.4（`com.vrmc.gltf`・`com.vrmc.vrm`、MIT License）。VRM のモデルを読みこみ、表情・ばね骨・コンストレイントを動かすのに使う
- 集中線（`Game/View/Fx/SpeedLines.cs`・`Resources/Shaders/SpeedLines.shader`）：[MirzaBeig/Anime-Speed-Lines](https://github.com/MirzaBeig/Anime-Speed-Lines)（Unlicense）の考え方（角度で線を分けて乱数で太さ・始まりを決める）を参考にした。コードはそのまま使わず、Unity 6 の render graph 用に書き直している
