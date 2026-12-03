using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// キャラのまわりの効果の絵（光を当てない半透明）：足元の影・ための輪（チョークで描いた円）・振りの残り・シールドの粉
    /// </summary>
    public static class FxTex
    {
        private static Texture2D blob, circle, trail, shield;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            blob = null; circle = null; trail = null; shield = null;
        }

        private static Texture2D New(int w, int h, Color32[] px, TextureWrapMode wrap)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
            t.wrapMode = wrap;
            t.filterMode = FilterMode.Trilinear;
            t.SetPixelData(px, 0);
            t.Apply(true, true);
            return t;
        }

        /// <summary>まるいぼかし（足元の影。まん中が濃い）</summary>
        public static Texture2D Blob()
        {
            if (blob != null) return blob;
            const int S = 64;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            blob = New(S, S, px, TextureWrapMode.Clamp);
            return blob;
        }

        /// <summary>チョークで描いた円（2重の輪と目盛り。かすれ）</summary>
        public static Texture2D ChalkCircle()
        {
            if (circle != null) return circle;
            const int S = 256;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float th = Mathf.Atan2(dy, dx);
                    float u = (th / (2f * Mathf.PI) + 0.5f);
                    float scratch = FNoise.Fbm(u * 180f, r * 60f, 180, 2, 3);
                    float wob = 0.012f * Mathf.Sin(th * 3f + 1f) + 0.008f * Mathf.Sin(th * 7f);
                    float ring1 = Mathf.Exp(-Mathf.Pow((r - 0.9f - wob) / 0.035f, 2f));
                    float ring2 = Mathf.Exp(-Mathf.Pow((r - 0.76f + wob) / 0.014f, 2f)) * 0.8f;
                    float tick = 0f;
                    float tu = Mathf.Repeat(u * 24f, 1f);
                    if (r > 0.78f && r < 0.88f && Mathf.Abs(tu - 0.5f) < 0.06f) tick = 0.7f;
                    float glow = Mathf.Exp(-Mathf.Pow((r - 0.85f) / 0.16f, 2f)) * 0.25f;
                    float a = Mathf.Max(Mathf.Max(ring1, ring2), tick) * (0.45f + 0.75f * scratch) + glow;
                    a = Mathf.Clamp01(a);
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            circle = New(S, S, px, TextureWrapMode.Clamp);
            return circle;
        }

        /// <summary>振りの残り（u = 古さ 0 新しい → 1 古い、v = 根元 0 → 先 1）。チョークの粉の筋</summary>
        public static Texture2D Trail()
        {
            if (trail != null) return trail;
            const int W = 64, H = 64;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float streak = FNoise.Fbm(u * 3f, v * 40f, 0, 3, 61);
                    float a = Mathf.Pow(1f - u, 1.8f) * Mathf.Clamp01((v - 0.15f) / 0.5f) * (0.35f + 0.9f * streak);
                    a *= Mathf.Clamp01((1f - v) / 0.06f + 0.4f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            trail = New(W, H, px, TextureWrapMode.Clamp);
            return trail;
        }

        /// <summary>シールドの輪（チョークのかすれ。u = 輪にそって）</summary>
        public static Texture2D Shield()
        {
            if (shield != null) return shield;
            const int W = 256, H = 16;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float s = FNoise.Fbm(u * 64f, v * 4f, 64, 3, 71);
                    float a = Mathf.Clamp01(0.35f + 0.9f * s);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            shield = New(W, H, px, TextureWrapMode.Repeat);
            return shield;
        }
    }

    /// <summary>
    /// 振りの残り（刀・チョークの先が通ったあとの粉の帯）。アリーナの座標で、最近の点をなめらかにつなぐ
    /// </summary>
    public sealed class SwingTrail
    {
        private const int N = 12;          // おぼえる点
        private const int Sub = 3;         // 点のあいだを分ける数
        private const int M = (N - 1) * Sub + 1;
        private readonly Vector3[] b = new Vector3[N], t = new Vector3[N];
        private readonly float[] age = new float[N];
        private int count;
        private readonly Vector3[] verts = new Vector3[M * 2];
        private readonly Vector2[] uvs = new Vector2[M * 2];
        private readonly Mesh mesh;
        private readonly GameObject go;
        private readonly Material mat;
        public float Life = 0.13f;

        public SwingTrail(Transform space, Color color, string name)
        {
            mesh = new Mesh();
            mesh.name = name;
            mesh.MarkDynamic();
            var tri = new int[(M - 1) * 6];
            for (int i = 0; i < M - 1; i++)
            {
                int a = i * 2;
                tri[i * 6 + 0] = a; tri[i * 6 + 1] = a + 1; tri[i * 6 + 2] = a + 2;
                tri[i * 6 + 3] = a + 1; tri[i * 6 + 4] = a + 3; tri[i * 6 + 5] = a + 2;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tri;
            go = new GameObject(name);
            go.transform.SetParent(space, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            mat = Prim.NewUnlit(new Color(color.r, color.g, color.b, 0.7f), FxTex.Trail(), true, true, false);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
        }

        public void SetColor(Color c, float alpha)
        {
            mat.color = new Color(c.r, c.g, c.b, alpha);
        }

        public void Clear()
        {
            count = 0;
            if (go.activeSelf) go.SetActive(false);
        }

        public void Push(Vector3 basePt, Vector3 tipPt)
        {
            for (int i = N - 1; i > 0; i--)
            {
                b[i] = b[i - 1];
                t[i] = t[i - 1];
                age[i] = age[i - 1];
            }
            b[0] = basePt;
            t[0] = tipPt;
            age[0] = 0f;
            if (count < N) count++;
        }

        /// <summary>古さを進めて形を作る。visible = false なら隠すだけ</summary>
        public void Update(float dt, bool visible)
        {
            for (int i = 0; i < count; i++) age[i] += dt;
            while (count > 0 && age[count - 1] > Life) count--;
            bool show = visible && count >= 2;
            if (go.activeSelf != show) go.SetActive(show);
            if (!show) return;
            int last = count - 1;
            for (int j = 0; j < M; j++)
            {
                float f = j / (float)Sub;
                int i = Mathf.Min(last, Mathf.FloorToInt(f));
                float s = f - i;
                if (i >= last) { i = Mathf.Max(0, last - 1); s = 1f; }
                Vector3 pb = CR(b, i, s, last), pt = CR(t, i, s, last);
                float ag = Mathf.Lerp(age[i], age[Mathf.Min(last, i + 1)], s) / Life;
                if (j > last * Sub) { pb = b[last]; pt = t[last]; ag = 1f; }
                verts[j * 2] = pb;
                verts[j * 2 + 1] = pt;
                uvs[j * 2] = new Vector2(Mathf.Clamp01(ag), 0f);
                uvs[j * 2 + 1] = new Vector2(Mathf.Clamp01(ag), 1f);
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.RecalculateBounds();
        }

        // Catmull-Rom（点 i と i+1 のあいだ）
        private static Vector3 CR(Vector3[] p, int i, float s, int last)
        {
            Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[Mathf.Min(last, i + 1)], p3 = p[Mathf.Min(last, i + 2)];
            float s2 = s * s, s3 = s2 * s;
            return 0.5f * (2f * p1 + (-p0 + p2) * s + (2f * p0 - 5f * p1 + 4f * p2 - p3) * s2 + (-p0 + 3f * p1 - 3f * p2 + p3) * s3);
        }
    }

    /// <summary>
    /// ダッシュの残像（体の形を半透明のプレイヤーの色で、少しのあいだ残す）。Graphics.DrawMesh で描く（物を増やさない）
    /// </summary>
    public sealed class Afterimages
    {
        private const int K = 5;
        private const int MaxParts = 8;
        private readonly Matrix4x4[] at = new Matrix4x4[K];
        private readonly float[] life = new float[K];
        private readonly Material[] mats = new Material[K];
        private Mesh[] meshes;
        private Matrix4x4[] rel;
        private int next;
        private Color color;
        public float Life = 0.22f;

        public Afterimages(Color c)
        {
            color = c;
            for (int i = 0; i < K; i++) mats[i] = Prim.NewUnlit(new Color(c.r, c.g, c.b, 0.3f));
        }

        /// <summary>残す形（体の部品のメッシュと、体の親から見た位置）</summary>
        public void SetShape(Mesh[] m, Matrix4x4[] r)
        {
            meshes = m;
            rel = r;
        }

        public void Spawn(Matrix4x4 figWorld)
        {
            at[next] = figWorld;
            life[next] = Life;
            next = (next + 1) % K;
        }

        public void Clear()
        {
            for (int i = 0; i < K; i++) life[i] = 0f;
        }

        public void Update(float dt, bool visible)
        {
            if (meshes == null) return;
            for (int i = 0; i < K; i++)
            {
                if (life[i] <= 0f) continue;
                life[i] -= dt;
                if (life[i] <= 0f || !visible) continue;
                float a = 0.38f * (life[i] / Life);
                mats[i].color = new Color(color.r, color.g, color.b, a);
                for (int j = 0; j < meshes.Length && j < MaxParts; j++)
                {
                    Graphics.DrawMesh(meshes[j], at[i] * rel[j], mats[i], 0, null, 0, null, false, false);
                }
            }
        }
    }
}
