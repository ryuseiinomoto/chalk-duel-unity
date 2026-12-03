# タッチのプレイログ設計書（Unity 版）

Unity 版で iPhone などのタッチで遊んだときの指の動きを、あとで調べられる形でファイルに残すための設計。
Web 版のプレイログ（[`logging-design.md`](logging-design.md)）と同じ JSONL の形にそろえ、重なる種類（`stroke`・`charge`・`match_start` など）は名前と意味を合わせる。

## 1. 目的

Web 版の手元ログを集計したところ、描く操作 66 本はすべて PC の Q キーで、タッチの線は 0 本だった（2026-12-03 の時点）。
スマホでの誤操作を語るデータも、線の見分け器や NN を育てるデータも、いまは無い。このログはその穴を埋める。

ログで答えたい問い（取る項目はここから決めた）：

1. **思っていない操作がどれだけ出ているか。** 描くつもりがタップ攻撃になった／カメラを回すつもりが攻撃になった／ボタンを押しそこねて別の役目になった、など。
2. **線の形の見分けがどれだけ外れているか。** あとで別の見分け器（見本との照合や NN）を同じ線で試し直せるように、見分けにわたした点をそのまま残す。
3. **「ため」の長さ、始めと終わりの気の量がどう散らばっているか。**
4. **指の太さ（radius）や押す強さ（pressure）が、iPhone で使える値として出ているか。**

## 2. 全体の形

```
Input System（EnhancedTouch）
  └─ Touch.onFingerDown / onFingerMove / onFingerUp（入力のできごと1件ごと。コマに1回ではない）
        └─ Game/Log/PlayLog：指ごとに点（x, y, 時刻, radius, pressure）をためる
InputReader（いままでどおり、コマに1回 activeTouches を読んで役目を決める）
  └─ IInputLogSink（新しく足した。記録するだけで、入力の動きは変えない）
        ├─ 指の役目が決まった（ボタン名／描く／スティック／カメラ／どれでもない）
        ├─ カメラの指を離した（タップ攻撃になったか）
        └─ 線を描き終えた（見分けの答え・点・時刻）
Core（Sim）
  └─ SimEvent.Stroke（新しく足した事実）：線をわたした結果（出た／失敗／気が足りない／タップ扱い／動けなかった）
GameRoot
  └─ 試合・ラウンドの始まりと終わり、Step のあとの「ため」の始まり・終わり、毎コマの書き出しの合図を PlayLog にわたす
PlayLog → LogWriter（文字をためて約3秒おきに、メインスレッドの外でファイルに追記）
```

- `Assets/ChalkDuel/Core/` には `UnityEngine` を入れない。Core に足したのは `SimEventType.Stroke`（とその結果を入れる `SimEvent.Outcome`）と、ルールの版の文字 `Rules.VERSION` だけ。ルールの動きは変えていない（`Stroke` は `TryStroke` の結果を外に知らせるだけ）。
- ログのコードは `Assets/ChalkDuel/Game/Log/` に置く。
- 入力の動き（役目の決め方・しきい値）は変えない。InputReader に足したのは「記録の相手に知らせる」呼び出しと、線の点の時刻（記録用）だけ。

## 3. 置き場所と取り出し方

- 場所：`Application.persistentDataPath/logs/<始めた時刻 yyyyMMdd-HHmmss>_<sid>/events.jsonl`
  - iPhone：アプリの `Documents/logs/...`。
  - Mac のエディタ：`~/Library/Application Support/DefaultCompany/chalk-duel-unity/logs/...`（会社名・製品名は ProjectSettings のまま）。
- アプリを起動するたびに新しいフォルダ（1セッション）になる。
- iPhone で取り出せるように、ビルド後の処理（`Assets/ChalkDuel/Editor/IosFileSharing.cs`）で Info.plist に `UIFileSharingEnabled` と `LSSupportsOpeningDocumentsInPlace` を `true` で足す。
  - これで「ファイル」アプリの「このiPhone内 → chalk-duel-unity → logs」と、Mac の Finder（iPhone をつないで「ファイル」タブ）から見える。
  - この Mac の Unity には iOS のビルド部品が入っていないので、`UnityEditor.iOS.Xcode` は使わず、Info.plist を XML としてそのまま直す（EditMode テストで中身を確かめる）。
