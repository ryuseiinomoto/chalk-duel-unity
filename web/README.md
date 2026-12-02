# チョーク決闘 Web 版

three.js で作ったブラウザ版。このフォルダの中だけで動く。
`npm run …` は、どれも `web/` に入ってから（`cd web`）実行する。

## 遊び方（3D版）
- 移動：WASD　カメラ：マウス（画面をクリックするとマウス操作モード、Escで解除）／トラックパッド二本指スワイプ（ピンチで寄る・引く）
- 攻撃：左クリック（連打で3連コンボ）。空中で押すと相手を自動で狙うチョーク弾
- ジャンプ：Space。空中でもう一回押すと大ジャンプ（気を20使う、着地でまわりにダメージ）
- ダッシュ：Shift（一瞬むてき）　ため：E 長押し（気がたまる）
- Qを押しながらマウスを動かして線を描く（右ドラッグでも可、気を半分使う）：まっすぐ＝チョーク砲、まる＝シールド（弾をはね返す）、ジグザグ＝いなずま
- キャラ選択（v0.12.6）：タイトルで「剣士（近距離）」か「弓使い（遠距離）」を選ぶ。弓使いは地上の攻撃が矢になり、近づかれると弱く、体力は少なめ。スキンとは別に選べて、ネット対戦では相手にも伝わる。くわしい数値は [docs/ranged-character-spec.md](../docs/ranged-character-spec.md)（Unity で作り直すときの設計書）
- エイム補助（v0.12.4）：相手が離れているとき、カメラが相手を少し追って画面に入れる（ロックオンではない）。自分でカメラを回している間は止まる。タイトルの下とメニューの「エイム補助」ボタンで ON／OFF（最初は ON）
- スマホ：左下でスティック、右下でカメラ、タップで攻撃、ボタンで攻撃・ジャンプ・ダッシュ・ため。画面の上のほう（点線より上）に指で線を描くと技が出る

## 友達とネット対戦
**試作版（v0.14ルール＋エイム補助）** は https://ryuseiinomoto.github.io/chalk-duel/proto/ で遊べる（`web/variants/proto/` フォルダ。`proto/extended-prototype` ブランチの `www/` を写したもの）。
- 部屋はいつもの版とは別（部屋コードが同じでも、いつもの版の人とはつながらない）。友達にも `/proto/` のURLを開いてもらう
- 試作版を更新したら、`proto/extended-prototype` の `www/index.html`・`playlog.js`・`vendor/` を `web/variants/proto/` に写し直し、部屋の名前 `chalkduel-v1-`／`BroadcastChannel('chalkduel-'` を `chalkduel-proto-` に変える

**ryuya 版（間合いを取っても攻撃できる）** は https://ryuseiinomoto.github.io/chalk-duel/ryuya/ で遊べる（`web/variants/ryuya/` フォルダ。`ryuya/ranged-attack` ブランチの `www/` を写したもの）。
- 近いと斬る（届く距離 3.0m）、離れていると攻撃で「斬撃波」が飛ぶ（6ダメージ、シールドではね返せる、ダッシュでよけられる）
- 部屋はいつもの版・試作版とは別（`chalkduel-ryuya-`）。友達にも `/ryuya/` のURLを開いてもらう
- 更新したら、`ryuya/ranged-attack` の `www/index.html`・`playlog.js`・`vendor/`・`models/` を `web/variants/ryuya/` に写し直す

公開URL https://ryuseiinomoto.github.io/chalk-duel/ を2人とも開く。
1. 1人が「友達と対戦：部屋を作る」を押す → 4けたの部屋コードが出る
2. もう1人がそのコードを入れて「部屋に入る」
- 通信は PeerJS（WebRTC）で直接つなぐ方式。学校や会社のネットなど、環境によってはつながらないことがある
- 当たり判定は「受けた側」が決める（`game/src/net.js`）
- 途中でやめる：画面上の「≡ メニュー」か Pキー

## ファイル
- `game/index.html`：ゲームのページ（3D版、three.js 使用）。版の番号 `GAME_VERSION` と、`src/` を読み込む順番のリストがある
- `game/css/game.css`：見た目（もとは `index.html` の `<style>`）
- `game/src/`：ゲーム本体。機能ごとに20ファイルに分けてある（下の表）
- `game/playlog.js`：詳しいプレイログ
- `game/vendor/three.min.js`：three.js 0.149.0
- `game/vendor/peerjs.min.js`：PeerJS 1.5.4（ネット対戦用）
- `game/vendor/avatar.bundle.js`、`game/models/girl.vrm`：3Dキャラ（下の「キャラクター」）
- `variants/proto/`、`variants/ryuya/`：別ブランチの版の写し（手を入れない。上の「友達とネット対戦」）
- `legacy/legacy-2d.html`：最初に作った2D版（参考用）
- `avatar-src/`：3Dキャラの元ファイル（まとめると `game/vendor/avatar.bundle.js` になる）
- `tools/`：ログ・ビルドの道具
- `package.json`、`package-lock.json`、`capacitor.config.json`：npm と iPhone アプリの設定

