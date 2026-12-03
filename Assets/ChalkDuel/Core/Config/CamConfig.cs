namespace ChalkDuel.Core
{
    /// <summary>エイム補助の道具ごとの値（JS: camera.js の AIM.dev.*）</summary>
    public struct AimDevice
    {
        /// <summary>「追う」の強さ</summary>
        public float Follow;
        /// <summary>「戻す」の強さ</summary>
        public float Pull;
        /// <summary>手を止めてから効きはじめるまでの秒</summary>
        public float Quiet;
        /// <summary>効きはじめてから全部効くまでの秒</summary>
        public float Fade;

        public AimDevice(float follow, float pull, float quiet, float fade)
        {
            Follow = follow;
            Pull = pull;
            Quiet = quiet;
            Fade = fade;
        }
    }

    /// <summary>
    /// カメラ・エイム補助・マウスの数値（JS: state.js、camera.js、input.js、stage.js）。
    /// ルールではない（Game 側だけが使う）が、数値は1か所にまとめる決まりなのでここに置く。
    /// </summary>
    public static class CamConfig
    {
        // ---- state.js ----
        /// <summary>カメラの向きのはじめ（JS: camYaw = Math.PI / 2）</summary>
        public const float YAW0 = M.PI / 2f;
        /// <summary>見下ろしのはじめ（JS: camPitch = 0.32）</summary>
        public const float PITCH0 = 0.32f;
        /// <summary>距離のはじめ（JS: camDist = 7.5）。Unity 版は肩ごしに寄せるので 6（見た目だけ。2026-12-03）</summary>
        public const float DIST0 = 6f;
        /// <summary>
        /// 肩ごしのカメラ：カメラと見る点を、右へこれだけずらす（m）。JS にない値（見た目だけ）。
        /// 自分が画面の少し左に立ち、まん中の照準の先が空く
        /// </summary>
        public const float SHOULDER = 0.85f;

        // ---- input.js ----
        /// <summary>見下ろしの下限（JS: clamp(camPitch + dy, -0.05, 0.95)）</summary>
        public const float PITCH_MIN = -0.05f;
        /// <summary>見下ろしの上限</summary>
        public const float PITCH_MAX = 0.95f;
        /// <summary>寄る・引くの下限（JS: clamp(camDist + ..., 4.5, 12)）</summary>
        public const float DIST_MIN = 4.5f;
        /// <summary>寄る・引くの上限</summary>
        public const float DIST_MAX = 12f;
        /// <summary>マウスのホイール1回で寄る・引く量（JS: Math.sign(dy) * 0.6）</summary>
        public const float WHEEL_STEP = 0.6f;
        /// <summary>
        /// ホイールで寄る・引くの間を最低これだけ空ける（秒）。JS にない値（見た目だけ・入力だけ）。
        /// JS はマウスのホイールとトラックパッドを見分けるが、Unity ではできないので、
        /// トラックパッドで毎コマ寄りすぎないように間引く。
        /// </summary>
        public const float WHEEL_MIN_GAP = 0.08f;
        /// <summary>1回に回せる左右の上限（JS: rotateCam の clamp(dx, -0.5, 0.5)）</summary>
        public const float ROT_MAX_DX = 0.5f;
        /// <summary>1回に回せる上下の上限（JS: clamp(dy, -0.4, 0.4)）</summary>
        public const float ROT_MAX_DY = 0.4f;
        /// <summary>これより大きく回したら「手で回した」（JS: Math.abs(dx) > 0.002）</summary>
        public const float MANUAL_MIN_DX = 0.002f;
        /// <summary>マウス操作モード（pointer lock）の左右の速さ（JS: e.movementX * 0.0028）</summary>
        public const float MOUSE_LOCK_X = 0.0028f;
        /// <summary>マウス操作モードの上下の速さ（JS: e.movementY * 0.0022）</summary>
        public const float MOUSE_LOCK_Y = 0.0022f;

        // ---- camera.js：updateCamera ----
        /// <summary>カメラが見る点が自分についていく速さ（JS: Math.min(1, dt * 10)）</summary>
        public const float FOLLOW_RATE = 10f;
        /// <summary>見る点の高さ = 自分の高さ × これ + TARGET_Y_ADD（JS: p.pos.y * 0.6 + 1.4）</summary>
        public const float TARGET_Y_MUL = 0.6f;
        /// <summary>見る点の高さに足す（JS: + 1.4）</summary>
        public const float TARGET_Y_ADD = 1.4f;
        /// <summary>カメラの高さに足す（JS: camDist * sp + 0.6）</summary>
        public const float CAM_UP = 0.6f;
        /// <summary>見る点より前を見る（JS: camTarget.x + fx * 3）</summary>
        public const float LOOK_AHEAD = 3f;
        /// <summary>見る点より上を見る（JS: camTarget.y + 0.4）</summary>
        public const float LOOK_UP = 0.4f;
        /// <summary>タイトル画面でまわる半径（JS: Math.cos(t) * 18）</summary>
        public const float TITLE_ORBIT_R = 18f;
        /// <summary>タイトル画面のカメラの高さ（JS: 8）</summary>
        public const float TITLE_ORBIT_Y = 8f;
        /// <summary>タイトル画面でまわる速さ（JS: performance.now() / 6000 → 6 秒で 1 ラジアン）</summary>
        public const float TITLE_ORBIT_SEC = 6f;
        /// <summary>見た目の1コマの時間の上限（JS: main.js の Math.min(0.033, raw)）</summary>
        public const float VIEW_DT_CAP = 0.033f;

        // ---- stage.js：resize ----
        /// <summary>縦の視野（度）（JS: PerspectiveCamera(60, ...)）</summary>
        public const float FOV = 60f;
        /// <summary>縦長の画面で視野を広げるときのもとの角度（度）（JS: Math.tan(26 * Math.PI / 180)）</summary>
        public const float FOV_PORTRAIT_BASE = 26f;
        /// <summary>縦長の画面の視野の上限（度）（JS: clamp(..., 60, 80)）</summary>
        public const float FOV_MAX = 80f;
        /// <summary>カメラの近い面（JS: PerspectiveCamera(60, 1, 0.1, 200)）</summary>
        public const float NEAR = 0.1f;
        /// <summary>カメラの遠い面</summary>
        public const float FAR = 200f;

        // ---- camera.js：AIM ----
        /// <summary>これより近いと何もしない（JS: AIM.near）</summary>
        public const float AIM_NEAR = 4.5f;
        /// <summary>「追う」が全部効く距離（JS: AIM.far）</summary>
        public const float AIM_FAR = 8f;
        /// <summary>「戻す」が全部効く距離（JS: AIM.farPull）</summary>
        public const float AIM_FAR_PULL = 6f;
        /// <summary>画面の横幅の真ん中から 55% の線より外に出たら戻す（JS: AIM.keep）</summary>
        public const float AIM_KEEP = 0.55f;
        /// <summary>keep の線の角度の下限（JS: AIM.keepMin）</summary>
        public const float AIM_KEEP_MIN = 0.2f;
        /// <summary>戻す強さ（JS: AIM.pull。いまのコードでは使われない。dev の pull を使う）</summary>
        public const float AIM_PULL = 2.5f;
        /// <summary>戻す速さの上限（JS: AIM.maxSpd）</summary>
        public const float AIM_MAX_SPD = 1.6f;
        /// <summary>相手が大きく後ろにいるときの戻す速さの上限（JS: AIM.maxSpdBack）</summary>
        public const float AIM_MAX_SPD_BACK = 1.2f;
        /// <summary>maxSpdBack に切りかえるずれの角度（JS: Math.abs(err) > 1.75）</summary>
        public const float AIM_BACK_ANGLE = 1.75f;
        /// <summary>戻す速さの変わり方（JS: AIM.accel）</summary>
        public const float AIM_ACCEL = 5f;
        /// <summary>わざと目をそらしたあと、戻すまで待つ秒（JS: AIM.lookAway）</summary>
        public const float AIM_LOOK_AWAY = 1.2f;
        /// <summary>相手からにげている間、戻すのを止める秒（JS: AIM.awayHold）</summary>
        public const float AIM_AWAY_HOLD = 0.4f;
        /// <summary>「追う」の1回の上限（JS: clamp(dB, -0.05, 0.05)）</summary>
        public const float AIM_FOLLOW_MAX = 0.05f;
        /// <summary>手で回したばかりとみなす秒（JS: since < 0.1）</summary>
        public const float AIM_MANUAL_RECENT = 0.1f;
        /// <summary>動く向きが相手の方（JS: dot > 0.3）</summary>
        public const float AIM_TOWARD_DOT = 0.3f;
        /// <summary>動く向きが相手からにげる方（JS: dot < -0.5）</summary>
        public const float AIM_AWAY_DOT = -0.5f;
        /// <summary>動いているとみなす入力の大きさ（JS: mm > 0.3）</summary>
        public const float AIM_MOVE_MIN = 0.3f;
        /// <summary>相手に背を向けて動いているとみなす角度（JS: Math.abs(errP) > 1.2）</summary>
        public const float AIM_BACK_TURN = 1.2f;
        /// <summary>画面の外とみなす値（JS: u = 9）</summary>
        public const float AIM_OFFSCREEN_U = 9f;
        /// <summary>keep の線の角度の上限に使う割合（JS: 0.8 * halfH）</summary>
        public const float AIM_KEEP_HALF = 0.8f;

        /// <summary>マウス（JS: AIM.dev.mouse）</summary>
        public static readonly AimDevice AIM_MOUSE = new AimDevice(0.5f, 2.5f, 0.35f, 0.6f);
        /// <summary>トラックパッド（JS: AIM.dev.pad）。Unity 版ではまだ使わない</summary>
        public static readonly AimDevice AIM_PAD = new AimDevice(0.5f, 2.5f, 0.6f, 0.6f);
        /// <summary>タッチ（JS: AIM.dev.touch）。Unity 版ではまだ使わない</summary>
        public static readonly AimDevice AIM_TOUCH = new AimDevice(0.65f, 3f, 0.15f, 0.4f);

        // ---- ロックオン（タッチのとき。JS にない。docs/thumb-pad-design.md）----
        /// <summary>相手の向きへのずれを、1秒にこれだけの割合で縮める（はじめの値。「調整」で変えられる）</summary>
        public const float LOCK_RATE = 6f;
        /// <summary>回る速さの上限（ラジアン/秒）</summary>
        public const float LOCK_MAX_SPD = 4f;
        /// <summary>横の距離がこれより近いと回らない（真上・すれちがい）</summary>
        public const float LOCK_NEAR_MIN = 0.8f;
        /// <summary>横の距離がこれより遠いと、ふつうに回る（LOCK_NEAR_MIN との間はなめらかに強くなる）</summary>
        public const float LOCK_NEAR = 2.5f;
        /// <summary>ずれがこれより大きい（ほぼ真後ろ）ときは、前の回と同じ向きに回り続ける（左右に行ったり来たりしない）</summary>
        public const float LOCK_BACK = 170f * M.PI / 180f;
        /// <summary>相手が高いところにいるとき、見る点を相手の高さへ寄せる割合</summary>
        public const float LOCK_LOOK_Y = 0.5f;
        /// <summary>見る点の高さが動く速さ（1秒にこれだけの割合）</summary>
        public const float LOCK_LOOK_RATE = 6f;
        /// <summary>ロックオンの ON／OFF を覚える場所（PlayerPrefs）</summary>
        public const string LOCK_PREF = "chalkduel-lockon";
    }
}