- 外には送らない。ネットへの送信は作らない。
- 名前やメールなど人が分かるものは入れない。端末の名前は `SystemInfo.deviceModel`（例 `iPhone15,2`）だけを使い、持ち主が付けた名前（`SystemInfo.deviceName`、例「〇〇の iPhone」）は使わない。`deviceUniqueIdentifier` も使わない。

### 取る・取らないの切りかえ

| 場合 | ログ |
| --- | --- |
| iPhone・Mac のアプリ、エディタで Play | 取る |
| `-batchmode`（`tools/unity-check.sh` のテストなど） | 取らない（テストが自分でフォルダを指定して開いたときだけ取る） |
| 環境変数 `CHALKDUEL_LOG=0` | 取らない |

画面からの切りかえ（設定のボタン）は、まだ作っていない。

## 4. 1行の形（events.jsonl）

1行が1件の JSON。どの行にも次の5つが付く（Web 版と同じ名前・同じ意味）：

| キー | 意味 |
| --- | --- |
| `t` | セッション開始からのミリ秒（`Time.realtimeSinceStartupAsDouble` 基準、小数1桁）。行を作った時刻 |
| `f` | 画面のコマ番号（`Time.frameCount`） |
| `sid` | セッションID（起動するたびに新しい。時刻と乱数から作る） |
| `mid` | 試合ID（試合の外は `null`） |
| `r` | ラウンド番号（試合の外は `null`） |
| `type` | 種類（下の表） |

座標はすべて **画面のピクセル、左上が原点、下が +y**（InputReader の線と同じ）。CSS ピクセルにしたいときは `session_start.env.cssPx` で割る。

### 4.1 種類の一覧

| type | いつ | Web 版との関係 |
| --- | --- | --- |
| `session_start` | ログを開いた | 同じ名前。中身は Unity 用（下） |
| `screen` | 画面の大きさ・向き・セーフエリアが変わった | Web の `resize` に近い（Unity 用の名前） |
| `app_pause` | アプリが裏に回った・戻った（`paused`） | Web の `visibility` に近い |
| `match_start` / `round_start` / `round_end` / `match_end` | 試合とラウンドの始まりと終わり | 同じ名前・同じ意味。`match_end.result` に `quit`（途中でやめた）を足した |
| `finger` | 指1本を置いてから離すまで（1件） | Unity で足した |
| `stroke` | 線を描き終えて、結果が決まった | 同じ名前・同じ意味。Unity で項目を足した |
| `tap_attack` | 指（またはマウスの右ボタン）のタップが攻撃になった | Unity で足した |
| `charge` | ためが始まった・終わった（`who` つき） | 同じ名前・同じ意味。気は小数2桁にした |
| `pad` | 技パッド（右親指）の指1本の見分けの結果（4.9） | Unity で足した（技パッドの版から） |
| `move` | Core が技パッドの技を出した・取り消した・出せなかった（4.9） | Unity で足した（技パッドの版から） |
| `grab` | 自分のつかみ1回ぶん（右側の2本指。4.10） | Unity で足した（つかみの版から） |
| `hit` | 攻撃が当たった（自分も CPU も。4.11） | Unity で足した（2026-12-03） |
| `blocked` | 攻撃が止められた（シールド・ダッシュ・無敵・アーマー。4.11） | Unity で足した（2026-12-03） |
| `tempo` | 全体の速さ（テンポ）を変えた（4.11） | Unity で足した（2026-12-03） |
| `dash` | 自分のダッシュが出た（4.12） | Unity で足した（2026-12-03） |
| `log_cap` | 1セッションの大きさの上限に達した（以後は書かない） | Unity で足した |
| `session_end` | アプリを閉じる | 同じ名前 |

### 4.2 `session_start`

```json
{"t":0.0,"f":1,"sid":"m9x2k1ab","mid":null,"r":null,"type":"session_start","v":1,"app":"1.0","unity":"6000.3.29f1","rules":"0.12.6","env":{"model":"iPhone15,2","os":"iOS 18.1","platform":"IPhonePlayer","screen":[2556,1179],"dpi":460,"cssPx":2.82,"hz":120,"safe":[177,63,2202,1116],"touch":true,"mobile":true,"cores":6,"memMB":5703,"tzMin":540},"dir":"20261203-142501_m9x2k1ab"}
```

