# ChalkDuel（Unity 版）

Web 版 main v0.12.6（気・ため・3本先取、剣士と弓使い）のルールを、Unity 6.3 LTS の C# に写したもの。
1人用（CPU 対戦）だけ。1対1 のほかに、2対2 のチーム戦（自分＋味方の CPU 対 相手の CPU 2人。Web 版にない）がある：`docs/team-battle-spec.md`。

2026-12-03：Unity 6.3 LTS（6000.3.29f1）でコンパイルが通り、再生でタイトル画面が出るところまで確かめた。試合の中身とテストは、まだ Unity で確かめていない。

## フォルダ

```
Assets/ChalkDuel/
├─ Core/     ルール。素の C#（UnityEngine を使わない）。asmdef: ChalkDuel.Core（noEngineReferences）
│  ├─ Config/   数値（Rules・AiTable・GestureConfig・CamConfig・ViewConfig）。JS の名前をコメントに書いてある
│  ├─ Math/     Vec3・Vec2・M（float の計算）・Rng（種つき乱数 xorshift32）
│  ├─ Sim/      試合・ラウンド・キャラ・弾・いなずま・ゆっくり再生・ヒットストップ（Sim・Fighter・SimEvent など）
│  ├─ Combat/   攻撃・ダメージ・KO・描く技（cast）・線をわたしたときの判断（finishStroke）
│  ├─ Gesture/  線の見分け（recognize をそのまま写したもの）
│  ├─ Progress/ ポイント・セーブの中身（Profile）・武器のレベルの表（Unity 版だけ。docs/progress-spec.md）
│  └─ Ai/       CPU（cpuInput）
├─ Game/     Unity 側。asmdef: ChalkDuel.Game（ChalkDuel.Core と Unity.InputSystem を使う）
│  ├─ Bootstrap.cs  Play を押すと GameRoot を作る（どのシーンでも、空のシーンでも）
│  ├─ ProfileStore.cs  記録（Profile）をこの端末に保存する・読む（PlayerPrefs の chalkduel-profile）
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
4. タイトルで難しさを押すと始まる（「モード」で 1対1 か 2対2 を選べる）。ゲームの画面をクリックするとマウスでカメラを回せる。Esc でメニュー

操作：WASD 移動、マウス カメラ、ホイール 寄る・引く、左クリック 攻撃（J でも）、Space ジャンプ（空中でもう一回で大ジャンプ）、
Shift ダッシュ（K でも）、E 長押し ため（C・L でも）、Q を押しながらマウスを動かす（または右ドラッグ）で線を描く、
P・M・Esc メニュー、H 技の表。

描き方は URP 17.3（2026-12-03 に Built-in から切りかえた）。設定は `Assets/ChalkDuel/Settings/`（`Editor/PipelineSetup.cs` が作る。色空間はリニア、HDR、やわらかい影、SSAO）。
見た目は 2026-12-03 のユーザーの方針で、Web 版の写しではなく「Unity を活かした本物らしい見た目」と「当てたところに色が塗られる爽快感」にしている（ルールは Web 版 v0.12.6 のまま）。
- 舞台：`Game/View/ArenaView.cs`・`Game/View/Stage/`（午後の教室、床に置いた大きな黒板、窓の日ざし、画面の効果）
- キャラ：`Game/View/FighterView.cs`・`Game/View/Fighter/`（チョークでできた人形、スキン「墨」、体に付く塗料、動きのばね）
- スキン「ねこ耳パーカー」：`Game/View/Avatar/`（VRM のモデル `Art/Avatar/Resources/Avatar/girl.vrm` を UniVRM 0.131.4 で読む。色・眼帯とねこ耳・パーカーと厚底ぐつ・動きは Web 版 avatar.js・outfit.js の写し）。
  `Editor/AvatarImport.cs` が、まっさらな Library で girl.vrm の読みこみがシェーダーより先になって失敗したときに、自動で読み直す（アプリを作る前にも確かめる）
- 塗料と手ごたえ：`Game/View/Paint/`（床の塗料）・`Game/View/Fx/`（粒・カメラのパンチ・当たった瞬間の画面の効果）
- 絵（色・でこぼこ）はファイルを使わず、起動したときにその場で作る
- 見た目「マンガ」（2026-12-03、はじめは ON）：画面の効果のあとに、色を残したままカラーマンガの絵にする（明るさを帯にそろえて鮮やかに、影だけ墨の網点、奥行きのふちに墨の線、光るエフェクトは元の色）。
  `Game/View/Fx/MangaLook.cs`・`Resources/Shaders/MangaLook.shader`、数値は `FxConfig` の `MANGA_*`。タイトルとメニューの「見た目：マンガ／ふつう」で切りかえる（PlayerPrefs `chalkduel-look`）
- カメラは肩ごし（右へ 0.85 m、距離 6 m。`CamConfig.SHOULDER`・`DIST0`）、照準はまん中をあけた十字

確かめ方：エディタを閉じて `tools/unity-check.sh`（コンパイル・EditMode・PlayMode の場面の絵を `Logs/unity-check/shots/` に出す）。画面なし（`-batchmode`）で動くあいだは音を出さない（`Bootstrap.MuteWhenBatchMode`）。
Mac 用のアプリは ChalkDuel > 開発 > Mac 用のアプリを作る（`Builds/ChalkDuel.app`）。
アプリの自動撮影（開発用、`Game/AutoShot.cs`）：`Builds/ChalkDuel.app/Contents/MacOS/chalk-duel-unity -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -chalkduel-autoshot 保存先`。
タイトル → 試合（自分も CPU）→ 当たった直後 → メニュー → 結果 を文字やボタンごと PNG に撮って、アプリを閉じる。`-chalkduel-skin chalk|sumi|neko`・`-chalkduel-chara ken|yumi`・`-chalkduel-mode 1v1|2v2` も付けられる（選んだスキンはアプリに覚えられる）。

スマホ向けの設定：品質レベル 0〜2 は軽い URP 設定 `ChalkDuel-URP-Mobile`（描く大きさ 0.8、MSAA 2、影 1 段、SSAO なし）。スマホではぼかし（被写界深度）を切り、Bloom を 1/4 の大きさにする。
フレームは 60 fps（`GameRoot` の `Application.targetFrameRate`）、画面は消えないようにしている。文字とボタンの大きさは Mac では窓の高さ 800 を 1 倍、スマホでは dpi で決める（`Ui/ChalkStyle.CssPx`。HUD とタッチ操作で同じ値）。

## テストの動かし方

Window > General > Test Runner を開き、EditMode のタブで Run All。

テストの中身：線の見分け（まっすぐ・まる・ジグザグ・タップ・ななめで反転した線・上下左右の反転・見分けられない U の字。答えは JS の recognize と同じになるのを node で確かめた）、
数値の確かめ、体力 0 で KO と相手に1点、3点で試合が終わる（勝ちと負けの両方）、同じ種と同じ入力なら同じ状態（3600 回）、
技を出すと気が 50 減る（Step を通したときの「気が足りない」も）、弓使いの体力 150、無敵中は当たらない、剣士の3連コンボが 8・9・15。
JS と同じ数になるか（`JsParityTests`。場面は `JsScenario`、答えは index.html のルールの関数を node でそのまま動かした値）：
ジャンプと大ジャンプの着地ダメージ、3連コンボ（ダメージ・押し返し・前へ出る）、弓使いの矢の先読みと反動、はたき、シールドではね返したチョーク砲、
いなずま、ためと描いている間のゆっくり再生、空中のチョーク弾、CPU の判断（3つの強さ。乱数を引いた回数まで同じ）。
チーム戦（`TeamTests`）：人数 1 なら今までの1対1 と同じ試合、4人の位置、ねらう相手、1人の KO ではラウンドが終わらず2人で終わる、次のラウンドで全員が起きる、弾といなずまが味方に当たらない、斬りが前の2人に当たる、CPU だけの 2対2 が終わる・同じ種なら同じ試合。
自分も CPU（`Sim.CpuP1`）：CPU どうしの試合が終わる・同じ種なら同じ試合（3つの強さと弓使い）、自分の入力を使わない。
ポイント・セーブ・武器のレベル（`ProgressTests`）：記録を文字にして読みもどす（こわれた文字でも落ちない）、勝ち負けと強さ別のポイント、
解放は順番でポイントが足りないとできない、装備は解放した段だけ、段ごとの斬りのダメージと届く距離・矢のダメージと速さ、はたきと空中のチョーク弾は変わらない。

Unity がなくても、Core と Tests は素の C# なので .NET SDK だけで動かせる（`tools/core-test.sh`。Unity の画面・入力のコードは確かめられない）。

## 写したもの

- 動き：歩く・向く・ジャンプ・大ジャンプ（気 20、着地のダメージ 14 と押し返し）・ダッシュ（0.16 秒むてき）・ため・気の自然回復・重力・アリーナの端・押し合い
- 攻撃：剣士の3連コンボ（届く距離・角度・高さ、前へ出る、押し返し）、空中のチョーク弾、弓使いの矢（先読み 50%、後ろへ下がる）とはたき
- 描く技：チョーク砲・シールド（弾をはね返す）・いなずま。線の見分け（recognize）
- ダメージ・ひるみ・KO・3本先取・ラウンドのはじめ（位置・気 50・無敵 1.2 秒）・ゆっくり再生（KO のあと 0.25、描いている間 0.3）・ヒットストップ 0.05 秒
- CPU（3つの強さ、乱数は種つき。1人用の CPU はいつも剣士）
- カメラ（後ろから、マウスで回す、ホイールで寄る・引く）とエイム補助（ON／OFF は PlayerPrefs の `chalkduel-aim`）
- 画面：タイトル（難しさ・キャラ・エイム補助。キャラは `chalkduel-chara`）、体力・気のバー、星、VS、「ラウンド N」「一本！」、ポップアップ、描いている線、技の表、よけ方のヒント、画面の外の相手の矢印、メニュー、結果

## Unity 版で足した遊び

- 称号：通算 10・100・1000 勝でもらえる。タイトルと結果の画面に出る（`Core/Titles/`・`Game/Titles/`。決まりは `docs/titles-spec.md`、勝ち数はセーブの土台 `ProfileStore` の `wins`）

## レア武器（Unity 版だけ。Web 版にない）

試合が終わるたびに、低い確率で、まだ持っていないレア武器が 1 つ手に入る。レア武器は武器の見た目だけで、強さ・当たり・技は変わらない。キャラ（スキン）の見た目も変えない。
手に入れたものは、タイトルの「レア武器」の行で付けられる（「ふつう」でもとの武器）。剣（大きなチョーク・墨の刀）にも弓にも、いま持っている武器にそのままかかる。

- 確率：勝った試合 3%、負けた試合 1%（`Core/Loot/RareDrop.cs` の `RATE_WIN`・`RATE_LOSE`）。途中でやめた試合と、自分も CPU の試合（`Sim.CpuP1`）では落ちない。全部持っていたら落ちない
- どれが落ちるか：持っていないものの中から、重みで選ぶ（`WEIGHTS`）

| id | 名前 | 重み | 見た目 |
|---|---|---|---|
| `kin` | ★黄金 | 50 | 金の武器。金色の光がゆっくり強弱する。振りの残りも金色 |
| `onibi` | ★鬼火 | 35 | 青い火をまとう。青い光がゆらぐ。振りの残りは水色 |
| `niji` | ★虹 | 15 | 白銀の武器に、色の流れる光。振りの残りも色が流れる |

- 作り：`Game/View/Fighter/RareWeaponFx.cs` が、武器の材質を写して色・金属らしさ・光（`_EmissionColor`。Bloom でにじむ）を変え、まわりに光のにじみ（半透明の板 2 枚）を足す。色と光の数は `Game/View/RareWeapons.cs` の `Look`
- 軽さの決まり：粒は出さない。足すのは板 2 枚と写した材質だけ。毎コマするのは色を入れること（数こ）だけ。武器の形・絵・モデルは足していない
- 保存：持っているものは PlayerPrefs の `chalkduel-rare-weapons`（id をカンマでつなぐ）、付けているものは `chalkduel-rare-weapon`
- 落ちたら結果の画面に「レア武器「…」を手に入れた！」と出る（`GameRoot.LastDrop` を `GameGui` が読む）
- 確かめるための近道（エディタで再生中）：ChalkDuel > 開発 > 「レア武器：次の試合でかならず落とす」「全部もらう」「全部なくす」
- テスト：`Tests/RareDropTests.cs`（確率より下のときだけ落ちる・重みどおりに選ぶ・持っているものは落ちない・全部持っていたら落ちない・2万試合で 3% 前後）

## Unity 版だけの機能

- ポイント・セーブ・武器のレベル（剣・弓それぞれ 5 段。試合でポイントがたまり、タイトルで解放する）。数値と保存の形は [docs/progress-spec.md](../../docs/progress-spec.md)

## まだやっていないこと

- トラックパッドの二本指で回す・ピンチ
- プレイのログ（telemetry・snapshot・playlog）
- ネット対戦（PeerJS）
- iPhone の実機での確かめ（速さ・タッチ・安全な範囲・フォント）。タッチの操作は書いたが、まだ指で動かしていない
- その場で作っている絵を、エディタで先に作って圧縮して置く（起動の時間とメモリを減らす）
- girl.vrm の絵の圧縮（いまはアプリに 25.8 MB のまま入る）
- iPhone に出すときの bundle id・署名のチーム、画面の向き（いまは縦も許している）

## JS から変えたところ（コードの `// NOTE:` の一覧）

