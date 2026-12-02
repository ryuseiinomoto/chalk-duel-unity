# Unity への対応表（Web 版 → Unity 版）

> Web 版のコードの場所について：このリポジトリには Web 版を置いていない（2026-12-02 に外した）。文中の `web/game/src/<ファイル>.js` は、このリポジトリのコミット `371768c` にある形（Web 本体を20ファイルに分けたもの）。分ける前のもとのファイルは [ryuseiinomoto/chalk-duel](https://github.com/ryuseiinomoto/chalk-duel) の `5043a8c` の `www/index.html`。

Web 版のどの部分が、Unity 版のどこに行くかの地図。
ルールのくわしい数値と動きは、ここには書かない。ルールごとの設計書（5章）にこれから書く。

## 0. 読み方

- 元にしたのは main の `5043a8c`（Web 版 v0.12.6：気・ため・3本先取、剣士と弓使い）
- コードの場所は `web/game/src/<ファイル>.js` で書く。これは段階2のあとの場所。もとの `www/index.html` の `<script>` を、区切りのコメント（`// ===== 設定 =====` など）のところで20個に切ったもの。行番号は変わるので書かない
- Unity の行き先は `Assets/ChalkDuel/` の下のフォルダ名で書く（`Core/Sim` など。くわしくは [`../Assets/ChalkDuel/README.md`](../Assets/ChalkDuel/README.md)）
- 長さの単位は Web 版のまま（アリーナの半径 15、キャラの身長だいたい 2.4）。時間は秒、角度はラジアン
- 「わからない」「おかしい」と思ったところは、そのまま書いてある。直すかどうかは設計書を書くときに決める

## 1. 全体で気をつけること

| 話 | Web 版 | Unity 版でどうするか |
|---|---|---|
| 時間の進み方 | 画面の1コマごとに進む。1コマの時間 `dt` は 0.033 秒で頭打ち（`main.js` の `loop`）。30 fps より遅いと、ゲームがゆっくりになる | Core は 1 秒に 60 回の決まった間かく。見た目は Core の状態を写すだけ |
| コマ数で効き方が変わる式 | `updateFighter` の `f.vel.multiplyScalar(0.9)`（KO中）、`*= 0.8`（ため中）、`*= 0.92`（ひるみ中など）は「1コマごとに何割」。速い画面ほど早く止まる | 60 Hz で同じになるように、設計書で決め直す |
| ゆっくり再生 | `update` の `timeScale`：KO のあと 0.25、線を描いている間 0.3（1人用のときだけ）。`hitStop`：当たったとき 0.05 秒止める | ルールの一部なので Core に入れる |
| 乱数 | `Math.random` がルールにも入っている（CPU の判断、CPU のねらいのずれ）。見た目（粒・床の跡・いなずまの形）にも使う | Core の乱数は種（seed）を決められるものにする。見た目の乱数は Game 側で別に持つ |
| 当たりの判定 | ネット対戦では「受けた側」が決める（`damage` の `online && t.id === 1` で止める） | ネット対戦は持っていかないので、Core がすべて決める |
| 状態と見た目がまざっている | キャラ（`makeFighter`）も弾（`addBullet`）も、ルールの値と three.js の形を同じものに持つ。弾の位置は形の位置（`b.m.position`）そのもの | Core の状態（ただの値）と、Game/View の形を分ける |
| ログがルールの中にある | `damage` などのルールの関数が、記録（`S(f)`、`L(...)`）を直接書いている | Core は「起きたこと」を出すだけ。Game/Log が受け取って書く |
| 座標の向き | three.js は右手系、Y が上、カメラの前は −Z。キャラの前は +Z で、向き `yaw` は `Math.atan2(x, z)`（前 =（sin yaw, cos yaw））| Unity は左手系、Y が上、前は +Z。`Quaternion.Euler(0, yaw の度, 0)` でも前は（sin, cos）になるので、キャラの向きの式はそのまま使える。ただし数値をそのまま写すと世界が左右反対（鏡写し）になり、「右」の向き（`playerInput` の `rx = -fz, rz = fx`）とマウスで回す向き（`rotateCam` の `camYaw -= dx`）が逆になる。どちらに合わせるかは移動の設計書で決める |
| 画面の座標 | canvas は左上が原点で、下が +y | Unity の画面座標は左下が原点で、上が +y。線の見分けは左右・上下の反転では答えが変わらない作り（`recognize` は長さと角度の大きさだけを見る）が、ボタンの位置などは直す |
| 画面の大きさ | 線の見分け、タッチのボタン、スティック、表示の大きさが、画面の大きさ（`SW`・`SH`）から決まる | Unity でも同じ考え方で、画面の大きさから計算する |
| 保存した設定 | `localStorage` の `chalkduel-skin`・`chalkduel-chara`・`chalkduel-aim`・`chalkduel-log` | Game 側で `PlayerPrefs` などに置きかえる（名前は設計書で決める） |

### 見落としやすい決まり

対応表だけを読んで作ると抜けやすいもの。2026-12-02 にコードと突き合わせて足した。ルールごとの設計書（5章）を書くときに、それぞれの設計書に入れる。

- **描く技を出せる条件がゆるい。** 人の技を止めるのは「自分が KO」か「ラウンドが終わったあと」だけ（`gesture.js` の `finishStroke`）。`cast` 自体には条件がない。ひるみ中・「ラウンド N」の表示中・ダッシュ中・ため中・空中でも出せる。CPU もひるみ中や空中で `cast` を直接呼ぶ
- **動けない状態（`busy`）は `stun > 0`、または「ラウンド N」の表示中。** KO のあとのゆっくり再生の間（`roundOver`）、生き残った側は動けるし攻撃も出せる（ダメージは入らない）。CPU だけは、その間と表示中、入力が 0 になる
- **`roundTimer`（「ラウンド N」の 1.3 秒、KO のあとの 2.4 秒）は本当の時間で減る。** キャラの残り時間・弾・いなずまは、ゆっくり再生がかかった時間で進む。`hitStop` の間とメニューで止めている間は `update` が丸ごと止まる
- **`timeScale` は目標の値へなめらかに近づく**（`timeScale += (目標 − timeScale) × min(1, rawDt × 10)`）。KO のときだけ、すぐ 0.25 にする
- **気とため。** 気の自然回復は `roundOver` の間は止まる。ためられるのは「地上・ダッシュしていない・`busy` でない」ときだけ。ため中は移動・攻撃・ジャンプ・ダッシュができない。ダメージを受けるとためが切れる
- **いなずま。** 当たりは横と奥だけの距離なので、ジャンプではよけられない。落ちる場所は出した瞬間の相手の位置で、先読みしない。押し返しはない
- **大ジャンプ。** 着地のダメージ 14、届く距離は横と奥で 3.6 より近く、相手の高さが 1.2 より低いとき。押し返しは（相手の位置 − 自分の位置）× 3、上向き 6。`usedBig` は地上でジャンプしたときと `placeFighter` でしか戻らないので、押し返しで浮いたときは前の値が残る
- **空中のチョーク弾の次まで。** 人は 0.4 秒、CPU は強さ別に 1.3／0.9／0.5 秒
- **KO されたキャラには重力がかからない。** 速さは高さの向きもふくめて、1コマごとに 0.9 倍
- **弓使いの設計書（`ranged-character-spec.md`）との食いちがいが2つある。** ①「起き上がりの無敵中の相手には当たらない」とあるが、コードに起き上がりの無敵はない（無敵はラウンドはじめの `inv: 1.2` だけ）。②「矢は相手が 2.6 より遠いとき」とあるが、コードは「高さもふくめた距離が 2.6 より近く、かつ高さの差が 1.6 より小さい」ときだけはたきで、それ以外は矢（近くても高さの差が大きければ矢）。Unity でどちらに合わせるかは、弓使いの設計書を書き直すときに決める

## 2. ファイルごとの対応（読み込む順）

### 1. `config.js`（設定）

- 役割：ゲーム全体の決まった数値と、小さな計算の道具。
- 主な中身：
  - `R`・`WIN_POINTS`・`MAX_HP`・`KI_MAX`・`SKILL_COST`・`BIG_JUMP_COST`・`GRAV`・`JUMP_V`・`BIG_JUMP_V`・`MOVE`・`DASH`：ルールの数値（3章）
  - `C`・`CSS`：色（three.js 用と画面の文字用）
  - `rand`・`clamp`・`dist2`：道具。`dist2` は横と奥だけ（2次元）の距離で、高さは見ない
- Unity での行き先：数値は `Core/Config`。色は `Game/View`・`Game/Ui`。`rand` は `Core` の種つき乱数に置きかえる。
- 気をつけること：`dist2`（2次元の距離）と `distanceTo`（高さもふくめた距離）が、場所によって使い分けられている。どちらを使うかは設計書に書く。

### 2. `stage.js`（描画の準備、床）

- 役割：three.js の準備（描画・シーン・カメラ・光）と、床（黒板）・まわりの柵・壁を作る。
- 主な中身：
  - `renderer`・`scene`・`camera`（視野 60 度）、`resize`（画面が縦長のときは視野を 60〜80 度に広げる）
  - `toon`・`withOutline`：トゥーン調の材質と、ふち線
  - `resetFloor`・`scribble`：床の絵（落書き・闘技場の白線）を canvas で描く
  - `splat`：当たったところに残るチョークの跡（最大 `SPLAT_MAX` = 600 個）
  - 柵（`posts` = 36 本、半径 `R + 0.8`）、壁（半径 48）
- Unity での行き先：`Game/View`（床・柵・壁・跡）、`Game/Camera`（視野の計算）、描き方の設定（URP にするなら）は `Settings/`。
- 気をつけること：
  - 床の絵は毎回プログラムで描いている（落書きの位置や薄さに `rand` を使う）。Unity では絵を用意するか、同じように描くかを決める
  - ルールに関わるのは `R` だけ。それ以外は見た目
  - `camera` の視野（`fov`）と横長さ（`aspect`）は、エイム補助（`aimAssistStep`）も使っている

### 3. `fighter.js`（キャラクター、スキン「墨」）

- 役割：キャラの性能の表、キャラの状態を作る、キャラの見た目（チョーク人形・墨・弓・シールドの輪など）を作る。
- 主な中身：
  - `CHARAS`：剣士（`ken`）と弓使い（`yumi`）の名前・体力・説明
  - `ARROW`・`BASH`：弓使いの矢とはたきの数値
  - `SKINS`・`mySkin`・`myChara`：選んだスキンとキャラ（`localStorage` から読む）
  - `makeFighter`：キャラの状態（位置・速さ・向き・体力・気・いろいろな残り時間）と見た目をいっしょに作る
  - `placeFighter`：ラウンドのはじめに位置と状態を戻す
  - `applyChara`・`applySkin`・`refreshWeapon`：キャラ・スキンを付けかえる
  - `makeFighterMesh`・`makeInkParts`・`inkSealTex`：見た目を three.js の形で組み立てる
- Unity での行き先：`CHARAS`・`ARROW`・`BASH` は `Core/Config`。`makeFighter` の状態の部分と `placeFighter` は `Core/Sim`。見た目の部分（`makeFighterMesh` など）は `Game/View` と `Art/`。
- 気をつけること：
  - キャラの状態の中に見た目（`f.m`）が入っている。Core のキャラは値だけにする
  - 「ねこ耳パーカー」は外のファイル（`vendor/avatar.bundle.js` の `ChalkAvatar`、VRM モデル）。Unity でどう読むかは決まっていない
  - スキンは見た目だけ。動き・当たり・技は変わらない（コードのコメントにもそう書いてある）
  - 弓使いの数値は [`ranged-character-spec.md`](ranged-character-spec.md) にある

### 4. `effects.js`（効果：粒・弾・いなずま）

- 役割：弾といなずまを出す、粒（ちり）と、浮かぶ文字（ポップアップ）を出す。
- 主な中身：
  - `spawnBullet`・`addBullet`：弾（空中のチョーク弾 `air`・チョーク砲 `line`・矢 `arrow`）を作る。ねらう先の計算と、先読み（`lead`）、CPU のねらいのずれもここ
  - `spawnBolt`・`addBolt`：いなずまの予告の輪を置く（0.8 秒後に落ちる）
  - `bullets`・`bolts`・`popups`：いま出ているものの一覧
  - `dust`・`updateParticles`：粒（最大 `PART_MAX` = 350 個）
  - `popup`：キャラの上に文字を出す
  - `warmUpEffects`：初回に止まらないよう、先に形を準備する
- Unity での行き先：弾といなずまの状態と、ねらいの計算は `Core/Sim`（または `Core/Combat`）。形・粒・ポップアップは `Game/View`・`Game/Ui`。
- 気をつけること：
  - 弾の位置は three.js の形（`b.m.position`）に入っている。Core では弾を値として持つ
  - CPU のねらいのずれ（`spawnBullet` の中）は `Math.random` を使う。ルールなので Core の乱数にする
  - 弾の動き（進む・当たる・はね返る・消える）は、ここではなく `update.js` の `update` にある
  - `spawnBullet`・`spawnBolt` はネット対戦の送信（`netSend`）もしている。Unity では外す

### 5. `sound.js`（サウンド）

- 役割：効果音をその場で作って鳴らす（音のファイルはない）。
- 主な中身：
  - `audio`：Web Audio を始める
  - `sfx`：`swing` はノイズ、そのほか11種（`hit`・`block`・`cast`・`zap`・`ko`・`point`・`fizzle`・`dash`・`jump`・`land`・`shot`）は「はじめの高さ・終わりの高さ・長さ・波の形・音量」の表で作る
- Unity での行き先：`Game/Audio`。
- 気をつけること：Unity にはこの作り方そのものはない。表から音のファイルを作って入れるか、Unity 側でプログラムで作るかを決める。Core は「音を鳴らす」を直接呼ばず、起きたことを出すだけにする。

### 6. `state.js`（ゲーム状態）

- 役割：試合全体の状態を入れる変数。
- 主な中身：`state`（`title`／`play`／`result`）、`difficulty`、`fighters`、`score`、`roundOver`・`roundTimer`・`roundMsg`、`shake`・`timeScale`・`hitStop`、`camYaw`・`camPitch`・`camDist`、`online`・`net`・`netTick`・`lastHeard`。
- Unity での行き先：試合とラウンドの値は `Core/Sim`。`shake` とカメラの値は `Game/Camera`。ネットの値は持っていかない。画面の切りかえ（`state`）は `Game/Ui`。
- 気をつけること：ファイルがまたがって、この変数を直接書きかえている。Core では1つの「試合の状態」にまとめ、書きかえる場所を決める。

### 7. `telemetry.js`（プレイ記録、詳しいプレイログ）

- 役割：1試合ごとのまとめ（`T`）とラウンドごとの集計（`RS`）を作って保存する。細かいイベントのログ（`L`）を `playlog.js` に渡す。
- 主な中身：`telemetryStart`・`roundStatsStart`・`saveLog`・`logRoundEnd`・`persistLog`・`netEvent`、集計の入れ物 `newSide`・`newStrokes`、集計を取り出す `S`、ログを書く `L`、だれかを書く `who`、数を丸める `r2`・`vec`、ラウンドの番号 `roundNo`。版の番号 `GAME_VERSION` は `index.html` の `<head>` にあり、ここでは読むだけ。
- Unity での行き先：`Game/Log`。
- 気をつけること：
  - 保存先は `localStorage`（`chalkduel-log`）と claude.ai の Artifact の DB（`window.claude.use('db')`）。Artifact は持っていかない
  - ログの中身と種類は [`logging-design.md`](logging-design.md) にある
  - ラウンドの番号（`roundNo`）がここにある。ラウンドの流れの一部として Core に持たせる

### 8. `match.js`（待合、試合とラウンドの始まり）

- 役割：試合を始める、ラウンドを始める、ネット対戦の待合。
- 主な中身：
  - `startMatch`：点数を0にして、キャラとスキンを付けて、1ラウンド目へ。1人用では相手は必ず剣士・チョーク
  - `startRound`：2人を x = −8 と +8 に置き、`roundTimer` = 1.3 秒の「ラウンド N」を出す。カメラとエイム補助も戻す
  - `clearShots`：弾といなずまを消す
  - `startLobby`・`leaveLobby`・`lobby`・`lobbyCode`：ネット対戦の待合
- Unity での行き先：`startMatch`・`startRound` のルールの部分は `Core/Sim`。画面とカメラを戻す部分は `Game`。待合は持っていかない。
- 気をつけること：`startRound` がカメラ（`camTarget`）やエイム補助の値も直接戻している。Core からは「ラウンドが始まった」を出し、Game/Camera が受けて戻す。

### 9. `input.js`（入力）

- 役割：キーボード・マウス・タッチ・トラックパッドを読む。
- 主な中身：
  - `keys`、`pendingAttack`・`pendingDash`・`pendingJump`（押した1回分）
  - キー：WASD／矢印で移動、Space でジャンプ、Shift／K でダッシュ、J で攻撃、Q を押している間マウスで線を描く
  - マウス：左クリックで攻撃。マウス操作モード（pointer lock）でなければ、同時にモードに入るよう頼む（押したまま動かすとカメラを回す）。右ドラッグで線を描く
  - タッチ：`touchButtons`（攻撃・ジャンプ・ダッシュ・ためのボタン、右下）、`drawZoneY`（画面の上から 45% より上に指を置くと描く）、左 40% でスティック、そのほかでカメラ。短いタップ（300 ms より短く動かない）は攻撃
  - トラックパッド：二本指で回す、ピンチで寄る・引く。マウスのホイールは寄る・引くだけ
  - `addStrokePt`：線の点を足す。`rotateCam`：カメラを回す
- Unity での行き先：`Game/Input`（Input System）。
- 気をつけること：
  - ため（E／C／L、ためボタン）は `cpu.js` の `playerInput` で読む。メニュー（P／M）は `menu.js`、技の表（H）は `hud.js`、ログ保存（F9）は `playlog.js`
  - `addStrokePt` は前の点から 3 ピクセルより動いたときだけ足す。この 3 は画面の大きさに合わせていない
  - pointer lock 中は、画面の真ん中から始まる「見えないカーソル」（`virt`）で線を描く
  - カメラの回る速さが道具ごとにちがう（例：pointer lock 中のマウスは `e.movementX * 0.0028`）。回すとき「どの道具か」をエイム補助に知らせる（`markManualCam`）

### 10. `gesture.js`（ジェスチャー認識）

- 役割：描いた線の形を見分けて、技を出す。
- 主な中身：
  - `recognize`：点の列から `tap`・`line`・`circle`・`zigzag`・`none` のどれかを返す。はじめに画面の大きさで正規化する（`1600 / Math.max(SW, SH * 16 / 9, 1)`）
  - `finishStroke`：結果に合わせて、攻撃（タップ）・しっぱい・気が足りない・技を出す（`cast`）を分ける
- Unity での行き先：`recognize` は `Core/Gesture`（点の列と画面の大きさを受け取る形にする）。`finishStroke` の判断は `Core/Combat`、文字と音は `Game`。
- 気をつけること：
  - `recognize` は入力と答えが決まるので、Web と Unity で同じテストデータを使える。Web 版は `window.__game.recognize` から呼べる（`main.js`）
  - 画面の大きさ `SW`・`SH` を外から読んでいる。引数にする
  - Q キーのタップは攻撃にならず、「Qを押したままマウスで描いてな」と出る

### 11. `combat.js`（わざ・ダメージ）

- 役割：描く技を出す、ダメージを与える、KO を決める。
- 主な中身：
  - `cast`：気を `SKILL_COST` 使って、シールド（`circle`）・チョーク砲（`line`）・いなずま（`zigzag`）を出す
  - `damage`：無敵・ダッシュ中・シールドなら当たらない。当たれば体力を減らし、ひるみ・押し返し・画面のゆれ・ヒットストップ、当てた側の気を +10。体力 0 で `knockOut`
  - `knockOut`：点を足し、ゆっくり再生にして、2.4 秒後に次へ
- Unity での行き先：`Core/Combat`。ゆれ・粒・音・跡・ポップアップは `Game`。
- 気をつけること：
  - `damage` の中に、ルール・見た目・音・ログ・ネット送信が全部入っている。Core に入れるのはルールだけ
  - `damage` は待合（`lobby`）のときと、ラウンドが終わったあと（`roundOver`）は何もしない
  - 弾がダッシュ中・無敵中の相手に当たっても、弾は消えずに飛び続ける（`damage` が false を返すため）

### 12. `cpu.js`（CPU）

- 役割：CPU の入力を作る。人の入力もここでまとめる。
- 主な中身：
  - `AI`：強さ3段階の表（3章）
  - `cpuInput`：決まった間かくで考え直す。飛んでくる弾にシールド・ジャンプ・ダッシュ、いなずまからにげる、技を出す、ため、近づく・横に回る・攻撃・下がる
  - `playerInput`：キー・スティックの入力を、カメラの向きに合わせた移動の向きにする
- Unity での行き先：`cpuInput` と `AI` は `Core/Ai`。`playerInput` は `Game/Input`（Core には「移動の向き＋押したボタン」だけ渡す）。
- 気をつけること：
  - `cpuInput` は `Math.random` をたくさん使う。Core の種つき乱数にする
  - `cpuInput` は技を出すとき、入力ではなく `cast` を直接呼ぶ（線は描かない）
  - CPU は1人用ではいつも剣士。`updateFighter` に CPU の弓使い用の数値（`[1.1, 0.8, 0.55]`）があるが、いまは使われない
  - `playerInput` は CPU とは関係ないが、この区切りに入っている

### 13. `update.js`（更新）

- 役割：1コマ分ゲームを進める。キャラを動かし、見た目に写す。
- 主な中身：
  - `updateFighter`：残り時間を減らす、気の自然回復とため、ジャンプ・大ジャンプ、ダッシュ、攻撃（空中のチョーク弾・弓使いの矢とはたき・剣士の3連コンボ）、歩き、重力、着地（大ジャンプの着地ダメージ）、アリーナの外に出さない、2人の押し合い
  - `update`：ゆっくり再生とヒットストップ、ラウンドの時間、2人の更新、弾の移動・当たり・はね返し・消える、いなずまが落ちる
  - `syncMesh`：キャラの状態を見た目に写す（歩きのゆれ、振りのアニメ、シールド、ための輪、点滅）
- Unity での行き先：`updateFighter` と `update` のルールの部分は `Core/Sim`（攻撃の部分は `Core/Combat`）。`syncMesh` は `Game/View`。
- 気をつけること：
  - ルールの多くはここに数値のまま書いてある（3章の後半）
  - 1章の「コマ数で効き方が変わる式」はここ
  - `update` の中で、ネット対戦の送信（0.05 秒おき）と切断の確認もしている
  - 剣士の斬りは、ボタンを押した瞬間に当たりを決める（振っている間の当たりはない）。距離は高さもふくめた距離（`dO = f.pos.distanceTo(o.pos)`）。弓使いの「はたき」も同じ `dO` を使う。弾（矢・空中のチョーク弾・チョーク砲）の当たりも高さをふくめた距離（相手の位置を 1.1 上げた点から `b.r + 0.75` より近い）。横と奥だけの距離（`dist2` など）を使うのは、大ジャンプの着地・いなずま・CPU の判断の大部分だけ
  - シールドではね返した弾は、残り時間が戻らない（ネットで受けたはね返しだけ `b.life = 2` にしている）

### 14. `net.js`（ネット対戦）

- 役割：PeerJS で友達とつなぐ。状態・攻撃・弾・KO を送り合う。
- 主な中身：`netSend`・`onNet`・`updateRemote`・`netLost`・`netReady`・`openRoom`、部屋のボタン。
- Unity での行き先：持っていかない（4章）。
- 気をつけること：`onNet` に、斬り・はたき・着地のダメージの判定が、`updateFighter` とは別に書いてある（はたきの届く距離は、ここでは 3）。写すときはこちらを見ない。

### 15. `menu.js`（メニュー）

- 役割：途中で止める・やめる。ログのコピー。試合の終わり。
- 主な中身：`openMenu`・`closeMenu`・`quitMatch`・`paused`、Esc で pointer lock が外れたらメニューを開く、P／M キー、「ログをコピー」ボタン、`endMatch`（結果の画面を出す）。
- Unity での行き先：`Game/Ui`。`endMatch` の「勝ち負けを決める」は `Core/Sim`、画面は `Game/Ui`。
- 気をつけること：1人用では止まる（`update` が進まない）。ネット対戦では止まらない。`endMatch` がこの区切りにあるのはたまたま。

### 16. `camera.js`（カメラ、エイム補助）

- 役割：自分の後ろからのカメラ。相手を画面に入れておく手伝い（エイム補助）。
- 主な中身：
  - `camTarget`：カメラが見る点（自分の位置に少しおくれてついていく）
  - `AIM`：エイム補助の数値（3章）。道具（マウス・トラックパッド・タッチ）ごとの強さ
  - `aimAssistStep`：①相手が離れていく向きに少しついていく ②相手が `keep` の線（画面の横幅の真ん中から 55%。画面の内側）より外に出たら戻す。左右だけ回す
  - `setAimAssist`・`aimAssist`：ON／OFF（`chalkduel-aim` に保存）
  - `updateCamera`：カメラの位置と向きを決める。まだ1回も試合をしていないとき（`fighters` が空）は、まわりをゆっくり回る
- Unity での行き先：`Game/Camera`。
- 気をつけること：
  - `performance.now()`（本当の時間）で「最後に手で回してから何秒」を数えている
  - 画面の横幅の角度を、カメラの視野と横長さから計算している。Unity のカメラでも同じ値が取れるか確かめる
  - カメラはルールには関わらない（攻撃の向きは `updateFighter` が自動で決める）。ただし人の移動の向きはカメラの向きで決まる

### 17. `hud.js`（画面の表示：`txt` から `drawTouch` まで）

- 役割：ゲーム中の表示を canvas 2D で毎コマ描く。
- 主な中身：
  - `drawUI`：名前・体力・気のバー（相手の気も見せる）、点数の星、待合の部屋コード、通信の速さ、画面の外の相手を指す矢印、ポップアップ、描いている線、よけ方のヒント、照準の点、「ラウンド N」などの文字
  - `drawCommands`・`paintCommands`・`glyph`：技の表（H で小さくできる）
  - `drawTouch`：タッチのボタン、スティック、描くエリアの境目の点線
  - `txt`・`bar`：文字とバーを描く道具
- Unity での行き先：`Game/Ui`。
- 気をつけること：大きさは画面から計算する（`s = clamp(Math.min(SW, SH * 1.6) / 900, 0.55, 1.4)`）。三次元の位置を画面に写す（`project(camera)`）のは、Unity ではカメラの機能で置きかえる。

### 18. `screens.js`（画面遷移）

- 役割：タイトル画面のボタン（スキン・キャラ・難しさ）と、結果の画面のボタン。
- 主な中身：スキンの行（3Dキャラが読めないときは「ねこ耳パーカー」をかくす）、キャラの行（説明を出す）、難しさ（やさしい／ふつう／つよい）、「もう一回」「タイトルへ」。
- Unity での行き先：`Game/Ui`（画面そのものは `Scenes/`）。
- 気をつけること：画面の部品は `index.html` の HTML にある（タイトルの説明文、ボタン）。Unity では作り直し。

### 19. `snapshot.js`（ログ：状態のスナップショット）

- 役割：0.5 秒おき（ログサーバーのときは 0.1 秒おき）に状態を、5 秒おきに重さを記録する。
- 主な中身：`logFrame`・`fSnap`、`lastPInp`（最後の人の入力）。
- Unity での行き先：`Game/Log`。
- 気をつけること：`lastPInp` はエイム補助（`aimAssistStep`）も使う。重さの記録（描く回数・メモリ）は Unity の道具で取り直す。

### 20. `main.js`（ループ、版の確認）

- 役割：毎コマ回す。新しい版があれば読み込み直す。
- 主な中身：`loop`（`update` → `syncMesh` → `updateCamera` → 描く → `drawUI` → `logFrame`）、`checkVersion`、テスト用の入口 `window.__game`。
- Unity での行き先：`Game` の起動の部分（Core を 60 Hz で回し、見た目を毎コマ写す）。
- 気をつけること：1章の「時間の進み方」。版の確認は持っていかない。

## 3. 数値の一覧

### 名前の付いた数値

| 名前 | 値 | 意味 | ファイル |
|---|---|---|---|
| `R` | 15 | アリーナの半径 | config |
| `WIN_POINTS` | 3 | 何本とったら勝ちか | config |
| `MAX_HP` | 180 | 体力（剣士） | config |
| `KI_MAX` | 100 | 気の上限 | config |
| `SKILL_COST` | 50 | 描く技1回に使う気 | config |
| `BIG_JUMP_COST` | 20 | 大ジャンプに使う気 | config |
| `GRAV` | 32 | 重力（／秒²） | config |
| `JUMP_V` | 11.5 | ジャンプの上向きの速さ | config |
| `BIG_JUMP_V` | 16 | 大ジャンプの上向きの速さ | config |
| `MOVE` | 7.5 | 歩く速さ | config |
| `DASH` | 24 | ダッシュの速さ | config |
| `CHARAS.ken.hp` | `MAX_HP`（180） | 剣士の体力 | fighter |
| `CHARAS.yumi.hp` | 150 | 弓使いの体力 | fighter |
| `ARROW` | `speed: 38, dmg: 9, r: 0.28, cd: 0.5, lead: 0.5` | 矢（速さ・ダメージ・当たりの半径・次まで・先読み） | fighter |
| `BASH` | `dmg: 5, kb: 15, up: 5, cd: 0.5` | 弓ではたく（ダメージ・押す速さ・上向き・次まで） | fighter |
| `SPLAT_MAX` | 600 | 床の跡の数の上限（見た目） | stage |
| `PART_MAX` | 350 | 粒の数の上限（見た目） | effects |
| `camYaw`・`camPitch`・`camDist` のはじめ | π/2・0.32・7.5 | カメラの向き・見下ろし・距離 | state |
| `GAME_VERSION` | `'0.12.6-3d'` | 版の番号 | `index.html` の `<head>` |

### CPU の強さ（`AI`、cpu）

| | `react` | `aggro` | `skill` | `guard` | `speed` | `jump` |
|---|---|---|---|---|---|---|
| やさしい（0） | 0.3 | 0.6 | 0.35 | 0.25 | 0.85 | 0.15 |
| ふつう（1） | 0.26 | 0.65 | 0.4 | 0.35 | 0.9 | 0.2 |
| つよい（2） | 0.14 | 0.85 | 0.75 | 0.7 | 1 | 0.4 |

`react` は考え直すまでの秒（×0.7〜1.3 の乱数）。ほかは確率か倍率。使い方は `cpuInput` を見る。

### エイム補助（`AIM`、camera）

| 名前 | 値 | 意味（コードのコメントから） |
|---|---|---|
| `near` | 4.5 | これより近いと何もしない |
| `far` | 8 | 「追う」が全部効く距離 |
| `farPull` | 6 | 「戻す」が全部効く距離 |
| `keep` | 0.55 | 画面の横幅の真ん中から 55% の線より外に出たら戻す |
| `keepMin` | 0.2 | `keep` の線の角度の下限（縦向きのスマホ用） |
| `pull` | 2.5 | 戻す強さ |
| `maxSpd`・`maxSpdBack` | 1.6・1.2 | 戻す速さの上限（カメラの向きと相手の向きのずれが 1.75 より大きいときは `maxSpdBack`） |
| `accel` | 5 | 戻す速さの変わり方 |
| `lookAway` | 1.2 | わざと目をそらしたあと、戻すまで待つ秒 |
| `awayHold` | 0.4 | 相手からにげている間、戻すのを止める秒 |
| `dev.mouse` | `follow: 0.5, pull: 2.5, quiet: 0.35, fade: 0.6` | マウス |
| `dev.pad` | `follow: 0.5, pull: 2.5, quiet: 0.6, fade: 0.6` | トラックパッド |
| `dev.touch` | `follow: 0.65, pull: 3, quiet: 0.15, fade: 0.4` | タッチ |

`AIM.pull`（2.5）は、いまのコードでは使われていない（戻す強さは `dev` の `pull` を使う）。

### 関数の中に書いてある数値

ダメージ・残り時間・距離・気の増え方・CPU の強さの多くは、名前を付けずに関数の中に書いてある。全部はここに書かない。**次の段階で、ルールごとの設計書に取り出す。** 場所は次のとおり。

| 関数（ファイル） | 中にある数値の種類 | 例（コードのまま） |
|---|---|---|
| `placeFighter`（fighter） | ラウンドはじめの気・無敵 | `ki: 50`、`inv: 1.2` |
| `startRound`（match） | はじめの位置、「ラウンド N」の時間 | `-8`／`8`、`roundTimer = 1.3` |
| `spawnBullet`（effects） | 弾が出る高さ・ねらう高さ、CPU のねらいのずれ | `0, 1.3, 0`、`0, 1.0, 0`、`[3.2, 2.2, 0.9]`（空中弾）・`[1.8, 1.2, 0.4]`（ほか） |
| `addBullet`・`addBolt`（effects） | 弾が消えるまで、いなずまが落ちるまで | `life: 2.2`、`t: 0.8` |
| `cast`（combat） | シールドの時間、チョーク砲 | `f.shield = 2.5`、`spawnBullet(f, o, 30, 28, 0.55, 'line')` |
| `damage`（combat） | ひるみ・点滅、ヒットストップ、当てた側の気 | `t.stun = 0.22`、`hitStop = 0.05`、`src.ki + 10` |
| `knockOut`（combat） | KO のあとのゆっくり再生と待ち時間 | `timeScale = 0.25`、`roundTimer = 2.4` |
| `updateFighter`（update） | 気の自然回復とため、ダッシュ、空中のチョーク弾、剣士の3連コンボ、歩き、着地ダメージ、アリーナの端、押し合い | `5 * dt`、`55 * dt`、`f.dashT = 0.16; f.dashCd = 0.55`、`spawnBullet(f, o, 26, 9, 0.3, 'air')`、`[8, 9, 15][f.combo]`、`f.comboT = 0.65`、`lim = R - 0.6` |
| `update`（update） | 弾の当たりの半径・はね返し・場外、いなずまの当たり、描いている間のゆっくり再生 | `b.r + 0.75`、`multiplyScalar(-1.15)`、`R + 2`、`bd < 2.9`、`24`、`0.3` |
| `cpuInput`（cpu） | 弾に気づく距離、いなずまからにげる距離、技・ため・近づく距離、横に回る強さ | `< 9`、`< 3`、`d > 7`、`d > 11`、`d > 2.2` |
| `recognize`（gesture） | 線の見分けのしきい値 | `len < 80`、`d / len > 0.88`、`acc >= 22`、`da > 1.4` |
| `updateCamera`（camera） | カメラのついていき方、高さ | `dt * 10`、`p.pos.y * 0.6 + 1.4` |
| `rotateCam`・入力の関数（input） | 回る速さ、上下の範囲、寄る・引くの範囲 | `camPitch` は `-0.05`〜`0.95`、`camDist` は `4.5`〜`12` |

## 4. 持っていかないもの

| もの | Web 版の場所 | 理由・かわりに何をするか |
|---|---|---|
| ネット対戦（PeerJS） | `net.js` 全部、`match.js` の待合（`startLobby`・`leaveLobby`）、`update` の送信、`spawnBullet`・`damage` などの中の `netSend` | 移行の設計書で「あとで決める」。Unity で対戦を作るときは、仕組みから考え直す。Core が当たりを全部決める形にしておけば、あとで足しやすい |
| claude.ai の Artifact への保存 | `telemetry.js` の `db`（`window.claude.use('db')`）、`saveLog` の保存 | Unity のゲームは Artifact の中で動かない。ログは `Game/Log` がファイルなどに書く（ログの設計書で決める） |
| 版の確認と自動の読み込み直し | `main.js` の `checkVersion` | Web の公開URLで古いファイルが残る問題のためのもの。Unity（iPhone アプリ）では、アプリの更新で済む |
| 最初の2D版 | `web/legacy/legacy-2d.html` | 参考用。いまのルールとちがう |
| 別ブランチの版の写し | `web/variants/proto/`（試作版 v0.14e）、`web/variants/ryuya/`（v0.12.5） | 写すのは main のルール（v0.12.6）だけ。ほかのルールを入れるかは、別に決める |
| テスト用の入口 | `main.js` の `window.__game` | Unity では Core を直接テストする。ただし `recognize` を Web で呼んでテストデータを作るのには使える |

## 5. 次の段階で書く設計書

ルールごとに1つずつ書く（まだない）。置き場所は `docs/`。

| 設計書（仮の名前） | 中身 | 元になるファイル |
|---|---|---|
| 動き | 歩く・向きを変える・ジャンプ・大ジャンプ・ダッシュ（むてき）・重力・アリーナの端・押し合い・座標の向き | `config.js`、`fighter.js`（`placeFighter`）、`update.js`（`updateFighter`）、`cpu.js`（`playerInput`） |
| 地上の攻撃（剣士） | 3連コンボ、当たる範囲、ダメージ、押し返し、ひるみ、自動で向く | `update.js`（`updateFighter`）、`combat.js`（`damage`） |
| 気と描く技 | 気の増え方（自然・ため・当てる）、大ジャンプの着地、チョーク砲・シールド・いなずま、弾の飛び方とはね返し、空中のチョーク弾 | `combat.js`、`effects.js`、`update.js`（`updateFighter`・`update`） |
| 線の見分け | `recognize` のしきい値、正規化、タップの扱い、テストデータ | `gesture.js`、`input.js`（`addStrokePt`） |
| CPU | 考え直す間かく、判断の順番、強さ3段階、ねらいのずれ、乱数の種 | `cpu.js`、`effects.js`（`spawnBullet`）、`update.js`（空中弾の間かく） |
| カメラとエイム補助 | 後ろからのカメラ、回す速さ、寄る・引く、エイム補助 | `camera.js`、`input.js`（`rotateCam`・ホイール）、`stage.js`（`resize` の視野） |
| ラウンドと試合の流れ | 試合・ラウンドの始まり、KO、3本先取、ゆっくり再生、ヒットストップ、止める・やめる | `match.js`、`combat.js`（`knockOut`）、`update.js`（`update`）、`menu.js` |
| 入力 | キー・マウス・タッチの割り当て、タッチのボタンとエリア | `input.js`、`cpu.js`（`playerInput`）、`menu.js`、`hud.js`（H キー） |
| 画面 | ゲーム中の表示、技の表、タッチの表示、タイトル・メニュー・結果 | `hud.js`、`screens.js`、`menu.js`、`index.html` |
| ログ | Unity で何を記録して、どこに書くか | `telemetry.js`、`snapshot.js`、`playlog.js`、[`logging-design.md`](logging-design.md) |
| 弓使い | **もうある**：[`ranged-character-spec.md`](ranged-character-spec.md) | `fighter.js`（`CHARAS`・`ARROW`・`BASH`）、`update.js` |

見た目（キャラの形・スキン・床・粒）と音は、ルールではないので設計書は後回し。`stage.js`・`fighter.js`・`effects.js`・`sound.js` を見ながら作る。

## 6. 移す順番

移行の設計書の段階6の順。どの段も、先に設計書を書いて、Core のテストを作ってから写す。

| 順 | 中身 | 主なファイル | できたといえるとき |
|---|---|---|---|
| 1 | 移動とカメラ | `config.js`、`fighter.js`、`update.js`（`updateFighter` の動き）、`cpu.js`（`playerInput`）、`input.js`、`camera.js`、`stage.js` | アリーナの中を歩く・ジャンプ・ダッシュでき、端から出ず、カメラが後ろからついてくる。60 Hz で同じ入力なら同じ動きになるテストが通る |
| 2 | 斬る・体力・ラウンド | `update.js`（剣士の攻撃）、`combat.js`（`damage`・`knockOut`）、`match.js`、`menu.js`（`endMatch`）、`hud.js`（体力・点数） | 動かない相手を3連コンボで斬ると 8・9・15 のダメージが入り、体力 0 で一本、3本で試合が終わる |
| 3 | 描く技 | `gesture.js`、`combat.js`（`cast`）、`effects.js`（弾・いなずま）、`update.js`（弾といなずまの動き）、`input.js`（線を描く） | Web 版で作った線のデータで、`recognize` と同じ答えが出る。チョーク砲・シールド（はね返し）・いなずまが出る |
| 4 | CPU | `cpu.js`、`effects.js`（ねらいのずれ） | 3つの強さで CPU と最後まで試合ができる。同じ乱数の種なら同じ動きになる |
| 5 | 弓使い・スキン | `fighter.js`、`update.js`（矢・はたき）、`ranged-character-spec.md` | 弓使いの数値が設計書と合う。スキン（チョーク・墨）を付けかえても動きが変わらない |
| 6 | 画面・ログ | `hud.js`、`screens.js`、`menu.js`、`telemetry.js`、`snapshot.js`、`sound.js` | タイトル → 試合 → 結果 → もう一回、が回る。ログが書ける |
| 7 | iPhone | `input.js`（タッチ）、`hud.js`（`drawTouch`） | iPhone の実機で、スティック・ボタン・線を描く操作で1試合できる |