### `game/src/` のファイル（読み込む順）
| ファイル | 中身 |
|---|---|
| `config.js` | 設定（アリーナの大きさ・数値・色） |
| `stage.js` | 描画の準備（three.js の場面・光）と床の黒板 |
| `fighter.js` | キャラクター（スキン・キャラの種類・体の作り）とスキン「墨」 |
| `effects.js` | 効果（粒・弾・いなずま） |
| `sound.js` | 効果音 |
| `state.js` | ゲーム状態の変数 |
| `telemetry.js` | プレイ記録と詳しいプレイログ |
| `match.js` | 待合と、試合・ラウンドの始まり |
| `input.js` | 入力（キーボード・マウス・タッチ・パッド） |
| `gesture.js` | ジェスチャー認識（描いた線を技に変える） |
| `combat.js` | わざとダメージ |
| `cpu.js` | CPU の動きと、プレイヤーの入力まとめ |
| `update.js` | 毎フレームの更新 |
| `net.js` | ネット対戦（PeerJS） |
| `menu.js` | メニュー（途中でやめる）と試合の終わり |
| `camera.js` | カメラとエイム補助 |
| `hud.js` | 画面の表示（HP・気・技の表・タッチボタン） |
| `screens.js` | タイトルと結果の画面のボタン |
| `snapshot.js` | ログ用の状態のスナップショット |
| `main.js` | ループ、版の確認、`window.__game` |

直すときの決まり:
- 版の番号は `game/index.html` の `GAME_VERSION` だけに書く（`css/game.css` と `src/` のファイルの両方に `?v=版の番号` が付くので、公開URLで古いファイルがまざらない）
- ファイルは `index.html` のリストの順に読み込む。あとのファイルは前のファイルの変数や関数を使える。読み込みの途中で、あとのファイルの関数を呼ばないこと
- ビルドも ES モジュールも使っていない（`file://` で直接開いても動くように）。そのかわり全体をくるむ関数がないので、どのファイルの変数もほかのファイルから見える。名前がかぶらないように気をつける。`config.js` の `CSS`（色の表）はブラウザがもともと持っている `CSS` と同じ名前で、このページの中ではブラウザの方が見えなくなる。いまはゲームもライブラリも使っていないので問題ない。`CSS.supports` などを使うライブラリを足すときは、こちらの名前を変える。
- ファイルを足すときは、`src/` に置いて `index.html` のリストに名前を足す（`tools/build-artifact.mjs` もこのリストを読む）

## プレイログを取りながら遊ぶ
```
cd web
npm run play:log     # http://127.0.0.1:8787 を開いて遊ぶ（Ctrl+C で止める）
npm run log:report   # いちばん新しいセッションの要点を表示
```
ログは `web/logs/<日時>_<セッションID>/` に保存される（Git には入らない）。
`index.html` を直接開いたときは F9 でログをダウンロードできる。
何を取っているかは [docs/logging-design.md](../docs/logging-design.md)。

公開版（claude.ai の Artifact）: https://claude.ai/artifact/J4tcsnrX3i2dSaTvNivCeL
ここで遊んだログは Artifact の db に保存される（持ち主・編集者のみ）。ページは `web/` で `node tools/build-artifact.mjs` を実行して作る（`web/dist/artifact/` にできる）。

## PCで遊ぶ
`game/index.html` をブラウザで開くだけ。うまく動かないときは `web/` で `npm start` を実行してローカルサーバーを立てて開く。

## iPhoneアプリにする（Mac + Xcode が必要）
```
cd web
npm install
npx cap add ios
npx cap sync ios
npx cap open ios   # Xcodeが開くので、実機かシミュレータで実行
```
App Store 提出には Apple Developer Program（年 12,980円前後）への登録と、
`capacitor.config.json` の `appId` を自分のもの（例: com.あなたの名前.chalkduel）に変えることが必要。
アプリの中身は `game/` フォルダ（`capacitor.config.json` の `webDir`）。

## キャラクター（3Dモデル）

最初は全員チョーク人形です。タイトル画面の「スキン」で「ねこ耳パーカー」を選ぶと、自分のキャラが VRM の3Dモデルになります（[vrm-stage](https://github.com/ryuseiinomoto/vrm-stage) の「廃墟の街」の見た目を、対戦用に組み直したもの）。選んだスキンは覚えていて、ネット対戦では相手の画面にも出ます（2人とも選んだら、相手は色ちがい）。モデルは選んだときに初めて読み込みます。

「墨（笠の浪人）」を選んだら、浅くて前後に長い墨色の笠・墨色の羽織と袴・刀の姿になるで（帯の色は黄／ピンクのプレイヤー色）。見た目だけやから、動き・当たり・技はチョーク人形と同じや。黒板の上で見えやすいように、ふち線は白にしてる。ネット対戦では相手の画面にも出るで（相手が古い版やったら、相手の画面ではチョーク人形のまま）。

| 場所 | 内容 |
|---|---|
| `game/models/girl.vrm` | モデル本体（スマホ向けに絵を小さくしたもの） |
| `avatar-src/avatar.js` | 読み込み、色、小物、動き（立ち・走り・ジャンプ・ダッシュ・ため・斬り・のけぞり） |
| `avatar-src/outfit.js` | パーカーと厚底ぐつ（vrm-stage から持ってきたもの） |
| `game/vendor/avatar.bundle.js` | 上の2つと three-vrm を1つにまとめたもの。ゲームはこれを読み込む |

- `avatar-src/` を直したら `web/` で `npm install` のあと `npm run build:avatar` でまとめ直す
- モデルを差し替えるとき（`web/` で）: `python3 tools/optimize-vrm.py 元のファイル.vrm game/models/girl.vrm`
- モデルが読み込めなかったときは、自動でチョーク人形のまま遊べる

クレジットとライセンスは、一番上の [README.md](../README.md#クレジット) にある。
