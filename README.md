# チョーク決闘（CHALK DUEL）

黒板の中で戦う1対1のアクションゲーム。先に3本とった方の勝ち。

いまはブラウザで遊べる Web 版（three.js）があり、Unity 版を作りはじめるところ。

このリポジトリは、[chalk-duel](https://github.com/ryuseiinomoto/chalk-duel) の main（`5043a8c`、Web 版 v0.12.6）から分かれた、Unity 移行用のリポジトリ。フォルダを `web/` と `unity/` に分け、Web 本体を機能ごとのファイルに分けてある。もとの chalk-duel はそのあとも進んでいて（v0.12.7〜）、その分はここには入っていない。
遊び方・動かし方・作り方は [web/README.md](web/README.md) にある。

## 公開URL

| 版 | URL |
|---|---|
| いつもの版 | https://ryuseiinomoto.github.io/chalk-duel/ |
| 試作版（v0.14ルール＋エイム補助） | https://ryuseiinomoto.github.io/chalk-duel/proto/ |
| ryuya 版（間合いを取っても攻撃できる） | https://ryuseiinomoto.github.io/chalk-duel/ryuya/ |

公開URLを配っているのは、もとの chalk-duel リポジトリ（GitHub Pages）。このリポジトリは公開していない。

このリポジトリの形を chalk-duel の main に戻したときも、前と同じ短いURLで開けるようにしてある。中身は `web/` の下に引っこしたので、開くと新しい場所（`web/game/`・`web/variants/proto/`・`web/variants/ryuya/`）へ自動で送られる。前の `/www/` のURLも同じように送られる。

## フォルダの地図

| フォルダ | 中身 |
|---|---|
| `web/` | Web 版（three.js）。この中だけで動く。くわしくは [web/README.md](web/README.md) |
| `unity/` | Unity 版。中のフォルダの決まりは [unity/README.md](unity/README.md) |
| `docs/` | 設計書。Web 版と Unity 版の両方で使う |
| `www/`・`proto/`・`ryuya/` | 古いURL用。新しい場所へ送るページだけ（どれも `index.html`。`www/` には `legacy-2d.html` 用もある）。消さない |
| `index.html` | 公開URLの入口。`web/game/` へ送るだけ |

## 設計書（docs/）

- [docs/unity-migration-plan.md](docs/unity-migration-plan.md)：Unity 移行の進め方（フォルダの形、Web 本体の分け方、段階）
- [docs/unity-porting-map.md](docs/unity-porting-map.md)：Web 版のどこが Unity 版のどこになるかの対応表
- [docs/ranged-character-spec.md](docs/ranged-character-spec.md)：弓使い（遠距離キャラ）の設計書
- [docs/logging-design.md](docs/logging-design.md)：プレイログで何を取っているか

## クレジット

- モデル: `VRM1_Constraint_Twist_Sample` (c) 2022 pixiv Inc.、[VRM Public License 1.0](https://vrm.dev/licenses/1.0/)。配布元は [vrm-c/vrm-specification](https://github.com/vrm-c/vrm-specification/tree/master/samples/VRM1_Constraint_Twist_Sample)。髪と目の色を変え、絵を小さくして使っています。
- [@pixiv/three-vrm](https://github.com/pixiv/three-vrm)（MIT）、[three.js](https://threejs.org/)（MIT）
