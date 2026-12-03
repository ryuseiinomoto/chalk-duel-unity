using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 剣の属性（炎・氷・雷）のエフェクト。Unity 版の決まり（Web 版にない）。見た目だけでルールには関係しない。
    /// - 振っている間：刃にそって粒を出す（炎は立ちのぼる火と火の粉、氷は結晶ときり、雷は小さな放電）
    /// - 当たった瞬間：属性ごとのはじけ方（炎は爆ぜる火、氷はとげと結晶、雷は空からの稲妻と放電）
    /// - 当たったあと少しの間：受けた側の体に残る（燃える・凍る・しびれる）
    /// 粒は全部 ImpactFx に出すので、描く回数は増えない（ImpactFx の 2 回のまま）。粒の上限も ImpactFx のまま。
    /// 属性と強さは <see cref="Elements.ForFighter"/> と <see cref="Elements.PowerOf"/> から読む（将来は武器のレベルで決まる）。
    /// </summary>
    public sealed class ElementFx
    {
        // ---- 数（見た目だけ）----
        /// <summary>振っている間に1秒で出す粒のまとまりの数（炎・氷・雷）</summary>
        private const float TRAIL_RATE_FIRE = 130f, TRAIL_RATE_ICE = 100f, TRAIL_RATE_THUNDER = 70f;
        /// <summary>持っているだけの間（振っていない）に、刃から1秒で出す数。剣を見れば属性が分かるように</summary>
        private const float IDLE_RATE_FIRE = 45f, IDLE_RATE_ICE = 32f, IDLE_RATE_THUNDER = 24f;
        /// <summary>体に残っている間に1秒で出す数</summary>
        private const float LINGER_RATE_FIRE = 42f, LINGER_RATE_ICE = 30f, LINGER_RATE_THUNDER = 24f;
        /// <summary>体に残る秒（しめの一撃は FINISH_K 倍）</summary>
        private const float LINGER_FIRE = 0.7f, LINGER_ICE = 0.85f, LINGER_THUNDER = 0.5f;
        /// <summary>しめの一撃（3連コンボの3つ目）の倍率</summary>
        private const float FINISH_K = 1.6f;
        /// <summary>1コマで出すまとまりの上限（コマが長くなったときに出しすぎない）</summary>
        private const int MAX_PER_FRAME = 8;
        /// <summary>刃の速さの上限（m/秒。ワープで粒が飛びすぎない）</summary>
        private const float BLADE_SPEED_MAX = 30f;

        private struct Linger
        {
            public int Who;
            public Element El;
            public float T, Acc, Power;
        }

        private readonly ImpactFx fx;
        private readonly CameraJuice cam;
        private readonly FighterView[] views;
        private readonly System.Random rnd = new System.Random();
        private readonly float[] trailAcc = new float[2];
        private readonly Vector3[] prevTip = new Vector3[2];
        private readonly bool[] hadBlade = new bool[2];
        private readonly Element[] shown = { (Element)(-1), (Element)(-1) };
        private readonly List<Linger> lingers = new List<Linger>();

        public ElementFx(ImpactFx fx, CameraJuice cam, FighterView[] views)
        {
            this.fx = fx;
            this.cam = cam;
            this.views = views;
        }

        /// <summary>体に残っているエフェクトの数（確かめ用）</summary>
        public int LingerCount { get { return lingers.Count; } }

        // ================= 小さな道具 =================

        private float Rand(float a, float b)
        {
            return a + (float)rnd.NextDouble() * (b - a);
        }

        private bool Chance(float p)
        {
            return rnd.NextDouble() < p;
        }

        private Vector3 RandDir()
        {
            Vector3 v = new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f));
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.up;
        }

        private Vector3 RandFlat()
        {
            float a = Rand(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        /// <summary>色を k 倍に明るくする（1 より大きいと Bloom に乗る）。a は濃さ</summary>
        private static Color Lit(Color c, float k, float a = 1f)
        {
            return new Color(c.r * k, c.g * k, c.b * k, a);
        }

        private static Vector3 V(Vec3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        /// <summary>a から b へのギザギザの光の線（segs 本。まん中の点を jitter ずらす）</summary>
        private void Arc(Vector3 a, Vector3 b, int segs, float jitter, Color color, float width0, float width1, float life)
        {
            Vector3 prev = a;
            for (int i = 1; i <= segs; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)segs);
                if (i < segs) p += RandDir() * jitter;
                // 色のついた半透明の線（明るい背景でも黄色く見える）の上に、光る細い線
                fx.Beam(prev, p, new Color(1f, 0.78f, 0.05f, 0.9f), width0 * 1.3f, width1 * 1.3f, life, 1f, false);
                fx.Beam(prev, p, color, width0 * 0.7f, width1 * 0.7f, life);
                prev = p;
            }
        }

        /// <summary>
        /// 色のついた半透明の火を1つ（下が赤く、上へのぼりながら小さくなる）。足し算の光とちがって、明るい背景の前でも色が見える
        /// </summary>
        private void Flame(Vector3 p, Vector3 v, float size, float life)
        {
            // 色は濃いオレンジと黄色寄り（赤すぎると、うすくなったときにピンクに見える）
            Color c = Chance(0.5f) ? new Color(1f, 0.45f, 0.03f, 0.9f) : new Color(1f, 0.66f, 0.1f, 0.85f);
            fx.Emit(PaintBrushes.SP_PUFF, false, p, v, c, size, size * 0.25f, life, -3f, 2.5f, 0f, Rand(0f, 6.28f), Rand(-3f, 3f), 0.8f);
        }

        /// <summary>
        /// 炎の舌を1本（根元 a から上へ h。根元が太く、先がとがる）。色のついた半透明のオレンジの外側と、黄色く光る芯。
        /// 短い時間で消えるので、続けて出すとゆらめいて見える
        /// </summary>
        private void Tongue(Vector3 a, float h, float width, float life)
        {
            Vector3 b = a + Vector3.up * h + RandFlat() * (h * 0.22f);
            fx.Beam(a, b, new Color(1f, 0.42f, 0.03f, 0.9f), width, width * 0.6f, life, 1.5f, false, 0.05f);
            fx.Beam(a, a + (b - a) * 0.65f, new Color(1f, 0.8f, 0.25f, 0.9f), width * 0.5f, width * 0.3f, life, 1.5f, true, 0.05f);
        }

        /// <summary>氷のとげ1本（a が根元、b が先）。色のついた半透明の体（先がとがる）と、細い光の芯。しばらく形を保ってから消える</summary>
        private void Shard(Vector3 a, Vector3 b, float width, float life)
        {
            fx.Beam(a, b, new Color(0.25f, 0.62f, 1f, 0.9f), width, width * 0.8f, life, 3f, false, 0.05f);
            fx.Beam(a, b, new Color(0.7f, 0.92f, 1f, 0.8f), width * 0.45f, width * 0.3f, life, 3f, true, 0.05f);
        }

        /// <summary>色のついた半透明の氷のつぶ（明るい背景の前でも水色に見える）</summary>
        private void Frost(Vector3 p, Vector3 v, float size, float life)
        {
            fx.Emit(PaintBrushes.SP_STAR, false, p, v, new Color(0.3f, 0.7f, 1f, 0.95f), size, size * 0.2f, life, 2.5f, 2f, 0f, Rand(0f, 6.28f), Rand(-4f, 4f));
        }

        // ================= 毎コマ =================

        /// <summary>
        /// 剣の見た目を属性に合わせ、振っている間の粒と、体に残る粒を出す。dt は粒の時間（止めている間は 0、ゆっくり再生なら小さい）。
        /// sim が null（まだ試合をしていない）なら、剣の見た目だけ合わせる
        /// </summary>
        public void Update(Sim sim, float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                Element el = Elements.ForFighter(i);
                if (el != shown[i])
                {
                    shown[i] = el;
                    views[i].SetElement(el);
                }
                Vector3 b, t;
                bool swinging;
                if (sim != null && el != Element.None && dt > 0f && views[i].Blade(out b, out t, out swinging))
                {
                    Vector3 v = hadBlade[i] ? (t - prevTip[i]) / dt : Vector3.zero;
                    if (v.sqrMagnitude > BLADE_SPEED_MAX * BLADE_SPEED_MAX) v = v.normalized * BLADE_SPEED_MAX;
                    prevTip[i] = t;
                    hadBlade[i] = true;
                    float power = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(Elements.PowerOf(i)));
                    float rate = swinging
                        ? (el == Element.Fire ? TRAIL_RATE_FIRE : el == Element.Ice ? TRAIL_RATE_ICE : TRAIL_RATE_THUNDER)
                        : (el == Element.Fire ? IDLE_RATE_FIRE : el == Element.Ice ? IDLE_RATE_ICE : IDLE_RATE_THUNDER);
                    trailAcc[i] += rate * power * dt;
                    int n = 0;
                    while (trailAcc[i] >= 1f)
                    {
                        trailAcc[i] -= 1f;
                        if (n++ >= MAX_PER_FRAME) continue;
                        Vector3 p = Vector3.Lerp(b, t, Rand(0.15f, 1f)) + RandDir() * 0.05f;
                        TrailOne(el, p, v, b, t);
                    }
                }
                else
                {
                    hadBlade[i] = false;
                }
            }
            if (sim == null || dt <= 0f) return;

            int keep = 0;
            for (int i = 0; i < lingers.Count; i++)
            {
                Linger l = lingers[i];
                l.T -= dt;
                if (l.T <= 0f) continue;
                float rate = l.El == Element.Fire ? LINGER_RATE_FIRE : l.El == Element.Ice ? LINGER_RATE_ICE : LINGER_RATE_THUNDER;
                l.Acc += rate * l.Power * dt;
                Vector3 feet = V(sim.Fighters[l.Who].Pos);
                int n = 0;
                while (l.Acc >= 1f)
                {
                    l.Acc -= 1f;
                    if (n++ >= MAX_PER_FRAME) continue;
                    LingerOne(l.El, feet);
                }
                lingers[keep++] = l;
            }
            lingers.RemoveRange(keep, lingers.Count - keep);
        }

        /// <summary>刃の上の点 p から粒を1まとまり出す。v は刃の先の速さ、b・t は刃の両はし</summary>
        private void TrailOne(Element el, Vector3 p, Vector3 v, Vector3 b, Vector3 t)
        {
            Color core = Elements.Core(el), hot = Elements.Hot(el), haze = Elements.Haze(el);
            switch (el)
            {
                case Element.Fire:
                    // 立ちのぼる火（色のついた半透明の火＋光。足し算の光だけだと、明るい教室では白くうすく見える）
                    Flame(p, v * 0.15f + Vector3.up * Rand(0.6f, 1.8f) + RandDir() * 0.4f, Rand(0.3f, 0.48f), Rand(0.25f, 0.42f));
                    Tongue(p, Rand(0.3f, 0.6f), Rand(0.5f, 0.8f), Rand(0.1f, 0.18f));
                    if (Chance(0.4f))
                        fx.Emit(PaintBrushes.SP_GLOW, true, p, v * 0.15f + Vector3.up * Rand(0.6f, 1.8f) + RandDir() * 0.4f, Lit(core, 1.1f),
                            Rand(0.25f, 0.4f), 0.04f, Rand(0.22f, 0.4f), -2.5f, 2.5f, 0f, 0f, 0f, 1.3f);
                    
                    // 火の粉
                    if (Chance(0.35f))
                        fx.Emit(PaintBrushes.SP_SPARK, true, p, v * 0.3f + RandDir() * 1.8f + Vector3.up * 1.5f, Lit(hot, 1.6f),
                            0.06f, 0.02f, Rand(0.35f, 0.7f), -1.5f, 1.5f, 0.03f);
                    // 煙
                    if (Chance(0.1f))
                        fx.Emit(PaintBrushes.SP_PUFF, false, p, Vector3.up * 1.2f + RandDir() * 0.3f, Lit(haze, 1f, 0.28f),
                            0.25f, 0.7f, Rand(0.5f, 0.8f), -0.8f, 2f, 0f, Rand(0f, 6.28f), Rand(-1.5f, 1.5f), 1.4f);
                    break;
                case Element.Ice:
                    // 氷の結晶（きらめいて、ゆっくり落ちる）
                    Frost(p, v * 0.1f + RandDir() * 0.6f, Rand(0.3f, 0.5f), Rand(0.35f, 0.6f));
                    fx.Emit(PaintBrushes.SP_STAR, true, p, v * 0.1f + RandDir() * 0.6f, Lit(hot, 1.2f),
                        Rand(0.2f, 0.34f), 0.03f, Rand(0.3f, 0.55f), 2.5f, 2f, 0f, Rand(0f, 6.28f), Rand(-4f, 4f));
                    if (Chance(0.3f)) fx.Emit(PaintBrushes.SP_GLOW, true, p, v * 0.1f, Lit(core, 1f), 0.35f, 0.08f, 0.25f);
                    // 冷たいきり（下へしずむ）
                    if (Chance(0.3f))
                        fx.Emit(PaintBrushes.SP_PUFF, false, p, RandDir() * 0.3f + Vector3.down * 0.3f, Lit(haze, 1f, 0.5f),
                            0.3f, 0.85f, Rand(0.5f, 0.9f), 0.6f, 3f, 0f, Rand(0f, 6.28f), Rand(-1f, 1f), 1.4f);
                    // 氷のかけら（落ちる）
                    if (Chance(0.25f))
                        fx.Emit(PaintBrushes.SP_SPARK, true, p, v * 0.2f + RandDir() * 1.2f, Lit(core, 1.5f),
                            0.05f, 0.02f, Rand(0.3f, 0.5f), 9f, 1f, 0.04f);
                    break;
                case Element.Thunder:
                    // 刃からのびる小さな放電
                    Arc(p, p + RandDir() * Rand(0.4f, 0.9f), 3, 0.12f, Lit(hot, 1.6f), 0.7f, 0.16f, Rand(0.06f, 0.12f));
                    if (Chance(0.5f))
                        fx.Emit(PaintBrushes.SP_SPARK, true, p, RandDir() * Rand(3f, 7f), Lit(core, 1.8f),
                            0.05f, 0.02f, Rand(0.08f, 0.2f), 4f, 3f, 0.05f);
                    if (Chance(0.2f)) fx.Emit(PaintBrushes.SP_GLOW, true, p, Vector3.zero, Lit(core, 1.3f), 0.35f, 0.1f, 0.08f);
                    // 刃そのものを走る光
                    if (Chance(0.3f)) Arc(b, t, 3, 0.08f, Lit(hot, 1.5f), 0.5f, 0.14f, 0.08f);
                    break;
            }
        }

        /// <summary>受けた側の体（足元 feet）に残る粒を1まとまり出す</summary>
        private void LingerOne(Element el, Vector3 feet)
        {
            Color core = Elements.Core(el), hot = Elements.Hot(el), haze = Elements.Haze(el);
            Vector3 p = feet + Vector3.up * Rand(0.3f, 1.9f) + RandFlat() * (ViewConfig.BODY_R * Rand(0.6f, 1.1f));
            switch (el)
            {
                case Element.Fire:
                    Flame(p, Vector3.up * Rand(1f, 2.4f) + RandDir() * 0.3f, Rand(0.4f, 0.65f), Rand(0.3f, 0.5f));
                    Tongue(p, Rand(0.5f, 1f), Rand(0.9f, 1.4f), Rand(0.12f, 0.2f));
                    if (Chance(0.3f))
                        fx.Emit(PaintBrushes.SP_GLOW, true, p, Vector3.up * Rand(1f, 2.4f) + RandDir() * 0.3f, Lit(core, 1.1f),
                            Rand(0.3f, 0.45f), 0.05f, Rand(0.25f, 0.45f), -2.5f, 2f, 0f, 0f, 0f, 1.3f);
                    if (Chance(0.3f))
                        fx.Emit(PaintBrushes.SP_SPARK, true, p, RandDir() * 1.5f + Vector3.up * 2f, Lit(hot, 1.6f),
                            0.05f, 0.02f, Rand(0.4f, 0.7f), -1.5f, 1.5f, 0.03f);
                    break;
                case Element.Ice:
                    fx.Emit(PaintBrushes.SP_STAR, true, p, RandDir() * 0.2f, Lit(hot, 1.4f),
                        Rand(0.18f, 0.32f), 0.03f, Rand(0.25f, 0.5f), 0.8f, 2f, 0f, Rand(0f, 6.28f), Rand(-3f, 3f));
                    if (Chance(0.35f))
                        fx.Emit(PaintBrushes.SP_PUFF, false, new Vector3(p.x, feet.y + Rand(0.1f, 0.5f), p.z), RandFlat() * 0.5f, Lit(haze, 1f, 0.3f),
                            0.35f, 1f, Rand(0.5f, 0.9f), 0.3f, 3f, 0f, Rand(0f, 6.28f), Rand(-1f, 1f), 1.4f);
                    break;
                case Element.Thunder:
                    Arc(p, feet + Vector3.up * Rand(0.3f, 1.9f) + RandFlat() * (ViewConfig.BODY_R * Rand(0.6f, 1.1f)), 3, 0.15f,
                        Lit(hot, 1.5f), 0.6f, 0.14f, Rand(0.06f, 0.12f));
                    if (Chance(0.5f))
                        fx.Emit(PaintBrushes.SP_SPARK, true, p, RandDir() * Rand(3f, 6f), Lit(core, 1.8f),
                            0.05f, 0.02f, Rand(0.08f, 0.2f), 4f, 3f, 0.05f);
                    break;
            }
        }

        // ================= 当たった =================

        /// <summary>
        /// 剣・はたきが当たった（e.Who = 受けた側、e.Other = 当てた側）。当てた側に属性がなければ何もしない。
        /// GameRoot.HandleEvents が、いつもの手ごたえ（HitFeel.Hit）のあとに呼ぶ
        /// </summary>
        public void Hit(Sim sim, SimEvent e, bool finisher)
        {
            int src = e.Other;
            if (src < 0) return;
            Element el = Elements.ForFighter(src);
            if (el == Element.None) return;
            Vector3 vp = V(e.Pos);
            Vector3 ap = V(sim.Fighters[src].Pos);
            Vector3 dir = new Vector3(vp.x - ap.x, 0f, vp.z - ap.z);
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : RandFlat();
            Vector3 hit = vp + Vector3.up * FxConfig.HitY(e.Kind) - dir * ViewConfig.BODY_R * 0.7f;
            Burst(el, hit, dir, new Vector3(vp.x, 0f, vp.z), e.Who, finisher, Elements.PowerOf(src));
        }

        /// <summary>
        /// 属性のはじけを出す。hit = 当たった点、dir = 当てた側から受けた側への横の向き、ground = 受けた側の足元の床、
        /// who = 受けた側（体に残す。-1 なら残さない）、power = 強さ（0〜1）
        /// </summary>
        public void Burst(Element el, Vector3 hit, Vector3 dir, Vector3 ground, int who, bool finisher, float power)
        {
            if (el == Element.None) return;
            float k = (finisher ? FINISH_K : 1f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(power));
            Color core = Elements.Core(el), hot = Elements.Hot(el), haze = Elements.Haze(el);
            float linger = 0f;
            switch (el)
            {
                case Element.Fire:
                {
                    fx.Flash(hit, core, 1.5f * k, 0.14f);
                    int flames = Mathf.RoundToInt(16f * k);
                    for (int i = 0; i < flames; i++)
                    {
                        Vector3 fv = dir * Rand(1f, 4f) + RandDir() * 2.5f + Vector3.up * Rand(2f, 5f);
                        Flame(hit + RandDir() * 0.3f, fv, Rand(0.6f, 1.1f) * k, Rand(0.4f, 0.7f));
                        if (i % 3 == 0) fx.Emit(PaintBrushes.SP_GLOW, true, hit + RandDir() * 0.15f, fv, Lit(core, 1.1f), Rand(0.4f, 0.7f) * k, 0.06f, Rand(0.3f, 0.5f), -4f, 3f, 0f, 0f, 0f, 1.3f);
                    }
                    for (int i = 0; i < 2; i++)
                        fx.Emit(PaintBrushes.SP_GLOW, true, hit, RandDir() * 1.5f, Lit(hot, 1.4f), 0.6f * k, 0.15f, 0.16f);
                    int tongues = Mathf.RoundToInt(9f * k);
                    for (int i = 0; i < tongues; i++)
                        Tongue(ground + RandFlat() * Rand(0.1f, 0.6f) + Vector3.up * Rand(0.1f, 1.3f), Rand(0.9f, 1.8f) * k, Rand(1.2f, 2f), Rand(0.2f, 0.4f));
                    int embers = Mathf.RoundToInt(16f * k);
                    for (int i = 0; i < embers; i++)
                        fx.Emit(PaintBrushes.SP_SPARK, true, hit, (dir + RandDir() * 0.9f).normalized * Rand(3f, 9f) + Vector3.up * 2f,
                            Lit(hot, 1.6f), 0.07f, 0.02f, Rand(0.4f, 0.9f), 3f, 1.5f, 0.035f);
                    for (int i = 0; i < 3; i++)
                        fx.Emit(PaintBrushes.SP_PUFF, false, hit + RandDir() * 0.2f, Vector3.up * Rand(1f, 2f) + RandDir() * 0.6f, Lit(haze, 1f, 0.32f),
                            0.5f, 1.4f, Rand(0.6f, 1f), -0.8f, 2f, 0f, Rand(0f, 6.28f), Rand(-1.5f, 1.5f), 1.4f);
                    if (finisher)
                    {
                        fx.Shockwave(ground, core, 2.8f, 0.4f);
                        cam.Flash(core, 0.14f);
                    }
                    linger = LINGER_FIRE;
                    break;
                }
                case Element.Ice:
                {
                    fx.Flash(hit, core, 1.3f * k, 0.12f);
                    // 当たった点から生える氷のとげ
                    int spikes = Mathf.RoundToInt(7f * k);
                    for (int i = 0; i < spikes; i++)
                    {
                        Vector3 d = (dir * 0.6f + RandDir()).normalized;
                        Vector3 a = hit - d * 0.1f, b = hit + d * Rand(0.6f, 1.2f) * k;
                        float life = Rand(0.4f, 0.65f);
                        Shard(a, b, 1.3f, life);
                    }
                    int stars = Mathf.RoundToInt(14f * k);
                    for (int i = 0; i < stars; i++)
                    {
                        if (i % 2 == 0) Frost(hit, (dir * 0.5f + RandDir()).normalized * Rand(2f, 6f), Rand(0.3f, 0.55f), Rand(0.4f, 0.7f));
                        else fx.Emit(PaintBrushes.SP_STAR, true, hit, (dir * 0.5f + RandDir()).normalized * Rand(2f, 7f), Lit(hot, 1.5f),
                            Rand(0.2f, 0.4f), 0.04f, Rand(0.35f, 0.7f), 8f, 2f, 0f, Rand(0f, 6.28f), Rand(-5f, 5f));
                    }
                    for (int i = 0; i < 5; i++)
                        fx.Emit(PaintBrushes.SP_PUFF, false, hit + RandDir() * 0.3f, RandDir() * 0.8f, Lit(haze, 1f, 0.55f),
                            0.6f, 1.7f, Rand(0.6f, 1f), 0.4f, 3f, 0f, Rand(0f, 6.28f), Rand(-1f, 1f), 1.4f);
                    fx.Shockwave(ground, core, 2.2f * k, 0.5f);
                    if (finisher)
                    {
                        // 足元から立つ氷の柱
                        for (int i = 0; i < 10; i++)
                        {
                            Vector3 o = RandFlat();
                            Vector3 a = ground + o * Rand(0.5f, 0.9f);
                            Vector3 b = a + Vector3.up * Rand(0.7f, 1.4f) + o * 0.35f;
                            float life = Rand(0.5f, 0.8f);
                            Shard(a, b, 1.5f, life);
                        }
                        cam.Flash(core, 0.12f);
                    }
                    linger = LINGER_ICE;
                    break;
                }
                case Element.Thunder:
                {
                    fx.Flash(hit, core, 1.6f * k, 0.12f);
                    // 空から当たった点へ落ちる稲妻（太い芯と、ずれた細い線）と、床へぬける線
                    Vector3 top = hit + Vector3.up * 7f + RandFlat() * 1.5f;
                    Arc(top, hit, 7, 0.45f, Lit(hot, 1.6f), 1.8f * k, 0.4f, 0.16f);
                    Arc(top, hit, 7, 0.6f, Lit(core, 1.2f), 0.9f, 0.2f, 0.24f);
                    Arc(hit, ground, 3, 0.3f, Lit(hot, 1.4f), 1f, 0.2f, 0.12f);
                    int arcs = Mathf.RoundToInt(5f * k);
                    for (int i = 0; i < arcs; i++)
                        Arc(hit, hit + RandDir() * Rand(0.9f, 1.9f), 3, 0.25f, Lit(hot, 1.5f), 1.1f, 0.2f, Rand(0.1f, 0.2f));
                    int sparks = Mathf.RoundToInt(20f * k);
                    for (int i = 0; i < sparks; i++)
                        fx.Emit(PaintBrushes.SP_SPARK, true, hit, RandDir() * Rand(6f, 14f), Lit(core, 1.8f),
                            0.06f, 0.02f, Rand(0.1f, 0.25f), 6f, 3f, 0.05f);
                    fx.Shockwave(ground, core, 2f * k, 0.3f);
                    cam.Flash(hot, finisher ? 0.14f : 0.05f);
                    linger = LINGER_THUNDER;
                    break;
                }
            }
            if (who >= 0 && linger > 0f)
            {
                // 同じ相手に重ねて当てたら、時間をのばすだけ（粒を増やさない）
                float t = linger * (finisher ? FINISH_K : 1f);
                for (int i = 0; i < lingers.Count; i++)
                {
                    if (lingers[i].Who != who) continue;
                    Linger l = lingers[i];
                    l.El = el;
                    l.T = Mathf.Max(l.T, t);
                    l.Power = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(power));
                    lingers[i] = l;
                    return;
                }
                lingers.Add(new Linger { Who = who, El = el, T = t, Power = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(power)) });
            }
        }

        /// <summary>体に残っているものと、振りの続きを消す（試合・ラウンドのはじめ）。出ている粒は ImpactFx が消す</summary>
        public void Clear()
        {
            lingers.Clear();
            trailAcc[0] = trailAcc[1] = 0f;
            hadBlade[0] = hadBlade[1] = false;
        }
    }
}