`v` はこのログの形の版（いまは 1）。`rules` は Core のルールの版（`Rules.VERSION`）。`hz` は `Screen.currentResolution.refreshRateRatio`。`safe` はセーフエリア（左上原点に直した x, y, 幅, 高さ）。

### 4.3 `finger`（指1本）

```json
{"t":51234.5,"f":3071,"sid":"…","mid":"…","r":1,"type":"finger","fid":12,"tid":40,"role":"cam","x":1810,"y":870,"t0":51013.2,"ms":212.4,"end":"ended","res":"tap-attack","move":4.1,"n":27,"nf":13,"trunc":false,"near":{"btn":"attack","d":1.42},"st":{"ki":42.31,"hp":100,"dist":11.02,"busy":false,"air":false},"path":[[1810,870,0,21.2,21.2,0],[1811,869,8.3,21.2,21.2,0],…]}
```

| キー | 意味 |
| --- | --- |
| `fid` | このログの中の指の通し番号（`stroke.fid` と結びつける） |
| `tid` | Input System の `touchId` |
| `role` | 決まった役目：`pad`（技パッド。技パッドの版から）、`jump`（ボタン）、`stick`、`ui`、`none`、`idle`。技パッドの前の版では `attack` `jump` `dash` `charge`（ボタン）、`draw`（描く）、`draw-busy`（描くエリアだが、ほかの指で描いている途中なので何もしない）、`stick`、`cam`、`ui`（≡ メニューのボタン）、`none`（どれにもならない：スティックもカメラもほかの指が使っている）、`idle`（試合の外・止めている間に置いた指） |
| `x`, `y` | 置いた場所（ピクセル） |
| `t0` | 置いた時刻（セッション開始からのミリ秒） |
| `ms` | 置いていた時間（ミリ秒。入力のできごとの時刻から計算） |
| `end` | `ended`（離した）／`canceled`（OS に取り消された）／`lost`（離したできごとを受け取れなかった。ログを閉じたときなど） |
| `res` | 技パッドの指：`pad.result` と同じ（4.9）。技パッドの前の版のカメラの指：`tap-attack`（攻撃になった）／`rotate`（回した）／`hold`（動かさずに長く置いた） |
| `move` | 置いた場所からいちばん離れた距離（CSS ピクセル） |
| `n` | 点の数（`path` の長さ。上限を超えたら `trunc: true` で `n` は数え続ける） |
| `nf` | 点があったコマの数。`n / nf` が 1 より大きければ、コマの間の細かい動きが取れている |
| `btn` | ボタンの役目のときだけ：押したボタンのまん中からのずれ `{"dx":…,"dy":…,"d":…}`（どれも半径で割った値。`d` が 1.15 未満なら押せた扱い） |
| `near` | 「おしい」：押したボタン以外で、置いた場所がボタンの半径の 1.15 倍〜1.6 倍にあったもの（いちばん近い1つ）。`{"btn":"jump","d":1.31}` |
| `st` | 置いたときの小さな状態（4.7） |
| `path` | 通った点の列。1点は `[x, y, 置いてからのミリ秒, radius.x, radius.y, pressure]`。x, y は整数ピクセル、ミリ秒と radius は小数1桁、pressure は小数3桁 |

点は `Touch.onFingerDown / onFingerMove / onFingerUp` で、Input System が受け取ったできごと1件ごとに足す（5章）。

指の行は、離してから `PlayLog.Frame()` 3回ぶん（`EndWaitFrames`）待って書く。同じコマで置いて離した指は、InputReader には1〜2コマおくれて「離した」と見えるので、すぐ書くと `res` や線の行の `fid` と結びつけられない（PlayMode テストで実際にこれが起きたので入れた）。待っても間に合わなかったときのために、最近書いた指を 16 本おぼえておき、線の行の `fid` はそこからも引く。

### 4.4 `stroke`（線）

```json
{"t":…,"type":"stroke","src":"touch","result":"none","outcome":"fail","m":{"len":412,"straight":0.41,"closeRatio":0.63,"corners":1,"turnDeg":201},"n":38,"ms":402,"holdMs":455,"stillMs":53,"ki":61.42,"screen":[2556,1179],"cssPx":2.82,"fid":12,"st":{…},"pts":[[812,300,0],[818,302,17],…]}
```