| 場所 | 中身 |
|---|---|
| `Core/Combat/Sim.Combat.cs`（Attack） | 弓使いの「はたき／矢」の分かれ目は JS に合わせた（高さもふくめた距離 2.6 より近く、かつ高さの差 1.6 より小さいときだけはたき）。`ranged-character-spec.md` の「相手が 2.6 より遠いと矢」とはちがう |
| `Core/Combat/Sim.Combat.cs`（Damage） | `ranged-character-spec.md` の「起き上がりの無敵」は JS にないので入れていない（無敵はラウンドはじめの 1.2 秒だけ） |
| `Core/Combat/Sim.Combat.cs`（Damage） | 試合が終わったあと（MatchOver）はダメージが入らない。JS では試合が終わると update が止まるので、ふるまいは同じ |
| `Core/Config/Rules.cs`（STEP_DT） | 時間がちょうど 1/60 秒の倍のもの（ラウンドの表示 1.3 秒、ヒットストップ 0.05 秒、いなずま 0.8 秒など）は、float の Core と double の JS（ちょうど 60 fps）で終わる回が 1 回ずれることがある。気がちょうど 50 になる回の「気が足りるか」も同じ。JS も1コマの時間がゆれるので、どちらに転ぶかは決まっていない。式は JS と同じ |
| `Core/Combat/Sim.Combat.cs`（Attack）・`Core/Progress/` | 武器のレベル（JS にない）。斬りのダメージと届く距離、矢のダメージと速さに、装備している段の数値をかける・足す。1 段目は倍率 1・足す長さ 0 なので JS と同じ |
| `Core/Sim/Sim.cs`（CpuP1） | 自分も CPU にできる（JS にない。見本の動き・絵をとるため）。自分の CPU にも CPU 用の数（ねらいのずれ・空中弾の間かく・弓使いの矢の間かく）を使い、ダッシュのポップアップは出さない |
| `Core/Sim/Sim.cs`（TeamSize）ほか | 2対2 のチーム戦（JS にない）。番号が偶数なら自分のチーム。ねらう相手は相手チームのいちばん近い立っているキャラ、味方には当たらない、チームの全員が KO でラウンドが終わる。1対1 のふるまいは同じ。くわしくは `docs/team-battle-spec.md` |
| `Core/Sim/FrameInput.cs` | 押した1回分（攻撃・ダッシュ・ジャンプ）は Core のキャラが持つ（JS は input.js）。ヒットストップ中などキャラが動かない Step では残る。ふるまいは JS と同じ |
| `Game/GameRoot.cs` | JS は1コマの時間を 0.033 秒で頭打ち（30 fps より遅いとゆっくり）。Unity 版は1コマで最大 5 回（12 fps）まで Core を進めて追いつく |
| `Game/Camera/OrbitCamera.cs`・`Game/Input/InputReader.cs` | Core の座標をそのまま Unity に写しているので、世界は Web 版の鏡写しになる。操作が同じ感じになるよう、マウスで回す向き（`camYaw += dx`、JS は `-=`）と、移動の「右」（`rx = cos yaw, rz = -sin yaw`、JS は `rx = -fz, rz = fx`）を逆にした。ルールは左右対称なので、勝ち負けには関係しない |
| `Game/Input/InputReader.cs` | カーソルを固定していないときの左ドラッグでカメラを回す（JS の 0.005／0.004）は写していない（クリックですぐ固定されるため） |
| `Game/Input/InputReader.cs` | ホイールはトラックパッドと見分けられないので、寄る・引くを 0.08 秒に1回に間引く（`CamConfig.WHEEL_MIN_GAP`、JS にない値） |
| `Game/Input/InputReader.cs` | 線の点の間かく 3 ピクセルは Unity の画面のピクセル（JS は CSS ピクセル）。高解像度の画面では細かくなる。見分けは画面の大きさで正規化するので答えへの影響は小さいはず（未確認） |
| `Game/View/ArenaView.cs`・`Game/View/Stage/` | 見た目は Web 版の写しではなく、教室に置いた本物らしい黒板（ユーザーの方針）。落書き・白線・チョークの柵は Web 版から引きついだ |
| `Game/View/FighterView.cs`・`Game/View/Fighter/` | 形と大きさは Web 版のまま、質感は本物らしく（チョーク・毛糸・漆など）。影は本物の影。当たると体に相手の色の塗料が付く（JS にない）。スキンはチョーク・ねこ耳パーカー・墨 |
| `Game/View/Avatar/` | ねこ耳パーカーは Web 版の avatar.js のまま（身長 2.45、LOOKS[0] の色、強気の顔、動き）。ちがうところ：動きの時間はゲームの時間（ゆっくり再生・ヒットストップで止まる。ばね骨も）。武器は弓も右手に持つ（Web 版は弓だけ体の横の点）。体ごとのかたむき（KO で倒れる・当たったはずみ）は Unity 版のばねを使う。教室の強い日ざしで白くとばないよう、トゥーンの色を 0.42 倍（リニア）にし、ふちの光を少し足した。画面の SSAO が肌をざらざらにするので、不透明のあとの順（2501）で描く。当たると体に塗料のかたまりが付く（骨に付ける、32 こを使い回す。Web 版にない） |
| `Game/Ui/GameGui.cs`（技の表） | 「二本指スワイプ／視界を回す」を「マウス／視界を回す」にした |
| `Game/Ui/GameGui.cs`（タイトル） | HTML の説明から、トラックパッドとオンライン対戦の話をはずした。スマホの行はタッチのときだけ出す |
| `Game/Ui/GameGui.cs`（タイトル・結果・ゲーム中） | ポイントと武器の段の行、結果の「+N ポイント」、名前の「Lv3」は JS にない |
| `Game/Ui/GameGui.cs`（ゲーム中） | 体力の減った分が遅れて縮む、当たった側のゆれ、「2 HIT!」などは JS にない（見た目だけ） |
| `Game/View/Paint/`・`Game/View/Fx/` | 床と体に当てた側の色の塗料を残す、粒・カメラのパンチ・画面の効果は JS にない（見た目だけ。ルールは変えていない） |
| `Game/View/Fx/Element.cs`・`ElementFx.cs` | 剣の属性（炎・氷・雷）のエフェクトは JS にない（見た目だけ。ダメージ・当たりは変えていない）。選び方は仮（タイトルの「剣の属性」の行か、試合中の T キー）。くわしくは `docs/element-fx.md` |

ほかに、JS で「1コマごとに何割」の式（KO 中の 0.9、ため中の 0.8、ひるみ中などの 0.92）は、Core の1回（1/60 秒）ごとに同じ倍率をかけている。JS を 60 fps で動かしたときと同じ効き方になる（`Core/Config/Rules.cs` と `Core/Sim/Sim.Fighter.cs` にコメント）。
