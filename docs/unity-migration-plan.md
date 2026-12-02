# Unity 移行：進め方の設計

- 土台：main の `5043a8c`（2026-12-02 時点、Web 版 v0.12.6）。このあと main に入ったものは、この作業では追いかけない
- 置き場所：`ryuseiinomoto/chalk-duel-unity`（2026-12-02 に、もとの `ryuseiinomoto/chalk-duel` のブランチ `chore/restructure-web-unity` から移した）。この文書で「main」と書いているのは、もとの chalk-duel の main のこと
- 分担：方針と確認は Fable、実装は Opus 5.5

> **2026-12-02 の変更（7章）：** このリポジトリ（chalk-duel-unity）は Unity 版だけを置く。Web 版は外した。Unity プロジェクトはリポジトリの一番上（`Assets/`・`Packages/`）にある。1〜5章は、そこに至るまでの記録として残す。

## 1. いまの main を調べてわかったこと

| # | 足りていないところ | 直し方 |
|---|---|---|
| 1 | 一番上のフォルダに、ゲーム3つ（`www/`・`proto/`・`ryuya/`）・道具・キャラの元ファイル・npm の設定がまざっている。Unity を置く場所がない | `web/` と `unity/` に分ける（2章） |
| 2 | ゲーム本体が1つの HTML（1,436行）。全部の機能が1つの `<script>` に入っていて、どのブランチも同じファイルを直す | 機能ごとのファイルに分ける（3章） |
| 3 | `proto/`・`ryuya/` は別ブランチの `www/` を手で写したもの。three.js・PeerJS・playlog.js・モデルは3つとも同じ中身 | 「写し」とわかる場所（`web/variants/`）に移す。中身はさわらない（理由は2章） |
| 4 | ルールの設計書がほとんどない（弓使いとログだけ）。数値はコードの中にちらばっている | 「Web のどこが Unity のどこになるか」の対応表を作る。ルールごとの設計書は次の段階 |
| 5 | テストがない。線の形を見分ける `recognize` は入力と答えが決まるのに、確かめる手段がない | 次の段階で、Web と Unity で同じテストデータを使う |
| 6 | README に遊び方・公開の手順・キャラの作り方・クレジットが全部入っている | 入口の README と `web/README.md` に分ける |
| 7 | 道具（`tools/`）が `www/` の場所を決め打ちしている | 新しい場所に合わせる |
| 8 | この Mac に Unity も .NET も入っていない。C# を書いても動かして確かめられない | 今回は Unity の置き場所と決まりだけ作る。プロジェクトは Unity Hub で作ってから |

## 2. フォルダの形

```
chalk-duel/
├─ README.md          入口（ゲームの説明、フォルダの地図、公開URL）
├─ index.html         公開URLの入口。web/game/ へ送るだけ
├─ docs/              設計書（Web と Unity の両方で使う）
├─ web/               Web 版（three.js）。この中だけで動く
│  ├─ README.md       Web 版の遊び方・作り方
│  ├─ package.json, package-lock.json, capacitor.config.json
│  ├─ game/           いつもの版（公開URLの本体、iPhone アプリの中身）
│  │  ├─ index.html   画面の部品と、読み込むファイルの並び
│  │  ├─ css/game.css
│  │  ├─ src/         機能ごとの JS（3章）
│  │  ├─ playlog.js, vendor/, models/
│  ├─ variants/       別ブランチの版の写し（手を入れない）
│  │  ├─ proto/       試作版 v0.14e
│  │  └─ ryuya/       ryuya 版 v0.12.5
│  ├─ legacy/         最初の2D版（legacy-2d.html）
│  ├─ avatar-src/     3Dキャラの元ファイル（→ game/vendor/avatar.bundle.js）
│  └─ tools/          ログ・ビルドの道具
├─ unity/             Unity 版
│  ├─ README.md       中のフォルダの決まり
│  ├─ .gitignore
│  └─ ChalkDuel/      Unity プロジェクト（Unity Hub で作る。今回は作らない）
└─ www/ proto/ ryuya/ 古いURL用。新しい場所へ送るページだけ
```

決めたこと：

