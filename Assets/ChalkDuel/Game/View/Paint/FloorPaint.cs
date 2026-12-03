using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 床に残る塗料（当たったところに、当てた側の色のしぶきが残る。試合のはじめに消す）。
    ///
    /// しくみ：
    /// - 床（一辺 2×HALF の四角、y = 0）全体をおおう1枚の RenderTexture（塗料の絵）を持つ。
    ///   RGB = 色（不透明さをかけたもの）、A = 塗料の厚さ（0〜1）。色の空間は描くときの空間（Linear なら Linear）
    /// - 当たったとき（イベントのときだけ）に、しぶきの形（PaintBrushes）を四角に貼って、この絵に「押す」。
    ///   押す四角は1コマぶんためて、Flush で1回の描画（1枚のメッシュ・1回の DrawMesh）にまとめる
    /// - 見せるのは床の少し上（y = Y）の平たい四角。PaintFloor シェーダーが絵を読み、
    ///   厚さの変化からでこぼこ（法線）を作って、太陽の光・影・まわりの光でつやのある塗料に見せる
    /// 重さ：毎コマの仕事は床の四角を1回描くだけ（絵を読むのは1ピクセルあたり5回）。絵を書きかえるのは当たったコマだけ。
    /// </summary>
    public sealed class FloorPaint
    {
        /// <summary>塗れる範囲の半分（m）。黒板の床（FLOOR_SIZE = 36）と同じ</summary>
        public const float HALF = ViewConfig.FLOOR_SIZE / 2f;
        /// <summary>見せる四角の高さ（床の上の面 y = 0 より少し上）</summary>
        public const float Y = 0.012f;
        /// <summary>絵の大きさ（ピクセル）。スマホは 1024（1ピクセル 3.5 cm）、ほかは 2048（1.8 cm）</summary>
        public static int Res { get { return Application.isMobilePlatform ? 1024 : 2048; } }
        /// <summary>1コマにためる四角の上限（これより多いと古いものから捨てずに、そのコマはそこまで）</summary>
        private const int MaxQuads = 1024;

        private struct Quad
        {
            public Vector2 C, Ax, Ay; // まん中と、半分の長さの向き（uv）
            public Vector4 Uv;
            public Color Col;
        }

        private readonly RenderTexture rt;
        private readonly Material stampMat, floorMat;
        private readonly GameObject display;
        private readonly Mesh stampMesh;
        private readonly CommandBuffer cmd = new CommandBuffer();
        private readonly List<Quad> pending = new List<Quad>();
        private readonly List<Vector3> sv = new List<Vector3>();
        private readonly List<Vector2> su = new List<Vector2>();
        private readonly List<Color> sc = new List<Color>();
        private readonly List<int> si = new List<int>();
        private readonly System.Random rnd = new System.Random();
        private bool needClear = true;

        /// <summary>今までに押した四角の数（確かめ用）</summary>
        public int StampCount { get; private set; }
        public RenderTexture Texture { get { return rt; } }

        public FloorPaint(Transform parent)
        {
            int res = Res;
            rt = new RenderTexture(res, res, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            rt.name = "FloorPaint";
            rt.useMipMap = true;
            rt.autoGenerateMips = false;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.filterMode = FilterMode.Trilinear;
            rt.anisoLevel = 4;
            rt.Create();

            stampMat = new Material(LoadShader("PaintStamp"));
            stampMat.SetTexture("_BrushTex", PaintBrushes.Brushes);
            floorMat = new Material(LoadShader("PaintFloor"));
            floorMat.SetTexture("_PaintTex", rt);
            floorMat.SetFloat("_WorldSize", HALF * 2f);

            stampMesh = new Mesh();
            stampMesh.name = "PaintStamps";
            stampMesh.MarkDynamic();

            Mesh quad = new Mesh();
            quad.name = "PaintFloorQuad";
            quad.vertices = new[] { new Vector3(-HALF, 0f, -HALF), new Vector3(HALF, 0f, -HALF), new Vector3(HALF, 0f, HALF), new Vector3(-HALF, 0f, HALF) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateBounds();
            display = new GameObject("FloorPaint");
            display.transform.SetParent(parent, false);
            display.transform.localPosition = new Vector3(0f, Y, 0f);
            display.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer mr = display.AddComponent<MeshRenderer>();
            mr.sharedMaterial = floorMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static Shader LoadShader(string name)
        {
            Shader s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/" + name);
            return s;
        }

        /// <summary>色を描くときの空間にする（Linear のプロジェクトなら Linear に）</summary>
        public static Color Work(Color c)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        }

        private float Rand(float a, float b)
        {
            return a + (float)rnd.NextDouble() * (b - a);
        }

        // ================= 押す形 =================

        /// <summary>
        /// ブラシ1つを押す。pos は床の上の点（y は見ない）、dir は形の「右（前）」の向き（xz）、
        /// length・width は大きさ（m）、opacity は濃さ（0〜1）
        /// </summary>
        public void Stamp(int cell, Vector3 pos, Vector2 dir, float length, float width, Color color, float opacity)
        {
            if (pending.Count >= MaxQuads) return;
            if (Mathf.Abs(pos.x) > HALF + length || Mathf.Abs(pos.z) > HALF + length) return;
            float inv = 1f / (2f * HALF);
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.right;
            dir.Normalize();
            Quad q = new Quad();
            q.C = new Vector2((pos.x + HALF) * inv, (pos.z + HALF) * inv);
            q.Ax = dir * (length * 0.5f * inv);
            q.Ay = new Vector2(-dir.y, dir.x) * (width * 0.5f * inv);
            q.Uv = PaintBrushes.BrushUv(cell);
            Color w = Work(color);
            w.a = Mathf.Clamp01(opacity);
            q.Col = w;
            pending.Add(q);
        }

        /// <summary>
        /// 当たったときのしぶき（向きあり）。dir の向きへ飛び散る。size は本体の大きさ（m）。
        /// 本体1つ＋前へ伸びるすじ数本＋まわりのしずく
        /// </summary>
        public void Splat(Vector3 pos, Vector3 dir, Color color, float size)
        {
            Vector2 d = new Vector2(dir.x, dir.z);
            if (d.sqrMagnitude < 1e-4f)
            {
                float a = Rand(0f, Mathf.PI * 2f);
                d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            d.Normalize();
            Vector3 c = pos + new Vector3(d.x, 0f, d.y) * size * 0.12f;
            Stamp(PaintBrushes.BLOB0 + rnd.Next(PaintBrushes.BLOB_N), c, Rotate(d, Rand(-0.35f, 0.35f)), size * Rand(1.25f, 1.5f), size * Rand(1.05f, 1.3f), color, 0.95f);
            int streaks = 2 + rnd.Next(3);
            for (int i = 0; i < streaks; i++)
            {
                Vector2 sd = Rotate(d, Rand(-0.6f, 0.6f));
                float len = size * Rand(0.6f, 1.15f);
                Vector3 sp = c + new Vector3(sd.x, 0f, sd.y) * (size * 0.3f + len * 0.45f);
                Stamp(PaintBrushes.STREAK0 + rnd.Next(PaintBrushes.STREAK_N), sp, sd, len, len * Rand(0.18f, 0.28f), color, 0.9f);
            }
            int drops = 3 + rnd.Next(5);
            for (int i = 0; i < drops; i++)
            {
                Vector2 dd = Rotate(d, Rand(-1.1f, 1.1f));
                float r = size * Rand(0.06f, 0.16f);
                Vector3 dp = c + new Vector3(dd.x, 0f, dd.y) * size * Rand(0.6f, 1.3f);
                Stamp(PaintBrushes.DROP0 + rnd.Next(PaintBrushes.DROP_N), dp, Rotate(d, Rand(-3f, 3f)), r * 2f, r * 2f, color, 0.9f);
            }
        }

        /// <summary>まわり全部へ飛び散るしぶき（KO・大ジャンプの着地・いなずま）。streaks = 放射状のすじの数</summary>
        public void Burst(Vector3 pos, Color color, float size, int streaks)
        {
            float a0 = Rand(0f, Mathf.PI * 2f);
            Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
            Stamp(PaintBrushes.BLOB0 + rnd.Next(PaintBrushes.BLOB_N), pos, d0, size * 1.15f, size * 1.15f, color, 0.95f);
            Stamp(PaintBrushes.BLOB0 + rnd.Next(PaintBrushes.BLOB_N), pos, -d0, size, size * 0.95f, color, 0.9f);
            for (int i = 0; i < streaks; i++)
            {
                float a = (i + Rand(-0.35f, 0.35f)) / streaks * Mathf.PI * 2f;
                Vector2 sd = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float len = size * Rand(0.55f, 1.05f);
                Vector3 sp = pos + new Vector3(sd.x, 0f, sd.y) * (size * 0.35f + len * 0.45f);
                Stamp(PaintBrushes.STREAK0 + rnd.Next(PaintBrushes.STREAK_N), sp, sd, len, len * Rand(0.16f, 0.26f), color, 0.9f);
            }
            int drops = streaks + rnd.Next(streaks + 1);
            for (int i = 0; i < drops; i++)
            {
                float a = Rand(0f, Mathf.PI * 2f);
                float r = size * Rand(0.04f, 0.12f);
                Vector3 dp = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * Rand(0.8f, 1.6f);
                Stamp(PaintBrushes.DROP0 + rnd.Next(PaintBrushes.DROP_N), dp, new Vector2(Mathf.Sin(a), Mathf.Cos(a)), r * 2f, r * 2f, color, 0.9f);
            }
        }

        /// <summary>飛んできたしずくが床に落ちた跡。vel は落ちたときの速さ（速いほど細長くのびる）</summary>
        public void Droplet(Vector3 pos, Vector3 vel, Color color, float r)
        {
            Vector2 v = new Vector2(vel.x, vel.z);
            float sp = v.magnitude;
            if (sp > 2.5f)
            {
                float len = r * 2f * Mathf.Min(3.2f, 1f + sp * 0.12f);
                Stamp(PaintBrushes.STREAK0 + rnd.Next(PaintBrushes.STREAK_N), pos + new Vector3(v.x, 0f, v.y) / sp * len * 0.3f, v, len, r * 1.6f, color, 0.85f);
            }
            else
            {
                Stamp(PaintBrushes.DROP0 + rnd.Next(PaintBrushes.DROP_N), pos, Rotate(Vector2.right, Rand(-3f, 3f)), r * 2f, r * 2f, color, 0.85f);
            }
        }

        private static Vector2 Rotate(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // ================= 消す・書きこむ =================

        /// <summary>全部消す（試合のはじめ）。実際に消すのは次の Flush</summary>
        public void Clear()
        {
            pending.Clear();
            needClear = true;
            StampCount = 0;
        }

        /// <summary>
        /// ためた形を絵に書きこむ（1コマに1回、GameRoot の Update から）。何もなければ何もしない。
        /// 絵がなくなったとき（スマホでアプリを裏に回したなど）は作り直して消す。
        /// </summary>
        public void Flush()
        {
            if (!rt.IsCreated())
            {
                rt.Create();
                needClear = true;
            }
            if (!needClear && pending.Count == 0) return;
            cmd.Clear();
            cmd.name = "FloorPaint";
            cmd.SetRenderTarget(rt);
            if (needClear)
            {
                cmd.ClearRenderTarget(false, true, Color.clear);
                needClear = false;
            }
            if (pending.Count > 0)
            {
                BuildStampMesh();
                cmd.DrawMesh(stampMesh, Matrix4x4.identity, stampMat, 0, 0);
                StampCount += pending.Count;
                pending.Clear();
            }
            cmd.GenerateMips(rt);
            // 描く先がこの絵のままにならないよう、もとに戻す（あとの OnGUI などが絵に描いてしまわないように）
            RenderTexture prev = RenderTexture.active;
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = prev;
        }

        private void BuildStampMesh()
        {
            sv.Clear();
            su.Clear();
            sc.Clear();
            si.Clear();
            for (int i = 0; i < pending.Count; i++)
            {
                Quad q = pending[i];
                int b = sv.Count;
                // 左下・右下・右上・左上（ブラシの左＝根元、右＝前）
                sv.Add(q.C - q.Ax - q.Ay);
                sv.Add(q.C + q.Ax - q.Ay);
                sv.Add(q.C + q.Ax + q.Ay);
                sv.Add(q.C - q.Ax + q.Ay);
                su.Add(new Vector2(q.Uv.x, q.Uv.y));
                su.Add(new Vector2(q.Uv.z, q.Uv.y));
                su.Add(new Vector2(q.Uv.z, q.Uv.w));
                su.Add(new Vector2(q.Uv.x, q.Uv.w));
                for (int k = 0; k < 4; k++) sc.Add(q.Col);
                si.Add(b);
                si.Add(b + 1);
                si.Add(b + 2);
                si.Add(b);
                si.Add(b + 2);
                si.Add(b + 3);
            }
            stampMesh.Clear();
            stampMesh.SetVertices(sv);
            stampMesh.SetUVs(0, su);
            stampMesh.SetColors(sc);
            stampMesh.SetTriangles(si, 0, false);
            stampMesh.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(4f, 4f, 2f));
        }

        public void SetVisible(bool on)
        {
            display.SetActive(on);
        }
    }
}