| キー | 意味（Web 版と同じものは同じ意味） |
| --- | --- |
| `src` | `touch`／`right-drag`（マウスの右ドラッグ）／`q-key`（Web と同じ） |
| `result` | 見分けた答え：`line` `circle` `zigzag` `tap` `none`（Web と同じ） |
| `outcome` | そのあとどうなったか：`cast`（出た）／`fail`（失敗）／`no-ki`（気が足りない）／`tap`（タップ扱い）は Web と同じ。Unity で `ignored`（動けなかった：KO 中・ラウンドが終わったあと）と `dropped`（メニューを開いたなどで Core にわたらなかった）を足した |
| `m` | 測った値（`result` が `none` のときだけ。ほかは `null`。Web と同じ） |
| `n` | 点の数 |
| `ms` | 描きはじめから最後の点までのミリ秒（Web と同じ） |
| `holdMs` | 描きはじめから描き終えるまでのミリ秒（Web と同じ） |
| `stillMs` | 最後の点から描き終えるまで＝離す前に指を止めていた時間（`holdMs - ms`） |
| `ki` | 描き終えたときの気（小数2桁。Web は整数） |
| `screen` | 見分けにわたした画面の大きさ（ピクセル）。`pts` と同じ単位 |
| `cssPx` | そのときの `TouchLayout.CssPx` |
| `fid` | タッチの線なら、描いた指の `finger.fid`（細かい点の列はそちら）。ほかは `null` |
| `pts` | **見分けにわたした点** `[x, y, 描きはじめからのミリ秒]`（x, y は小数2桁に丸める）。`Gesture.Recognize(pts, screen)` に入れ直せば、丸めのぶんを除いて同じ答えになる（集計の道具が見分け直して、同じだった数を出す）。別の見分け器を試すときもこれを使う。ミリ秒はその点を読んだコマの時刻（`Time.unscaledTimeAsDouble`）。コマの間の細かい点は `fid` の `finger.path` にある |

### 4.5 `tap_attack`

```json
{"t":…,"type":"tap_attack","src":"cam","fid":12,"dist":4.1,"ms":212.4,"st":{…}}
```

`src` は `cam`（カメラの指を動かさず 0.3 秒より早く離した）／`draw`（描くエリアでちょんと触った＝線が `tap` で攻撃になった）／`right-drag`（マウスの右ボタン）。`dist` は置いた場所からいちばん離れた距離（CSS ピクセル）、`ms` は置いていた時間。しきい値は、カメラの指が 10 CSS ピクセル・0.3 秒、線が正規化した長さ 80。

### 4.6 `charge`

```json
{"type":"charge","who":"player","phase":"start","ki":31.17,"st":{…}}
{"type":"charge","who":"player","phase":"end","sec":0.83,"kiGain":20.75,"ki":51.92,"steps":50,"st":{…}}
```

Core の `Fighter.Charging` が切りかわった Step のあとに書く（押している間でも、空中・ひるみ中などで Core が「ためていない」としている間は入らない）。`sec` は Core の Step の数 × 1/60 秒（ゲームの時間。画面が遅れてゆっくりになったときは本当の時間とずれる）。ボタンを押していた時間は `finger`（`role: "charge"`）の `ms` を見る。`who` は `player`／`cpu`。

### 4.7 小さな状態 `st`

入力の行（`finger`・`stroke`・`tap_attack`・`charge`）に付ける。自分（`charge` は `who` の側）から見た値。

| キー | 意味 |
| --- | --- |
| `ki` | 気（小数2桁） |
| `hp` | 体力（小数1桁） |
| `dist` | 相手との距離（小数2桁） |
| `busy` | 動けない（ひるみ中、または「ラウンド N」の表示中。Core の `UpdateFighter` と同じ式） |
| `air` | 空中 |

### 4.8 試合とラウンド

```json
{"type":"match_start","difficulty":1,"mode":"match","matchId":"m9x2k1ab-1","chara":"ken","input":"touch"}
{"type":"round_start","round":1,"score":[0,0]}
{"type":"round_end","winner":"player","koBy":"slash","hpLeft":62.5,"score":[1,0],"sec":21.4}
{"type":"match_end","result":"win","score":[3,1],"sec":96.2}
```