- **Web と Unity はお互いのファイルを読まない。** 共通なのは `docs/` だけ
- **公開URLはこわさない。** GitHub Pages は main の一番上をそのまま配るので、フォルダを動かすと URL が変わる。`/`・`/www/`・`/proto/`・`/ryuya/` と、2D版の `/www/legacy-2d.html` には、新しい場所へ送るページを残す。部屋コード（PeerJS の名前）と保存した設定（スキンなど）は URL のフォルダに関係ないので、そのまま使える
- **3つの版の共通化はしない。** `proto/`・`ryuya/` は別ブランチの写しで、更新は「ブランチの `www/` を丸ごと写す」の1手で済んでいる。共通のフォルダを作ると、写すたびにパスを書き直すことになる。同じ中身のファイルは Git の中では1つ分しか場所を取らない
- **移動は `git mv`。** 履歴が残る。道具やキャラの元ファイルは、main があとで進んでも Git が移動先に変更を運べる。ゲーム本体（`www/index.html`）だけは運べない（3章の注意）

## 3. Web 本体を機能ごとに分ける

対象は `web/game/` だけ（`variants/` と `legacy/` は分けない）。

- `<style>` → `css/game.css`
- `<script>` の中身 → `src/` の下の20ファイル。**もとの並びのまま、区切りのコメント（`// ===== 設定 =====` など）の場所で切る。** 中身は書きかえない
- ビルドなし。`index.html` が順番に読み込む。ファイルを直接開いても（`file://`）、公開URLでも、iPhone アプリでも動く形にする
- 全体をくるんでいた `(() => { … })();` は外す。ファイルをまたいで変数を使えるようにするため

| 順 | ファイル | もとの区切り | Unity では |
|---|---|---|---|
| 1 | `config.js` | 設定 | Core/Config |
| 2 | `stage.js` | 描画の準備、床 | Game/View |
| 3 | `fighter.js` | キャラクター、スキン「墨」 | Core/Config（キャラの数値）＋ Game/View（見た目） |
| 4 | `effects.js` | 効果（粒・弾・いなずま） | Core/Sim（弾）＋ Game/View |
| 5 | `sound.js` | サウンド | Game/Audio |
| 6 | `state.js` | ゲーム状態 | Core/Sim |
| 7 | `telemetry.js` | プレイ記録、詳しいプレイログ | Game/Log |
| 8 | `match.js` | 待合、試合とラウンドの始まり | Core/Sim |
| 9 | `input.js` | 入力 | Game/Input |
| 10 | `gesture.js` | ジェスチャー認識 | Core/Gesture |
| 11 | `combat.js` | わざ・ダメージ | Core/Combat |
| 12 | `cpu.js` | CPU（人の入力をまとめる `playerInput` もここ） | Core/Ai ＋ Game/Input |
| 13 | `update.js` | 更新 | Core/Sim ＋ Game/View |
| 14 | `net.js` | ネット対戦 | 持っていかない（あとで決める） |
| 15 | `menu.js` | メニュー（試合の終わり `endMatch` もここ） | Game/Ui ＋ Core/Sim |
| 16 | `camera.js` | カメラ、エイム補助 | Game/Camera |
| 17 | `hud.js` | 画面の表示（`txt` から `drawTouch` まで） | Game/Ui |
| 18 | `screens.js` | 画面遷移 | Game/Ui |
| 19 | `snapshot.js` | ログ：状態のスナップショット | Game/Log |
| 20 | `main.js` | ループ、版の確認 | Game（起動） |

中身を変えてよいのは次の3つだけ：

1. **版の番号（`GAME_VERSION`）を `index.html` に置く。** `index.html` が `css/game.css?v=版の番号` と `src/*.js?v=版の番号` の形で読み込む。公開URLでは、古いファイルと新しいファイルがまざらないようにするため。「新しい版があるか確かめる」処理は今のまま動く
2. **名前のぶつかり。** くるみを外すと、変数がブラウザのもともとの名前（`CSS` など）とぶつかることがある。ぶつかったものだけ名前を変え、報告する
3. **読み込む順のせいで動かなくなるところ**（あとのファイルの関数を、読み込みの途中で呼んでいる場合）。順番の入れかえで直し、報告する

確かめ方：`src/` を順につないだものが、もとの `<script>` の中身と同じになること（上の3つを除く）。そのうえでブラウザで実際に遊ぶ。

結果（2026-12-02）：変えたのは1だけ。2と3は起きなかった（名前の変更も、順番の入れかえもなし）。
`config.js` の `const CSS`（色の表）は、ブラウザがもともと持っている `CSS` を、このページの中では見えなくする。エラーにはならず、ゲームも `vendor/` のライブラリもブラウザの `CSS` を使っていないので、そのままにした。あとで `CSS.supports` などを使うライブラリを足すときは、こちらの名前を変える。

