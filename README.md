# チョーク決闘 Unity 版（CHALK DUEL）

黒板の中で戦う1対1のアクションゲームを、Unity で作り直すためのリポジトリ。先に3本とった方の勝ち。

- Web 版（three.js、今遊べるもの）は [ryuseiinomoto/chalk-duel](https://github.com/ryuseiinomoto/chalk-duel) にある。このリポジトリには入れない
- 写したルールは、chalk-duel の main `5043a8c`（Web 版 v0.12.6：気・ため・3本先取、剣士と弓使い）。そのあと chalk-duel に入ったもの（v0.12.7 の瞬閃など）は、まだ入っていない

## いまの状態（2026-12-02）

- C# のコードとパッケージの一覧（`Packages/manifest.json`）を書いたところ。**まだ一度もコンパイルしていない**（書いた Mac に Unity も .NET もなかったため）
- `ProjectSettings/`・`.meta` ファイル・シーンはまだない。Unity で開くと Unity が作る。作られたものはコミットする
- 写したもの・まだのもの：[Assets/ChalkDuel/README.md](Assets/ChalkDuel/README.md)

## 開き方

1. Unity Hub と **Unity 6 LTS**（iPhone で動かすなら iOS Build Support も）を入れる
2. Unity Hub の「Add」→「Add project from disk」で、このリポジトリのフォルダを選ぶ（版を聞かれたら Unity 6 LTS を選ぶ）
3. 開いたとき「新しい Input System を有効にするか」と聞かれたら「Yes」（Unity が再起動する）
4. どのシーンでもよいので再生（▶）を押すと、タイトル画面が出る
5. エラーが出たら、Console の内容をそのまま伝えてほしい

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
- [docs/ranged-character-spec.md](docs/ranged-character-spec.md)：弓使い（遠距離キャラ）の設計書
- [docs/logging-design.md](docs/logging-design.md)：Web 版のプレイログで何を取っているか（Unity 版の記録を作るときの参考）

## クレジット

- フォント：M PLUS Rounded 1c（Copyright 2016 The Rounded M+ Project Authors）。[SIL Open Font License 1.1](Assets/ChalkDuel/Resources/Fonts/OFL.txt)。`Assets/ChalkDuel/Resources/Fonts/` に入れてある