`mode` は `match`（ふつうの試合）／`practice`（練習モード。docs/thumb-pad-design.md の 7章）。練習モードの試合の間に書いた行には、どの種類にも `"practice": true` と、そのときの練習の相手の種類 `"dummy"`（`none` = 相手なし／`stand`／`shield`／`charge`。docs/thumb-pad-design.md の 7.1）がつく（練習では KO がないので `round_end` は出ない）。

`koBy` は KO の直前に入ったダメージの種類（Web の `slash` `bash` `air` `arrow` `land` `line` `zigzag`。技パッドの版で `tilt` `smash` `dash-attack` を足した）。`sec` は本当の時間。`match_end.result` は `win`／`lose`／`quit`。

### 4.9 技パッド：`pad` と `move`

技パッドの見分け方は docs/thumb-pad-design.md。

```json
{"type":"pad","fid":12,"result":"smash","dir":"side","move":"smash-side","peak":1830,"decide":1210,"dist":52.3,"path":61.0,"ms":742.0,"phaseMs":690.5,"stillMs":655.2,"stage":2,"stageMs":[250.1,550.1],"mash":false,"canceled":false,"st":{…}}
{"type":"move","who":"player","phase":"fire","move":"smash-side","stage":2,"st":{…}}
```

| キー | 意味 |
| --- | --- |
| `result` | `jab`（タップ）／`tilt`（なでる）／`smash`（はじいて離した）／`cancel`（はじいたあと戻して離した。`CancelDist` が 0 のとき＝はじめの値では出ない）／`hold`（長押しで離した）／`draw`（長押しのあと描いた）／`none`（タップより長く長押しより短く、動かさずに離した） |
| `dir` | `side`／`up`／`down`（`tilt`・`smash`・`cancel` のときだけ） |
| `move` | 入力として Core にわたした技（`jab` `tilt-side` … `smash-down`）。`cancel` `hold` `draw` `none` は `null` |
| `peak` | いちばん速かった速さ（CSS ピクセル／秒） |
| `decide` | はじいたと決めたときの速さ（はじいていなければ 0） |
| `dist` | 置いた点からいちばん遠くへ行った距離（CSS ピクセル） |
| `path` | 通った道のり（CSS ピクセル） |
| `ms` | 置いてから離すまで |
| `phaseMs` | はじいた・長押しになったときから離すまで（なければ `null`） |
| `stillMs` | はじいた・長押しになったあと、止めていた時間（60 px/秒より遅い間。止まった指は点が来ないので、点と点の間が 0.05 秒より長いときも、その間は止まっていたとみなす） |
| `stage` | 離したときの、ための段（0〜3）。スマッシュ（`smash`・`cancel`）ははじいてから、長押し（`hold`・`draw`）は置いてからの時間で数える。ほかは `null`。本当に出た段は `move.stage` |
| `stageMs` | 段に届いた時刻（置いてからのミリ秒）。届いた段の数だけ並ぶ（`[1段, 2段, 満タン]`）。ほかは `null` |
| `mash` | 連打中に置いた指か（連打中の指は長押しにならない。docs/thumb-pad-design.md の 2.1） |
| `canceled` | 取り消したか |

`move.phase` は `fire`（出た）／`cancel`（スマッシュのためを取り消した。攻撃を受けて消えたときも）／`dropped`（先に入れたが 0.15 秒の間に出せなかった）。`move.stage` は出たスマッシュのための段（0〜3。スマッシュ以外と、`cancel`・`dropped` は `null`）。弱（タップ）は今の攻撃なので `move` の行は書かない（`pad.result: "jab"` を見る）。`who` は `player`／`cpu`（CPU は今は技パッドの技を使わない）。

### 4.10 つかみ：`grab`

つかみの決まりは docs/thumb-pad-design.md の 9 章。自分（player）が構えて、取り消した・外した・投げた・ふりほどかれたときに1行。

```json
{"type":"grab","result":"throw","startDist":118.4,"shrink":0.412,"pinchMs":233.0,"lateShrink":false,"hit":true,"missWhy":null,"holdMs":416.7,"attacks":1,"recenterMs":0.0,"throw":"forward","throwMs":416.7,"brokeFree":false,"end":null,"canceled":false,"st":{…}}
```

