# ChalkDuel（Unity 版）

Web 版 main v0.12.6（気・ため・3本先取、剣士と弓使い）のルールを、Unity 6 LTS の C# に写したもの。
1人用（CPU 対戦）だけ。

**まだ一度もコンパイルしていない。** 書いた環境に Unity も .NET もなかったので、コードを読み直して確かめただけ。はじめて開いたときにエラーが出たら、そこから直す。

## フォルダ

```
Assets/ChalkDuel/
├─ Core/     ルール。素の C#（UnityEngine を使わない）。asmdef: ChalkDuel.Core（noEngineReferences）
│  ├─ Config/   数値（Rules・AiTable・GestureConfig・CamConfig・ViewConfig）。JS の名前をコメントに書いてある
│  ├─ Math/     Vec3・Vec2・M（float の計算）・Rng（種つき乱数 xorshift32）
│  ├─ Sim/      試合・ラウンド・キャラ・弾・いなずま・ゆっくり再生・ヒットストップ（Sim・Fighter・SimEvent など）
│  ├─ Combat/   攻撃・ダメージ・KO・描く技（cast）・線をわたしたときの判断（finishStroke）
│  ├─ Gesture/  線の見分け（recognize をそのまま写したもの）
│  └─ Ai/       CPU（cpuInput）
├─ Game/     Unity 側。asmdef: ChalkDuel.Game（ChalkDuel.Core と Unity.InputSystem を使う）
│  ├─ Bootstrap.cs  Play を押すと GameRoot を作る（どのシーンでも、空のシーンでも）
│  ├─ GameRoot.cs   毎コマの流れ、Core を 1/60 秒ごとに進める、起きたことから音・粒・ゆれ・文字を出す、画面の切りかえ
│  ├─ View/     床・キャラ・弾・いなずま・粒（CreatePrimitive だけで作る）
│  ├─ Input/    キーボードとマウス（Input System）
│  ├─ Camera/   後ろからのカメラとエイム補助
│  ├─ Ui/       IMGUI（OnGUI）の画面：タイトル・ゲーム中の表示・メニュー・結果・ポップアップ
│  └─ Audio/    効果音（JS の表からその場で作る、かんたんな写し）
└─ Tests/    Core の EditMode テスト。asmdef: ChalkDuel.Tests
```

Core は Game を知らない。Game は Core の状態を読み、`Sim.Step(入力)` を呼ぶだけ。
Core で起きたこと（当たった・KO・技を出した・ポップアップの文字など）は `Sim.Events` にたまり、Game が読んで見た目と音にする。

## 動かし方

1. Unity Hub でこのリポジトリのいちばん上のフォルダ（`Assets/` と `Packages/` があるところ）を Unity 6 LTS で開く
2. 「新しい入力（Input System）のバックエンドを有効にして再起動するか」と聞かれたら Yes を押す
   - 聞かれなかったときは Edit > Project Settings > Player > Active Input Handling を「Input System Package (New)」か「Both」にする
3. どのシーンでもよい（File > New Scene の空のシーンでもよい）ので、Play を押す
4. タイトルで難しさを押すと始まる。ゲームの画面をクリックするとマウスでカメラを回せる。Esc でメニュー

操作：WASD 移動、マウス カメラ、ホイール 寄る・引く、左クリック 攻撃（J でも）、Space ジャンプ（空中でもう一回で大ジャンプ）、
Shift ダッシュ（K でも）、E 長押し ため（C・L でも）、Q を押しながらマウスを動かす（または右ドラッグ）で線を描く、
P・M・Esc メニュー、H 技の表。

描き方は Built-in でも URP でも、設定なしで出るはず（形は `GameObject.CreatePrimitive`、色は既定の材質の写しの色を変えるだけ。`Shader.Find` は使っていない）。URP はまだ入れていない。

## テストの動かし方

Window > General > Test Runner を開き、EditMode のタブで Run All。

テストの中身：線の見分け（まっすぐ・まる・ジグザグ・タップ・ななめで反転した線・上下左右の反転・見分けられない U の字。答えは JS の recognize と同じになるのを node で確かめた）、
数値の確かめ、体力 0 で KO と相手に1点、3点で試合が終わる（勝ちと負けの両方）、同じ種と同じ入力なら同じ状態（3600 回）、
技を出すと気が 50 減る（Step を通したときの「気が足りない」も）、弓使いの体力 150、無敵中は当たらない、剣士の3連コンボが 8・9・15。

## 写したもの

