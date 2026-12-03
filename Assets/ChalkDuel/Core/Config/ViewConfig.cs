namespace ChalkDuel.Core
{
    /// <summary>
    /// 見た目の数値（色・ゆれ・粒・ポップアップ・形の大きさ）。ルールではない。Game 側だけが使う。
    /// JS から写した値は「JS: ...」、Unity 版で決めた値は「見た目だけ」と書く。
    /// 色は 0xRRGGBB。
    /// </summary>
    public static class ViewConfig
    {
        // ---- config.js：C（three.js 用の色）----
        /// <summary>チョークの白（JS: C.chalk）</summary>
        public const uint C_CHALK = 0xf4f1e6;
        /// <summary>自分の色（黄）（JS: C.p1）</summary>
        public const uint C_P1 = 0xffe36b;
        /// <summary>相手の色（ピンク）（JS: C.p2）</summary>
        public const uint C_P2 = 0xff8fb8;
        /// <summary>黒板（JS: C.board）</summary>
        public const uint C_BOARD = 0x1f3a2e;
        /// <summary>シールド（JS: C.shield）</summary>
        public const uint C_SHIELD = 0xbfe9ff;
        /// <summary>いなずま（JS: C.bolt）</summary>
        public const uint C_BOLT = 0xfff7a8;
        /// <summary>木（JS: C.wood）</summary>
        public const uint C_WOOD = 0x6b4526;
        /// <summary>空の色・霧の色（JS: stage.js の scene.background 0x14261d）</summary>
        public const uint C_SKY = 0x14261d;
        /// <summary>まわりの床（教室の床）（JS: stage.js の outer 0x3a2716）</summary>
        public const uint C_OUTER = 0x3a2716;
        /// <summary>遠くの黒板の壁（JS: stage.js の wallCv '#18302a'）</summary>
        public const uint C_WALL = 0x18302a;
        /// <summary>目（JS: fighter.js の black 0x111111）</summary>
        public const uint C_EYE = 0x111111;
        /// <summary>ふち線の色（JS: stage.js の OUTLINE 0x0b1610）。影に使う</summary>
        public const uint C_OUTLINE = 0x0b1610;
        /// <summary>当たったときの体の色（JS: syncMesh の 0xffffff）</summary>
        public const uint C_FLASH = 0xffffff;
        /// <summary>柵のチョークの色の順（JS: stage.js の chalkColors の 0x9fd8ff）</summary>
        public const uint C_POST_BLUE = 0x9fd8ff;
        /// <summary>空の光の下の色（JS: HemisphereLight(0xffffff, 0x2a4a3a, 0.75)）</summary>
        public const uint C_HEMI_GROUND = 0x2a4a3a;
        /// <summary>空の光の強さ（JS: 0.75）</summary>
        public const float HEMI_INTENSITY = 0.75f;
        /// <summary>日の光の強さ（JS: DirectionalLight(0xffffff, 0.7)）</summary>
        public const float SUN_INTENSITY = 0.7f;
        /// <summary>日の光の位置（向きだけ使う）（JS: sun.position.set(8, 20, 6)）</summary>
        public const float SUN_X = 8f, SUN_Y = 20f, SUN_Z = 6f;
        /// <summary>霧のはじまり（JS: Fog(0x14261d, 30, 70)）</summary>
        public const float FOG_NEAR = 30f;
        /// <summary>霧のおわり</summary>
        public const float FOG_FAR = 70f;

        // ---- config.js：CSS（画面の文字の色）----
        /// <summary>うすい文字の不透明度（JS: CSS.dim = 'rgba(244,241,230,0.4)'）</summary>
        public const float DIM_ALPHA = 0.4f;

        // ---- ゆれ（JS: shake）----
        /// <summary>当たったときのゆれ = min(SHAKE_HIT_MAX, SHAKE_HIT_BASE + dmg × SHAKE_HIT_PER_DMG)（JS: Math.min(0.5, 0.15 + dmg * 0.012)）</summary>
        public const float SHAKE_HIT_MAX = 0.5f;
        public const float SHAKE_HIT_BASE = 0.15f;
        public const float SHAKE_HIT_PER_DMG = 0.012f;
        /// <summary>KO のゆれ（JS: knockOut の shake = 0.6）</summary>
        public const float SHAKE_KO = 0.6f;
        /// <summary>大ジャンプの着地のゆれ（JS: shake = 0.35）</summary>
        public const float SHAKE_BIG_LAND = 0.35f;
        /// <summary>つかんだ瞬間にカメラが寄る角度（視野を度でせまくする。JS にない。仮）</summary>
        public const float GRAB_ZOOM_DEG = 2.5f;
        /// <summary>つかんだ瞬間にカメラを相手の方へ押す強さ（JS にない。仮）</summary>
        public const float GRAB_PUNCH = 0.6f;
        /// <summary>いなずまのゆれ（JS: shake = 0.4）</summary>
        public const float SHAKE_BOLT = 0.4f;
        /// <summary>ゆれのおさまる速さ（／秒）（JS: shake - rawDt * 1.5）</summary>
        public const float SHAKE_DECAY = 1.5f;

        // ---- effects.js：popup ----
        /// <summary>ポップアップの出る高さ（JS: f.pos + (0, 2.8, 0)）</summary>
        public const float POPUP_Y = 2.8f;
        /// <summary>ポップアップの時間（JS: life: 1）</summary>
        public const float POPUP_LIFE = 1f;
        /// <summary>ポップアップの文字の大きさ（JS: size = 28）</summary>
        public const float POPUP_SIZE = 28f;
        /// <summary>ポップアップが上がる速さ（JS: p.p.y += 1.2 * rawDt）</summary>
        public const float POPUP_RISE = 1.2f;
        /// <summary>ダメージの数字の高さ（JS: damage の 2.5）</summary>
        public const float DMG_POPUP_Y = 2.5f;
        /// <summary>ダメージの数字の横のずれ（JS: rand(-0.3, 0.3)）</summary>
        public const float DMG_POPUP_JITTER = 0.3f;
        /// <summary>ダメージの数字の時間（JS: life: 0.8）</summary>
        public const float DMG_POPUP_LIFE = 0.8f;
        /// <summary>ダメージの数字の大きさ（JS: size: 24）</summary>
        public const float DMG_POPUP_SIZE = 24f;

        // ---- effects.js：dust（粒）----
        /// <summary>粒の数の上限（JS: PART_MAX）</summary>
        public const int PART_MAX = 350;
        /// <summary>粒の大きさ（JS: BoxGeometry(0.12, 0.12, 0.12)）</summary>
        public const float PART_SIZE = 0.12f;
        /// <summary>粒の重力（JS: p.vy -= 14 * dt）</summary>
        public const float PART_GRAV = 14f;
        /// <summary>粒の床の高さ（JS: p.y < 0.05）</summary>
        public const float PART_FLOOR = 0.05f;
        /// <summary>粒が床ではねたときの速さ（JS: *= 0.5）</summary>
        public const float PART_BOUNCE = 0.5f;
        /// <summary>粒の大きさ = max(0.1, life × これ)（JS: Math.max(0.1, p.life * 1.5)）</summary>
        public const float PART_SCALE_PER_LIFE = 1.5f;
        public const float PART_SCALE_MIN = 0.1f;
        /// <summary>粒の時間（JS: rand(0.35, 0.8)）</summary>
        public const float PART_LIFE_MIN = 0.35f;
        public const float PART_LIFE_MAX = 0.8f;
        /// <summary>粒の横の速さの下限の割合（JS: rand(spd * 0.3, spd)）</summary>
        public const float PART_SPEED_MIN = 0.3f;
        /// <summary>dust の n・spd・up のはじめの値（JS: n = 10, spd = 6, up = 4）</summary>
        public const int DUST_N = 10;
        public const float DUST_SPD = 6f;
        public const float DUST_UP = 4f;
        /// <summary>ため中に粒を出す確率（1コマごと）（JS: Math.random() < 0.4）</summary>
        public const float CHARGE_DUST_CHANCE = 0.4f;
        /// <summary>弾のうしろに粒を出す確率（1コマごと）（JS: Math.random() < 0.5）</summary>
        public const float BULLET_DUST_CHANCE = 0.5f;

        // ---- stage.js：床と柵 ----
        /// <summary>黒板の床の一辺（JS: FLOOR_SIZE = 2 * R + 6）</summary>
        public const float FLOOR_SIZE = 2f * Rules.R + 6f;
        /// <summary>闘技場の白線の不透明度（JS: 'rgba(244,241,230,0.55)'）</summary>
        public const float ARENA_LINE_ALPHA = 0.55f;
        /// <summary>まん中の小さい輪の半径（JS: 2.5 / FLOOR_SIZE * FT）</summary>
        public const float CENTER_RING_R = 2.5f;
        /// <summary>まん中の横線のはじまり（JS: 3 / FLOOR_SIZE * FT）</summary>
        public const float CENTER_LINE_FROM = 3f;
        /// <summary>まん中の横線のおわり（JS: 0.35 * FT * R / FLOOR_SIZE * 2 → 0.7 × R）</summary>
        public const float CENTER_LINE_TO = 0.7f * Rules.R;
        /// <summary>柵の本数（JS: posts = 36）</summary>
        public const int POSTS = 36;
        /// <summary>柵の半径（JS: R + 0.8）</summary>
        public const float POST_RING = Rules.R + 0.8f;
        /// <summary>柵の太さ（半径）（JS: CylinderGeometry(0.22, 0.22, 1.2)）</summary>
        public const float POST_R = 0.22f;
        /// <summary>柵の高さ</summary>
        public const float POST_H = 1.2f;
        /// <summary>遠くの壁の半径（JS: CylinderGeometry(48, 48, 18)）</summary>
        public const float WALL_R = 48f;
        /// <summary>遠くの壁の高さ</summary>
        public const float WALL_H = 18f;
        /// <summary>遠くの壁のまん中の高さ（JS: wall.position.y = 7）</summary>
        public const float WALL_Y = 7f;

        // ---- Unity 版の舞台（本物らしい教室。見た目だけ）----
        // 1 = 約 8 cm の縮尺（キャラは 20 cm くらいの人形、柵は 10 cm のチョーク、部屋は 8 m 四方）。
        // 黒板（床）は上の面が y = 0。まわりの教室の床はそれより BOARD_THICK だけ低い。
        /// <summary>教室の壁の内側までの距離（見た目だけ。WALL_R と同じ）</summary>
        public const float ROOM_HALF = WALL_R;
        /// <summary>教室の天井の高さ（見た目だけ）</summary>
        public const float ROOM_H = 46f;
        /// <summary>黒板（床）の厚さ。教室の床の上の面は y = -BOARD_THICK（見た目だけ）</summary>
        public const float BOARD_THICK = 0.3f;
        /// <summary>黒板のふち（木の枠）の幅と、黒板の面から出る高さ（見た目だけ）</summary>
        public const float FRAME_W = 0.8f, FRAME_UP = 0.12f;
        /// <summary>闘技場の白線の太さ（見た目だけ。JS の lineWidth 5 / 1024 × 36 ≈ 0.18）</summary>
        public const float ARENA_LINE_W = 0.2f;
        /// <summary>まん中の小さい輪と横線の太さ（見た目だけ）</summary>
        public const float CENTER_LINE_W = 0.11f;
        /// <summary>柵のチョークの長さのばらつき（いちばん短いものの割合）（見た目だけ）</summary>
        public const float POST_H_MIN = 0.86f;
        /// <summary>床板のくり返しの大きさ・板の幅（見た目だけ）</summary>
        public const float WOOD_TILE = 16f, PLANK_W = 1.25f;
        /// <summary>窓（+X の壁）：窓の下のふち・上のふち・窓の端（z）・柱の間かく（見た目だけ）</summary>
        public const float WINDOW_SILL = 6f, WINDOW_TOP = 43f, WINDOW_Z = 42f, WINDOW_STEP = 12f;
        /// <summary>前の黒板（+Z の壁）の幅・高さ・下のふち（見た目だけ）</summary>
        public const float FRONT_BOARD_W = 60f, FRONT_BOARD_H = 17f, FRONT_BOARD_Y = 10f;
        /// <summary>後ろの黒板（-Z の壁）の幅・高さ・下のふち（見た目だけ）</summary>
        public const float BACK_BOARD_W = 40f, BACK_BOARD_H = 12f, BACK_BOARD_Y = 14f;

        /// <summary>午後の日ざし：色・明るさ・高さ（度）・向き（度、+X の窓から少しななめ）（見た目だけ）</summary>
        public const uint C_SUN_REAL = 0xffd9a8;
        public const float SUN_LUX = 2.6f, SUN_ELEV = 34f, SUN_AZIM = 24f;
        /// <summary>影の濃さ（1 で日の光を全部さえぎる）（見た目だけ）</summary>
        public const float SUN_SHADOW = 0.9f;
        /// <summary>まわりの光（窓の側・天井・床の照り返し・全体）（見た目だけ）</summary>
        public const uint C_AMB_WINDOW = 0xd8e4f4, C_AMB_CEIL = 0xf0e6d6, C_AMB_FLOOR = 0x9a7552, C_AMB_BASE = 0x6e675e;
        public const float AMB_WINDOW = 0.9f, AMB_CEIL = 0.35f, AMB_FLOOR = 0.35f, AMB_BASE = 0.55f;
        /// <summary>部屋の空気（遠くの壁が少しかすむ）（見た目だけ）</summary>
        public const uint C_ROOM_FOG = 0x8a7f70;
        public const float ROOM_FOG_NEAR = 55f, ROOM_FOG_FAR = 260f;
        /// <summary>窓の外の明るさ（光るので、1 より大きい）（見た目だけ）</summary>
        public const float SKY_GLOW = 1.25f;
        /// <summary>差しこむ光の筋の濃さ（0 で出さない）（見た目だけ）</summary>
        public const float SHAFT_ALPHA = 0.05f;

        /// <summary>画面にかける効果：明るさ（EV）・コントラスト・色の濃さ・色温度（見た目だけ）</summary>
        public const float POST_EXPOSURE = 0.25f, POST_CONTRAST = 12f, POST_SATURATION = 6f, POST_TEMPERATURE = 6f;
        /// <summary>光のにじみ（Bloom）：しきい値・強さ・広がり（見た目だけ）</summary>
        public const float BLOOM_THRESHOLD = 1.1f, BLOOM_INTENSITY = 0.45f, BLOOM_SCATTER = 0.65f;
        /// <summary>画面のすみを暗く（見た目だけ）</summary>
        public const float VIGNETTE = 0.24f;
        /// <summary>遠くをぼかす（Gaussian）。はじまり・おわりの距離。0 なら使わない（見た目だけ）</summary>
        public const float DOF_START = 34f, DOF_END = 110f;

        // ---- fighter.js：makeFighterMesh ----
        /// <summary>体（カプセル）の半径（JS: CapsuleGeometry(0.5, 0.7)）</summary>
        public const float BODY_R = 0.5f;
        /// <summary>体のまん中の長さ（半球をのぞく）</summary>
        public const float BODY_LEN = 0.7f;
        /// <summary>体の高さ（JS: body.position.y = 0.95）</summary>
        public const float BODY_Y = 0.95f;
        /// <summary>頭の半径（JS: SphereGeometry(0.46)）</summary>
        public const float HEAD_R = 0.46f;
        /// <summary>頭の高さ（JS: head.position.y = 1.95）</summary>
        public const float HEAD_Y = 1.95f;
        /// <summary>目の半径（JS: SphereGeometry(0.07)）</summary>
        public const float EYE_R = 0.07f;
        /// <summary>目の位置（JS: e.position.set(±0.16, 2.0, 0.41)）</summary>
        public const float EYE_X = 0.16f, EYE_Y = 2.0f, EYE_Z = 0.41f;
        /// <summary>マフラー（JS: TorusGeometry(0.42, 0.12)、y 1.55）</summary>
        public const float SCARF_R = 0.42f, SCARF_TUBE = 0.12f, SCARF_Y = 1.55f;
        /// <summary>武器を持つ点（JS: pivot.position.set(0.55, 1.25, 0.05)）</summary>
        public const float PIVOT_X = 0.55f, PIVOT_Y = 1.25f, PIVOT_Z = 0.05f;
        /// <summary>大きなチョーク（JS: CylinderGeometry(0.13, 0.13, 1.6)、z 0.8）</summary>
        public const float STICK_R = 0.13f, STICK_LEN = 1.6f, STICK_Z = 0.8f;
        /// <summary>弓（JS: TorusGeometry(0.75, 0.07, ..., Math.PI)、bow.position.z = 0.35、弦の長さ 1.5）</summary>
        public const float BOW_R = 0.75f, BOW_TUBE = 0.07f, BOW_Z = 0.35f, BOW_STRING = 1.5f, BOW_STRING_R = 0.015f;
        /// <summary>矢を撃つとき弓がはねる量（JS: Math.sin(t * Math.PI) * 0.22）</summary>
        public const float BOW_KICK = 0.22f;
        /// <summary>シールドの輪（JS: TorusGeometry(1.35, 0.06)、y 1.1）</summary>
        public const float SHIELD_R = 1.35f, SHIELD_TUBE = 0.06f, SHIELD_Y = 1.1f;
        /// <summary>シールドが回る速さ（1コマごと）（JS: m.shield.rotation.y += 0.08）</summary>
        public const float SHIELD_SPIN_PER_FRAME = 0.08f;
        /// <summary>ための輪（JS: RingGeometry(0.9, 1.05)、y 0.03）</summary>
        public const float CHARGE_RING_IN = 0.9f, CHARGE_RING_OUT = 1.05f, CHARGE_RING_Y = 0.03f;
        /// <summary>ための輪のふくらみ（JS: 1 + 0.15 * Math.sin(now / 50)）</summary>
        public const float CHARGE_RING_PULSE = 0.15f, CHARGE_RING_PULSE_MS = 50f;
        /// <summary>影（JS: CircleGeometry(0.6)、y 0.02、大きさ max(0.4, 1 - y * 0.08)）</summary>
        public const float SHADOW_R = 0.6f, SHADOW_Y = 0.02f, SHADOW_MIN = 0.4f, SHADOW_PER_Y = 0.08f;

        // ---- update.js：syncMesh ----
        /// <summary>歩いているとみなす速さ（JS: Math.hypot(f.vel.x, f.vel.z) > 1）</summary>
        public const float WALK_MIN_SPEED = 1f;
        /// <summary>歩くときの体の上下（JS: Math.abs(Math.sin(f.walk)) * 0.12）</summary>
        public const float WALK_BOB = 0.12f;
        /// <summary>歩くときの左右のかたむき（JS: Math.sin(f.walk) * 0.06）</summary>
        public const float WALK_ROLL = 0.06f;
        /// <summary>KO のときのたおれ方（JS: rotation.x = -1.3）</summary>
        public const float KO_TILT = -1.3f;
        /// <summary>ため中の前かがみ（JS: rotation.x = 0.15）</summary>
        public const float CHARGE_TILT = 0.15f;
        /// <summary>無敵中の点滅の速さ（JS: Math.floor(f.inv * 15) % 2）</summary>
        public const float INV_BLINK = 15f;
        /// <summary>振りのアニメ（JS: dir * (1.4 - t * 2.8)、3段目は x = -1 + t * 1.6）</summary>
        public const float SWING_YAW_FROM = 1.4f, SWING_YAW_SPAN = 2.8f, SWING_X_FROM = -1f, SWING_X_SPAN = 1.6f;
        /// <summary>かまえ（剣士）（JS: pivot.rotation.y = 0.5, x = -0.4）</summary>
        public const float IDLE_KEN_Y = 0.5f, IDLE_KEN_X = -0.4f;
        /// <summary>かまえ（弓使い）（JS: pivot.rotation.y = 0.2, x = -0.1）</summary>
        public const float IDLE_YUMI_Y = 0.2f, IDLE_YUMI_X = -0.1f;

        // ---- effects.js：弾・矢・いなずま ----
        /// <summary>矢の長さ（JS: m.scale.set(r * 1.6, r * 1.6, 2.2)）</summary>
        public const float ARROW_LEN = 2.2f;
        /// <summary>矢の太さ（ranged-character-spec.md の「太さ 0.13」）</summary>
        public const float ARROW_THICK = 0.13f;
        /// <summary>いなずまの予告の輪（JS: RingGeometry(2.4, 2.8)、y 0.05）</summary>
        public const float BOLT_RING_IN = 2.4f, BOLT_RING_OUT = 2.8f, BOLT_RING_Y = 0.05f;
        /// <summary>予告の輪の点滅（JS: 0.35 + 0.35 * Math.sin(performance.now() / 40)）</summary>
        public const float BOLT_RING_BLINK_MS = 40f;
        /// <summary>いなずまの線の上のはし（JS: for (let y = 16; y > 0; y -= 2)）</summary>
        public const float BOLT_TOP = 16f, BOLT_STEP = 2f;
        /// <summary>いなずまの線の横のずれ（JS: rand(-0.8, 0.8)）</summary>
        public const float BOLT_JITTER = 0.8f;
        /// <summary>いなずまの線の太さ（半径）（JS: TubeGeometry(..., 0.18)）</summary>
        public const float BOLT_TUBE = 0.18f;

        // ---- hud.js ----
        /// <summary>画面の表示の大きさ = clamp(min(SW, SH × 1.6) / 900, 0.55, 1.4)（JS: drawUI の s）</summary>
        public const float HUD_ASPECT = 1.6f, HUD_BASE = 900f, HUD_MIN = 0.55f, HUD_MAX = 1.4f;
        /// <summary>画面の端の余白（JS: pad = 16）</summary>
        public const float HUD_PAD = 16f;
        /// <summary>体力のバーの幅 = min(SW × 0.36, 460)（JS: bw）</summary>
        public const float HUD_BAR_W_RATIO = 0.36f, HUD_BAR_W_MAX = 460f;
        /// <summary>気のバーの幅（体力のバーの何割）（JS: bw * 0.55）</summary>
        public const float HUD_KI_W = 0.55f;
        /// <summary>描いている線の太さ（JS: u.lineWidth = 6）</summary>
        public const float STROKE_WIDTH = 6f;
        /// <summary>描いている線の不透明度（JS: u.globalAlpha = 0.9）</summary>
        public const float STROKE_ALPHA = 0.9f;
        /// <summary>よけ方のヒント：いなずまの輪の中（JS: < 3.2）</summary>
        public const float HINT_BOLT_R = 3.2f;
        /// <summary>よけ方のヒント：弾が近い（距離の2乗）（JS: dx * dx + dz * dz < 144）</summary>
        public const float HINT_SHOT_R2 = 144f;
        /// <summary>ヒントの点滅（JS: Math.sin(performance.now() / 70) > -0.3）</summary>
        public const float HINT_BLINK_MS = 70f, HINT_BLINK_TH = -0.3f;
    }
}
