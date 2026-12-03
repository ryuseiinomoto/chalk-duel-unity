namespace ChalkDuel.Core
{
    /// <summary>
    /// ルールの数値（Web 版 main v0.12.6 から写したもの）。
    /// 名前の付いていた数値は JS と同じ名前。関数の中に書いてあった数値は、名前を付けて「JS: どこの何」をコメントに書く。
    /// 長さの単位は Web 版のまま（アリーナの半径 15、キャラの身長だいたい 2.4）。時間は秒、角度はラジアン。
    /// </summary>
    public static class Rules
    {
        /// <summary>ルールの版（プレイログに書く）。ルールの数値やふるまいを変えたら上げる</summary>
        public const string VERSION = "0.12.6+pad2+grab2";

        // ---- Unity 版の決まり ----
        /// <summary>Core を進める1回の時間（1 秒に 60 回）。JS にはない（JS は画面の1コマごと）</summary>
        // NOTE: 時間がちょうど 1/60 秒の倍のもの（ラウンドの表示 1.3 秒 = 78 回、ヒットストップ 0.05 秒 = 3 回、いなずま 0.8 秒 = 48 回など）は、
        //       float の Core と double の JS（ちょうど 60 fps で動かしたとき）で、終わる回が 1 回ずれることがある。気がちょうど 50 になる回の
        //       「気が足りるか」も同じ。JS も本当は1コマの時間がゆれるので、どちらに転ぶかは決まっていない。ルールの式は JS と同じ
        //       （1/60 でない時間で JS と Core を並べて動かすと、試合の終わりまで同じになるのを node で確かめた）
        public const float STEP_DT = 1f / 60f;

        // ---- config.js ----
        /// <summary>アリーナの半径（JS: R）</summary>
        public const float R = 15f;
        /// <summary>何本とったら勝ちか（JS: WIN_POINTS）</summary>
        public const int WIN_POINTS = 3;
        /// <summary>1チームの人数の上限（JS にない。2 = 2対2）</summary>
        public const int TEAM_SIZE_MAX = 2;
        /// <summary>チーム戦のラウンドのはじめ、同じチームの2人の奥行きの間かく（JS にない）</summary>
        public const float TEAM_GAP_Z = 5f;
        /// <summary>剣士の体力（JS: MAX_HP）</summary>
        public const float MAX_HP = 180f;
        /// <summary>気の上限（JS: KI_MAX）</summary>
        public const float KI_MAX = 100f;
        /// <summary>描く技1回に使う気（JS: SKILL_COST）</summary>
        public const float SKILL_COST = 50f;
        /// <summary>大ジャンプに使う気（JS: BIG_JUMP_COST）</summary>
        public const float BIG_JUMP_COST = 20f;
        /// <summary>重力（／秒²）（JS: GRAV）</summary>
        public const float GRAV = 32f;
        /// <summary>ジャンプの上向きの速さ（JS: JUMP_V）</summary>
        public const float JUMP_V = 11.5f;
        /// <summary>大ジャンプの上向きの速さ（JS: BIG_JUMP_V）</summary>
        public const float BIG_JUMP_V = 16f;
        /// <summary>歩く速さ（JS: MOVE）</summary>
        public const float MOVE = 7.5f;
        /// <summary>ダッシュの速さ（JS: DASH）</summary>
        public const float DASH = 24f;

        // ---- fighter.js：弓使い ----
        /// <summary>弓使いの体力（JS: CHARAS.yumi.hp）</summary>
        public const float YUMI_HP = 150f;
        /// <summary>矢の速さ（JS: ARROW.speed）</summary>
        public const float ARROW_SPEED = 38f;
        /// <summary>矢のダメージ（JS: ARROW.dmg）</summary>
        public const float ARROW_DMG = 9f;
        /// <summary>矢の当たりの半径（JS: ARROW.r）</summary>
        public const float ARROW_R = 0.28f;
        /// <summary>次の矢まで（JS: ARROW.cd）</summary>
        public const float ARROW_CD = 0.5f;
        /// <summary>先読みの強さ（1 で完全に先読み）（JS: ARROW.lead）</summary>
        public const float ARROW_LEAD = 0.5f;
        /// <summary>弓ではたくダメージ（JS: BASH.dmg）</summary>
        public const float BASH_DMG = 5f;
        /// <summary>はたきの押す速さ（JS: BASH.kb）</summary>
        public const float BASH_KB = 15f;
        /// <summary>はたきの上向きの速さ（JS: BASH.up）</summary>
        public const float BASH_UP = 5f;
        /// <summary>はたきの次まで（JS: BASH.cd）</summary>
        public const float BASH_CD = 0.5f;

        // ---- fighter.js：placeFighter（ラウンドのはじめ）----
        /// <summary>ラウンドはじめの気（JS: placeFighter の ki: 50）</summary>
        public const float ROUND_START_KI = 50f;
        /// <summary>ラウンドはじめの無敵（JS: placeFighter の inv: 1.2）</summary>
        public const float ROUND_START_INV = 1.2f;

        // ---- match.js：startRound ----
        /// <summary>はじめの位置（自分は -8、相手は +8）（JS: startRound の side = -8）</summary>
        public const float START_X = 8f;
        /// <summary>「ラウンド N」を出している時間（JS: roundTimer = 1.3）</summary>
        public const float ROUND_INTRO_TIME = 1.3f;

        // ---- combat.js：knockOut ----
        /// <summary>KO のあとのゆっくり再生（JS: timeScale = 0.25）</summary>
        public const float KO_TIME_SCALE = 0.25f;
        /// <summary>KO から次のラウンドまで（本当の時間）（JS: roundTimer = 2.4）</summary>
        public const float KO_WAIT = 2.4f;

        // ---- update.js：update（ゆっくり再生）----
        /// <summary>線を描いている間のゆっくり再生（JS: update の 0.3）</summary>
        public const float DRAW_TIME_SCALE = 0.3f;
        /// <summary>timeScale が目標に近づく速さ（JS: Math.min(1, rawDt * 10)）</summary>
        public const float TIME_SCALE_EASE = 10f;

        // ---- combat.js：damage ----
        /// <summary>当たったときのひるみ（JS: t.stun = 0.22）</summary>
        public const float HIT_STUN = 0.22f;
        /// <summary>当たったときの点滅（JS: t.flash = 0.15）</summary>
        public const float HIT_FLASH = 0.15f;
        /// <summary>ヒットストップ（JS: hitStop = 0.05）</summary>
        public const float HIT_STOP = 0.05f;
        /// <summary>当てた側の気が増える量（JS: src.ki + 10）</summary>
        public const float KI_ON_HIT = 10f;

        // ---- combat.js：cast ----
        /// <summary>シールドの時間（JS: f.shield = 2.5）</summary>
        public const float SHIELD_TIME = 2.5f;
        /// <summary>チョーク砲の速さ（JS: spawnBullet(f, o, 30, 28, 0.55, 'line') の 30）</summary>
        public const float CANNON_SPEED = 30f;
        /// <summary>チョーク砲のダメージ（同 28）</summary>
        public const float CANNON_DMG = 28f;
        /// <summary>チョーク砲の当たりの半径（同 0.55）</summary>
        public const float CANNON_R = 0.55f;

        // ---- effects.js：spawnBullet・addBullet ----
        /// <summary>弾が出る高さ（足元から）（JS: spawnBullet の 1.3）</summary>
        public const float SHOT_FROM_Y = 1.3f;
        /// <summary>弾がねらう高さ（相手の足元から）（JS: spawnBullet の 1.0）</summary>
        public const float SHOT_TO_Y = 1.0f;
        /// <summary>弾が消えるまで（JS: addBullet の life: 2.2）</summary>
        public const float BULLET_LIFE = 2.2f;
        /// <summary>CPU のねらいのずれ（空中のチョーク弾、強さ別）（JS: [3.2, 2.2, 0.9]）</summary>
        public static readonly float[] CPU_AIM_ERR_AIR = { 3.2f, 2.2f, 0.9f };
        /// <summary>CPU のねらいのずれ（そのほかの弾、強さ別）（JS: [1.8, 1.2, 0.4]）</summary>
        public static readonly float[] CPU_AIM_ERR = { 1.8f, 1.2f, 0.4f };

        // ---- update.js：update（弾）----
        /// <summary>弾の当たり：相手の位置をこれだけ上げた点を見る（JS: t.pos.y + 1.1）</summary>
        public const float BULLET_HIT_Y = 1.1f;
        /// <summary>弾の当たり：弾の半径に足す相手の半径（JS: b.r + 0.75）</summary>
        public const float BULLET_HIT_PAD = 0.75f;
        /// <summary>シールドではね返すときの速さの倍率（向きは逆）（JS: multiplyScalar(-1.15)）</summary>
        public const float REFLECT_MUL = -1.15f;
        /// <summary>弾が当たった相手を押す強さ（弾の速さの何割）（JS: b.v.x * 0.25）</summary>
        public const float BULLET_KB = 0.25f;
        /// <summary>これより低いと弾は床に当たって消える（JS: bp.y < 0.1）</summary>
        public const float BULLET_GROUND_Y = 0.1f;
        /// <summary>アリーナの半径にこれを足した外で弾は消える（JS: R + 2）</summary>
        public const float BULLET_OUT_PAD = 2f;

        // ---- effects.js / update.js：いなずま ----
        /// <summary>予告の輪から落ちるまで（JS: addBolt の t: 0.8）</summary>
        public const float BOLT_DELAY = 0.8f;
        /// <summary>落ちたあと光っている時間（本当の時間）（JS: b.flash = 0.3）</summary>
        public const float BOLT_FLASH = 0.3f;
        /// <summary>いなずまの当たりの半径（横と奥だけ）（JS: bd < 2.9）</summary>
        public const float BOLT_HIT_R = 2.9f;
        /// <summary>いなずまのダメージ（JS: damage(t, ..., 24, null, 'zigzag')）</summary>
        public const float BOLT_DMG = 24f;

        // ---- update.js：updateFighter（気・ため）----
        /// <summary>気の自然回復（／秒）（JS: f.ki + 5 * dt）</summary>
        public const float KI_REGEN = 5f;
        /// <summary>ため中の気の増え方（／秒）（JS: f.ki + 55 * dt）</summary>
        public const float CHARGE_RATE = 55f;

        // ---- update.js：updateFighter（1コマごとに何割、の式）----
        // JS では「画面の1コマごと」にかけている。60 fps のときの効き方に合わせ、Core の1回（1/60 秒）ごとに同じ倍率をかける。
        /// <summary>KO されたキャラの速さ（高さもふくめる）（JS: f.vel.multiplyScalar(0.9)）</summary>
        public const float KO_DAMP = 0.9f;
        /// <summary>ため中の横の速さ（JS: f.vel.x *= 0.8）</summary>
        public const float CHARGE_DAMP = 0.8f;
        /// <summary>ひるみ中・「ラウンド N」の間の横の速さ（JS: f.vel.x *= 0.92）</summary>
        public const float BUSY_DAMP = 0.92f;

        // ---- update.js：updateFighter（ダッシュ）----
        /// <summary>ダッシュの時間（この間は無敵）（JS: f.dashT = 0.16）</summary>
        public const float DASH_TIME = 0.16f;
        /// <summary>次のダッシュまで（JS: f.dashCd = 0.55）</summary>
        public const float DASH_CD = 0.55f;
        /// <summary>「ダッシュ！（一瞬むてき）」を出す回数（1ラウンドに、自分だけ）（JS: st.dashes <= 2）</summary>
        public const int DASH_POPUP_COUNT = 2;

        // ---- update.js：updateFighter（空中のチョーク弾）----
        /// <summary>空中のチョーク弾の速さ（JS: spawnBullet(f, o, 26, 9, 0.3, 'air') の 26）</summary>
        public const float AIR_SPEED = 26f;
        /// <summary>空中のチョーク弾のダメージ（同 9）</summary>
        public const float AIR_DMG = 9f;
        /// <summary>空中のチョーク弾の当たりの半径（同 0.3）</summary>
        public const float AIR_R = 0.3f;
        /// <summary>人の空中のチョーク弾の次まで（JS: 0.4）</summary>
        public const float AIR_CD = 0.4f;
        /// <summary>CPU の空中のチョーク弾の次まで（強さ別）（JS: [1.3, 0.9, 0.5]）</summary>
        public static readonly float[] CPU_AIR_CD = { 1.3f, 0.9f, 0.5f };

        // ---- update.js：updateFighter（弓使い）----
        /// <summary>CPU が弓使いのときの次の矢まで（強さ別。いまは使われない）（JS: [1.1, 0.8, 0.55]）</summary>
        public static readonly float[] CPU_YUMI_ATK_CD = { 1.1f, 0.8f, 0.55f };
        /// <summary>はたきになる距離（高さもふくめた距離）（JS: dO < 2.6）</summary>
        public const float BASH_RANGE = 2.6f;
        /// <summary>近い攻撃が届く高さの差（JS: Math.abs(o.pos.y - f.pos.y) < 1.6）</summary>
        public const float MELEE_DY = 1.6f;
        /// <summary>振り・撃つ動きの時間（この間は足がおそい）（JS: f.swing = 0.2）</summary>
        public const float SWING_TIME = 0.2f;
        /// <summary>矢を撃ったとき後ろへ押される速さ（JS: Math.sin(f.yaw) * 3）</summary>
        public const float ARROW_RECOIL = 3f;

        // ---- update.js：updateFighter（剣士の3連コンボ）----
        /// <summary>これより近ければ斬るときに自動で相手を向く（JS: dO < 9）</summary>
        public const float AUTO_FACE_RANGE = 9f;
        /// <summary>コンボがつながる時間（JS: f.comboT = 0.65）</summary>
        public const float COMBO_WINDOW = 0.65f;
        /// <summary>1・2段目のあと次に攻撃できるまで（JS: 0.24）</summary>
        public const float ATK_CD = 0.24f;
        /// <summary>3段目のあと次に攻撃できるまで（JS: 0.45）</summary>
        public const float ATK_CD_FINISH = 0.45f;
        /// <summary>斬るときに前へ出る速さ（JS: Math.sin(f.yaw) * 6）</summary>
        public const float LUNGE = 6f;
        /// <summary>斬りの届く距離（高さもふくめた距離）（JS: dO < 2.6）</summary>
        public const float SLASH_REACH = 2.6f;
        /// <summary>斬りの届く角度（JS: da < 1.2）</summary>
        public const float SLASH_ANGLE = 1.2f;
        /// <summary>コンボ1・2・3段目のダメージ（JS: [8, 9, 15]）</summary>
        public static readonly float[] SLASH_DMG = { 8f, 9f, 15f };
        /// <summary>
        /// 技パッドの決まり（Sim.PadRules）が入っている試合・練習での、剣士の斬りのダメージ（1・2・3 段目）。2 人とも（CPU も）この数字。
        /// 設計側の追加 2026-12-03（弱攻撃の連打だけで勝ててしまうため）。満タンの横スマッシュ（17 × 1.9 = 32.3）が斬り 3 連（20）より大きい（仮）
        /// </summary>
        public static readonly float[] PAD_SLASH_DMG = { 5f, 5f, 10f };
        /// <summary>技パッドの決まりでの、斬りを当てたときに増える気（1・2・3 段目）。ほかの技は KI_ON_HIT のまま（仮）</summary>
        public static readonly float[] PAD_SLASH_KI = { 3f, 3f, 6f };
        /// <summary>1・2段目の押し返し（JS: kb = 4）</summary>
        public const float SLASH_KB = 4f;
        /// <summary>3段目の押し返し（JS: kb = 14）</summary>
        public const float SLASH_KB_FINISH = 14f;
        /// <summary>3段目の上向き（JS: y: 7）</summary>
        public const float SLASH_UP_FINISH = 7f;

        // ---- update.js：updateFighter（歩く・向く）----
        /// <summary>振っている間の歩く速さ（JS: f.swing > 0 ? 2.5 : MOVE）</summary>
        public const float SWING_MOVE = 2.5f;
        /// <summary>地上で速さが入力に近づく強さ（JS: ctrl = 12）</summary>
        public const float CTRL_GROUND = 12f;
        /// <summary>空中で速さが入力に近づく強さ（JS: ctrl = 4）</summary>
        public const float CTRL_AIR = 4f;
        /// <summary>これより大きい入力で向きを変える（JS: Math.hypot(inp.mx, inp.mz) > 0.2）</summary>
        public const float TURN_MIN_INPUT = 0.2f;
        /// <summary>向きが入力に近づく強さ（JS: Math.min(1, dt * 14)）</summary>
        public const float TURN_RATE = 14f;

        // ---- update.js：updateFighter（大ジャンプの着地）----
        /// <summary>着地のダメージが届く距離（横と奥だけ）（JS: dist2 < 3.6）</summary>
        public const float BIG_LAND_RANGE = 3.6f;
        /// <summary>相手がこれより低いと着地のダメージが入る（JS: o.pos.y < 1.2）</summary>
        public const float BIG_LAND_MAX_Y = 1.2f;
        /// <summary>着地のダメージ（JS: 14）</summary>
        public const float BIG_LAND_DMG = 14f;
        /// <summary>着地の押し返し（相手の位置 − 自分の位置 にかける）（JS: * 3）</summary>
        public const float BIG_LAND_KB = 3f;
        /// <summary>着地の上向き（JS: y: 6）</summary>
        public const float BIG_LAND_UP = 6f;

        // ---- update.js：updateFighter（アリーナの端・押し合い・歩き）----
        /// <summary>アリーナの端の内側の余白（JS: lim = R - 0.6）</summary>
        public const float ARENA_MARGIN = 0.6f;
        /// <summary>2人がこれより近いと押し合う（横と奥だけ）（JS: sep < 1.2）</summary>
        public const float PUSH_DIST = 1.2f;
        /// <summary>押し合う高さの差（JS: Math.abs(f.pos.y - o.pos.y) < 1.5）</summary>
        public const float PUSH_MAX_DY = 1.5f;
        /// <summary>歩きのゆれの進み方（JS: f.walk += ... * dt * 1.4）</summary>
        public const float WALK_RATE = 1.4f;

        // ---- 技パッドの技（JS にない。数字は仮。docs/thumb-pad-design.md の表）----
        /// <summary>先に入れた技を覚えておく秒</summary>
        public const float MOVE_BUFFER = 0.15f;
        /// <summary>ダッシュが終わってから、タップがダッシュ攻撃になる秒</summary>
        public const float DASH_ATK_AFTER = 0.25f;
        /// <summary>
        /// ための段の数（0 = ため無し、1・2、3 = 満タン）。段は入力の側が指を置いていた時間から決めて FrameInput.Stage でわたす
        /// （段の時間は端末の「調整」で変えられるので Core は時間を持たない。Core は段の数だけを見るので、2台で答えがずれない）
        /// </summary>
        public const int CHARGE_STAGES = 3;
        /// <summary>
        /// 段ごとのスマッシュのダメージ・押す強さの倍率（ため無し・1段目・2段目・満タン）。
        /// iPhone で触ったあと（2026-12-03）、ためた分の見返りを大きくした（設計側の追加。前は 1.0 / 1.1 / 1.25 / 1.4）（仮）
        /// </summary>
        public static readonly float[] SMASH_STAGE_MUL = { 1.0f, 1.2f, 1.5f, 1.9f };
        /// <summary>
        /// スマッシュの振りかぶり（Core の回数。12 回 = 0.2 秒 = 1段目の時間）。はじいてからこれだけたつまで出ない。
        /// 指を早く離しても、この回に段 0 で出る（設計側の追加 2026-12-03。はじき続けるだけで勝てないように）（仮）
        /// </summary>
        public const int SMASH_WINDUP_FRAMES = 12;
        /// <summary>
        /// スマッシュの振りかぶり・ための間に、無いものにできる弱い当たりの回数（オーナーの案 2026-12-03「連打されるはじめの何回かの攻撃は無敵」）。
        /// 弱い当たり = 斬りの 1・2 段目、はたき、空中のチョーク弾、矢（Sim.IsArmorHit）（仮）
        /// </summary>
        public const int SMASH_ARMOR_HITS = 2;
        /// <summary>満タンになってから、まだ持っていられる Core の回数（30 回 = 0.5 秒）。過ぎると自動で出す</summary>
        public const int SMASH_FULL_HOLD_FRAMES = 30;
        /// <summary>スマッシュをためていられる Core の回数の上限（段が満タンにならなくても、これで出す。4 秒）</summary>
        public const int SMASH_MAX_FRAMES = 240;

        // ---- つかみ（JS にない。Combat/Sim.Grab.cs）。数字は全部仮 ----
        /// <summary>つかみが届く距離（高さもふくめた距離。弱攻撃の SLASH_REACH 2.6 より少し短い）（仮）</summary>
        public const float GRAB_REACH = 2.2f;
        /// <summary>つかみが届く角度（向いている向きからのずれ。斬りの SLASH_ANGLE と同じ）（仮）</summary>
        public const float GRAB_ANGLE = 1.2f;
        /// <summary>構えの間の歩く速さの倍率（仮）</summary>
        public const float GRAB_STANCE_SPEED_MUL = 0.4f;
        /// <summary>構えを取り消したときのすき（秒）（仮）</summary>
        public const float GRAB_CANCEL_LAG = 0.15f;
        /// <summary>つかみを外したときのすき（秒）（仮）</summary>
        public const float GRAB_MISS_LAG = 0.5f;
        /// <summary>つかんだ瞬間のヒットストップ（Core の回数）（仮）</summary>
        public const int GRAB_HITSTOP_FRAMES = 5;
        /// <summary>持っていられる最大の秒（仮）。つかみ攻撃をしてものびない</summary>
        public const float GRAB_HOLD_MAX = 1.6f; // 2026-12-03 に 1.0 から（iPhone で 3 回とも約 0.77 秒でふりほどかれたため）
        /// <summary>持っている間、つかまれた側を置く距離（自分の前）。押し合いの PUSH_DIST 1.2 より少し遠く（仮）</summary>
        public const float GRAB_HOLD_DIST = 1.3f;
        /// <summary>ふりほどかれた・時間切れのとき、持っていた側のすき（秒）。つかまれていた側はすぐ動ける（仮）</summary>
        public const float GRAB_BREAK_LAG = 0.3f;
        /// <summary>ふりほどかれたとき2人を離す速さ（つかまれていた側。持っていた側はこの半分で後ろへ）（仮）</summary>
        public const float GRAB_BREAK_PUSH = 6f;
        /// <summary>スティックがこれより小さいと「まん中に戻した」（指を離した 0 もふくむ）（仮）</summary>
        public const float GRAB_STICK_CENTER = 0.3f;
        /// <summary>まん中に戻したあと、スティックがこれより大きいと投げる（仮）</summary>
        public const float GRAB_THROW_STICK = 0.6f;
        /// <summary>投げたあとのすき（秒）（仮）</summary>
        public const float GRAB_THROW_LAG = 0.25f;
        /// <summary>つかみ攻撃のダメージ（仮）</summary>
        public const float GRAB_ATTACK_DMG = 3f; // 2026-12-03 に 2 から
        /// <summary>つかみ攻撃の間（秒。本当の時間で数える）（仮）</summary>
        public const float GRAB_ATTACK_INTERVAL = 0.25f; // 2026-12-03 に 0.2 から
        /// <summary>つかみ攻撃のヒットストップ（Core の回数）（仮）。この回数ぶん、持っていられる時間を先に減らす（ヒットストップで持つ時間がのびないように）</summary>
        public const int GRAB_ATTACK_HITSTOP_FRAMES = 3;
        /// <summary>ふりほどきの操作1回で減る、持っていられる残りの秒（仮）</summary>
        public const float GRAB_ESCAPE_STEP = 0.08f;
        /// <summary>つかまれた側のスティックがこれより大きいと「倒した」と見る（ガチャガチャの見分け）（仮）</summary>
        public const float GRAB_ESCAPE_STICK = 0.5f;
        /// <summary>CPU・練習の相手がつかまれたとき、持っていられる時間が減る速さの倍率（1.5 なら 1.0 秒が約 0.67 秒。1.0 なら GRAB_HOLD_MAX のまま）（仮）</summary>
        public const float GRAB_CPU_ESCAPE_MUL = 1.0f; // 2026-12-03 に 1.5 から

        /// <summary>投げの数値（ThrowDir の順。None は使わない）（仮）</summary>
        public static readonly ThrowSpec[] THROWS =
        {
            default(ThrowSpec), // None
            //            名前        ダメージ 押す  上
            new ThrowSpec("前投げ",   10f,     14f,  6f),
            new ThrowSpec("後ろ投げ", 12f,     14f,  7f),
            new ThrowSpec("左投げ",   8f,      11f,  6f),
            new ThrowSpec("右投げ",   8f,      11f,  6f),
        };

        /// <summary>投げの数値</summary>
        public static ThrowSpec Throw(ThrowDir d) { return THROWS[(int)d]; }

        /// <summary>Core の回数ぶんのヒットストップの秒（ちょうどその回数だけ止まるように、半回ぶん引いておく）</summary>
        public static float HitStopFrames(int frames) { return (frames - 0.5f) * STEP_DT; }

        // ---- 練習モード（JS にない。Sim.Practice.cs）。数字は仮 ----
        /// <summary>攻撃がこの秒当たらなければ、体力を満タンに戻す</summary>
        public const float PRACTICE_HEAL_WAIT = 1.5f;
        /// <summary>自分の気が減ってからこの秒で満タンに戻す（「気を減らさない」のとき）</summary>
        public const float PRACTICE_KI_WAIT = 1.0f;
        /// <summary>練習のとき体力はここより下がらない</summary>
        public const float PRACTICE_MIN_HP = 1f;
        /// <summary>相手が元の場所からこれより離れて落ち着いたら、元へ戻す</summary>
        public const float PRACTICE_RETURN_DIST = 1.5f;
        /// <summary>落ち着いてからこの秒で元の場所に立ち直る</summary>
        public const float PRACTICE_RETURN_WAIT = 1.0f;
        /// <summary>「シールドを張りつづける」相手のシールドの残り（毎回これより少なければ足す）</summary>
        public const float PRACTICE_SHIELD_KEEP = 0.5f;

        /// <summary>技の数値（GroundMove の順。None と Jab は使わない）</summary>
        public static readonly MoveSpec[] MOVES =
        {
            default(MoveSpec), // None
            default(MoveSpec), // Jab（今の攻撃を使う）
            //            名前              ダメージ 届く  角度   高さ  押す  上   前へ  すき   ひるみ
            new MoveSpec("横強",            10f, 2.9f, 1.4f,  1.6f, 8f,  2f,  4f,  0.30f, 0.30f, HitKind.Tilt),
            new MoveSpec("上強",            9f,  2.4f, 1.3f,  2.6f, 2f,  10f, 1f,  0.30f, 0.30f, HitKind.Tilt),
            new MoveSpec("下強",            7f,  2.7f, 1.5f,  1.2f, 6f,  0f,  2f,  0.22f, 0.40f, HitKind.Tilt),
            new MoveSpec("横スマッシュ",    17f, 3.0f, 1.2f,  1.6f, 15f, 5f,  7f,  0.55f, 0.40f, HitKind.Smash),
            new MoveSpec("上スマッシュ",    15f, 2.6f, 1.4f,  3.2f, 3f,  14f, 0f,  0.55f, 0.40f, HitKind.Smash),
            new MoveSpec("下スマッシュ",    14f, 2.8f, 4f,    1.2f, 11f, 4f,  0f,  0.60f, 0.40f, HitKind.Smash),
            new MoveSpec("ダッシュ攻撃",    11f, 2.8f, 1.3f,  1.6f, 11f, 5f,  12f, 0.40f, 0.32f, HitKind.DashAttack),
        };

        /// <summary>
        /// 墨（笠の浪人）の技の数値（GroundMove の順。None と Jab は使わない。弱は SUMI_JAB_*）。docs/chara-moves-design.md の 3 章。数字は全部仮。
        /// 書いていない項目（角度・高さの差・上向き・前へ・ひるみ）は剣士と同じ。スマッシュの「出るまで」は振りかぶり（CharaTable.WindupFrames）
        /// </summary>
        public static readonly MoveSpec[] SUMI_MOVES =
        {
            default(MoveSpec), // None
            default(MoveSpec), // Jab（SUMI_JAB_* を使う）
            //            名前              ダメージ 届く  角度   高さ  押す  上   前へ  すき   ひるみ                    出るまで
            new MoveSpec("横強",            14f, 3.4f, 1.4f,  1.6f, 11f, 2f,  4f,  0.40f, 0.30f, HitKind.Tilt,       0.13f),
            new MoveSpec("上強",            12f, 2.8f, 1.3f,  3.0f, 2f,  12f, 1f,  0.40f, 0.30f, HitKind.Tilt,       0.12f),
            new MoveSpec("下強",            10f, 3.1f, 1.5f,  1.2f, 6f,  0f,  2f,  0.32f, 0.40f, HitKind.Tilt,       0.10f),
            new MoveSpec("横スマッシュ",    24f, 3.6f, 1.2f,  1.6f, 19f, 6f,  7f,  0.70f, 0.40f, HitKind.Smash,      0f),
            new MoveSpec("上スマッシュ",    21f, 3.0f, 1.4f,  3.6f, 3f,  17f, 0f,  0.70f, 0.40f, HitKind.Smash,      0f),
            new MoveSpec("下スマッシュ",    19f, 3.3f, 4f,    1.2f, 14f, 4f,  0f,  0.75f, 0.40f, HitKind.Smash,      0f),
            new MoveSpec("ダッシュ攻撃",    14f, 3.2f, 1.3f,  1.6f, 13f, 5f,  10f, 0.50f, 0.32f, HitKind.DashAttack, 0.10f),
        };

        // ---- 墨の弱（2 連。斬り下ろし → 斬り上げ）。角度・高さの差・前へ出る速さは剣士の斬りと同じ（仮）----
        /// <summary>墨の弱の段の数（剣士は 3 連）</summary>
        public const int SUMI_JAB_HITS = 2;
        /// <summary>墨の弱のダメージ（1・2 段目）。技パッドの決まりでも同じ（剣士の PAD_SLASH_DMG は使わない）</summary>
        public static readonly float[] SUMI_JAB_DMG = { 8f, 14f };
        /// <summary>墨の弱の届く距離（剣士は SLASH_REACH 2.6）</summary>
        public const float SUMI_JAB_REACH = 3.1f;
        /// <summary>墨の弱の出るまで（秒）</summary>
        public const float SUMI_JAB_STARTUP = 0.07f;
        /// <summary>墨の弱の、次の弱までの間かく（1・2 段目。出しはじめた回から数える。剣士は ATK_CD 0.24・ATK_CD_FINISH 0.45）</summary>
        public static readonly float[] SUMI_JAB_CD = { 0.34f, 0.55f };
        /// <summary>墨の弱の押す強さ（1・2 段目）</summary>
        public static readonly float[] SUMI_JAB_KB = { 5f, 15f };
        /// <summary>墨の弱の上向き（1・2 段目。2 段目で浮かせる）</summary>
        public static readonly float[] SUMI_JAB_UP = { 0f, 7f };

        // ---- 墨の体（docs/chara-moves-design.md の 3 章「体」）。数字は全部仮 ----
        /// <summary>墨の体力（剣士 180）</summary>
        public const float SUMI_HP = 210f;
        /// <summary>墨の歩く速さの倍率</summary>
        public const float SUMI_WALK_MUL = 0.85f;
        /// <summary>墨がふっとばされる強さの倍率（受ける側）</summary>
        public const float SUMI_KB_TAKEN_MUL = 0.8f;
        /// <summary>墨のスマッシュのアーマー（剣士は SMASH_ARMOR_HITS 2）</summary>
        public const int SUMI_SMASH_ARMOR_HITS = 3;
        /// <summary>墨のスマッシュの振りかぶり（Core の回数。18 回 = 0.3 秒。剣士は SMASH_WINDUP_FRAMES 12）</summary>
        public const int SUMI_SMASH_WINDUP_FRAMES = 18;

        /// <summary>技の数値（剣士の表。弓使いも同じ）</summary>
        public static MoveSpec Move(GroundMove m) { return MOVES[(int)m]; }

        /// <summary>キャラの技の数値（墨は SUMI_MOVES、ほかは MOVES）</summary>
        public static MoveSpec Move(CharaId c, GroundMove m) { return c == CharaId.Sumi ? SUMI_MOVES[(int)m] : MOVES[(int)m]; }

        /// <summary>「出るまで」の秒を Core の回数にする（切り上げ。0 秒なら 0 回）</summary>
        public static int StartupFrames(float sec) { return sec <= 0f ? 0 : (int)System.Math.Ceiling(sec / STEP_DT - 1e-3f); }

        /// <summary>スマッシュか</summary>
        public static bool IsSmash(GroundMove m) { return m == GroundMove.SmashSide || m == GroundMove.SmashUp || m == GroundMove.SmashDown; }

        /// <summary>段を 0〜CHARGE_STAGES におさめる</summary>
        public static int ClampStage(int stage) { return stage < 0 ? 0 : stage > CHARGE_STAGES ? CHARGE_STAGES : stage; }

        /// <summary>ための段 → ダメージ・押す強さの倍率</summary>
        public static float SmashMul(int stage) { return SMASH_STAGE_MUL[ClampStage(stage)]; }
    }

    /// <summary>技パッドの技1つの数値（JS にない）。角度は「向いている向き」からのずれ（±）。π より大きければ全周</summary>
    public struct MoveSpec
    {
        public readonly string Name;
        public readonly float Dmg, Reach, Angle, Dy, Kb, Up, Lunge, Lag, Stun;
        public readonly HitKind Kind;
        /// <summary>出るまで（秒）。出しはじめてからこれが過ぎた回に当たりを決める。剣士・弓使いは 0（JS と同じく、出した瞬間）</summary>
        public readonly float Startup;

        public MoveSpec(string name, float dmg, float reach, float angle, float dy, float kb, float up, float lunge, float lag, float stun, HitKind kind)
            : this(name, dmg, reach, angle, dy, kb, up, lunge, lag, stun, kind, 0f)
        {
        }

        public MoveSpec(string name, float dmg, float reach, float angle, float dy, float kb, float up, float lunge, float lag, float stun, HitKind kind, float startup)
        {
            Startup = startup;
            Name = name;
            Dmg = dmg;
            Reach = reach;
            Angle = angle;
            Dy = dy;
            Kb = kb;
            Up = up;
            Lunge = lunge;
            Lag = lag;
            Stun = stun;
            Kind = kind;
        }
    }

    /// <summary>投げ1つの数値（JS にない）。上向きは 0 より大きくする（投げた相手が地面に落ちた瞬間を ThrowLand で知らせるため）</summary>
    public struct ThrowSpec
    {
        public readonly string Name;
        public readonly float Dmg, Kb, Up;

        public ThrowSpec(string name, float dmg, float kb, float up)
        {
            Name = name;
            Dmg = dmg;
            Kb = kb;
            Up = up;
        }
    }

    /// <summary>
    /// キャラ（性能）の表（JS: fighter.js の CHARAS）。スキン（見た目）とは別。
    /// キャラごとの数字はここに集める（墨は JS にない。docs/chara-moves-design.md）
    /// </summary>
    public static class CharaTable
    {
        /// <summary>選べるキャラの並び（タイトルのキャラ選びの順）</summary>
        public static readonly CharaId[] All = { CharaId.Ken, CharaId.Sumi, CharaId.Yumi };

        public static float Hp(CharaId c) { return c == CharaId.Yumi ? Rules.YUMI_HP : c == CharaId.Sumi ? Rules.SUMI_HP : Rules.MAX_HP; }

        /// <summary>JS: CHARAS.*.name</summary>
        public static string Name(CharaId c) { return c == CharaId.Yumi ? "弓使い" : c == CharaId.Sumi ? "墨" : "剣士"; }

        /// <summary>JS: CHARAS.*.note</summary>
        public static string Note(CharaId c)
        {
            if (c == CharaId.Sumi) return "重い一撃。遅いが、刀が長く、ふっとばされにくい";
            return c == CharaId.Yumi
                ? "離れて矢を撃つ。近づかれると弱い（はたいて押し返すだけ）。体力は少なめ"
                : "近づいて斬る。連打で3連コンボ。体力が多い";
        }

        /// <summary>ログ・端末の保存に使う名前（ken・yumi・sumi）</summary>
        public static string Key(CharaId c) { return c == CharaId.Yumi ? "yumi" : c == CharaId.Sumi ? "sumi" : "ken"; }

        /// <summary>Key の逆（知らない名前は剣士）</summary>
        public static CharaId FromKey(string k) { return k == "yumi" ? CharaId.Yumi : k == "sumi" ? CharaId.Sumi : CharaId.Ken; }

        /// <summary>歩く速さの倍率</summary>
        public static float WalkMul(CharaId c) { return c == CharaId.Sumi ? Rules.SUMI_WALK_MUL : 1f; }

        /// <summary>ふっとばされる強さの倍率（受ける側）</summary>
        public static float KbTakenMul(CharaId c) { return c == CharaId.Sumi ? Rules.SUMI_KB_TAKEN_MUL : 1f; }

        /// <summary>スマッシュのアーマーの回数</summary>
        public static int ArmorHits(CharaId c) { return c == CharaId.Sumi ? Rules.SUMI_SMASH_ARMOR_HITS : Rules.SMASH_ARMOR_HITS; }

        /// <summary>スマッシュの振りかぶり（Core の回数）</summary>
        public static int WindupFrames(CharaId c) { return c == CharaId.Sumi ? Rules.SUMI_SMASH_WINDUP_FRAMES : Rules.SMASH_WINDUP_FRAMES; }

        /// <summary>弱の段の数（剣士 3・墨 2。弓使いは連打の段がない）</summary>
        public static int JabHits(CharaId c) { return c == CharaId.Sumi ? Rules.SUMI_JAB_HITS : 3; }
    }
}
