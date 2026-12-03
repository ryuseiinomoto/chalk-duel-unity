# ほかの Mac から iPhone に入れる手順

Xcode の入っている Mac で、このリポジトリの枝を取ってきて、つないだ iPhone にゲームを入れて起動するまでの手順。上から順にやれば入るように書いた。

**先に知っておいてほしいこと**：この手順を書いた Mac では、実機用のビルドは署名のところで止まり、**iPhone に入れるところまでは一度も通っていない**。シミュレータでは起動してタイトル画面が出るところまで見た。どの行が確かめてあって、どの行がまだかは、最後の「10. 確かめたこと・確かめていないこと」にまとめた。

チームの ID・メールアドレス・端末の ID は、リポジトリ・PR・ログに書かないこと。この文書にも書いていない。

## 1. 要るもの

### Mac

- **Xcode**（App Store から）。入れたい iPhone の iOS より Xcode が古いと、iPhone を認めない・入れられないことがある（一般の知識。この Mac では確かめていない）。そのときは Xcode を新しくする。
- Xcode を一度ひらいて、追加のコンポーネントを入れる（聞かれたら「Install」）。
- **Apple Account でサインイン**：Xcode > Settings > Accounts > 左下の「＋」> Apple Account。無料のアカウントでよい（その場合、チームは「（名前）(Personal Team)」になる）。
- **署名の証明書を作る**：同じ画面でチームを選ぶ > Manage Certificates > 左下の「＋」> Apple Development。
  - ターミナルで `security find-identity -v -p codesigning` を打つと、1 件以上出ればできている（0 件ならまだ）。
- **Unity 6000.3.29f1** と、その **iOS Build Support**（Unity Hub > Installs > 6000.3.29f1 の歯車 > Add modules）。版をそろえる。
- `xcode-select -p` が `/Applications/Xcode.app/Contents/Developer` を指していること。Command Line Tools を指していたら次で切りかえる：

```bash
sudo xcode-select -s /Applications/Xcode.app/Contents/Developer
```

### iPhone

- ケーブルで Mac につなぐ。iPhone に「このコンピュータを信頼しますか？」と出たら「信頼」。
- **デベロッパモード**を入れる：設定 > プライバシーとセキュリティ > デベロッパモード を ON にして再起動。この項目は、Xcode とつないだあとに出てくることが多い（一般の知識）。

## 2. 取ってくる枝

PR は次のように積んである（下が土台）。

| 枝 | PR | 入っているもの |
| --- | --- | --- |
| `dev` | | いちばん下 |
| `feat/touch-log` | #10 | タッチのログ |
| `feat/thumb-pad` | #14 | 右親指の技パッド・ための3段・連打・**練習モード**・**iPhone 向けビルドの道具**（`tools/ios-build.sh`） |
| `feat/grab` | #18 | **つかみ**（右側の2本指） |

いま試せるものを全部入れるなら **`feat/grab`** を取る（技パッド・練習モード・つかみが全部入っている）。

```bash
git clone https://github.com/ryuseiinomoto/chalk-duel-unity.git
```

```bash
cd chalk-duel-unity && git checkout feat/grab
```

すでに clone してあるなら：

```bash
git fetch origin && git checkout feat/grab && git pull
```

PR がマージされて枝が消えていたら、`dev` を取る。

## 3. 実行する

リポジトリのいちばん上のフォルダで：

```bash
tools/ios-build.sh device --run
```

これ1つで、次を順にやる。

1. Unity をバッチで動かして Xcode プロジェクトを `Builds/ios-device/xcode` に書き出す（4〜5 分。この Mac で 223〜269 秒）
2. `xcodebuild` でビルドする（自動署名）
3. つないである iPhone に入れて（`xcrun devicectl`）、起動する

- Unity のエディタでこのプロジェクトを開いていると止まる（「エディタでこのプロジェクトが開いている」）。閉じてから打つ。
- iPhone がつながっていなければ、入れる前に止まる（終了コード 3）。
- `Builds/` は git に入らない。

ほかの使い方：

```bash
tools/ios-build.sh device
```

（ビルドだけで、入れない）

```bash
tools/ios-build.sh device --run --skip-export
```

（Unity の書き出しをとばして、前に書き出した Xcode プロジェクトをビルドし直す。署名だけ直したいときに速い）

```bash
tools/ios-build.sh sim --run
```

（シミュレータ用。iOS のシミュレータのランタイムが要る：`xcodebuild -downloadPlatform iOS`）

## 4. 環境変数

どれも無くてもよい。

