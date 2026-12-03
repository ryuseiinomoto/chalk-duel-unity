using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 集中線（マンガのスピード線）。決めの瞬間だけ、画面のふちからその場所に向かって墨の線を出し、すっと消す。
    /// - 一本（KO）がいちばん強い。大きい当たり・大ジャンプの着地・自分のため満タン・自分の技・自分のダッシュは弱め
    /// - 出していないコマは何も描かない（画面の効果のあとに足す手順そのものを足さない）。出すときは画面いっぱいに1回だけ描く（Resources/Shaders/SpeedLines）
    /// - MangaLook と同じく、URP の設定ファイルは変えず、カメラが描きはじめるたびに自分の手順（pass）を足す。マンガの見た目のあとに描く
    /// - 文字やボタン（OnGUI）はこのあとに描かれるので、線はかぶらない
    /// 見た目だけ。ルールやタイミングは変えない。時間は本当の時間（KO のゆっくり再生でも同じ速さで消える）。
    /// GameRoot が消えたら、次にカメラが描くときに自分で後かたづけする（owner が null になったら外れる）。
    /// </summary>
    public sealed class SpeedLines : System.IDisposable
    {
        // ---- 強さと長さ（強さ 0〜1、長さは秒）----
        public const float KO_POWER = 1f, KO_LIFE = 0.8f;
        public const float BIG_HIT_POWER = 0.7f, BIG_HIT_LIFE = 0.38f;
        /// <summary>このダメージ以上を「大きい当たり」にする（剣士の3つ目のしめはダメージに関係なく大きい当たり）</summary>
        public const float BIG_HIT_DMG = 15f;
        public const float BIG_LAND_POWER = 0.55f, BIG_LAND_LIFE = 0.32f;
        public const float CHARGE_FULL_POWER = 0.6f, CHARGE_FULL_LIFE = 0.42f;
        public const float CAST_POWER = 0.5f, CAST_LIFE = 0.3f;
        public const float DASH_POWER = 0.35f, DASH_LIFE = 0.22f;

        // ---- 形 ----
        /// <summary>すじの数（一周で）。多いほど細かい</summary>
        public const float LINES = 120f;
        /// <summary>線のある割合（強さ 1 のとき。弱いほど減る）</summary>
        public const float DENSITY_MAX = 0.62f, DENSITY_MIN = 0.3f;
        /// <summary>いちばん細い・太い線（すじの幅に対する半分の幅）</summary>
        public const float WIDTH_MIN = 0.05f, WIDTH_MAX = 0.32f;
        /// <summary>いちばん強いときの内がわの丸の半径（画面の高さ = 1）。強さ 1 で INNER_STRONG、強さ 0 で INNER_WEAK</summary>
        public const float INNER_STRONG = 0.26f, INNER_WEAK = 0.6f;
        /// <summary>消えるとき、内がわの丸がここまで広がる（ふちの外。線がふちへ引いていく）</summary>
        public const float INNER_GONE = 1.05f;
        /// <summary>線の始まりのばらつき（画面の高さ = 1）</summary>
        public const float START_JITTER = 0.16f;
        /// <summary>中心を画面のまん中に寄せる範囲（0〜1 の画面で、この外へは出さない）</summary>
        public const float CENTER_MIN = 0.25f, CENTER_MAX = 0.75f;
        /// <summary>出はじめの速さ（秒）と、線を描き変える回数（1 秒に）</summary>
        public const float ATTACK = 0.05f, REDRAW_HZ = 12f;
        /// <summary>墨の色（MangaLook の MANGA_INK と同じ）と濃さ</summary>
        public const uint INK = 0x121214;
        public const float INK_ALPHA = 0.92f;

        /// <summary>出すか（テスト・設定用。false にすると何も描かない）</summary>
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = true;
        }

        /// <summary>試合で起きたこと（React・ため満タン）から線を出すか。false にすると Burst で出した線だけになる（テストで、試合の当たりに線を上書きされないように）</summary>
        public bool Listen = true;

        /// <summary>シェーダーが読めて、この機械で動く（テスト用）</summary>
        public bool Ready { get { return pass != null; } }
        /// <summary>いまの強さ（0 で出していない。テスト用）</summary>
        public float Level { get { return level; } }

        private readonly Object owner;
        private readonly Material mat;
        private readonly LinesPass pass;
        private bool disposed;

        // いま出している線
        private float power, life, age = 999f, level, env;
        private Vector3 focus;
        private bool followFocus;
        private float lastKi = -1f;

        public SpeedLines(Object owner)
        {
            this.owner = owner;
            Shader sh = Resources.Load<Shader>("Shaders/SpeedLines");
            if (sh == null)
            {
                Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/SpeedLines");
                return;
            }
            if (!sh.isSupported)
            {
                Debug.LogWarning("[ChalkDuel] この機械では SpeedLines のシェーダーが動かない。集中線は出さない");
                return;
            }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            pass = new LinesPass(mat);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>
        /// 線を出す。world はその場所（線が向かう先）、null なら画面のまん中。
        /// いま出している線より強いか、ほぼ消えかけのときだけ入れかえる（弱いのが強いのを上書きしない）。
        /// </summary>
        public void Burst(Vector3? world, float strength, float seconds)
        {
            if (pass == null) return;
            strength = Mathf.Clamp01(strength);
            if (strength < level - 0.05f) return;
            power = strength;
            life = Mathf.Max(0.05f, seconds);
            age = 0f;
            followFocus = world.HasValue;
            if (world.HasValue) focus = world.Value;
        }

        /// <summary>Core で起きたことから線を出す（GameRoot.HandleEvents のはじめに、1回の Step ぶんずつ）。自分 = 0</summary>
        public void React(Sim sim, System.Collections.Generic.List<SimEvent> events)
        {
            if (!Listen) return;
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent e = events[i];
                switch (e.Type)
                {
                    case SimEventType.RoundStart:
                        Reset();
                        break;
                    case SimEventType.Ko: // 一本！
                        Burst(At(e.Pos, 1f), KO_POWER, KO_LIFE);
                        break;
                    case SimEventType.Hit:
                    {
                        // 弱のコンボの最後（剣士は3つ目、墨は2つ目）は「しめ」（GameRoot と同じ見分け方）
                        Fighter atk = e.Other >= 0 && sim != null ? sim.Fighters[e.Other] : null;
                        bool finisher = e.Kind == HitKind.Slash && atk != null && atk.Combo == CharaTable.JabHits(atk.Chara) - 1;
                        if (finisher || e.Value >= BIG_HIT_DMG) Burst(At(e.Pos, 1.1f), BIG_HIT_POWER, BIG_HIT_LIFE);
                        break;
                    }
                    case SimEventType.BigLand:
                        Burst(At(e.Pos, 0.8f), BIG_LAND_POWER, BIG_LAND_LIFE);
                        break;
                    case SimEventType.Cast:
                        if (e.Who == 0) Burst(new Vector3(e.Pos.x, e.Pos.y, e.Pos.z), CAST_POWER, CAST_LIFE);
                        break;
                    case SimEventType.Dash:
                        if (e.Who == 0) Burst(null, DASH_POWER, DASH_LIFE); // 自分のダッシュは画面のまん中へ
                        break;
                }
            }
        }

        private static Vector3 At(Vec3 p, float up)
        {
            return new Vector3(p.x, p.y + up, p.z);
        }

        public void Reset()
        {
            age = 999f;
            level = 0f;
            env = 0f;
            power = 0f;
            lastKi = -1f;
        }

        /// <summary>毎コマ。dt は本当の時間。sim は試合中だけ（自分のため満タンを見る）</summary>
        public void Update(Sim sim, float dt)
        {
            if (sim != null && Listen)
            {
                Fighter me = sim.P1;
                // ため中に気が満タンになった瞬間（ルールは見るだけ）
                if (lastKi >= 0f && me.Charging && me.Ki >= Rules.KI_MAX && lastKi < Rules.KI_MAX)
                    Burst(new Vector3(me.Pos.x, me.Pos.y + 1.1f, me.Pos.z), CHARGE_FULL_POWER, CHARGE_FULL_LIFE);
                lastKi = me.Ki;
            }
            else lastKi = -1f;

            age += dt;
            env = Envelope(age, life);
            level = power * env;
        }

        /// <summary>出はじめはすぐ、そのあとは始めがゆっくり・終わりが速く消える（0〜1）</summary>
        public static float Envelope(float age, float life)
        {
            if (age >= life) return 0f;
            float a = Mathf.Clamp01(age / ATTACK);
            float t = Mathf.Clamp01(age / life);
            float d = 1f - t * t; // 終わりにかけて速く
            return a * d;
        }

        private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (disposed) return;
            if (owner == null) { Dispose(); return; } // GameRoot が消えた
            if (!Enabled || level <= 0.01f || cam.cameraType != CameraType.Game) return;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;

            Vector2 c = new Vector2(0.5f, 0.5f);
            if (followFocus)
            {
                Vector3 v = cam.WorldToViewportPoint(focus);
                if (v.z > 0f) c = new Vector2(v.x, v.y);
            }
            c.x = Mathf.Clamp(c.x, CENTER_MIN, CENTER_MAX);
            c.y = Mathf.Clamp(c.y, CENTER_MIN, CENTER_MAX);
            float seed = Mathf.Floor(Time.unscaledTime * REDRAW_HZ) % 97f;
            pass.Set(c, power, env, seed);
            data.scriptableRenderer.EnqueuePass(pass);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (mat != null) Object.Destroy(mat);
        }

        private sealed class LinesPass : ScriptableRenderPass
        {
            private static readonly int CenterId = Shader.PropertyToID("_SLCenter");
            private static readonly int ShapeId = Shader.PropertyToID("_SLShape");
            private static readonly int WidthId = Shader.PropertyToID("_SLWidth");
            private static readonly int InkId = Shader.PropertyToID("_SLInk");

            private readonly Material mat;
            private Vector2 center;
            private float strength, env, seed;

            private sealed class PassData
            {
                public TextureHandle Src;
                public Material Mat;
            }

            public LinesPass(Material m)
            {
                mat = m;
                // MangaLook（AfterRenderingPostProcessing）のすぐあと
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 1;
                requiresIntermediateTexture = true;
                profilingSampler = new ProfilingSampler("ChalkDuel.SpeedLines");
            }

            /// <summary>s = 出したときの強さ（線の多さ・太さ・どこまで内へ入るか）、e = 山の今の高さ（0〜1。消えるときの引き方と濃さ）</summary>
            public void Set(Vector2 c, float s, float e, float sd)
            {
                center = c;
                strength = s;
                env = e;
                seed = sd;
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                UniversalResourceData res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                TextureHandle src = res.activeColorTexture;
                if (!src.IsValid()) return;

                TextureDesc desc = rg.GetTextureDesc(src);
                desc.name = "_ChalkDuelSpeedLines";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                TextureHandle dst = rg.CreateTexture(desc);

                float w = Mathf.Max(1f, desc.width), h = Mathf.Max(1f, desc.height);
                float e = env * env * (3f - 2f * env); // なめらかに
                float inner = Mathf.Lerp(INNER_GONE, Mathf.Lerp(INNER_WEAK, INNER_STRONG, strength), e);
                float density = Mathf.Lerp(DENSITY_MIN, DENSITY_MAX, strength);
                mat.SetVector(CenterId, new Vector4(center.x, center.y, w / h, seed));
                mat.SetVector(ShapeId, new Vector4(strength, inner, LINES, density));
                mat.SetVector(WidthId, new Vector4(WIDTH_MIN, WIDTH_MAX * Mathf.Lerp(0.6f, 1f, strength), START_JITTER, h));
                Color ink = Prim.Hex(INK).linear;
                mat.SetVector(InkId, new Vector4(ink.r, ink.g, ink.b, INK_ALPHA * Mathf.Clamp01(env * 2.5f))); // 消えぎわはうすく。SetColor は色を勝手にリニアへ直すので、SetVector で渡す

                using (IRasterRenderGraphBuilder b = rg.AddRasterRenderPass<PassData>("ChalkDuel.SpeedLines", out PassData pd, profilingSampler))
                {
                    pd.Src = src;
                    pd.Mat = mat;
                    b.UseTexture(src, AccessFlags.Read);
                    b.SetRenderAttachment(dst, 0, AccessFlags.Write);
                    b.SetRenderFunc((PassData d, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, d.Src, new Vector4(1f, 1f, 0f, 0f), d.Mat, 0));
                }
                res.cameraColor = dst;
            }
        }
    }
}