- 動き：歩く・向く・ジャンプ・大ジャンプ（気 20、着地のダメージ 14 と押し返し）・ダッシュ（0.16 秒むてき）・ため・気の自然回復・重力・アリーナの端・押し合い
- 攻撃：剣士の3連コンボ（届く距離・角度・高さ、前へ出る、押し返し）、空中のチョーク弾、弓使いの矢（先読み 50%、後ろへ下がる）とはたき
- 描く技：チョーク砲・シールド（弾をはね返す）・いなずま。線の見分け（recognize）
- ダメージ・ひるみ・KO・3本先取・ラウンドのはじめ（位置・気 50・無敵 1.2 秒）・ゆっくり再生（KO のあと 0.25、描いている間 0.3）・ヒットストップ 0.05 秒
- CPU（3つの強さ、乱数は種つき。1人用の CPU はいつも剣士）
- カメラ（後ろから、マウスで回す、ホイールで寄る・引く）とエイム補助（ON／OFF は PlayerPrefs の `chalkduel-aim`）
- 画面：タイトル（難しさ・キャラ・エイム補助。キャラは `chalkduel-chara`）、体力・気のバー、星、VS、「ラウンド N」「一本！」、ポップアップ、描いている線、技の表、よけ方のヒント、画面の外の相手の矢印、メニュー、結果

## まだやっていないこと

- タッチ（スマホ）の操作（`Game/Input/InputReader.cs` に TODO）
- トラックパッドの二本指で回す・ピンチ
- スキン（墨・ねこ耳パーカー）。いつもチョーク人形
- 効果音はかんたんな写しだけ（swing のフィルターなし）。音の設計は未定
- プレイのログ（telemetry・snapshot・playlog）
- ネット対戦（PeerJS）
- URP の設定、トゥーン調の見た目・ふち線、床の落書き・チョークの跡
- `Scenes/`・`Art/`・`Settings/` は作っていない（Bootstrap がシーンなしで動かす）

## JS から変えたところ（コードの `// NOTE:` の一覧）

| 場所 | 中身 |
|---|---|
| `Core/Combat/Sim.Combat.cs`（Attack） | 弓使いの「はたき／矢」の分かれ目は JS に合わせた（高さもふくめた距離 2.6 より近く、かつ高さの差 1.6 より小さいときだけはたき）。`ranged-character-spec.md` の「相手が 2.6 より遠いと矢」とはちがう |
| `Core/Combat/Sim.Combat.cs`（Damage） | `ranged-character-spec.md` の「起き上がりの無敵」は JS にないので入れていない（無敵はラウンドはじめの 1.2 秒だけ） |
| `Core/Combat/Sim.Combat.cs`（Damage） | 試合が終わったあと（MatchOver）はダメージが入らない。JS では試合が終わると update が止まるので、ふるまいは同じ |
| `Core/Sim/FrameInput.cs` | 押した1回分（攻撃・ダッシュ・ジャンプ）は Core のキャラが持つ（JS は input.js）。ヒットストップ中などキャラが動かない Step では残る。ふるまいは JS と同じ |
| `Game/GameRoot.cs` | JS は1コマの時間を 0.033 秒で頭打ち（30 fps より遅いとゆっくり）。Unity 版は1コマで最大 5 回（12 fps）まで Core を進めて追いつく |
| `Game/Camera/OrbitCamera.cs`・`Game/Input/InputReader.cs` | Core の座標をそのまま Unity に写しているので、世界は Web 版の鏡写しになる。操作が同じ感じになるよう、マウスで回す向き（`camYaw += dx`、JS は `-=`）と、移動の「右」（`rx = cos yaw, rz = -sin yaw`、JS は `rx = -fz, rz = fx`）を逆にした。ルールは左右対称なので、勝ち負けには関係しない |
| `Game/Input/InputReader.cs` | カーソルを固定していないときの左ドラッグでカメラを回す（JS の 0.005／0.004）は写していない（クリックですぐ固定されるため） |
| `Game/Input/InputReader.cs` | ホイールはトラックパッドと見分けられないので、寄る・引くを 0.08 秒に1回に間引く（`CamConfig.WHEEL_MIN_GAP`、JS にない値） |
| `Game/Input/InputReader.cs` | 線の点の間かく 3 ピクセルは Unity の画面のピクセル（JS は CSS ピクセル）。高解像度の画面では細かくなる。見分けは画面の大きさで正規化するので答えへの影響は小さいはず（未確認） |
| `Game/View/ArenaView.cs` | 床は四角ではなく同じ大きさの円。落書き・壁の文字・チョークの跡はなし |
| `Game/View/FighterView.cs` | シールドとための輪は小さな箱を並べた不透明の輪（JS は半透明のトーラス）。影は暗い色の円（JS は半透明）。スキンはまだない |
| `Game/Ui/GameGui.cs`（技の表） | 「二本指スワイプ／視界を回す」を「マウス／視界を回す」にした |
| `Game/Ui/GameGui.cs`（タイトル） | HTML の説明から、トラックパッド・スマホ・「≡ メニュー」ボタンの話をはずした |

ほかに、JS で「1コマごとに何割」の式（KO 中の 0.9、ため中の 0.8、ひるみ中などの 0.92）は、Core の1回（1/60 秒）ごとに同じ倍率をかけている。JS を 60 fps で動かしたときと同じ効き方になる（`Core/Config/Rules.cs` と `Core/Sim/Sim.Fighter.cs` にコメント）。