| 名前 | いつ使う | 中身 |
| --- | --- | --- |
| `CHALKDUEL_IOS_TEAM` | 署名のチームが決まらないとき（Xcode に2つ以上のチームがあるとき） | チームの ID（英数字 10 文字） |
| `CHALKDUEL_IOS_DEVICE` | iPhone を2台以上つないでいるとき | `xcrun devicectl list devices` の Identifier か名前 |
| `CHALKDUEL_IOS_BUNDLE` | bundle identifier を自分用にしたいとき（5 章） | 例 `jp.chalkduel.game.daniel` |
| `UNITY` | Unity を Hub の決まった場所以外に入れたとき | Unity の実行ファイルの場所 |

使い方（1回だけ効く）：

```bash
CHALKDUEL_IOS_TEAM=ABCDE12345 tools/ios-build.sh device --run
```

（`ABCDE12345` は例。自分のチームの ID に置きかえる）

`CHALKDUEL_IOS_TEAM` が無いとき、スクリプトは Xcode の設定（`defaults` の `IDEProvisioningTeamByIdentifier`）を読み、チームが1つだけならそれを使う。値は画面に出さない。

**チームの ID の調べ方**（どれか1つ）：

- ターミナルで次を打ち、`teamID` の行を見る：

```bash
defaults read com.apple.dt.Xcode IDEProvisioningTeamByIdentifier | grep teamID
```

- キーチェーンアクセス > 自分の「Apple Development: …」の証明書をひらく > 「部署」（Organizational Unit）の値。

**チームの ID は、リポジトリ・PR・Issue・ログに書かない。** シェルの設定ファイル（`~/.zshrc` など）に `export CHALKDUEL_IOS_TEAM=…` と書いておくのはよい。

## 5. bundle identifier

はじめは `jp.chalkduel.game`（`ProjectSettings` に入れてある）。

bundle identifier は Apple のチームをまたいで1つしか使えない。ほかの人のチームが先に `jp.chalkduel.game` を登録していると、自分のチームでは使えないことがある（一般の知識から考えていること。この Mac では確かめていない）。そのときは `xcodebuild` が「No profiles for 'jp.chalkduel.game' were found」や「… is not available」のようなエラーで止まるはず。自分用の名前にする：

```bash
CHALKDUEL_IOS_BUNDLE=jp.chalkduel.game.daniel tools/ios-build.sh device --run
```

`CHALKDUEL_IOS_BUNDLE` の名前は書き出しの間だけ使い、終わったら `ProjectSettings` を元に戻す（人ごとの値がリポジトリに入らないように）。

## 6. はじめて起動するとき

無料のアカウント（Personal Team）で入れたアプリは、はじめは起動できないことがある（`devicectl` の起動が失敗するか、iPhone に「信頼されていない開発元」と出る）。

1. iPhone の 設定 > 一般 > VPN とデバイス管理 をひらく
2. 「デベロッパApp」の下の、自分の Apple Account の名前を選ぶ
3. 「（名前）を信頼」を押す
4. ホーム画面の「chalk-duel-unity」のアイコンをタップして起動する（もう一度 `--run` してもよい）

## 7. 無料のアカウントの限り

- 入れたアプリは **7 日で切れる**（起動できなくなる）。切れたら `tools/ios-build.sh device --run` でもう一度入れる（`--skip-export` でもよい）。
- 1週間に作れるアプリの名前（App ID）の数にも限りがある。bundle identifier をむやみに変えない。

（どちらも一般の知識。この Mac では確かめていない）

## 8. 入ったあと：何を試すか

横持ちで遊ぶ。左 40% がスティック、右 60% が技パッド、右下の丸がジャンプ。

**練習モード**：タイトルの「**れんしゅう（ひとり）**」を押す。はじめは相手がいない、ひとりの闘技場（床のチョークの「×」がロックオンの的）。KO も時間切れもない。メニュー（画面の上の「≡ メニュー」）で「気：減らさない／ふつう」と、相手（なし／立っているだけ／シールド／ため）を切りかえられる。つかみが当たる手ざわりは「立っているだけ」で試す。やめるときはメニューの「やめてタイトルへ」。

| 試すこと | 指の動き | 出るもの |
| --- | --- | --- |
| 弱 | 右側をタップ | 弱攻撃（3連） |
| 強攻撃 | 右側をゆっくりなでる（横・上・下） | 強攻撃 |
| スマッシュ | 右側をはじく。止めておくとためる（3段） | スマッシュ。段ごとに音・輪・振動 |
| 取り消し | はじいて元の所へ戻して離す | 何も出ない |
| 気ため | 右側を動かさずに長押し | 気がたまる |
| 描く技 | 長押しのあと線を描く（まっすぐ・まる・ジグザグ） | 描く技 |
| ダッシュ | 左のスティックをはじく | ダッシュ |
| つかみ（`feat/grab`） | 右側に2本指を置いて、2本の間をちぢめる | つかむ。指を離しても 1 秒持つ |
| 投げ | つかんだあと、左スティックを一度まん中に戻してから倒す | 前・後ろ・左・右へ投げる |
| つかみ攻撃 | 持っている間に右側をタップ | 小さいダメージ |

