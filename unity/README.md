# チョーク決闘：Unity 版

このフォルダは、チョーク決闘を Unity で作り直すための場所です。

- Web 版（three.js）は `../web/` にあります
- **Web 版と Unity 版は、お互いのファイルを読みません。** 共通なのは `../docs/` の設計書だけです
- 進め方：[`../docs/unity-migration-plan.md`](../docs/unity-migration-plan.md)
- Web のどこが Unity のどこになるか：[`../docs/unity-porting-map.md`](../docs/unity-porting-map.md)

## いまの状態

**Unity プロジェクトはまだありません。**（2026-12-02 時点）
この Mac には Unity も .NET も入っていないので、C# を書いても動かして確かめられません。
プロジェクトは、人が Unity Hub で作ります。

### プロジェクトの作り方（人がやること）

1. Unity Hub を入れる
2. Unity Hub から **Unity 6 LTS** を入れる。そのとき **iOS Build Support** のモジュールも選ぶ
3. Unity Hub で新しいプロジェクトを作る
   - テンプレート：**Universal 3D（URP）**
   - 名前：`ChalkDuel`
   - 場所：この `unity/` フォルダ（できあがりが `unity/ChalkDuel/` になる）
4. Package Manager で **Input System** を入れる（テンプレートに最初から入っていれば、そのまま）
5. `.meta` ファイルも含めてコミットする

## フォルダの決まり

自分たちのものは全部 `unity/ChalkDuel/Assets/ChalkDuel/` の下に置きます。

```
Assets/ChalkDuel/
├─ Core/          ルール。素の C#
│  ├─ Config/     数値の表（キャラ、技、CPU の強さなど）
│  ├─ Sim/        試合の進み方。動き、ジャンプ、弾、ラウンド、点数
│  ├─ Combat/     攻撃、ダメージ、気、描く技（チョーク砲・シールド・いなずま）
│  ├─ Gesture/    線の形を見分ける（まっすぐ・まる・ジグザグ）
│  └─ Ai/         CPU の考え方
├─ Game/          Unity 側
│  ├─ View/       見た目。キャラ、床、粒、弾の形を Core の状態に合わせて動かす
│  ├─ Input/      キーボード・マウス・タッチを、Core に渡す入力にする
│  ├─ Camera/     カメラとエイム補助
│  ├─ Ui/         画面の表示（体力・気・点数）、タイトル、メニュー、結果
│  ├─ Audio/      効果音
│  └─ Log/        プレイの記録
├─ Tests/         Core のテスト
├─ Art/           モデル、絵、素材
├─ Scenes/        シーン
└─ Settings/      URP や入力の設定
```

## 守ること

- **Core は素の C#。** `UnityEngine` を使いません。Core の asmdef は `noEngineReferences: true` にします
- **Core は 1 秒に 60 回、決まった間かくで進めます。** 画面の速さ（フレームレート）でルールが変わらないようにするためです
- **テストがさわるのは Core だけ。** Unity を起動しなくても、ルールを確かめられるようにするためです
- **Game は Core を使う。Core は Game を知らない。** 逆向きの参照は作りません
- **数値は `../docs/` の設計書から取ります。** 覚えている数値や、Web のコードをその場で読んで写すのはやめます。設計書にない数値が要るときは、先に設計書を書きます
- **持っていかないもの**（くわしくは移行の設計書の4章）
  - ネット対戦（PeerJS）
  - claude.ai の Artifact への保存
  - 最初の2D版
  - `web/variants/` の2つ（試作版 `proto/` と `ryuya/` 版）

## Git のこと

- `.meta` ファイルは必ずコミットします。消すと、素材どうしのつながりが切れます
- `.gitignore` は、Unity が作るフォルダ（`Library/`・`Temp/`・`Obj/`・`Build/`・`Builds/`・`Logs/`・`UserSettings/` など）、エディタが作るファイル（`*.csproj`・`*.sln`・`.vs/`・`.idea/` など）、ビルドしたもの（`*.apk` など）を外します
- モデル・絵・音のような大きいファイルは Git LFS が要りそうです。最初の1つを入れるときに決めます