| キー | 意味 |
| --- | --- |
| `result` | `cancel`（ちぢめずに離した）／`too-slow`（時間を過ぎた）／`miss`（外した）／`dropped`（動けない間につまみ、出せなかった）／`throw`（投げた）／`break`（ふりほどかれた・時間切れ・弾が当たった・KO） |
| `startDist` | 2本目を置いたときの2本の間（CSS ピクセル） |
| `shrink` | いちばんちぢんだ割合（0〜1。0.35 で出る） |
| `pinchMs` | 2本目を置いてから、つかみを出した・離したまで |
| `lateShrink` | 時間を過ぎてから分け目までちぢめた |
| `hit` | 当たったか（`miss`・`throw`・`break` のときだけ。ほかは `null`） |
| `missWhy` | 外れた理由（`Dash`・`Airborne`・`Invincible`・`OutOfReach`・`None`） |
| `holdMs` | 持っていた時間（`throw`・`break` のときだけ） |
| `attacks` | つかみ攻撃の回数 |
| `recenterMs` | つかんでからスティックをまん中に戻すまで（つかんだときまん中なら 0、戻さなかったら -1） |
| `throw` | 投げた向き（`forward`・`back`・`left`・`right`） |
| `throwMs` | つかんでから投げるまで |
| `brokeFree` / `end` | ふりほどかれたか、その理由（`timeout`・`escaped`・`interrupted`・`ko`） |
| `canceled` | 取り消しか（`cancel`・`too-slow`） |

`match_end.grabFingers` に、その試合で右側に2本目を置いた数を書く：`stance`（構えになった）・`tooClose`（2本が近すぎて構えにしなかった）・`holding`（持っている間で構えにしなかった）・`extra`（構えの最中の3本目）・`cancel`・`tooSlow`。構えに入って捨てた右親指の指は `pad.result: "grab"`。

### 4.11 戦いのログ：`hit`・`blocked`・`move`（CPU）・`tempo`

オーナー「僕の戦うときのログは取っておく」（2026-12-03）。docs/thumb-pad-design.md の 10 章。

```json
{"type":"hit","who":"cpu","target":"player","kind":"slash","dmg":10.0,"hpAfter":170.0,"stage":null,"intoCharge":true}
{"type":"blocked","who":"player","target":"player","by":"cpu","kind":"slash","why":"armor","armorLeft":1,"dmg":10.0}
{"type":"move","who":"cpu","phase":"fire","move":"slash2","stage":null,"st":{…}}
{"type":"tempo","tempo":0.9}
```

| キー | 意味 |
| --- | --- |
| `hit.who` | 当てた側（`player`／`cpu`） |
| `hit.target` | 受けた側 |
| `hit.kind` | 技の種類（`slash` `bash` `air` `arrow` `land` `line` `zigzag` `tilt` `smash` `dash-attack` `grab-attack` `throw`） |
| `hit.dmg`・`hit.hpAfter` | ダメージと、当たったあとの体力 |
| `hit.stage` | 当てた技がスマッシュのときの、ための段（0〜3。ほかは `null`） |
| `hit.intoCharge` | 受けた側がスマッシュの振りかぶり・ための最中だった（ためが消えた） |
| `blocked.who`・`blocked.target` | 止めた側（当てられそうになった側）。同じ値 |
| `blocked.by` | 当てようとした側 |
| `blocked.why` | `shield`／`dash`／`invincible`／`armor`（スマッシュのアーマー） |
| `blocked.armorLeft` | `armor` のとき、残りのアーマーの数（ほかは `null`） |

- `move` の `fire` に、技パッドでない攻撃も書く：`slash1`〜`slash3`（剣士の斬りの何段目か。技パッドの弱もこれ）、`bash`（はたき）、`air`（空中のチョーク弾）、`arrow`（矢）、`cannon`（チョーク砲）、`shield`、`bolt`（いなずま）。自分も CPU も書く（CPU は `who: "cpu"`）。
- `session_start` と `match_start` に `tempo`（全体の速さ。0.6〜1.0）。途中で変えたら `tempo` の行。
- 練習の行には `practice: true` と `dummy` がつく（4.8）。

### 4.12 ダッシュ：`dash`

自分（`player`）のダッシュが Core で出た回に 1 行。CPU のダッシュは書かない。
ダッシュ攻撃の決まり（ダッシュ中か、終わって 0.25 秒以内のタップ）を決める前に、ダッシュが何回出ているかを数えるため（2026-12-03 設計の指示）。

