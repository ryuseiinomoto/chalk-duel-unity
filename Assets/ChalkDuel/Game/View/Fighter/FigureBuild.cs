using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>塗料がのる部品（ろくろの形 1 つ）</summary>
    public sealed class PaintPart
    {
        public Transform T;
        public LatheShape Shape;
        public PaintSurface Surf;
    }

    /// <summary>スキン1つぶんの部品（チョーク人形・墨）</summary>
    public sealed class SkinRig
    {
        public GameObject Root;
        /// <summary>首（頭のゆれの中心）</summary>
        public Transform Head;
        /// <summary>まばたきする目（墨は描いた目なのでなし）</summary>
        public readonly List<Transform> Eyes = new List<Transform>();
        public readonly List<PaintPart> Paint = new List<PaintPart>();
        /// <summary>当たったとき白く光らせる材質</summary>
        public readonly List<Material> FlashMats = new List<Material>();
        public readonly List<ClothTail> Tails = new List<ClothTail>();
        /// <summary>残像の形</summary>
        public Mesh[] GhostMeshes;
        public Matrix4x4[] GhostRel;
        /// <summary>布が体に入らないための体の太さと高さの範囲</summary>
        public Transform BodyT;
        public float BodyR, BodyY0, BodyY1;
        /// <summary>いつも少しだけ光らせる色（チョークの白が影で灰色に沈まないように）</summary>
        public Color BaseEmission = Color.black;
        /// <summary>レアスキンが足す光（ふつうのスキンは黒。FighterView.ApplyLook が決める）</summary>
        public Color LookEmission = Color.black;
    }

    /// <summary>武器（大きなチョーク・刀・弓）</summary>
    public sealed class WeaponRig
    {
        public GameObject Root;
        /// <summary>振りの残りの根元と先（pivot のローカル）</summary>
        public Vector3 TrailBase, TrailTip;
        public readonly List<Material> GlowMats = new List<Material>();
        // 弓だけ
        public Transform StringTop, StringBottom;
        public Vector3 TipTop, TipBottom;
    }

    /// <summary>
    /// キャラの形を作る（Web 版の makeFighterMesh・makeInkParts の大きさと位置をそのまま使い、本物の小さな人形らしくする）。
    /// 位置は Web 版の数字（Unity の世界は Web の鏡写しなので、同じ数字でよい）。
    /// </summary>
    public static class FigureBuild
    {
        public const float NeckY = 1.62f;
        public const uint C_INK = 0x1d1d24, C_INK_SOFT = 0x2c2c36, C_SHU = 0xd8432e, C_SKIN = 0xf2e6d0;

        private static GameObject Part(Mesh mesh, Transform parent, Material mat, string name, bool shadows = true)
        {
            GameObject go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Mesh CachedMesh(string key, System.Func<Mesh> make)
        {
            Mesh m;
            if (FigTex.TryGet(key, out m) && m != null) return m;
            m = make();
            FigTex.Put(key, m);
            return m;
        }

        /// <summary>three.js の rotation（XYZ の順）と同じ回転</summary>
        public static Quaternion Rot3(float x, float y, float z)
        {
            return Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        }

        private sealed class Baked
        {
            public Color32[] Col;
            public float[] H;
        }

        /// <summary>ろくろの形の元の絵（同じ key なら使い回す）</summary>
        private static Baked Bake(string key, LatheShape s, int w, int h, FigTex.LathePixel f)
        {
            Baked b;
            if (FigTex.TryGet(key, out b)) return b;
            b = new Baked { Col = new Color32[w * h], H = new float[w * h] };
            FigTex.LatheBake(s, w, h, b.Col, b.H, f);
            FigTex.Put(key, b);
            return b;
        }

        /// <summary>塗料がのる部品を作る</summary>
        private static PaintPart PaintLathe(SkinRig rig, Transform parent, LatheShape s, Mesh mesh, Baked baked, int w, int h, float strength, float bump, string name)
        {
            var surf = new PaintSurface(w, h, baked.Col, baked.H, strength);
            Material m = FigTex.NewLit(Color.white, surf.Albedo, surf.Normal, 0f, bump);
            GameObject go = Part(mesh, parent, m, name);
            var pp = new PaintPart { T = go.transform, Shape = s, Surf = surf };
            rig.Paint.Add(pp);
            rig.FlashMats.Add(m);
            return pp;
        }

        // ================= チョーク人形 =================

        public static SkinRig Chalk(Transform fig, Transform space, Color mine, uint mineHex)
        {
            var rig = new SkinRig();
            rig.BaseEmission = new Color(0.045f, 0.044f, 0.04f); // チョークの粉の中で光がちる感じ（影の側も明るめ）
            rig.Root = new GameObject("Chalk");
            rig.Root.transform.SetParent(fig, false);
            Transform g = rig.Root.transform;
            Color32 chalk = FigTex.C(0xfbf9f2); // 石こうの白（ViewConfig.C_CHALK より少し明るく。影の側が灰色に沈まないように）

            // 体：カプセル（半径 0.5、半球のまん中 0.6 と 1.3 → 高さ 0.1〜1.8）。手作りの小さなゆがみ
            var bodyS = new LatheShape(LatheShape.Capsule(ViewConfig.BODY_R, ViewConfig.BODY_Y - ViewConfig.BODY_LEN / 2f, ViewConfig.BODY_Y + ViewConfig.BODY_LEN / 2f, 14));
            Mesh bodyM = CachedMesh("m:chalkBody", () => bodyS.Build(72, (u, v) => 1f + 0.018f * (FNoise.Fbm(u * 6f, v * 5f, 6, 2, 3) - 0.5f), "ChalkBody"));
            const int BW = 448, BH = 320;
            Baked bodyB = Bake("t:chalkBody", bodyS, BW, BH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                // 影：マフラーの下・体の下
                float ao = 1f - 0.28f * Mathf.Exp(-Mathf.Pow((p.y - 1.46f) / 0.09f, 2f)) - 0.3f * Mathf.Exp(-(p.y - 0.1f) / 0.14f);
                FigTex.ChalkPixel(x, y, p, chalk, ao, 0.38f, 11, ref c, ref hv);
            });
            PaintPart body = PaintLathe(rig, g, bodyS, bodyM, bodyB, BW, BH, 1.5f, 0.8f, "Body");
            rig.BodyT = body.T;
            rig.BodyR = 0.53f;
            rig.BodyY0 = 0.1f;
            rig.BodyY1 = 1.85f;

            // 頭（首を中心にゆれる）
            rig.Head = new GameObject("Head").transform;
            rig.Head.SetParent(g, false);
            rig.Head.localPosition = new Vector3(0f, NeckY, 0f);
            var headS = new LatheShape(LatheShape.Sphere(ViewConfig.HEAD_R, ViewConfig.HEAD_Y - NeckY, 28));
            Mesh headM = CachedMesh("m:chalkHead", () => headS.Build(64, (u, v) => 1f + 0.012f * (FNoise.Fbm(u * 5f, v * 4f, 5, 2, 7) - 0.5f), "ChalkHead"));
            const int HW = 384, HH = 192;
            Baked headB = Bake("t:chalkHead", headS, HW, HH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                float ao = 1f - 0.3f * Mathf.Exp(-Mathf.Pow((p.y - (ViewConfig.HEAD_Y - NeckY - ViewConfig.HEAD_R)) / 0.12f, 2f));
                FigTex.ChalkPixel(x, y, p, chalk, ao, 0f, 19, ref c, ref hv);
            });
            PaintLathe(rig, rig.Head, headS, headM, headB, HW, HH, 1.5f, 0.8f, "HeadMesh");

            // 目：つやのある黒い玉（少し頭にうまる）
            Mesh eyeM = CachedMesh("m:eye", () => new LatheShape(LatheShape.Sphere(0.5f, 0f, 12)).Build(16, null, "Eye"));
            Material eyeMat = Prim.Pbr(Prim.Hex(ViewConfig.C_EYE), 0.88f, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                GameObject e = Part(eyeM, rig.Head, eyeMat, "Eye", false);
                e.transform.localPosition = new Vector3(sx * ViewConfig.EYE_X, ViewConfig.EYE_Y - NeckY, ViewConfig.EYE_Z);
                e.transform.localScale = new Vector3(ViewConfig.EYE_R * 2f, ViewConfig.EYE_R * 2f, ViewConfig.EYE_R);
                rig.Eyes.Add(e.transform);
            }

            // マフラー：毛糸で編んだ太い輪（後ろが少し下がる）
            var scarfS = new LatheShape(LatheShape.Ring(ViewConfig.SCARF_R + 0.01f, ViewConfig.SCARF_TUBE + 0.015f, 0.85f, 0f, 20));
            Mesh scarfM = CachedMesh("m:scarf", () => scarfS.Build(72, (u, v) => 1f + 0.02f * Mathf.Sin(u * Mathf.PI * 2f * 3f + 1f), "Scarf"));
            const int SW = 512, SH = 112;
            Color32 yarn = mine;
            string ck = "t:knit:" + mineHex.ToString("x6");
            Baked knitB = Bake(ck, scarfS, SW, SH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                FigTex.KnitPixel(u, v, p, yarn, 40, 9, 5, ref c, ref hv);
            });
            Transform scarfT = new GameObject("ScarfPivot").transform;
            scarfT.SetParent(g, false);
            scarfT.localPosition = new Vector3(0f, ViewConfig.SCARF_Y, 0f);
            scarfT.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            PaintLathe(rig, scarfT, scarfS, scarfM, knitB, SW, SH, 2.6f, 1f, "Scarf");

            // 結び目とはし（はしは布としてゆれる）
            FigTex.Tex2 knitStatic;
            string sk = "s:knit:" + mineHex.ToString("x6");
            if (!FigTex.TryGet(sk, out knitStatic))
            {
                knitStatic = FigTex.MakeStatic("Knit", SW, SH, knitB.Col, knitB.H, 2.6f, true);
                FigTex.Put(sk, knitStatic);
            }
            Material knitMat = FigTex.SharedLit("knit", Color.white, knitStatic, 0f, 1f);
            Mesh knotM = CachedMesh("m:knot", () => new LatheShape(LatheShape.Sphere(0.5f, 0f, 10)).Build(16, (u, v) => 1f + 0.12f * Mathf.Sin(u * 18f) * Mathf.Sin(v * 9f), "Knot"));
            GameObject knot = Part(knotM, g, knitMat, "ScarfKnot");
            knot.transform.localPosition = new Vector3(0.14f, 1.5f, -0.5f);
            knot.transform.localRotation = Quaternion.Euler(10f, 25f, 15f);
            knot.transform.localScale = new Vector3(0.26f, 0.2f, 0.18f);
            Transform tailA = new GameObject("TailAnchor").transform;
            tailA.SetParent(g, false);
            tailA.localPosition = new Vector3(0.15f, 1.47f, -0.55f);
            var tail = new ClothTail(space, tailA, new Vector3(0.12f, -0.5f, -0.86f), 0.82f, 0.2f, 0.045f, 55f, 11, knitMat, "ScarfTail");
            rig.Tails.Add(tail);

            rig.GhostMeshes = new[] { bodyM, headM, scarfM };
            rig.GhostRel = new[]
            {
                Matrix4x4.identity,
                Matrix4x4.Translate(new Vector3(0f, NeckY, 0f)),
                Matrix4x4.TRS(new Vector3(0f, ViewConfig.SCARF_Y, 0f), scarfT.localRotation, Vector3.one),
            };
            return rig;
        }

        // ================= 墨（笠の浪人）=================

        public static SkinRig Sumi(Transform fig, Transform space, Color mine, uint mineHex)
        {
            var rig = new SkinRig();
            rig.Root = new GameObject("Sumi");
            rig.Root.transform.SetParent(fig, false);
            Transform g = rig.Root.transform;
            Color32 ink = FigTex.C(C_INK), inkSoft = FigTex.C(C_INK_SOFT), skin = FigTex.C(0xf6e4cc), shu = FigTex.C(C_SHU);
            Color32 white = FigTex.C(0xf1ece0);

            // 袴（すそが広い。ひだを付ける）
            var hakS = new LatheShape(new[]
            {
                new Vector2(0f, 0.03f), new Vector2(0.6f, 0.03f), new Vector2(0.685f, 0.02f), new Vector2(0.695f, 0.05f),
                new Vector2(0.6f, 0.35f), new Vector2(0.5f, 0.65f), new Vector2(0.43f, 0.88f), new Vector2(0f, 0.88f),
            });
            Mesh hakM = CachedMesh("m:hakama", () => hakS.Build(96, (u, v) =>
            {
                float f = Mathf.Repeat(u * 14f, 1f);
                float fold = (f < 0.5f ? f : 1f - f) * 2f;
                return 1f + 0.045f * Mathf.Clamp01(1.1f - v * 1.2f) * (fold - 0.5f);
            }, "Hakama"));
            const int KW = 480, KH = 160;
            Baked hakB = Bake("t:hakama", hakS, KW, KH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                FigTex.ClothPixel(x, y, p, ink, 0.2f, 31, ref c, ref hv);
                float f = Mathf.Repeat(u * 14f, 1f);
                float crease = Mathf.Exp(-Mathf.Pow(Mathf.Min(f, 1f - f) / 0.03f, 2f)) * Mathf.Clamp01(1f - p.y / 0.9f);
                c = new Color32((byte)(c.r * (1f - 0.35f * crease)), (byte)(c.g * (1f - 0.35f * crease)), (byte)(c.b * (1f - 0.35f * crease)), c.a);
                if (p.y < 0.07f) { hv += 0.15f; c.r = (byte)Mathf.Min(255, c.r + 10); c.g = (byte)Mathf.Min(255, c.g + 10); c.b = (byte)Mathf.Min(255, c.b + 12); }
            });
            PaintLathe(rig, g, hakS, hakM, hakB, KW, KH, 2.4f, 1f, "Hakama");

            // 着物（体）：カプセル。前に白い襟、背中に「墨」の赤い印
            const float RobeR = 0.46f;
            var robeS = new LatheShape(LatheShape.Capsule(RobeR, 1.15f - 0.225f, 1.15f + 0.225f, 12));
            Mesh robeM = CachedMesh("m:robe", () => robeS.Build(72, null, "Robe"));
            float[] glyph = FigTex.InkGlyph();
            const int RW = 416, RH = 272;
            Baked robeB = Bake("t:robe", robeS, RW, RH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                FigTex.ClothPixel(x, y, p, inkSoft, 0.24f, 41, ref c, ref hv);
                // 襟：首の横から胸の合わせ目へ（前）
                if (p.z > 0.05f && p.y > 1.0f)
                {
                    float dl = SegDist(new Vector2(p.x, p.y), new Vector2(-0.2f, 1.62f), new Vector2(0.05f, 1.02f));
                    float dr = SegDist(new Vector2(p.x, p.y), new Vector2(0.2f, 1.62f), new Vector2(-0.03f, 1.1f));
                    float band = Mathf.Min(dl, dr);
                    if (band < 0.05f)
                    {
                        // 内側の白い襟と、外側の黒い襟
                        float t = band / 0.05f;
                        Color32 cc = t < 0.55f ? white : FigTex.C(0x3a3a46);
                        float k = 0.92f + 0.08f * FNoise.Value3(p.x * 80f, p.y * 80f, p.z * 80f, 3);
                        c = new Color32((byte)(cc.r * k), (byte)(cc.g * k), (byte)(cc.b * k), (byte)(t < 0.55f ? 70 : 60));
                        hv = 0.62f + 0.1f * (1f - t);
                    }
                }
                // 背中の印（赤い角の丸い四角に、白い「墨」）
                if (p.z < -0.2f)
                {
                    float sx = p.x, sy = p.y - 1.27f;
                    float hs = 0.18f, rr = 0.04f;
                    float qx = Mathf.Max(Mathf.Abs(sx) - (hs - rr), 0f), qy = Mathf.Max(Mathf.Abs(sy) - (hs - rr), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - rr;
                    if (d < 0f)
                    {
                        float a = Mathf.Clamp01(-d / 0.006f);
                        float gch = FigTex.GlyphAt(glyph, (sx + hs) / (hs * 2f) * 1.1f - 0.05f, (sy + hs) / (hs * 2f) * 1.1f - 0.05f);
                        float k = 0.93f + 0.1f * FNoise.Value3(p.x * 60f, p.y * 60f, p.z * 60f, 9);
                        Color32 seal = new Color32((byte)(shu.r * k), (byte)(shu.g * k), (byte)(shu.b * k), 110);
                        Color32 chalkW = new Color32(244, 240, 228, 80);
                        Color32 cc = Color32.Lerp(seal, chalkW, Mathf.Clamp01(gch * 1.4f));
                        c = Color32.Lerp(c, cc, a);
                        hv = Mathf.Lerp(hv, 0.62f + 0.18f * gch, a);
                    }
                }
            });
            PaintPart robe = PaintLathe(rig, g, robeS, robeM, robeB, RW, RH, 2.4f, 1f, "Robe");
            rig.BodyT = robe.T;
            rig.BodyR = 0.53f;
            rig.BodyY0 = 0.4f;
            rig.BodyY1 = 1.85f;

            // 帯（プレイヤーの色の絹。2本の細い線）
            var obiS = new LatheShape(LatheShape.RoundedCylinder(0.5f, 0.82f, 1.02f, 0.025f, 3));
            Mesh obiM = CachedMesh("m:obi", () => obiS.Build(72, null, "Obi"));
            Color32 obiC = mine;
            const int OW = 448, OH = 48;
            Baked obiB = Bake("t:obi:" + mineHex.ToString("x6"), obiS, OW, OH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                FigTex.ClothPixel(x, y, p, obiC, 0.42f, 51, ref c, ref hv);
                float line = (Mathf.Abs(p.y - 0.855f) < 0.008f || Mathf.Abs(p.y - 0.985f) < 0.008f) ? 1f : 0f;
                if (line > 0f) { c = new Color32((byte)(c.r * 0.7f), (byte)(c.g * 0.7f), (byte)(c.b * 0.7f), 150); hv += 0.1f; }
            });
            PaintLathe(rig, g, obiS, obiM, obiB, OW, OH, 2f, 1f, "Obi");
            // 帯の結び目と垂れ（布としてゆれる）
            FigTex.Tex2 obiStatic;
            string ok = "s:obi:" + mineHex.ToString("x6");
            if (!FigTex.TryGet(ok, out obiStatic))
            {
                obiStatic = FigTex.MakeStatic("Obi", OW, OH, obiB.Col, obiB.H, 2f, true);
                FigTex.Put(ok, obiStatic);
            }
            Material obiMat = FigTex.SharedLit("obi", Color.white, obiStatic, 0f, 1f);
            Mesh lumpM = CachedMesh("m:lump", () => new LatheShape(LatheShape.Sphere(0.5f, 0f, 10)).Build(16, null, "Lump"));
            GameObject bow = Part(lumpM, g, obiMat, "ObiKnot");
            bow.transform.localPosition = new Vector3(0.02f, 0.93f, -0.5f);
            bow.transform.localScale = new Vector3(0.3f, 0.16f, 0.12f);
            float[] tailX = { 0.12f, -0.08f }, tailLen = { 0.7f, 0.55f };
            for (int i = 0; i < 2; i++)
            {
                Transform a = new GameObject("ObiTailAnchor").transform;
                a.SetParent(g, false);
                a.localPosition = new Vector3(tailX[i], 0.9f, -0.54f);
                rig.Tails.Add(new ClothTail(space, a, new Vector3(i == 0 ? 0.08f : -0.06f, -1f, -0.28f), tailLen[i], 0.16f, 0.04f, 70f, 7, obiMat, "ObiTail"));
            }

            // 頭（肌の色。細い目は描く。後ろと横は黒い髪）
            rig.Head = new GameObject("Head").transform;
            rig.Head.SetParent(g, false);
            rig.Head.localPosition = new Vector3(0f, NeckY, 0f);
            const float HR = 0.4f, HC = 1.9f - NeckY;
            var headS = new LatheShape(LatheShape.Sphere(HR, HC, 26));
            Mesh headM = CachedMesh("m:sumiHead", () => headS.Build(56, null, "SumiHead"));
            const int SW = 336, SH = 168;
            Baked headB = Bake("t:sumiHead", headS, SW, SH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                float n = FNoise.Fbm3(p * 20f, 2, 61);
                float ao = 1f - 0.25f * Mathf.Exp(-Mathf.Pow((p.y - (HC - HR)) / 0.1f, 2f));
                float k = (0.97f + 0.06f * n) * ao;
                c = new Color32((byte)(skin.r * k), (byte)(skin.g * k), (byte)(skin.b * k), (byte)(0.38f * 255f));
                hv = 0.5f + (n - 0.5f) * 0.15f;
                float ly = p.y - HC;
                // 髪：後ろ半分と頭の上
                bool hair = (p.z < 0.08f && ly > -0.14f) || ly > 0.22f || (p.z < -0.15f && ly > -0.3f);
                if (hair)
                {
                    float strand = Mathf.Sin((Mathf.Atan2(p.x, p.z) * 60f) + FNoise.Fbm3(p * 6f, 2, 63) * 5f);
                    byte hc = (byte)(24 + 8 * strand);
                    c = new Color32(hc, hc, (byte)(hc + 4), (byte)(0.5f * 255f));
                    hv = 0.6f + strand * 0.08f;
                }
                // 細い目（墨の線）
                if (p.z > 0.2f)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 e0 = new Vector2(s * 0.085f, -0.03f + s * 0.004f), e1 = new Vector2(s * 0.215f, -0.01f - s * 0.004f);
                        float d = SegDist(new Vector2(p.x, ly), e0, e1);
                        if (d < 0.02f)
                        {
                            float a = Mathf.Clamp01((0.02f - d) / 0.006f);
                            c = Color32.Lerp(c, new Color32(18, 18, 22, 160), a);
                        }
                    }
                }
            });
            PaintLathe(rig, rig.Head, headS, headM, headB, SW, SH, 2f, 1f, "HeadMesh");
            // 髷（まげ）
            GameObject knot = Part(lumpM, rig.Head, Prim.Pbr(FigTex.C(0x18181c), 0.45f, 0f), "HairKnot");
            knot.transform.localPosition = new Vector3(0f, HC + 0.1f, -0.38f);
            knot.transform.localScale = new Vector3(0.26f, 0.26f, 0.3f);

            // 笠：浅く平たく、前後に長い（漆を塗った編み笠）
            Transform hat = new GameObject("Kasa").transform;
            hat.SetParent(rig.Head, false);
            hat.localPosition = new Vector3(0f, 2.22f - NeckY, 0f);
            hat.localScale = new Vector3(0.95f, 1f, 1.4f);
            hat.localRotation = Rot3(0.08f, 0f, 0f);
            var hatS = new LatheShape(new[]
            {
                new Vector2(0f, 0.035f), new Vector2(0.13f, 0.035f), new Vector2(0.35f, -0.01f), new Vector2(0.7f, -0.075f),
                new Vector2(0.97f, -0.125f), new Vector2(1.0f, -0.128f), new Vector2(1.025f, -0.115f), new Vector2(1.02f, -0.095f),
                new Vector2(0.99f, -0.088f), new Vector2(0.7f, -0.03f), new Vector2(0.35f, 0.05f), new Vector2(0.13f, 0.1f),
                new Vector2(0.1f, 0.12f), new Vector2(0.075f, 0.15f), new Vector2(0f, 0.155f),
            });
            Mesh hatM = CachedMesh("m:kasa", () => hatS.Build(96, null, "Kasa"));
            const int AW = 640, AH = 224;
            Color32 lac = FigTex.C(0x221a16), straw = FigTex.C(0x6a5236), ringC = FigTex.C(0x3e3128);
            Baked hatB = Bake("t:kasa", hatS, AW, AH, (int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float hv) =>
            {
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                float sAlong = v * hatS.Len;
                bool top = sAlong > hatS.S[6];
                float strip = Mathf.Sin(u * 2f * Mathf.PI * 150f + FNoise.Fbm(u * 40f, r * 8f, 40, 2, 71) * 3f);
                float n = FNoise.Fbm(u * 60f, r * 30f, 60, 2, 73);
                if (top)
                {
                    // 漆をぬった編み目：放射状の細い割り竹（幅がむらになる）と、3本の輪の帯
                    float ring = 0f;
                    float[] rs = { 0.35f, 0.62f, 0.88f };
                    for (int i = 0; i < 3; i++) ring = Mathf.Max(ring, Mathf.Exp(-Mathf.Pow((r - rs[i]) / 0.014f, 2f)));
                    float stripT = 0.5f + 0.5f * strip;
                    float gap = Mathf.Pow(1f - stripT, 6f);
                    float tone = FNoise.Hash(Mathf.FloorToInt(u * 150f), 0, 75);
                    float k = (0.8f + 0.25f * stripT + 0.12f * (tone - 0.5f)) * (1f - 0.5f * gap) * (0.94f + 0.1f * n);
                    Color32 b = Color32.Lerp(lac, ringC, ring * 0.8f);
                    c = new Color32((byte)Mathf.Min(255f, b.r * k), (byte)Mathf.Min(255f, b.g * k), (byte)Mathf.Min(255f, b.b * k), (byte)((0.42f - 0.2f * gap - 0.1f * ring) * 255f));
                    hv = 0.5f + stripT * 0.2f - gap * 0.3f + ring * 0.3f + (n - 0.5f) * 0.1f;
                }
                else
                {
                    // 裏：漆をぬっていない編み目と、竹の骨
                    float rib = Mathf.Exp(-Mathf.Pow(Mathf.Min(Mathf.Repeat(u * 24f, 1f), 1f - Mathf.Repeat(u * 24f, 1f)) / 0.04f, 2f));
                    float weave = Mathf.Sin(r * 160f) * Mathf.Sin(u * 2f * Mathf.PI * 120f);
                    float k = (0.8f + 0.12f * weave + 0.1f * n) * (1f - 0.35f * rib) * (0.75f + 0.25f * Mathf.Clamp01(r / 0.5f));
                    c = new Color32((byte)(straw.r * k), (byte)(straw.g * k), (byte)(straw.b * k), (byte)(0.18f * 255f));
                    hv = 0.5f + weave * 0.15f + rib * 0.3f;
                }
            });
            PaintLathe(rig, hat, hatS, hatM, hatB, AW, AH, 2.2f, 1f, "KasaMesh");
            // 笠のひも（赤）
            Material shuCord = Prim.Pbr(Prim.Hex(C_SHU), 0.3f, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = new Vector3(s * 0.34f, 0.5f, 0.1f), b = new Vector3(s * 0.07f, HC - 0.36f, 0.24f);
                Vector3 m = (a + b) * 0.5f + new Vector3(s * 0.03f, 0f, 0.05f);
                Mesh cord = FigMesh.Tube(new[] { a, m, b }, new[] { 0.014f, 0.014f, 0.014f }, 6, Vector3.right, 1f, true, "Cord");
                Part(cord, rig.Head, shuCord, "HatCord", false);
            }

            // 鞘（赤い漆。刀は手に持っているので空）
            Transform sayaT = new GameObject("Saya").transform;
            sayaT.SetParent(g, false);
            sayaT.localPosition = new Vector3(-0.52f, 0.85f, 0.05f);
            sayaT.localRotation = Rot3(Mathf.PI / 2f - 0.35f, 0f, 0.15f);
            Mesh sayaM = CachedMesh("m:saya", () => new LatheShape(new[]
            {
                new Vector2(0f, -0.56f), new Vector2(0.05f, -0.56f), new Vector2(0.066f, -0.53f), new Vector2(0.066f, 0.52f),
                new Vector2(0.07f, 0.53f), new Vector2(0.07f, 0.56f), new Vector2(0.04f, 0.56f), new Vector2(0.04f, 0.5f), new Vector2(0f, 0.5f),
            }).Build(18, (u, v) => 1f + 0.2f * Mathf.Abs(Mathf.Cos(u * Mathf.PI * 2f)) - 0.1f, "Saya"));
            Part(sayaM, sayaT, Prim.Pbr(Prim.Hex(C_SHU), 0.86f, 0f), "SayaMesh");
            Mesh capM = CachedMesh("m:sayacap", () => LatheCylinder(0.07f, 0.06f, 12));
            Material blackLac = Prim.Pbr(FigTex.C(0x141416), 0.8f, 0f);
            GameObject kojiri = Part(capM, sayaT, blackLac, "Kojiri");
            kojiri.transform.localPosition = new Vector3(0f, -0.53f, 0f);
            GameObject koiguchi = Part(capM, sayaT, blackLac, "Koiguchi");
            koiguchi.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            koiguchi.transform.localScale = new Vector3(1.05f, 0.6f, 1.05f);

            rig.GhostMeshes = new[] { hakM, robeM, headM, hatM };
            rig.GhostRel = new[]
            {
                Matrix4x4.identity,
                Matrix4x4.identity,
                Matrix4x4.Translate(new Vector3(0f, NeckY, 0f)),
                Matrix4x4.Translate(new Vector3(0f, NeckY, 0f)) * Matrix4x4.TRS(hat.localPosition, hat.localRotation, hat.localScale),
            };
            return rig;
        }

        private static Mesh LatheCylinder(float r, float h, int seg)
        {
            return new LatheShape(LatheShape.RoundedCylinder(r, -h / 2f, h / 2f, Mathf.Min(r, h) * 0.2f, 2)).Build(seg, null, "Cyl");
        }

        private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        // ================= 武器 =================

        /// <summary>大きなチョーク（プレイヤーの色）。持つところに紙を巻いてある。前（+z）に長い</summary>
        public static WeaponRig Stick(Transform pivot, Color mine)
        {
            var w = new WeaponRig();
            w.Root = new GameObject("Stick");
            w.Root.transform.SetParent(pivot, false);
            Transform axis = new GameObject("Axis").transform;
            axis.SetParent(w.Root.transform, false);
            axis.localRotation = Quaternion.Euler(90f, 0f, 0f); // ローカルの y を前（+z）へ
            float R = ViewConfig.STICK_R, L = ViewConfig.STICK_LEN;
            Mesh stickM = CachedMesh("m:stick", () => new LatheShape(new[]
            {
                new Vector2(0f, 0f), new Vector2(R - 0.012f, 0f), new Vector2(R - 0.002f, 0.006f), new Vector2(R, 0.018f),
                new Vector2(R, L - 0.16f), new Vector2(R * 0.97f, L - 0.1f), new Vector2(R * 0.86f, L - 0.05f), new Vector2(R * 0.6f, L - 0.012f),
                new Vector2(R * 0.3f, L), new Vector2(0f, L + 0.002f),
            }).Build(28, (u, v) => 1f + 0.025f * (FNoise.Fbm(u * 5f, v * 12f, 5, 2, 17) - 0.5f), "ChalkStick"));
            Material stickMat = FigTex.NewLit(mine, FigTex.StickChalk().Albedo, FigTex.StickChalk().Normal, 0f, 0.9f);
            Part(stickM, axis, stickMat, "ChalkStick");
            w.GlowMats.Add(stickMat);
            Mesh paperM = CachedMesh("m:paper", () => new LatheShape(new[]
            {
                new Vector2(R - 0.004f, 0.05f), new Vector2(R + 0.009f, 0.05f), new Vector2(R + 0.009f, 0.05f), new Vector2(R + 0.009f, 0.42f),
                new Vector2(R + 0.009f, 0.42f), new Vector2(R - 0.004f, 0.42f),
            }).Build(28, (u, v) => 1f + 0.03f * Mathf.Sin(u * 37f + v * 5f) * Mathf.Sin(u * 13f), "Paper"));
            FigTex.Tex2 paper = FigTex.Paper();
            Part(paperM, axis, FigTex.SharedLit("paper", Color.white, paper, 0f, 1f), "Paper");
            w.TrailBase = new Vector3(0f, 0f, 0.45f);
            w.TrailTip = new Vector3(0f, 0f, L);
            return w;
        }

        /// <summary>刀（墨）。柄・鍔（プレイヤーの色）・はばき・反った刃</summary>
        public static WeaponRig Katana(Transform pivot, Color mine)
        {
            var w = new WeaponRig();
            w.Root = new GameObject("Katana");
            w.Root.transform.SetParent(pivot, false);
            Transform axis = new GameObject("Axis").transform;
            axis.SetParent(w.Root.transform, false);
            axis.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Mesh tsukaM = CachedMesh("m:tsuka", () => new LatheShape(new[]
            {
                new Vector2(0f, -0.09f), new Vector2(0.05f, -0.09f), new Vector2(0.062f, -0.08f), new Vector2(0.06f, 0.1f),
                new Vector2(0.064f, 0.28f), new Vector2(0f, 0.28f),
            }).Build(20, (u, v) => 1f - 0.18f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)), "Tsuka"));
            FigTex.Tex2 tsuka = FigTex.Tsuka();
            Part(tsukaM, axis, FigTex.SharedLit("tsuka", Color.white, tsuka, 0f, 1f), "Tsuka");
            Mesh capM = CachedMesh("m:kashira", () => LatheCylinder(0.058f, 0.03f, 16));
            GameObject kashira = Part(capM, axis, Prim.Pbr(FigTex.C(0x2a2622), 0.6f, 0.8f), "Kashira");
            kashira.transform.localPosition = new Vector3(0f, -0.095f, 0f);
            kashira.transform.localScale = new Vector3(1f, 1f, 0.82f);
            Mesh tsubaM = CachedMesh("m:tsuba", () => LatheCylinder(0.15f, 0.035f, 32));
            Material tsubaMat = FigTex.NewLit(new Color(mine.r * 0.85f, mine.g * 0.85f, mine.b * 0.85f, 1f), null, null, 0.75f, 1f, 0.62f);
            GameObject tsuba = Part(tsubaM, axis, tsubaMat, "Tsuba");
            tsuba.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            tsuba.transform.localScale = new Vector3(1f, 1f, 0.85f);
            w.GlowMats.Add(tsubaMat);
            Mesh habakiM = CachedMesh("m:habaki", () => LatheCylinder(0.042f, 0.06f, 12));
            GameObject habaki = Part(habakiM, axis, Prim.Pbr(FigTex.C(0xc9a35a), 0.7f, 1f), "Habaki");
            habaki.transform.localPosition = new Vector3(0f, 0.345f, 0f);
            habaki.transform.localScale = new Vector3(0.55f, 1f, 1.5f);
            Mesh bladeM = CachedMesh("m:blade", () => FigMesh.Blade(1.45f, 0.115f, 0.034f, 0.07f, "Blade"));
            FigTex.Tex2 blade = FigTex.Blade();
            Material bladeMat = FigTex.NewLit(Color.white, blade.Albedo, blade.Normal, 1f, 0.6f);
            GameObject bl = Part(bladeM, w.Root.transform, bladeMat, "Blade");
            bl.transform.localPosition = new Vector3(0f, 0.0f, 0.31f);
            bl.transform.localRotation = Quaternion.Euler(-2f, 0f, 0f);
            w.GlowMats.Add(bladeMat);
            w.TrailBase = new Vector3(0f, 0f, 0.5f);
            w.TrailTip = new Vector3(0f, 0.08f, 1.75f);
            return w;
        }

        /// <summary>
        /// 弓（弓使い）：木の弧（上下に長く、前（+z）にふくらむ）・プレイヤーの色の布を巻いた握りと先・弦。
        /// Web 版の位置：pivot の前 0.35 に弦、半径 0.75 の半円
        /// </summary>
        public static WeaponRig Bow(Transform pivot, Color mine)
        {
            var w = new WeaponRig();
            w.Root = new GameObject("Bow");
            w.Root.transform.SetParent(pivot, false);
            w.Root.transform.localPosition = new Vector3(0f, 0f, ViewConfig.BOW_Z);
            const int N = 41;
            float R = ViewConfig.BOW_R;
            var path = new Vector3[N];
            var rad = new float[N];
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                float a = t * Mathf.PI;
                float y = Mathf.Cos(a) * R;
                float z = Mathf.Sin(a) * R * 0.86f;
                // 先が少し前へ反る（リカーブ）
                float tip = Mathf.Max(0f, Mathf.Abs(t - 0.5f) * 2f - 0.82f) / 0.18f;
                z += tip * tip * 0.1f;
                y *= 1f + tip * 0.03f;
                path[i] = new Vector3(0f, y, z);
                float mid = 1f - Mathf.Abs(t - 0.5f) * 2f;
                rad[i] = Mathf.Lerp(0.026f, 0.058f, Mathf.Pow(mid, 0.7f));
            }
            Mesh limbM = CachedMesh("m:bowLimb", () => FigMesh.Tube(path, rad, 12, Vector3.right, 1.3f, true, "BowLimb"));
            FigTex.Tex2 wood = FigTex.Wood();
            Part(limbM, w.Root.transform, FigTex.SharedLit("wood", Color.white, wood, 0f, 1f), "Limb");
            // 布を巻いたところ（握りと両はし）
            FigTex.Tex2 wrap = FigTex.Wrap();
            Material wrapMat = FigTex.NewLit(mine, wrap.Albedo, wrap.Normal, 0f, 1f);
            w.GlowMats.Add(wrapMat);
            int[][] spans = { new[] { 17, 23 }, new[] { 2, 4 }, new[] { 36, 38 } };
            for (int s = 0; s < spans.Length; s++)
            {
                int a = spans[s][0], b = spans[s][1];
                var pp = new Vector3[b - a + 1];
                var rr = new float[b - a + 1];
                for (int i = a; i <= b; i++) { pp[i - a] = path[i]; rr[i - a] = rad[i] + 0.011f; }
                Mesh wm = FigMesh.Tube(pp, rr, 12, Vector3.right, 1.3f, true, "BowWrap");
                Part(wm, w.Root.transform, wrapMat, "Wrap");
            }
            // 房（握りの下にさがる小さな飾り）
            Mesh tasM = FigMesh.Tube(new[] { path[24] + new Vector3(0f, 0f, 0.02f), path[24] + new Vector3(0f, -0.12f, 0.03f), path[24] + new Vector3(0f, -0.2f, 0.02f) },
                new[] { 0.016f, 0.02f, 0.006f }, 8, Vector3.right, 1f, true, "Tassel");
            Part(tasM, w.Root.transform, wrapMat, "Tassel", false);
            // 弦（上の先 → 矢をつがえる点 → 下の先。毎コマ形を合わせる）
            w.TipTop = path[1];
            w.TipBottom = path[N - 2];
            Mesh strM = CachedMesh("m:string", () => FigMesh.Tube(new[] { Vector3.zero, new Vector3(0f, 1f, 0f) }, new[] { ViewConfig.BOW_STRING_R * 0.8f, ViewConfig.BOW_STRING_R * 0.8f }, 6, Vector3.right, 1f, false, "String"));
            Material strMat = Prim.Pbr(FigTex.C(0xece6d6), 0.35f, 0f);
            w.StringTop = Part(strM, w.Root.transform, strMat, "StringTop", false).transform;
            w.StringBottom = Part(strM, w.Root.transform, strMat, "StringBottom", false).transform;
            w.TrailBase = new Vector3(0f, 0f, 0.4f);
            w.TrailTip = new Vector3(0f, 0f, ViewConfig.BOW_Z + R * 0.86f);
            return w;
        }

        /// <summary>弓の弦を、つがえる点 nock（弓のローカル）に合わせる</summary>
        public static void PoseString(WeaponRig w, Vector3 nock)
        {
            Place(w.StringTop, w.TipTop, nock);
            Place(w.StringBottom, nock, w.TipBottom);
        }

        private static void Place(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float l = d.magnitude;
            t.localPosition = a;
            t.localRotation = l > 1e-5f ? Quaternion.FromToRotation(Vector3.up, d / l) : Quaternion.identity;
            t.localScale = new Vector3(1f, Mathf.Max(1e-4f, l), 1f);
        }
    }
}
