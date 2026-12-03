using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 気の技（チョーク砲・シールド・いなずま）の見た目の数値。見た目だけでルール（ダメージ・当たり・時間）には関係しない。
    /// 光は HDR（1 より大きいと光のにじみに乗る。見た目「マンガ」でも元の色のまま残る）。
    /// </summary>
    public static class KiConfig
    {
        // ---- チョーク砲（ビーム）----
        /// <summary>熱い芯の大きさ（弾の半径に対する倍率：横, 前後）</summary>
        public const float BEAM_CORE_W = 0.75f, BEAM_CORE_L = 2.4f;
        /// <summary>まわりの光の大きさ（弾の半径に対する倍率：横, 前後）</summary>
        public const float BEAM_GLOW_W = 2.1f, BEAM_GLOW_L = 4.2f;
        /// <summary>尾の長さ（m）と太さ（弾の半径に対する倍率）</summary>
        public const float BEAM_TAIL = 6f, BEAM_TAIL_W = 1.7f;
        /// <summary>明るさ（芯, 光, 尾）</summary>
        public const float BEAM_CORE_BOOST = 3.2f, BEAM_GLOW_BOOST = 1.6f, BEAM_TAIL_BOOST = 2.2f;
        /// <summary>光の表面のゆれ（m。熱のゆらぎ）</summary>
        public const float BEAM_WOBBLE = 0.12f;
        /// <summary>尾からこぼれる火の粉（1 秒あたり）</summary>
        public const float BEAM_EMBERS = 70f;
        /// <summary>白に寄せる割合（チームの色を熱く見せる）</summary>
        public const float BEAM_HOT = 0.2f;

        // ---- シールド ----
        /// <summary>玉の大きさ（横の半径, 縦の半径, m）</summary>
        public const float SHIELD_RX = 1.4f, SHIELD_RY = 1.55f;
        /// <summary>出たときに広がる秒、消えるときにほどける秒</summary>
        public const float SHIELD_POP = 0.18f, SHIELD_VANISH = 0.22f;
        /// <summary>のこりがこの秒より短いとちらつく（もうすぐ切れる合図）</summary>
        public const float SHIELD_WARN = 0.5f;
        /// <summary>膜の色（ふちはチームの色をこの割合でまぜる）</summary>
        public const uint SHIELD_COLOR = 0x8fdcff;
        public const float SHIELD_TEAM_RIM = 0.35f;
        public const float SHIELD_BOOST = 1.7f;

        // ---- いなずま ----
        /// <summary>いなずまの光の色（青白）。チームの色をこの割合でまぜる</summary>
        public const uint BOLT_COLOR = 0xa8c4ff;
        public const float BOLT_TEAM = 0.25f;
        /// <summary>雲の高さ（m）と、上の端のずれ（m）</summary>
        public const float BOLT_TOP = 16f, BOLT_TOP_SPREAD = 2.2f;
        /// <summary>折れ線を何回こまかくするか（2^n 本の線になる）と、ずらす強さ（線の長さに対する割合）</summary>
        public const int BOLT_DEPTH = 5;
        public const float BOLT_DISP = 0.26f;
        /// <summary>枝の数（最小, 最大）と長さ（m）</summary>
        public const int BOLT_BRANCH_MIN = 3, BOLT_BRANCH_MAX = 5;
        public const float BOLT_BRANCH_LEN0 = 2.2f, BOLT_BRANCH_LEN1 = 5f;
        /// <summary>帯の太さ（m。光の広がりこみ。芯はもっと細く見える）：幹, 枝</summary>
        public const float BOLT_W = 0.9f, BOLT_BRANCH_W = 0.45f;
        public const float BOLT_BOOST = 4f;
        /// <summary>落ちたあと、光るのこりがこの割合になったら形を変えてもう一度光る（2 度光る）</summary>
        public const float BOLT_RESTRIKE = 0.55f;
        /// <summary>床を照らす光の半径（m）と明るさ</summary>
        public const float BOLT_GROUND_R = 6.5f, BOLT_GROUND_BOOST = 1.4f;
        /// <summary>予告の輪の明るさ、輪のまわりのぱちぱち（1 秒あたり）</summary>
        public const float BOLT_WARN_BOOST = 1.5f, BOLT_WARN_SPARKS = 30f;
        /// <summary>床の焦げ（色・大きさ m）。チームの色のしぶき（1.8〜2 m）より大きくして、まわりに黒いすじがはみ出すように</summary>
        public const uint SCORCH_COLOR = 0x15110e;
        public const float SCORCH_SIZE = 2.4f;

        // ---- 火の粉 ----
        public const int SPARK_MAX = 260;
    }

    /// <summary>気の技の見た目で使う材質と形（玉・帯・床の四角）</summary>
    public static class KiFx
    {
        private static Shader energy, shield;
        private static Mesh sphere, ribbon, flat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            sphere = null;
            ribbon = null;
            flat = null;
        }

        private static Shader Load(ref Shader s, string name)
        {
            if (s == null) s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/" + name);
            return s;
        }

        /// <summary>
        /// 光る材質（KiEnergy）。mode：0 = 帯、1 = 殻、2 = 床の輪、3 = 床の光。
        /// 毎回新しく作る（明るさを毎コマ変えるため）。使い終わったら Object.Destroy する
        /// </summary>
        public static Material Energy(int mode, Color color, float boost)
        {
            Material m = new Material(Load(ref energy, "KiEnergy"));
            m.SetFloat("_Mode", mode);
            m.SetColor("_Color", color);
            m.SetFloat("_Boost", boost);
            m.renderQueue = (int)RenderQueue.Transparent + 15;
            return m;
        }

        /// <summary>シールドの材質（KiShield）</summary>
        public static Material Shield(Color fill, Color rim)
        {
            Material m = new Material(Load(ref shield, "KiShield"));
            m.SetColor("_Color", fill);
            m.SetColor("_Rim", rim);
            m.SetFloat("_Boost", KiConfig.SHIELD_BOOST);
            m.renderQueue = (int)RenderQueue.Transparent + 5;
            return m;
        }

        /// <summary>チームの色を、少し白に寄せた熱い色に</summary>
        public static Color Hot(Color c, float white)
        {
            return Color.Lerp(c, Color.white, white);
        }

        /// <summary>メッシュを置く（影なし）</summary>
        public static GameObject Place(Mesh mesh, Material mat, Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>半径 1 の玉（経度 20 × 緯度 14。頂点の色は白）</summary>
        public static Mesh Sphere()
        {
            if (sphere != null) return sphere;
            const int LON = 20, LAT = 14;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var idx = new List<int>();
            for (int y = 0; y <= LAT; y++)
            {
                float th = Mathf.PI * y / LAT;
                for (int x = 0; x <= LON; x++)
                {
                    float ph = 2f * Mathf.PI * x / LON;
                    Vector3 p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    v.Add(p);
                    n.Add(p);
                    c.Add(Color.white);
                }
            }
            for (int y = 0; y < LAT; y++)
                for (int x = 0; x < LON; x++)
                {
                    int a = y * (LON + 1) + x, b = a + LON + 1;
                    idx.Add(a); idx.Add(a + 1); idx.Add(b);
                    idx.Add(a + 1); idx.Add(b + 1); idx.Add(b);
                }
            sphere = new Mesh { name = "KiSphere" };
            sphere.SetVertices(v);
            sphere.SetNormals(n);
            sphere.SetColors(c);
            sphere.SetTriangles(idx, 0);
            sphere.RecalculateBounds();
            return sphere;
        }

        /// <summary>
        /// 尾の帯：z = 0（頭）から z = -1（尾）まで、はば 1 の四角を十字に 2 枚。
        /// uv.x = 頭 0 → 尾 1、uv.y = 横はば 0〜1
        /// </summary>
        public static Mesh Ribbon()
        {
            if (ribbon != null) return ribbon;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var idx = new List<int>();
            Vector3[] axes = { Vector3.right, Vector3.up };
            for (int k = 0; k < 2; k++)
            {
                int b = v.Count;
                Vector3 s = axes[k] * 0.5f;
                v.Add(-s); v.Add(s); v.Add(s + Vector3.back); v.Add(-s + Vector3.back);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                for (int i = 0; i < 4; i++) c.Add(Color.white);
                idx.Add(b); idx.Add(b + 1); idx.Add(b + 2);
                idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
            }
            ribbon = new Mesh { name = "KiRibbon" };
            ribbon.SetVertices(v);
            ribbon.SetUVs(0, uv);
            ribbon.SetColors(c);
            ribbon.SetTriangles(idx, 0);
            ribbon.RecalculateNormals();
            ribbon.bounds = new Bounds(new Vector3(0, 0, -0.5f), new Vector3(1, 1, 1));
            return ribbon;
        }

        /// <summary>床に平たい四角（-1〜1、uv 0〜1）</summary>
        public static Mesh Flat()
        {
            if (flat != null) return flat;
            flat = new Mesh { name = "KiFlat" };
            flat.SetVertices(new List<Vector3> { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) });
            flat.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            flat.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            flat.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            flat.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2 }, 0);
            flat.RecalculateBounds();
            return flat;
        }
    }

    /// <summary>
    /// 気の技の火の粉（砲の尾からこぼれる・いなずまの予告の輪のぱちぱち・落ちたあとの燃えかす）。
    /// 全部を毎コマ 1 枚のメッシュに作り直して描く（描く回数 1 回）。足し算で光る。動く向きに細長くのびる
    /// </summary>
    public sealed class KiSparks
    {
        private struct P
        {
            public Vector3 Pos, Vel;
            public float Life, Max, Size, Grav;
            public Color Col;
        }

        private readonly List<P> ps = new List<P>();
        private readonly Mesh mesh = new Mesh();
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Vector2> u = new List<Vector2>();
        private readonly List<Color> c = new List<Color>();
        private readonly List<int> idx = new List<int>();
        private readonly Vector4 uv;

        public KiSparks(Transform parent)
        {
            mesh.name = "KiSparks";
            mesh.MarkDynamic();
            Shader sh = Resources.Load<Shader>("Shaders/PaintFx");
            if (sh == null) Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/PaintFx");
            Material m = new Material(sh);
            m.SetTexture("_MainTex", PaintBrushes.Sprites);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_Boost", 2.2f);
            m.renderQueue = (int)RenderQueue.Transparent + 25;
            GameObject go = KiFx.Place(mesh, m, parent, "KiSparks");
            renderer = go.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            uv = PaintBrushes.SpriteUv(PaintBrushes.SP_SPARK);
        }

        public int Count { get { return ps.Count; } }

        /// <summary>1 つ出す。grav = 下へ引く強さ（m/秒²。負なら上へ）</summary>
        public void Emit(Vector3 pos, Vector3 vel, Color col, float size, float life, float grav)
        {
            if (ps.Count >= KiConfig.SPARK_MAX) return;
            ps.Add(new P { Pos = pos, Vel = vel, Life = life, Max = life, Size = size, Grav = grav, Col = FloorPaint.Work(col) });
        }

        /// <summary>動かしてメッシュを作り直す（本当の時間）</summary>
        public void Update(float dt)
        {
            int n = 0;
            for (int i = 0; i < ps.Count; i++)
            {
                P p = ps[i];
                p.Life -= dt;
                if (p.Life <= 0f) continue;
                p.Vel.y -= p.Grav * dt;
                p.Vel *= 1f / (1f + 2f * dt);
                p.Pos += p.Vel * dt;
                if (p.Pos.y < 0.03f)
                {
                    p.Pos.y = 0.03f;
                    p.Vel.y = Mathf.Abs(p.Vel.y) * 0.35f;
                    p.Vel.x *= 0.6f;
                    p.Vel.z *= 0.6f;
                }
                ps[n++] = p;
            }
            ps.RemoveRange(n, ps.Count - n);

            v.Clear();
            u.Clear();
            c.Clear();
            idx.Clear();
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 fwd = cam.transform.forward, right = cam.transform.right;
                for (int i = 0; i < ps.Count; i++)
                {
                    P p = ps[i];
                    float k = p.Life / p.Max;
                    float s = p.Size * (0.4f + 0.6f * k);
                    Vector3 vel = p.Vel - Vector3.Dot(p.Vel, fwd) * fwd;
                    float len = vel.magnitude;
                    Vector3 axis = len > 1e-4f ? vel / len : right;
                    Vector3 ax = axis * (s + len * 0.035f);
                    Vector3 ay = Vector3.Cross(fwd, axis) * s * 0.6f;
                    Color col = p.Col;
                    col.a = k;
                    int b = v.Count;
                    v.Add(p.Pos - ax - ay); v.Add(p.Pos + ax - ay); v.Add(p.Pos + ax + ay); v.Add(p.Pos - ax + ay);
                    u.Add(new Vector2(uv.x, uv.y)); u.Add(new Vector2(uv.z, uv.y)); u.Add(new Vector2(uv.z, uv.w)); u.Add(new Vector2(uv.x, uv.w));
                    c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                    idx.Add(b); idx.Add(b + 1); idx.Add(b + 2);
                    idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
                }
            }
            renderer.enabled = v.Count > 0;
            if (v.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0, u);
            mesh.SetColors(c);
            mesh.SetTriangles(idx, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
        }

        public void Clear()
        {
            ps.Clear();
            renderer.enabled = false;
        }
    }

    /// <summary>
    /// チョーク砲の見た目：白く熱い芯＋チームの色の光（表面がゆらぐ）＋のびる尾＋こぼれる火の粉。
    /// 当たり（弾の位置と半径）は Core のまま。ここは形を写すだけ
    /// </summary>
    public sealed class KiBeam
    {
        public readonly GameObject Go;
        private readonly Transform core, glow, tail;
        private readonly Material coreMat, glowMat, tailMat;
        private readonly float r;
        private Vector3 start;
        private float emitAcc;
        private Color color;

        public KiBeam(Transform parent, Vector3 pos, float radius, Color team)
        {
            r = radius;
            start = pos;
            Go = new GameObject("KiBeam");
            Go.transform.SetParent(parent, false);
            Go.transform.localPosition = pos;
            color = KiFx.Hot(team, KiConfig.BEAM_HOT);
            coreMat = KiFx.Energy(1, color, KiConfig.BEAM_CORE_BOOST);
            coreMat.SetFloat("_Core", 1.6f);
            coreMat.SetFloat("_Pow", 0.6f);
            glowMat = KiFx.Energy(1, color, KiConfig.BEAM_GLOW_BOOST);
            glowMat.SetFloat("_Core", 0.2f);
            glowMat.SetFloat("_Pow", 2.2f);
            glowMat.SetFloat("_Wobble", KiConfig.BEAM_WOBBLE);
            tailMat = KiFx.Energy(0, color, KiConfig.BEAM_TAIL_BOOST);
            tailMat.SetFloat("_Fade", 1.4f);
            tailMat.SetFloat("_Core", 1.2f);
            core = KiFx.Place(KiFx.Sphere(), coreMat, Go.transform, "Core").transform;
            core.localScale = new Vector3(r * KiConfig.BEAM_CORE_W, r * KiConfig.BEAM_CORE_W, r * KiConfig.BEAM_CORE_L);
            glow = KiFx.Place(KiFx.Sphere(), glowMat, Go.transform, "Glow").transform;
            tail = KiFx.Place(KiFx.Ribbon(), tailMat, Go.transform, "Tail").transform;
            tail.localScale = new Vector3(r * KiConfig.BEAM_TAIL_W, r * KiConfig.BEAM_TAIL_W, 0.01f);
        }

        /// <summary>はね返されて持ち主が変わった：色を変えて、尾をそこから出し直す</summary>
        public void SetTeam(Color team, Vector3 pos)
        {
            color = KiFx.Hot(team, KiConfig.BEAM_HOT);
            coreMat.SetColor("_Color", color);
            glowMat.SetColor("_Color", color);
            tailMat.SetColor("_Color", color);
            start = pos;
        }

        /// <summary>位置・向きを写す。dt = 本当の時間（止めているときは 0）</summary>
        public void Sync(Vector3 pos, Vector3 vel, float dt, float timeS, KiSparks sparks, System.Random rnd)
        {
            Transform t = Go.transform;
            t.localPosition = pos;
            float sp = vel.magnitude;
            Vector3 dir = sp > 1e-4f ? vel / sp : t.localRotation * Vector3.forward;
            if (sp > 1e-4f) t.localRotation = Quaternion.LookRotation(dir);
            float breathe = 1f + 0.07f * Mathf.Sin(timeS * 38f) + 0.04f * Mathf.Sin(timeS * 91f);
            glow.localScale = new Vector3(r * KiConfig.BEAM_GLOW_W * breathe, r * KiConfig.BEAM_GLOW_W * breathe, r * KiConfig.BEAM_GLOW_L);
            float len = Mathf.Min(KiConfig.BEAM_TAIL, Vector3.Distance(pos, start));
            tail.localScale = new Vector3(tail.localScale.x, tail.localScale.y, Mathf.Max(0.01f, len));
            if (dt <= 0f || sparks == null) return;
            emitAcc += KiConfig.BEAM_EMBERS * dt;
            while (emitAcc >= 1f)
            {
                emitAcc -= 1f;
                float back = (float)rnd.NextDouble() * Mathf.Min(len, 2.5f);
                Vector3 jitter = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f);
                Vector3 p = pos - dir * back + jitter * r * 1.2f;
                Vector3 v = -dir * (2f + 4f * (float)rnd.NextDouble()) + jitter * 3f;
                Color c = (rnd.NextDouble() < 0.35) ? Color.white : color;
                sparks.Emit(p, v, c, 0.05f + 0.06f * (float)rnd.NextDouble(), 0.2f + 0.25f * (float)rnd.NextDouble(), 3f);
            }
        }

        public void Destroy()
        {
            Object.Destroy(Go);
            Object.Destroy(coreMat);
            Object.Destroy(glowMat);
            Object.Destroy(tailMat);
        }
    }

    /// <summary>
    /// いなずまの見た目：予告の輪（のこり時間でちぢむ内の輪）→ 枝分かれする稲妻（2 度光る）＋床を照らす光＋燃えかす。
    /// 落ちる場所・時間・当たりは Core のまま。ここは形を写すだけ
    /// </summary>
    public sealed class KiBolt
    {
        private readonly Transform root;
        private readonly float x, z;
        private readonly Color halo, team;
        private readonly Transform warn;
        private readonly Material warnMat;
        private Transform strike, ground;
        private Material strikeMat, groundMat;
        private Mesh strikeMesh;
        private bool restruck;
        private float sparkAcc;

        public KiBolt(Transform parent, float x, float z, Color team)
        {
            root = parent;
            this.x = x;
            this.z = z;
            this.team = team;
            halo = Color.Lerp(HexColor(KiConfig.BOLT_COLOR), team, KiConfig.BOLT_TEAM);
            warnMat = KiFx.Energy(2, Color.Lerp(halo, team, 0.5f), KiConfig.BOLT_WARN_BOOST);
            warn = KiFx.Place(KiFx.Flat(), warnMat, parent, "BoltWarn").transform;
            warn.localPosition = new Vector3(x, 0.04f, z);
            float rr = ChalkDuel.Core.Rules.BOLT_HIT_R;
            warn.localScale = new Vector3(rr, 1f, rr);
        }

        private static Color HexColor(uint hex)
        {
            return new Color(((hex >> 16) & 0xff) / 255f, ((hex >> 8) & 0xff) / 255f, (hex & 0xff) / 255f, 1f);
        }

        private float Rand(System.Random rnd, float a, float b)
        {
            return a + (float)rnd.NextDouble() * (b - a);
        }

        /// <summary>落ちる前。left = のこり（1 → 0）</summary>
        public void SyncWarn(float left, float timeS, float dt, KiSparks sparks, System.Random rnd)
        {
            left = Mathf.Clamp01(left);
            warnMat.SetFloat("_Fill", left);
            // 落ちる直前ほど速く明るく脈打つ
            float rate = Mathf.Lerp(28f, 9f, left);
            warnMat.SetFloat("_Boost", KiConfig.BOLT_WARN_BOOST * (0.8f + 0.35f * Mathf.Sin(timeS * rate) + 0.6f * (1f - left)));
            if (dt <= 0f || sparks == null) return;
            sparkAcc += KiConfig.BOLT_WARN_SPARKS * (1.5f - left) * dt;
            float rr = ChalkDuel.Core.Rules.BOLT_HIT_R * 0.93f;
            while (sparkAcc >= 1f)
            {
                sparkAcc -= 1f;
                float a = Rand(rnd, 0f, Mathf.PI * 2f);
                Vector3 p = new Vector3(x + Mathf.Cos(a) * rr, 0.05f, z + Mathf.Sin(a) * rr);
                Vector3 v = new Vector3(Rand(rnd, -1f, 1f), Rand(rnd, 1.5f, 4f), Rand(rnd, -1f, 1f));
                sparks.Emit(p, v, rnd.NextDouble() < 0.5 ? Color.white : halo, Rand(rnd, 0.04f, 0.08f), Rand(rnd, 0.15f, 0.3f), 9f);
            }
        }

        /// <summary>落ちたあと。flash = 光ののこり（1 → 0）</summary>
        public void SyncStrike(float flash, KiSparks sparks, System.Random rnd)
        {
            flash = Mathf.Clamp01(flash);
            if (strike == null)
            {
                warn.gameObject.SetActive(false);
                strikeMesh = new Mesh { name = "KiBoltMesh" };
                strikeMesh.MarkDynamic();
                Build(rnd);
                strikeMat = KiFx.Energy(0, halo, KiConfig.BOLT_BOOST);
                strikeMat.SetFloat("_Core", 1.4f);
                strike = KiFx.Place(strikeMesh, strikeMat, root, "BoltStrike").transform;
                groundMat = KiFx.Energy(3, halo, KiConfig.BOLT_GROUND_BOOST);
                ground = KiFx.Place(KiFx.Flat(), groundMat, root, "BoltGlow").transform;
                ground.localPosition = new Vector3(x, 0.05f, z);
                ground.localScale = new Vector3(KiConfig.BOLT_GROUND_R, 1f, KiConfig.BOLT_GROUND_R);
                Embers(sparks, rnd);
            }
            if (!restruck && flash < KiConfig.BOLT_RESTRIKE)
            {
                // 2 度目：形を変えてもう一度光る（本物のいなずまのように、同じ道をちらつく）
                restruck = true;
                Build(rnd);
            }
            // 光り方：落ちてすぐ明るい → 一瞬暗く → もう一度光って消える
            float k;
            if (!restruck) k = flash > 0.8f ? 1f : Mathf.Lerp(0.25f, 1f, (flash - KiConfig.BOLT_RESTRIKE) / (0.8f - KiConfig.BOLT_RESTRIKE));
            else k = Mathf.Pow(flash / KiConfig.BOLT_RESTRIKE, 0.6f);
            strikeMat.SetFloat("_Boost", KiConfig.BOLT_BOOST * k);
            groundMat.SetFloat("_Boost", KiConfig.BOLT_GROUND_BOOST * k);
        }

        private void Embers(KiSparks sparks, System.Random rnd)
        {
            if (sparks == null) return;
            for (int i = 0; i < 26; i++)
            {
                float a = Rand(rnd, 0f, Mathf.PI * 2f), s = Rand(rnd, 2f, 7f);
                Vector3 v = new Vector3(Mathf.Cos(a) * s, Rand(rnd, 2f, 7f), Mathf.Sin(a) * s);
                Color c = rnd.NextDouble() < 0.4 ? Color.white : (rnd.NextDouble() < 0.5 ? halo : KiFx.Hot(team, 0.3f));
                sparks.Emit(new Vector3(x, 0.15f, z), v, c, Rand(rnd, 0.05f, 0.1f), Rand(rnd, 0.4f, 0.9f), 14f);
            }
        }

        // ---- 稲妻の形 ----

        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<Vector3> tmp = new List<Vector3>();
        private readonly List<Vector3> mv = new List<Vector3>();
        private readonly List<Vector2> mu = new List<Vector2>();
        private readonly List<Color> mc = new List<Color>();
        private readonly List<int> mi = new List<int>();

        /// <summary>a から b への折れ線（線をまん中でずらして、こまかくするのを depth 回）</summary>
        private void Bolt(Vector3 a, Vector3 b, int depth, float disp, System.Random rnd, List<Vector3> outPts)
        {
            outPts.Clear();
            outPts.Add(a);
            outPts.Add(b);
            for (int d = 0; d < depth; d++)
            {
                tmp.Clear();
                for (int i = 0; i < outPts.Count - 1; i++)
                {
                    Vector3 p0 = outPts[i], p1 = outPts[i + 1];
                    float len = Vector3.Distance(p0, p1);
                    Vector3 off = new Vector3(Rand(rnd, -1f, 1f), Rand(rnd, -0.3f, 0.3f), Rand(rnd, -1f, 1f)) * len * disp;
                    tmp.Add(p0);
                    tmp.Add((p0 + p1) * 0.5f + off);
                }
                tmp.Add(outPts[outPts.Count - 1]);
                outPts.Clear();
                outPts.AddRange(tmp);
            }
        }

        /// <summary>折れ線を、十字の帯（2 枚）にしてメッシュに足す。fade = 先へ向かって細く・暗く</summary>
        private void AddStrip(List<Vector3> pts, float width, float alpha0, float alpha1)
        {
            int n = pts.Count;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 1e-4f) continue;
                d /= len;
                // つなぎ目のすき間が出ないよう、少し長めに
                a -= d * width * 0.15f;
                b += d * width * 0.15f;
                Vector3 p1 = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 p2 = Vector3.Cross(d, p1);
                float t0 = (float)i / (n - 1), t1 = (float)(i + 1) / (n - 1);
                float w0 = width * Mathf.Lerp(1f, 0.55f, t0) * 0.5f, w1 = width * Mathf.Lerp(1f, 0.55f, t1) * 0.5f;
                Color c0 = new Color(1, 1, 1, Mathf.Lerp(alpha0, alpha1, t0)), c1 = new Color(1, 1, 1, Mathf.Lerp(alpha0, alpha1, t1));
                Quad(a - p1 * w0, a + p1 * w0, b + p1 * w1, b - p1 * w1, c0, c1);
                Quad(a - p2 * w0, a + p2 * w0, b + p2 * w1, b - p2 * w1, c0, c1);
            }
        }

        private void Quad(Vector3 a0, Vector3 a1, Vector3 b1, Vector3 b0, Color ca, Color cb)
        {
            int b = mv.Count;
            mv.Add(a0); mv.Add(a1); mv.Add(b1); mv.Add(b0);
            mu.Add(new Vector2(0.5f, 0)); mu.Add(new Vector2(0.5f, 1)); mu.Add(new Vector2(0.5f, 1)); mu.Add(new Vector2(0.5f, 0));
            mc.Add(ca); mc.Add(ca); mc.Add(cb); mc.Add(cb);
            mi.Add(b); mi.Add(b + 1); mi.Add(b + 2);
            mi.Add(b); mi.Add(b + 2); mi.Add(b + 3);
        }

        private readonly List<Vector3> branch = new List<Vector3>();

        private void Build(System.Random rnd)
        {
            mv.Clear();
            mu.Clear();
            mc.Clear();
            mi.Clear();
            Vector3 top = new Vector3(x + Rand(rnd, -1f, 1f) * KiConfig.BOLT_TOP_SPREAD, KiConfig.BOLT_TOP, z + Rand(rnd, -1f, 1f) * KiConfig.BOLT_TOP_SPREAD);
            Vector3 bottom = new Vector3(x, 0f, z);
            Bolt(top, bottom, KiConfig.BOLT_DEPTH, KiConfig.BOLT_DISP, rnd, path);
            // 幹は上から下まで同じ太さ（AddStrip の細りを打ち消すため、半分ずつ）
            int half = path.Count / 2;
            var upper = path.GetRange(0, half + 1);
            var lower = path.GetRange(half, path.Count - half);
            AddStrip(upper, KiConfig.BOLT_W * 0.8f, 0.7f, 1f);
            AddStrip(lower, KiConfig.BOLT_W * 1.25f, 1f, 1f);
            int nb = rnd.Next(KiConfig.BOLT_BRANCH_MIN, KiConfig.BOLT_BRANCH_MAX + 1);
            for (int k = 0; k < nb; k++)
            {
                int i = rnd.Next(2, Mathf.Max(3, path.Count - 6));
                Vector3 s = path[i];
                Vector3 down = (path[Mathf.Min(i + 1, path.Count - 1)] - s).normalized;
                Vector3 side = new Vector3(Rand(rnd, -1f, 1f), 0f, Rand(rnd, -1f, 1f)).normalized;
                Vector3 dir = (down * 0.8f + side * 0.9f + Vector3.down * 0.4f).normalized;
                float len = Rand(rnd, KiConfig.BOLT_BRANCH_LEN0, KiConfig.BOLT_BRANCH_LEN1);
                Vector3 e = s + dir * len;
                if (e.y < 0.2f) e.y = 0.2f;
                Bolt(s, e, 3, 0.3f, rnd, branch);
                AddStrip(branch, KiConfig.BOLT_BRANCH_W, 0.85f, 0f);
            }
            strikeMesh.Clear();
            strikeMesh.SetVertices(mv);
            strikeMesh.SetUVs(0, mu);
            strikeMesh.SetColors(mc);
            strikeMesh.SetTriangles(mi, 0, false);
            strikeMesh.RecalculateBounds();
        }

        public void Destroy()
        {
            Object.Destroy(warn.gameObject);
            Object.Destroy(warnMat);
            if (strike != null)
            {
                Object.Destroy(strike.gameObject);
                Object.Destroy(ground.gameObject);
                Object.Destroy(strikeMat);
                Object.Destroy(groundMat);
                Object.Destroy(strikeMesh);
            }
        }
    }
}