| キー | 意味 |
| --- | --- |
| `who` | いつも `player` |
| `src` | `stick`（タッチの画面。左のスティックのはじき。タッチではほかにダッシュの出し方はない）／`key`（キーボード） |
| `st` | そのときの自分の様子（ほかの行と同じ形） |

時刻は、ほかの行と同じ共通の `t`・`f`。

## 5. コマの間の細かい動き（調べたこと）

Input System 1.20.1 のソース（`Plugins/EnhancedTouch/Finger.cs`）を読んで分かったこと：

- `Finger` は指ごとに `InputStateHistory<TouchState>` を持ち、**入力のできごと1件ごとに** `OnTouchRecorded` を呼ぶ。そこで `Touch.onFingerDown`（Began）・`onFingerMove`（Moved）・`onFingerUp`（Ended／Canceled）が呼ばれる。
- `Touch.activeTouches` は1本の指につきそのコマの最後の状態しか見せない。InputReader はこちらを使っている（変えない）。
- `Touch.history` も使えるが、1本の指につき 64 件までの輪の入れ物で、長い線では古い点が消える。
- **そこでログは `onFingerDown / onFingerMove / onFingerUp` を使い、1件ごとに `finger.lastTouch` の位置・時刻（`touch.time`、できごとの時刻）・`radius`・`pressure` を足す。** 呼ばれるのは Input System ができごとを処理するとき（メインスレッド、Update の前）。
- `Stationary`（動いていない）のできごとでは呼ばれないので、動かずに押す強さだけが変わったときは取れない。
- **気をつけること：Input System は、既定では同じ指の「動いた」できごとが1コマの中に続くと、最後の1つにまとめてしまう**（`InputManager.MergeWithNextEvent` → `Touchscreen.MergeForward`。設定 `InputSettings.disableRedundantEventsMerging` が false のとき）。まとめられたできごとは EnhancedTouch にも届かない。
  - そこで、ログを開いている間だけ `disableRedundantEventsMerging` を true にする（`PlayLog.KeepSubFrameMoves`。閉じたら元に戻す）。やり方は設定の種類で分ける：
    - プロジェクトに設定のファイルが無いとき、Input System は一時もの（`HideFlags.HideAndDontSave`）の設定を使う。これは**その場で true にして、閉じたら false に戻す**。一時ものを `InputSystem.settings` の差しかえで外すと、Input System がそれを消してしまう（`InputManager.settings` の中で `DestroyImmediate`）ので、差しかえない。
    - 設定のファイルがあるときは、ファイルを書きかえないように**写し（一時もの）を作って差しかえ**、閉じたら元のファイルの設定に戻す（写しは Input System が消す）。
    - PlayMode テストで「閉じたら元に戻っている」ことを確かめている。
  - 入力の動きは変わらない：InputReader が読むのは、指はそのコマの最後の位置（`activeTouches`）、マウスは動き量とホイールのコマの中の合計（`Pointer.OnStateEvent`・`Mouse.OnStateEvent` が足しこむ）で、どちらもまとめても切っても同じ値になる（ソースを読んで確かめた。実機では未確認）。
  - 1コマに処理するできごとの数は少し増える（指1本で 120 Hz なら 1コマ 2件ほど）。

iPhone がどれくらい細かくできごとを送るか（60 Hz か 120 Hz か、`coalescedTouches` まで来るか）は、**未確認**（実機が無い）。`finger.n / finger.nf` で分かる。

## 6. 重さへの配慮

- 指の点は、指の入れ物（最大 10 本ぶんを使い回す `List<構造体>`）に数を入れるだけ。毎コマ・毎点の文字列は作らない。
- 文字にするのは、指を離したとき・線の結果が出たときなど「できごとのとき」だけ。数は自前で桁を並べて書き、`ToString` の文字列を作らない。1つの `StringBuilder` を使い回す。
- たまった文字は約3秒おきに UTF-8 のバイト列にして、書き出し用のスレッド（1本）にわたす。ファイルへの追記はそのスレッドが行う。
- アプリが裏に回るとき（`OnApplicationPause(true)`）・フォーカスを失うとき・閉じるとき（`OnApplicationQuit`・`OnDestroy`）は、その場で書き切る。
- 上限：1セッションのファイルは 48 MB まで（超えたら `log_cap` を1行書いて止める）。1本の指の点は 6000 点まで（120 Hz で約 50 秒。超えたら `trunc: true`、`n` は数え続ける）。
- 見つもり：120 Hz で点1つ約 30 バイト。3分の試合でスティックとカメラの指をずっと置いていても 2〜3 MB 程度（未確認。実機で見る）。