注意：この形を chalk-duel の main に戻すとき、`5043a8c` よりあとに main の `www/index.html` に入った変更は、Git が自動で運べない（もとの場所には転送ページを置き、中身は `src/` に分けたため）。その分は手で `web/game/src/` に写す。2026-12-02 の時点で、main はすでに v0.12.7（`9455e74`、剣士の「瞬閃」。`www/index.html` が26か所変わっている）まで進んでいる。履歴を追いやすいように、**フォルダ分け（移動だけ）と分割は別のコミットにする。**

## 4. Unity 側

- Unity 6 LTS、URP、Input System。プロジェクトは `unity/ChalkDuel/`
- 写すのは main のルール（v0.12.6：気・ため・3本先取、剣士と弓使い）
- 1行ずつ写さない。ルールは素の C#（`UnityEngine` を使わない、60Hz 固定）、見た目・入力は Unity 側、と分ける

```
unity/ChalkDuel/Assets/ChalkDuel/
├─ Core/     ルール。素の C#（Config, Sim, Combat, Gesture, Ai）
├─ Game/     Unity 側（View, Input, Camera, Ui, Audio, Log）
├─ Tests/    Core のテスト
└─ Art/, Scenes/, Settings/
```

- Game は Core を使う。Core は Game を知らない
- 持っていかないもの：ネット対戦（PeerJS）、Artifact への保存、2D版、`variants/` の2つ

## 5. 段階

| 段階 | 中身 | 担当 | 状態 |
|---|---|---|---|
| 0 | 調査と設計（この文書） | Fable | 済 |
| 1 | フォルダ分け、古いURLの転送、道具と README の直し | Opus 5.5 | 済 |
| 2 | Web 本体を機能ごとのファイルに分ける | Opus 5.5 | 済 |
| 3 | Unity の置き場所と決まり、対応表（`docs/unity-porting-map.md`） | Opus 5.5 | 済 |
| 4 | Unity を入れてプロジェクトを作る（Unity Hub） | 人 | 7章：先にファイルを書いた。Unity を入れて開くのは人 |
| 5 | Core の骨組みとテスト、ルールごとの設計書 | Opus 5.5 | 7章：Core とテストは書いた（未コンパイル）。ルールごとの設計書はまだ |
| 6 | 機能を順に写す：移動とカメラ → 斬る・体力・ラウンド → 描く技 → CPU → 弓使い・スキン → 画面・ログ → iPhone | Opus 5.5 | 次 |

各段階の終わりに Fable が動かして確かめる。

## 7. 2026-12-02 の変更：Unity 版だけのリポジトリにする

ユーザーの指示：「Web 版は新しいリポジトリに入れない」「Unity を入れる」。

- Web 版（`web/`・`www/`・`proto/`・`ryuya/`・入口の `index.html`）は外した。Web 版は今までどおり [ryuseiinomoto/chalk-duel](https://github.com/ryuseiinomoto/chalk-duel) にある。20ファイルに分けた形は、このリポジトリのコミット `371768c` に残っている（対応表はこの形で書いてある）
- Unity プロジェクトは `unity/ChalkDuel/` ではなく、リポジトリの一番上に置く（`Assets/ChalkDuel/`・`Packages/manifest.json`）。`unity/` フォルダはなくした
- この Mac に Unity も .NET もないので、Unity Hub でプロジェクトを作る代わりに、C# とパッケージの一覧を手で書いた。`ProjectSettings/`・`.meta`・シーンはない。Unity で開いたときに Unity が作る。作られたものはコミットする
- まだコンパイルしていない。最初に Unity で開いたときに出たエラーを直すところから始める
- 描き方は、まず Unity の標準（Built-in）で動く形にした（形は `CreatePrimitive`、色は `material.color`）。URP にしても同じコードで動く。URP の設定は、Unity で開いてから決める
- シーンファイルは作らず、どのシーンで再生してもゲームが立ち上がる（`Game/Bootstrap`）
- 段階4（人が Unity を入れる）・段階5（Core の骨組みとテスト）・段階6（機能を写す）を、一度に進めた。写したもの・写していないものは [`Assets/ChalkDuel/README.md`](../Assets/ChalkDuel/README.md)
