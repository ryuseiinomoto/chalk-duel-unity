using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 当たったときの粒：光（フラッシュ）・火花・チョークの煙・飛び散る塗料のしずく・床を走る輪。
    /// 全部の粒を毎コマ2枚のメッシュ（足し算で光るもの・ふつうの半透明）に作り直して描く（描く回数は2回だけ）。
    /// 塗料のしずくは放物線で飛び、床に落ちたところで FloorPaint に跡を押す。
    /// 時間は呼ぶ側が決める（GameRoot は KO のゆっくり再生に合わせて遅くする）。
    /// </summary>
    public sealed class ImpactFx
    {
        private const int MaxParticles = 700;
        /// <summary>床（これより下に来たら床に当たった）</summary>
        private const float FloorY = 0.02f;

        private enum Mode : byte
        {
            /// <summary>カメラに向いた四角</summary>
            Face,
            /// <summary>動く向きに細長くのびる（火花）</summary>
            Stretch,
            /// <summary>床に平たく（輪）</summary>
            Flat,
            /// <summary>2点をむすぶ線（動かない。Vel に「まん中から はし まで」を入れる）</summary>
            Beam,
        }

        private struct P
        {
            public Vector3 Pos, Vel;
            public float Life, Max;
            public float Size0, Size1;
            public Color Col; // 描くときの空間。a は濃さ
            public int Sprite;
            public Mode Mode;
            public bool Add;
            public float Grav, Drag, Stretch, Rot, RotV, FadePow;
            public bool Paint;
            public Color PaintCol; // 床に押す色（ふつうの色）
            public float PaintR;
        }

        private readonly List<P> ps = new List<P>();
        private readonly FloorPaint floor;
        private readonly System.Random rnd = new System.Random();
        private readonly Batch add, alpha;
        private readonly Vector4[] spriteUv;

        /// <summary>1つのメッシュ（足し算か半透明）</summary>
        private sealed class Batch
        {
            public readonly Mesh Mesh = new Mesh();
            public readonly MeshRenderer Renderer;
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> I = new List<int>();

            public Batch(Transform parent, string name, Material mat)
            {
                Mesh.name = name;
                Mesh.MarkDynamic();
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = Mesh;
                Renderer = go.AddComponent<MeshRenderer>();
                Renderer.sharedMaterial = mat;
                Renderer.shadowCastingMode = ShadowCastingMode.Off;
                Renderer.receiveShadows = false;
                Renderer.enabled = false;
            }

            public void Begin()
            {
                V.Clear();
                U.Clear();
                C.Clear();
                I.Clear();
            }

            public void Quad(Vector3 p, Vector3 ax, Vector3 ay, Vector4 uv, Color c)
            {
                int b = V.Count;
                V.Add(p - ax - ay);
                V.Add(p + ax - ay);
                V.Add(p + ax + ay);
                V.Add(p - ax + ay);
                U.Add(new Vector2(uv.x, uv.y));
                U.Add(new Vector2(uv.z, uv.y));
                U.Add(new Vector2(uv.z, uv.w));
                U.Add(new Vector2(uv.x, uv.w));
                C.Add(c);
                C.Add(c);
                C.Add(c);
                C.Add(c);
                I.Add(b);
                I.Add(b + 1);
                I.Add(b + 2);
                I.Add(b);
                I.Add(b + 2);
                I.Add(b + 3);
            }

            /// <summary>ax の先（+ax 側）だけ太さを tip 倍にした四角（先のとがった線）</summary>
            public void Taper(Vector3 p, Vector3 ax, Vector3 ay, float tip, Vector4 uv, Color c)
            {
                Quad(p, ax, ay, uv, c);
                int b = V.Count - 4;
                V[b + 1] = p + ax - ay * tip;
                V[b + 2] = p + ax + ay * tip;
            }

            public void End()
            {
                Renderer.enabled = V.Count > 0;
                if (V.Count == 0) return;
                Mesh.Clear();
                Mesh.SetVertices(V);
                Mesh.SetUVs(0, U);
                Mesh.SetColors(C);
                Mesh.SetTriangles(I, 0, false);
                Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            }
        }

        public ImpactFx(Transform parent, FloorPaint floor)
        {
            this.floor = floor;
            Transform root = new GameObject("ImpactFx").transform;
            root.SetParent(parent, false);
            Shader sh = Resources.Load<Shader>("Shaders/PaintFx");
            if (sh == null) Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/PaintFx");
            Material ma = new Material(sh);
            ma.SetTexture("_MainTex", PaintBrushes.Sprites);
            ma.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ma.SetFloat("_Boost", 1f);
            ma.renderQueue = (int)RenderQueue.Transparent + 10;
            Material mx = new Material(sh);
            mx.SetTexture("_MainTex", PaintBrushes.Sprites);
            mx.SetFloat("_DstBlend", (float)BlendMode.One);
            mx.SetFloat("_Boost", FxConfig.ADD_BOOST);
            mx.renderQueue = (int)RenderQueue.Transparent + 20;
            alpha = new Batch(root, "FxAlpha", ma);
            add = new Batch(root, "FxAdd", mx);
            spriteUv = new Vector4[PaintBrushes.SPRITE_COLS * PaintBrushes.SPRITE_ROWS];
            for (int i = 0; i < spriteUv.Length; i++) spriteUv[i] = PaintBrushes.SpriteUv(i);
        }

        private float Rand(float a, float b)
        {
            return a + (float)rnd.NextDouble() * (b - a);
        }

        private Vector3 RandDir()
        {
            Vector3 v = new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f));
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.up;
        }

        private void Add(P p)
        {
            if (ps.Count >= MaxParticles) return;
            p.Max = p.Life;
            if (p.FadePow <= 0f) p.FadePow = 1f;
            ps.Add(p);
        }

        /// <summary>明るい色（白に寄せる。足し算の光用）</summary>
        public static Color Hot(Color c, float white)
        {
            return Color.Lerp(c, Color.white, white);
        }

        // ================= 出す =================

        /// <summary>当たった点の光（やわらかい光＋星形）。size は直径（m）</summary>
        public void Flash(Vector3 pos, Color color, float size, float life)
        {
            Color w = FloorPaint.Work(Hot(color, 0.55f));
            P g = new P { Pos = pos, Life = life, Size0 = size * 0.6f, Size1 = size * 1.2f, Col = w, Sprite = PaintBrushes.SP_GLOW, Mode = Mode.Face, Add = true, FadePow = 1.6f };
            Add(g);
            P s = new P { Pos = pos, Life = life * 0.8f, Size0 = size * 1.1f, Size1 = size * 0.5f, Col = FloorPaint.Work(Hot(color, 0.8f)), Sprite = PaintBrushes.SP_STAR, Mode = Mode.Face, Add = true, Rot = Rand(0f, 6.28f), FadePow = 1.2f };
            Add(s);
        }

        /// <summary>火花。dir の向き（0 ならまわり全部）へ、cone（0〜1、1 で半球）の広がりで飛ぶ</summary>
        public void Sparks(Vector3 pos, Vector3 dir, Color color, int n, float speed, float cone)
        {
            Color w = FloorPaint.Work(Hot(color, 0.5f));
            bool any = dir.sqrMagnitude < 1e-4f;
            Vector3 d = any ? Vector3.up : dir.normalized;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = any ? RandDir() : (d + RandDir() * cone).normalized;
                float sp = speed * Rand(0.45f, 1.1f);
                P p = new P
                {
                    Pos = pos, Vel = v * sp, Life = Rand(0.16f, 0.38f), Size0 = Rand(0.05f, 0.09f), Size1 = 0.02f,
                    Col = w, Sprite = PaintBrushes.SP_SPARK, Mode = Mode.Stretch, Add = true, Grav = 9f, Drag = 2.5f, Stretch = 0.045f,
                };
                Add(p);
            }
        }

        /// <summary>チョークの煙（ふわっと広がって消える）。size は直径（m）</summary>
        public void Puffs(Vector3 pos, Color color, int n, float size, float speed)
        {
            Color w = FloorPaint.Work(Color.Lerp(color, Prim.Hex(ViewConfig.C_CHALK), 0.45f));
            for (int i = 0; i < n; i++)
            {
                Vector3 v = RandDir();
                v.y = Mathf.Abs(v.y) * 0.6f + 0.2f;
                w.a = Rand(0.35f, 0.6f);
                P p = new P
                {
                    Pos = pos + v * size * 0.15f, Vel = v * speed * Rand(0.4f, 1f), Life = Rand(0.45f, 0.9f),
                    Size0 = size * Rand(0.35f, 0.55f), Size1 = size * Rand(1.2f, 1.7f), Col = w, Sprite = PaintBrushes.SP_PUFF,
                    Mode = Mode.Face, Grav = -0.6f, Drag = 3.5f, Rot = Rand(0f, 6.28f), RotV = Rand(-1.5f, 1.5f), FadePow = 1.4f,
                };
                Add(p);
            }
        }

        /// <summary>
        /// 飛び散る塗料のしずく。dir の向きへ、up の高さぶん上にも飛ぶ。r は床に残る跡の半径（m）。
        /// 床に落ちると FloorPaint に跡を押す
        /// </summary>
        public void PaintDrops(Vector3 pos, Vector3 dir, Color color, int n, float speed, float up, float r)
        {
            Color w = FloorPaint.Work(color);
            Vector3 d = new Vector3(dir.x, 0f, dir.z);
            bool any = d.sqrMagnitude < 1e-4f;
            if (!any) d.Normalize();
            for (int i = 0; i < n; i++)
            {
                Vector3 h;
                if (any)
                {
                    float a = Rand(0f, 6.283f);
                    h = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                }
                else
                {
                    float a = Rand(-0.9f, 0.9f);
                    h = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * d;
                }
                float rr = r * Rand(0.5f, 1.3f);
                P p = new P
                {
                    Pos = pos, Vel = h * speed * Rand(0.35f, 1.1f) + Vector3.up * up * Rand(0.4f, 1.1f), Life = 3f,
                    Size0 = rr * 1.1f, Size1 = rr * 0.9f, Col = w, Sprite = PaintBrushes.SP_DROP, Mode = Mode.Face,
                    Grav = 22f, Drag = 0.4f, FadePow = 0.01f, Paint = true, PaintCol = color, PaintR = rr,
                };
                p.Col.a = 1f;
                Add(p);
            }
        }

        /// <summary>床を走る輪（衝撃）。radius まで広がる</summary>
        public void Shockwave(Vector3 pos, Color color, float radius, float life)
        {
            Color w = FloorPaint.Work(Hot(color, 0.35f));
            P p = new P
            {
                Pos = new Vector3(pos.x, 0.05f, pos.z), Life = life, Size0 = 0.4f, Size1 = radius * 2f, Col = w,
                Sprite = PaintBrushes.SP_RING, Mode = Mode.Flat, Add = true, FadePow = 1.5f,
            };
            Add(p);
        }

        /// <summary>
        /// 粒を1つ出す（属性のエフェクトなど、外で組み立てる演出用）。sprite は PaintBrushes.SP_*。add = 足し算で光る。
        /// color はふつうの色（a は濃さ）で、1 より明るくしてもよい。stretch が 0 より大きいと、動く向きにのびる（火花）。
        /// grav は下向きが正（マイナスなら上へのぼる）
        /// </summary>
        public void Emit(int sprite, bool add, Vector3 pos, Vector3 vel, Color color, float size0, float size1, float life,
            float grav = 0f, float drag = 0f, float stretch = 0f, float rot = 0f, float rotV = 0f, float fadePow = 1f)
        {
            Color w = WorkHdr(color);
            P p = new P
            {
                Pos = pos, Vel = vel, Life = life, Size0 = size0, Size1 = size1, Col = w, Sprite = sprite,
                Mode = stretch > 0f ? Mode.Stretch : Mode.Face, Add = add, Grav = grav, Drag = drag, Stretch = stretch,
                Rot = rot, RotV = rotV, FadePow = fadePow,
            };
            Add(p);
        }

        /// <summary>
        /// a から b への線（いなずまの1本・氷のとげ）。width0 → width1 は太さ（m）。動かずに消える。
        /// add = 足し算で光る（false なら色のついた半透明。明るい背景の前でも色が見える）。tip = b 側の太さの割合（0 に近いほど先がとがる）
        /// </summary>
        public void Beam(Vector3 a, Vector3 b, Color color, float width0, float width1, float life, float fadePow = 1f, bool add = true, float tip = 1f)
        {
            Vector3 half = (b - a) * 0.5f;
            if (half.sqrMagnitude < 1e-8f) return;
            P p = new P
            {
                Pos = a + half, Vel = half * 1.06f, Life = life, Size0 = width0, Size1 = width1, Col = WorkHdr(color),
                Sprite = PaintBrushes.SP_BEAM, Mode = Mode.Beam, Add = add, FadePow = fadePow, Stretch = tip,
            }; // 絵は両はしがうすいので、少し長くしてつなぎ目を重ねる。絵の線は四角の高さの 1/4 ほどなので、太さは見た目の 4 倍で渡す
            Add(p);
        }

        /// <summary>1 より明るい色も、色あいを保ったまま描く空間に直す</summary>
        private static Color WorkHdr(Color c)
        {
            float m = Mathf.Max(1f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            Color w = FloorPaint.Work(new Color(c.r / m, c.g / m, c.b / m, c.a));
            return new Color(w.r * m, w.g * m, w.b * m, c.a);
        }

        // ================= 毎コマ =================

        /// <summary>動かして、メッシュを作り直す。dt は粒の時間（ゆっくり再生なら小さい）</summary>
        public void Update(float dt, Camera cam)
        {
            int n = 0;
            for (int i = 0; i < ps.Count; i++)
            {
                P p = ps[i];
                p.Life -= dt;
                if (p.Life <= 0f) continue;
                if (p.Mode == Mode.Beam)
                {
                    ps[n++] = p; // 線は動かない（Vel は長さ）
                    continue;
                }
                p.Vel.y -= p.Grav * dt;
                if (p.Drag > 0f) p.Vel *= 1f / (1f + p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.Rot += p.RotV * dt;
                if (p.Pos.y < FloorY && p.Grav > 0f)
                {
                    if (p.Paint)
                    {
                        floor.Droplet(p.Pos, p.Vel, p.PaintCol, p.PaintR);
                        continue;
                    }
                    p.Pos.y = FloorY;
                    p.Vel.y *= -0.3f;
                    p.Vel.x *= 0.5f;
                    p.Vel.z *= 0.5f;
                }
                ps[n++] = p;
            }
            ps.RemoveRange(n, ps.Count - n);
            Build(cam);
        }

        private void Build(Camera cam)
        {
            add.Begin();
            alpha.Begin();
            if (cam != null && ps.Count > 0)
            {
                Transform ct = cam.transform;
                Vector3 right = ct.right, up = ct.up, fwd = ct.forward;
                for (int i = 0; i < ps.Count; i++)
                {
                    P p = ps[i];
                    float t = 1f - p.Life / p.Max;
                    float ease = 1f - (1f - t) * (1f - t);
                    float s = Mathf.Lerp(p.Size0, p.Size1, ease) * 0.5f;
                    Color c = p.Col;
                    c.a *= Mathf.Pow(Mathf.Clamp01(1f - t), p.FadePow);
                    Vector3 ax, ay;
                    switch (p.Mode)
                    {
                        case Mode.Stretch:
                        {
                            Vector3 v = p.Vel - Vector3.Dot(p.Vel, fwd) * fwd;
                            float len = v.magnitude;
                            Vector3 axis = len > 1e-4f ? v / len : right;
                            ax = axis * (s + len * p.Stretch);
                            ay = Vector3.Cross(fwd, axis) * s;
                            break;
                        }
                        case Mode.Beam:
                        {
                            Vector3 side = Vector3.Cross(fwd, p.Vel);
                            float sl = side.magnitude;
                            ax = p.Vel;
                            ay = (sl > 1e-5f ? side / sl : right) * s;
                            (p.Add ? add : alpha).Taper(p.Pos, ax, ay, p.Stretch, spriteUv[p.Sprite], c);
                            continue;
                        }
                        case Mode.Flat:
                        {
                            float cr = Mathf.Cos(p.Rot), sr = Mathf.Sin(p.Rot);
                            ax = new Vector3(cr, 0f, sr) * s;
                            ay = new Vector3(-sr, 0f, cr) * s;
                            break;
                        }
                        default:
                        {
                            float cr = Mathf.Cos(p.Rot), sr = Mathf.Sin(p.Rot);
                            ax = (right * cr + up * sr) * s;
                            ay = (up * cr - right * sr) * s;
                            break;
                        }
                    }
                    (p.Add ? add : alpha).Quad(p.Pos, ax, ay, spriteUv[p.Sprite], c);
                }
            }
            add.End();
            alpha.End();
        }

        public int Count { get { return ps.Count; } }

        /// <summary>全部消す（試合のはじめ）</summary>
        public void Clear()
        {
            ps.Clear();
            add.Begin();
            add.End();
            alpha.Begin();
            alpha.End();
        }
    }
}