## 7. 集計の道具

`tools/touch-log-report.py`（Python 3 だけで動く。追加のインストールはいらない）。

```bash
python3 tools/touch-log-report.py                       # エディタ・Mac アプリのいちばん新しいセッション
python3 tools/touch-log-report.py <logs フォルダ | セッションのフォルダ | events.jsonl> [...]
```

iPhone のログは `tools/ios-pull-logs.sh` で Mac にコピーしてから読む（コピー先は `CHALKDUEL_LOG_DIR`、なければ `~/chalk-duel-logs/device`。`tools/ios-build.sh device --install / --run` も、入れる前にこれを呼ぶ）。

```bash
tools/ios-pull-logs.sh
python3 tools/touch-log-report.py --all ~/chalk-duel-logs/device
```

出すもの：技ごと（自分・CPU）の出た・捨てられた・消された、当たり（だれ → だれ、技の種類、ダメージ）、ための間に当てられた回数とアーマーではじいた回数、つかみの結果、`dummy` と `tempo`、セッションの情報、指の役目の数、線の「答え × 結果」の表、タップ扱いになった線の数、`pts` を Python に写した見分け器で見分け直したときの一致数、タップ攻撃の距離・時間の散らばりとしきい値に近いものの数、ボタンのずれの散らばり、おしい指の数、ための秒数・増えた気の散らばり、radius・pressure が 0 以外で出ている割合、`n / nf`（コマの間の点が取れているか）。

## 8. 確かめ方

| 何を | どう |
| --- | --- |
| 1行の形（書いて読み戻して同じ）、点の列、上限 | EditMode テスト `Assets/ChalkDuel/LogTests/PlayLogTests.cs`（ファイルに書き、`Game/Log/JsonRead` で読み戻して値を比べる） |
| Info.plist の書きかえ | EditMode テスト（Unity が作る形の plist に2つのキーが入り、もとの中身が残る） |
| ルールが変わっていない | `tools/unity-check.sh`（JS との一致テストをふくむ） |
| エディタで試合を動かすとファイルができて、集計の道具で読める | PlayMode テスト `Assets/ChalkDuel/PlayTests/TouchLogTests.cs`：Input System に「にせのタッチ画面」を足し、指のできごとを流して試合を動かす。できた events.jsonl を集計の道具で読む |

エディタではタッチは本物の指ではなく、テストが流したできごと（または Device Simulator のマウスのまね）なので、radius・pressure はテストが入れた値（12・0.5）か 0、点の細かさもテストが決めたものになる。実機での値は分からない。

### 実機で見ること（未確認）

1. iPhone 向けにビルドする（この Mac には iOS のビルド部品が無いので、入っている Mac で）。Xcode で Info.plist に `UIFileSharingEnabled`・`LSSupportsOpeningDocumentsInPlace` が `YES` で入っているか見る。
2. 1試合遊ぶ（ボタン・描く・スティック・カメラ・ためをひととおり）。
3. 「ファイル」アプリ →「このiPhone内」→ chalk-duel-unity → logs にフォルダがあるか。Mac の Finder でも見えるか。
4. events.jsonl を Mac に移して `python3 tools/touch-log-report.py <フォルダ>`。radius・pressure が 0 以外か、`n/nf` が 1 より大きいか。
5. 重さ：Xcode の Instruments などで、ログありとなし（`CHALKDUEL_LOG=0` は iPhone では使えないので、ビルドを分けるか、あとで切りかえを作る）でコマの時間と GC を比べる。

## 9. やらないこと

- 外へ送ること（ネットへの送信）。人が分かる情報（名前・メール・端末の持ち主の名前・端末の固有ID）の記録。
- 入力の動き（役目の決め方・しきい値）とルールを変えること。
- 状態のスナップショット（Web の `snap`）・重さの記録（Web の `perf`）・CPU の考え（`ai`）・ダメージの行。このログは指と線に絞った。足すときは同じ形で足せる。
- 古いセッションのフォルダを自動で消すこと（いまは消さない。たまりすぎたら「ファイル」アプリで消す）。
- ログを取る・取らないを画面で切りかえること。