くわしい決まりと数字は [docs/thumb-pad-design.md](thumb-pad-design.md)。数字はメニューの「調整」で変えられる。

遊んだときの指の動きは、アプリの中にログとして残る。取り出し方は [docs/touch-log-design.md](touch-log-design.md) の 3 章。

## 9. よくある失敗と直し方

ログは `Builds/ios-device/` に残る。

| ファイル | 中身 |
| --- | --- |
| `unity-export.log` | Unity の書き出し |
| `xcodebuild.log` | Xcode のビルド（署名のエラーはここ）。**チームの ID がコマンドの行に入るので、人に渡すときは消す** |
| `install.log` | iPhone に入れたとき |
| `launch.log` | 起動したとき |

| 出たもの | わけ | 直し方 |
| --- | --- | --- |
| `error: No Accounts: Add a new account in Accounts settings.` | Xcode にサインインしていない（または切れている） | Xcode > Settings > Accounts でサインインし直す（1 章） |
| `No profiles for 'jp.chalkduel.game' were found` | 署名の証明書がない、またはその bundle identifier が自分のチームで使えない | 証明書を作る（1 章）。それでも出たら `CHALKDUEL_IOS_BUNDLE` で自分用の名前にする（5 章） |
| `署名のチームが決まらない。CHALKDUEL_IOS_TEAM に…` | Xcode にチームが無い、または2つ以上ある | サインインする。2つ以上なら `CHALKDUEL_IOS_TEAM` をわたす（4 章） |
| `Unity の iOS 用モジュールが入っていない` | iOS Build Support が無い | Unity Hub で足す（1 章） |
| `Xcode が見つからない` | `xcode-select` が Command Line Tools を指している | `sudo xcode-select -s /Applications/Xcode.app/Contents/Developer` |
| `Unable to find a destination … iOS xx.x is not installed` | Xcode の iOS のプラットフォームが入っていない | Xcode > Settings > Components で iOS を入れる（または `xcodebuild -downloadPlatform iOS`） |
| `iPhone がつながっていない（または信頼・ペアリングがまだ）` | ケーブル・信頼・デベロッパモード | 1 章の iPhone のところ。`xcrun devicectl list devices` に出るか見る |
| 入れるとき・起動するときに、iPhone の iOS が新しすぎるといったエラー | Xcode が iPhone の iOS より古い | Xcode を新しくする |
| `起動に失敗した` | 開発元をまだ信頼していない | 6 章。入ってはいるので、信頼してからアイコンをタップ |
| `エディタでこのプロジェクトが開いている` | Unity のエディタで開いている | エディタを閉じる |

## 10. 確かめたこと・確かめていないこと

この手順を書いた Mac（2026-12-03）：Xcode 16.4、Unity 6000.3.29f1、iPhone 16（iOS 27）。

| 手順 | 結果 |
| --- | --- |
| Unity で Xcode プロジェクトを書き出す（実機用・シミュレータ用） | **通った**（223 秒・269 秒。Unity の警告 6 件）。Info.plist のファイル共有のキー、横向きだけになっていることを見た |
| `xcodebuild`（シミュレータ用） | **通った**（251 秒、警告 9 件。どれも Unity が書き出したコードの古い書き方の警告と、アイコンの 1024 px が無い警告） |
| シミュレータ（iPhone 16 Pro、iOS 18.6）に入れて起動 | **通った**。タイトル画面（「チョーク決闘」）が出るのを画面の写しで見た。触っては遊んでいない。このとき入れたのは `feat/thumb-pad`（つかみの前） |
| チームを Xcode の設定から読む | 読めた（値は出していない） |
| `xcodebuild`（実機用） | **止まった**：`error: No Accounts: Add a new account in Accounts settings.` と `No profiles for 'jp.chalkduel.game' were found`。この Mac の Xcode にサインインと証明書がなかったため |
| iPhone に入れる（`devicectl device install`） | **一度も通していない** |
| iPhone で起動する（`devicectl device process launch`） | **一度も通していない** |
| 開発元を信頼する（6 章）・7 日で切れる（7 章） | 一般の知識。確かめていない |
| bundle identifier がほかのチームとかぶる（5 章） | 一般の知識から考えたこと。確かめていない |
| `CHALKDUEL_IOS_BUNDLE` を使ったあと `ProjectSettings` が元に戻る | コードで直した。Unity で書き出して確かめてはいない |
| Xcode 16.4 で iOS 27 の iPhone に入れられるか | 確かめていない（入れる前で止まったため） |

つまり、**`xcodebuild`（実機用）から先は、どの Mac でもまだ通ったことがない**。最初に通したときは、出たエラーをそのまま（チームの ID は消して）知らせてほしい。
