using ChalkDuel.Core;
using ChalkDuel.Game.Cameras;
using ChalkDuel.Game.Sounds;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 起動画面の舞台（JS にない。docs/home-screen.md）。試合をしていない間（AppState.Title）のキャラとカメラを動かす。
    /// タイトル：2人がにらみ合う → すれちがいざまに一閃 → 集中線とロゴ。タップでホームへ。
    /// ホーム：自分のキャラが左に大きく立ち、数秒おきに素振りする。さわると一振りして色のしぶきが飛ぶ。
    /// 見た目だけ。Core の Sim は使わず、Fighter を2つ持って FighterView に見せる（ルールにはさわらない）。
    /// </summary>
    public sealed class HomeStage
    {
        public enum Phase
        {
            /// <summary>タイトル（一閃とロゴ。タップ待ち）</summary>
            Intro,
            /// <summary>ホーム（キャラとボタン）</summary>
            Home,
        }

        // ---- タイトルの時間（秒。数字は仮。遊んで決める）----
        /// <summary>にらみ合いの長さ</summary>
        public const float STARE_END = 0.9f;
        /// <summary>すれちがうのにかかる時間</summary>
        public const float PASS_TIME = 0.16f;
        /// <summary>ロゴが出る時刻と、出きるまでの時間</summary>
        public const float LOGO_AT = 1.3f, LOGO_IN = 0.26f;
        /// <summary>「タップしてスタート」が出る時刻</summary>
        public const float PROMPT_AT = 1.9f;
        /// <summary>にらみ合いの2人の間の半分（m）</summary>
        public const float GAP = 3.2f;
        /// <summary>タイトルのカメラ：はじめの距離・一閃のときの距離・高さ・見る高さ</summary>
        public const float INTRO_DIST0 = 8.2f, INTRO_DIST1 = 7f, INTRO_CAM_Y = 1.15f, INTRO_LOOK_Y = 1.5f;

        // ---- ホーム ----
        /// <summary>ホームのカメラ：距離・高さ・見る高さ</summary>
        public const float HOME_DIST = 3.7f, HOME_CAM_Y = 1.5f, HOME_LOOK_Y = 1.3f;
        /// <summary>キャラを画面のまん中からどれだけ左に寄せるか（画面の半分の幅に対する割合）</summary>
        public const float HOME_SIDE = 0.46f;
        /// <summary>キャラの向き（カメラのほうを向いて、少し画面のまん中へ）</summary>
        public const float HOME_YAW = Mathf.PI - 0.32f;
        /// <summary>素振りの間（秒。この間でばらつく）</summary>
        public const float IDLE_MIN = 3.2f, IDLE_MAX = 5.5f;
        /// <summary>さわってから次にさわれるまで（秒）</summary>
        public const float POKE_CD = 0.28f;
        /// <summary>ホームに入ったときの画面の切りかえ（白い幕が消えるまでの秒）</summary>
        public const float WIPE_TIME = 0.3f;
        /// <summary>床の塗料の跡がこれより増えたら消す（ホームでさわり続けても重くならないように）</summary>
        public const int PAINT_MAX = 260;

        public Phase Now { get; private set; }
        /// <summary>タイトルが始まってからの秒</summary>
        public float IntroT { get; private set; }
        /// <summary>ホームに入ってからの秒</summary>
        public float HomeT { get; private set; }
        /// <summary>さわって振らせた回数（確かめ用）</summary>
        public int Pokes { get; private set; }
        /// <summary>素振り（自分で振った分もふくむ）の回数（確かめ用）</summary>
        public int Swings { get; private set; }
        /// <summary>ホームのキャラ（確かめ用）</summary>
        public Fighter Me { get { return me; } }

        private readonly GameRoot root;
        private readonly FighterView[] views;
        private readonly OrbitCamera cam;
        private readonly SpeedLines lines;
        private readonly ImpactFx impact;
        private readonly FloorPaint paint;
        private readonly SfxPlayer sfx;
        private readonly System.Random rnd = new System.Random(20261204);
        private Fighter me, foe;
        private bool passDone, slashDone, logoDone;
        private float idleT, pokeT;

        public HomeStage(GameRoot root, FighterView[] views, OrbitCamera cam, SpeedLines lines, ImpactFx impact, FloorPaint paint, SfxPlayer sfx)
        {
            this.root = root;
            this.views = views;
            this.cam = cam;
            this.lines = lines;
            this.impact = impact;
            this.paint = paint;
            this.sfx = sfx;
            Enter(true);
        }

        /// <summary>この舞台に入る。intro = タイトル（一閃とロゴ）から。false ならホームから（試合から戻ったとき）</summary>
        public void Enter(bool intro)
        {
            me = NewFighter(0);
            foe = NewFighter(1);
            passDone = slashDone = logoDone = false;
            IntroT = 0f;
            if (intro) Now = Phase.Intro;
            else GoHome();
        }

        private static Fighter NewFighter(int id)
        {
            Fighter f = new Fighter(id);
            f.Inv = 0f; // ラウンドのはじめの無敵（点滅）は出さない
            f.Ki = 0f;
            return f;
        }

        private void GoHome()
        {
            Now = Phase.Home;
            HomeT = 0f;
            idleT = 1.2f; // 入ってすぐ1回振る
            pokeT = 0f;
            me.Charging = false;
            me.DashT = 0f;
            me.Swing = 0f;
            me.Vel = Vec3.Zero;
        }

        /// <summary>
        /// タイトルで画面をタップした。ロゴが出る前なら演出を飛ばしてロゴへ、ロゴが出きっていたらホームへ。
        /// ホームに進んだときだけ true
        /// </summary>
        public bool Tap()
        {
            if (Now != Phase.Intro) return false;
            if (IntroT < LOGO_AT)
            {
                // 飛ばす：一閃の光と音は出さず、ロゴだけ出す
                IntroT = LOGO_AT;
                passDone = slashDone = true;
                return false;
            }
            if (IntroT < LOGO_AT + LOGO_IN) return false;
            GoHome();
            return true;
        }

        /// <summary>ホームでキャラをさわった：一振りして、色のしぶきが飛ぶ</summary>
        public void Poke()
        {
            if (Now != Phase.Home || pokeT > 0f) return;
            pokeT = POKE_CD;
            Pokes++;
            Swing(true);
        }

        private void Swing(bool loud)
        {
            Swings++;
            me.Shot = me.Chara == CharaId.Yumi;
            me.Combo = (me.Combo + 1) % 3;
            me.Swing = Rules.SWING_TIME;
            idleT = IDLE_MIN + (float)rnd.NextDouble() * (IDLE_MAX - IDLE_MIN);
            if (!loud)
            {
                sfx.Play("swing", 0.95f + (float)rnd.NextDouble() * 0.1f, 0.22f);
                return;
            }
            sfx.Play(me.Shot ? "shot" : "swing", 0.95f + (float)rnd.NextDouble() * 0.12f, 0.9f);
            // 色のしぶき：振った先から前へ飛んで、床に跡が残る
            Vector3 fwd = new Vector3(Mathf.Sin(me.Yaw), 0f, Mathf.Cos(me.Yaw));
            Vector3 side = new Vector3(fwd.z, 0f, -fwd.x) * (me.Combo % 2 == 0 ? 0.5f : -0.5f);
            Vector3 dir = (fwd + side).normalized;
            Vector3 at = new Vector3(me.Pos.x, 1.25f, me.Pos.z) + dir * 1.2f;
            Color c = Prim.Hex(ViewConfig.C_P1);
            if (paint.StampCount > PAINT_MAX) paint.Clear();
            impact.PaintDrops(at, dir, c, 9, 5.5f, 2.2f, 0.09f);
            impact.Sparks(at, dir, c, 6, 6f, 0.5f);
            paint.Splat(new Vector3(at.x + dir.x * 0.9f, 0f, at.z + dir.z * 0.9f), dir, c, 0.8f);
        }

        /// <summary>毎コマ（AppState.Title の間だけ）。dt は見た目の1コマの秒、nowMs は本当の時刻（ミリ秒）</summary>
        public void Update(float dt, float nowMs)
        {
            CharaId chara = root.MyChara;
            if (me.Chara != chara) me.ApplyChara(chara);
            me.WeaponLv = Progress.Equipped(ProfileStore.Current, chara);
            me.Swing = Mathf.Max(0f, me.Swing - dt);
            foe.Swing = Mathf.Max(0f, foe.Swing - dt);

            if (Now == Phase.Intro) StepIntro(dt);
            else StepHome(dt);

            bool two = Now == Phase.Intro;
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] == null) continue;
                bool show = i == 0 || (i == 1 && two);
                if (views[i].Visible != show) views[i].SetVisible(show);
            }
            views[0].Sync(me, nowMs, dt);
            if (two) views[1].Sync(foe, nowMs, dt);
        }

        private void StepIntro(float dt)
        {
            IntroT += dt;
            float t = IntroT;
            // にらみ合い → すれちがう（場所は時刻だけで決まる。飛ばしても同じ場所に着く）
            float u = Mathf.Clamp01((t - STARE_END) / PASS_TIME);
            bool passing = u > 0f && u < 1f;
            float x = Mathf.Lerp(-GAP, GAP, u);
            float speed = passing ? 2f * GAP / PASS_TIME : 0f;
            Pose(me, x, Mathf.PI / 2f, speed, t < STARE_END, passing);
            Pose(foe, -x, -Mathf.PI / 2f, -speed, t < STARE_END, passing);

            if (!passDone && t >= STARE_END)
            {
                passDone = true;
                me.Shot = foe.Shot = false;
                me.Swing = foe.Swing = Rules.SWING_TIME;
                sfx.Play("dash", 1.1f, 0.7f);
            }
            if (!slashDone && t >= STARE_END + PASS_TIME * 0.5f)
            {
                slashDone = true;
                sfx.Play("slash");
                Vector3 mid = new Vector3(0f, 1.35f, 0f);
                Color hot = Color.white;
                impact.Flash(mid, hot, 3.2f, 0.22f);
                impact.Sparks(mid, Vector3.zero, Prim.Hex(ViewConfig.C_P1), 16, 9f, 1f);
                impact.Sparks(mid, Vector3.zero, Prim.Hex(ViewConfig.C_P2), 10, 7f, 1f);
                lines.Burst(null, 1f, 1.5f);
                cam.Shake = Mathf.Max(cam.Shake, 0.5f);
            }
            if (!logoDone && t >= LOGO_AT)
            {
                logoDone = true;
                sfx.Play("logo");
                lines.Burst(null, 0.85f, 0.9f);
                cam.Shake = Mathf.Max(cam.Shake, 0.35f);
            }

            // カメラ：横から。にらみ合いの間ゆっくり寄り、一閃で止まる。うしろは前の黒板（+Z）
            cam.UpdateTitle(); // 画角だけ使う（場所はこのあと決める）
            float push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (STARE_END + PASS_TIME)));
            float dist = Mathf.Lerp(INTRO_DIST0, INTRO_DIST1, push) * WideFit();
            Place(new Vector3(0f, INTRO_CAM_Y, -dist), new Vector3(0f, INTRO_LOOK_Y, 0f));
        }

        private static void Pose(Fighter f, float x, float yaw, float speed, bool stare, bool passing)
        {
            f.Pos = new Vec3(x, 0f, 0f);
            f.Yaw = yaw;
            f.Vel = new Vec3(speed, 0f, 0f);
            f.Charging = stare; // ためのかまえ（低くかまえてふるえる）
            f.DashT = passing ? 0.1f : 0f;
        }

        private void StepHome(float dt)
        {
            HomeT += dt;
            pokeT = Mathf.Max(0f, pokeT - dt);
            me.Pos = Vec3.Zero;
            me.Vel = Vec3.Zero;
            me.Yaw = HOME_YAW;
            idleT -= dt;
            if (idleT <= 0f && me.Swing <= 0f) Swing(false);

            // カメラ：キャラの正面から。キャラが画面の左に来るよう、カメラを横にずらす。うしろは前の黒板（+Z）
            cam.UpdateTitle();
            Camera c = cam.Cam;
            float aspect = c.aspect;
            float dist = HOME_DIST, side = HOME_SIDE;
            if (aspect < 1f)
            {
                // 縦持ち：まん中に立たせて、少し引く（ボタンは下にならぶ）
                side = 0f;
                dist = HOME_DIST * 1.5f;
            }
            float halfW = dist * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
            float off = halfW * side;
            Place(new Vector3(off, HOME_CAM_Y, -dist), new Vector3(off, HOME_LOOK_Y, 0f));
        }

        /// <summary>横長でない画面では、2人が入るようにカメラを引く（16:9 より細いとき）</summary>
        private float WideFit()
        {
            float aspect = cam.Cam.aspect;
            return aspect >= 1.6f ? 1f : Mathf.Min(3f, 1.6f / Mathf.Max(0.3f, aspect));
        }

        private void Place(Vector3 pos, Vector3 look)
        {
            Transform t = cam.Cam.transform;
            float s = cam.Shake * 0.25f;
            if (s > 0f) pos += new Vector3(RandS(s), RandS(s), 0f);
            t.position = pos;
            t.LookAt(look);
        }

        private float RandS(float s)
        {
            return ((float)rnd.NextDouble() * 2f - 1f) * s;
        }
    }
}
