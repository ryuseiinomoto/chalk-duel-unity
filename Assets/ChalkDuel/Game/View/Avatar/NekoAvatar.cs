using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;
using UniVRM10;

namespace ChalkDuel.Game.View.Avatar
{
    /// <summary>
    /// スキン「ねこ耳パーカー」（Web 版 avatar-src/avatar.js の写し）。VRM のモデル（VRM1_Constraint_Twist_Sample (c) 2022 pixiv Inc.、VRM Public License 1.0）。
    /// モデルは UniVRM がエディタで prefab にしたもの（Art/Avatar/Resources/Avatar/girl.vrm）を Resources から読む。
    ///
    /// 作るのはスキンを初めて使うときの1回だけ（FighterView が呼ぶ）。中身：
    /// - 色（Web 版 LOOKS[0]）：髪・まゆ・ひとみの絵を塗りかえる（recolor）。顔つき「強気」（FACE）
    /// - 眼帯とねこ耳（vrm-stage の小物）、パーカーと厚底ぐつ（NekoOutfit）。元の上着とくつは隠す
    /// - ふとももを少し太く。右手はチョークをにぎる形
    /// 毎コマ（Sync）：Web 版 sync(f, now) の動き（立ち・走る・ジャンプ・ダッシュ・ため・のけぞる・振る・倒れる、腰の高さ、顔）。
    /// 骨は three-vrm の「正規化した骨」と同じ考え方で回す（休みの形で全部の骨の向きがそろっているとみなした回転を、元の骨に直す）。
    /// 時間はゲームの時間（ゆっくり再生とヒットストップで止まる）。ばね骨（髪・服）も同じ時間で動かす（NekoSpring）。
    /// 毎コマの new はしない。
    /// </summary>
    public sealed class NekoAvatar
    {
        public const string ResourcePath = "Avatar/girl";
        /// <summary>ゲームの中での身長（avatar.js の WORLD_HEIGHT。チョーク人形とほぼ同じ）</summary>
        public const float WORLD_HEIGHT = 2.45f;

        // 見た目（avatar.js の LOOKS[0]。自分＝「廃墟の街」そのまま）
        private const uint HAIR = 0xc9693a, EYE = 0x74b8ff, HOODIE = 0x15161b, EMBLEM = 0xff8a1f, KICK = 0x15161b, LED = 0x35e0ff;

        /// <summary>モデルとパーカーなど全部（fig の子。大きさは WORLD_HEIGHT に合わせる）</summary>
        public readonly GameObject Root;
        /// <summary>武器を持つ点（右手の骨の子。大きさはゲームの単位、向きは休みの形のモデルの向き）</summary>
        public readonly Transform Grip;

        private readonly Transform model;
        private readonly Vrm10Instance vrm;
        private readonly NekoSpringRuntime spring;
        private readonly float scale;

        // ---- 骨 ----
        private const int HIPS = 0, SPINE = 1, CHEST = 2, UCHEST = 3, NECK = 4, HEAD = 5, LSH = 6, RSH = 7, LUA = 8, RUA = 9,
            LLA = 10, RLA = 11, LH = 12, RH = 13, LUL = 14, RUL = 15, LLL = 16, RLL = 17, LF = 18, RF = 19, NB = 20;
        private static readonly HumanBodyBones[] BoneIds =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };
        private readonly Transform[] bones = new Transform[NB];
        private readonly Quaternion[] restLocal = new Quaternion[NB];
        private readonly Quaternion[] parentRest = new Quaternion[NB];   // 親の休みの向き（モデルの空間）
        private readonly Quaternion[] parentRestInv = new Quaternion[NB];
        private readonly float[] P = new float[NB * 3];   // 目ざす回転（three.js の座標の XYZ オイラー角、正規化した骨のローカル）
        private readonly float[] cur = new float[NB * 3];
        private Vector3 hipsRestPos;
        private float L1, L2;

        // ---- 状態（avatar.js の st）----
        private float t, hipY, blink;
        private float faceAngry, faceSurprised, faceBlink;
        private bool first = true;
        private float lastX, lastZ;
        private readonly System.Random rng = new System.Random(4242);

        // ---- 動きの手ざわり（見た目だけ。ルールの数値・当たりは変えない）----
        private float prevSwing;          // 前のコマの f.Swing（振り終わりを知る）
        private int followCombo;          // 振りぬいたあとの残りの形（どの段の振りか）
        private float followT;            // 振りぬいたあとの残りの時間
        private float airT;               // 空中にいる時間（とびあがりの伸び・宙返りの丸まりに使う）
        private bool prevGround = true;
        private float landK;              // 着地の沈み（0〜1、すぐ沈んでゆっくり戻る）
        private float prevVelY;
        private const float FOLLOW_TIME = 0.2f;   // 振りぬいたあと、その形を残す秒（入力は止めない。つぎの振りがすぐ上書きする）
        private const float TAKEOFF_TIME = 0.14f; // とびあがりで体がのびきる秒
        private const float LAND_TIME = 0.24f;    // 着地で沈んで戻る秒
        private bool followShot;          // 振りぬいたのが矢か（矢はフォロースルーなし）
        private float flipT = -1f;        // 大ジャンプの前宙の経過（-1 = していない）
        private bool prevBig;

        // ---- 当たったときの光 ----
        private readonly List<Material> mats = new List<Material>();
        private readonly List<Color> baseEmission = new List<Color>();
        private float lastFlash = -1f;

        // ---- 塗料（体の骨に付ける小さな塗料のかたまり。使い回し）----
        private const int PaintPool = 32;
        private readonly Transform[] blobs = new Transform[PaintPool];
        private readonly MeshRenderer[] blobR = new MeshRenderer[PaintPool];
        private readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        private int nextBlob;
        private readonly List<Capsule> caps = new List<Capsule>();

        private struct Capsule
        {
            public Transform T;       // ついていく骨
            public Vector3 A, B;      // 骨のローカルの両はし
            public float R;           // 半径（モデルの単位）
        }

        // 表情の名前（ExpressionKey.Angry などは呼ぶたびに作るので、1回だけ作っておく）
        private static readonly ExpressionKey KeyAngry = ExpressionKey.Angry, KeySurprised = ExpressionKey.Surprised, KeyBlink = ExpressionKey.Blink;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>モデルを読んで作る。読めなかったら null（チョーク人形のまま遊べる。Web 版と同じ）</summary>
        public static NekoAvatar Create(Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null || prefab.GetComponent<Vrm10Instance>() == null)
            {
                Debug.LogWarning("[ChalkDuel] ねこ耳パーカーのモデル（Resources/" + ResourcePath + "）を読めない。チョーク人形のまま続ける");
                return null;
            }
            return new NekoAvatar(parent, prefab);
        }

        private NekoAvatar(Transform parent, GameObject prefab)
        {
            Root = new GameObject("Neko");
            Root.transform.SetParent(parent, false);
            GameObject inst = Object.Instantiate(prefab, Root.transform, false);
            inst.name = "girl";
            model = inst.transform;
            vrm = inst.GetComponent<Vrm10Instance>();
            vrm.UpdateType = Vrm10Instance.UpdateTypes.None; // Process は Sync から呼ぶ（骨を決めたあとに、ゲームの時間で）
            var hum = vrm.Humanoid;
            System.Func<HumanBodyBones, Transform> bone = b => hum != null ? hum.GetBoneTransform(b) : null;

            // ---- 色（材質は写して使う。prefab の材質を変えるとエディタではファイルまで変わるため）----
            Material clothTemplate = null;
            Color hair = NekoColor.Hex(HAIR);
            Color brow = (hair.linear * 0.62f).gamma;
            var faceMeshes = new List<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // 腕をふり上げたときなどに画面のはしで消えないよう、見えるかを決める箱を少し大きくする（毎コマ計り直す updateWhenOffscreen は重いので使わない）
                Bounds lb = r.localBounds;
                r.localBounds = new Bounds(lb.center, lb.size * 1.5f);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                Material[] src = r.sharedMaterials;
                var keep = new List<int>();
                var outM = new List<Material>();
                for (int i = 0; i < src.Length; i++)
                {
                    Material m0 = src[i];
                    string n = m0 != null ? m0.name : "";
                    if (n.IndexOf("Tops", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Shoes", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (clothTemplate == null && n.IndexOf("Tops", System.StringComparison.OrdinalIgnoreCase) >= 0) clothTemplate = m0;
                        continue; // パーカーとくつで隠す（下で形から除く）
                    }
                    var m = new Material(m0) { name = n };
                    string part = n.IndexOf("Brow", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "brow"
                        : n.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "hair"
                        : n.IndexOf("Iris", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "eye" : null;
                    if (part != null)
                    {
                        Color hex = part == "brow" ? brow : part == "hair" ? hair : NekoColor.Hex(EYE);
                        Texture2D made = NekoTex.Recolor(m.GetTexture("_MainTex"), hex, part == "eye" ? 0.22f : part == "hair" ? 0.56f : 0.7f);
                        if (made != null)
                        {
                            m.SetTexture("_MainTex", made);
                            m.SetTexture("_ShadeTex", made);
                            m.SetColor("_Color", Color.white);
                            if (part != "brow") m.SetColor("_ShadeColor", NekoColor.Hex(0xb4b9d2));
                        }
                    }
                    Tune(m);
                    keep.Add(i);
                    outM.Add(m);
                    mats.Add(m);
                }
                if (keep.Count < src.Length) r.sharedMesh = DropSubmeshes(r.sharedMesh, keep);
                r.sharedMaterials = outM.ToArray();
                if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) faceMeshes.Add(r);
            }
            if (clothTemplate == null) clothTemplate = mats.Count > 0 ? mats[0] : null;
            // 顔つき「強気」（モデルの顔の形をまぜる。表情（Expression）が使わない形なので、1回決めればよい）
            foreach (SkinnedMeshRenderer r in faceMeshes)
            {
                Mesh mesh = r.sharedMesh;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string n = mesh.GetBlendShapeName(i);
                    if (n.EndsWith("Fcl_BRW_Angry")) r.SetBlendShapeWeight(i, 52f);
                    else if (n.EndsWith("Fcl_EYE_Angry")) r.SetBlendShapeWeight(i, 45f);
                    else if (n.EndsWith("Fcl_MTH_Up")) r.SetBlendShapeWeight(i, 32f);
                }
            }

            // ---- 大きさ ----
            Transform head = bone(HumanBodyBones.Head);
            float height = head != null ? model.InverseTransformPoint(head.position).y + 0.16f : 1.5f;
            float u = height / 1.55f;
            scale = WORLD_HEIGHT / height;

            // ---- 眼帯とねこ耳 ----
            if (head != null)
            {
                Material clone(Color c) { var m = NewToon(clothTemplate, c); return m; }
                BuildHeadProps(inst, head, u, clone, hair);
            }

            // ---- パーカーと厚底ぐつ ----
            var outfit = new NekoOutfit(model, vrm, bone, clothTemplate);
            outfit.Build(height, NekoColor.Hex(HOODIE), NekoColor.Hex(EMBLEM), NekoColor.Hex(KICK));
            foreach (Material m in outfit.Materials) { Tune(m); mats.Add(m); }

            // ---- 骨（休みの形をおぼえる）----
            for (int i = 0; i < NB; i++)
            {
                Transform b = bone(BoneIds[i]);
                bones[i] = b;
                if (b == null) continue;
                restLocal[i] = b.localRotation;
                parentRest[i] = Quaternion.Inverse(model.rotation) * b.parent.rotation;
                parentRestInv[i] = Quaternion.Inverse(parentRest[i]);
            }
            if (bones[HIPS] != null) hipsRestPos = bones[HIPS].localPosition;
            Vector3 pUL = Pos(LUL), pLL = Pos(LLL), pF = Pos(LF);
            L1 = bones[LUL] != null && bones[LLL] != null ? Vector3.Distance(pUL, pLL) : 0.4f;
            L2 = bones[LLL] != null && bones[LF] != null ? Vector3.Distance(pLL, pF) : 0.4f;
            BuildCapsules(bone);

            // 指：左は軽く、右はチョークをにぎる（1回だけ）
            Curl(bone, false, 0.45f);
            Curl(bone, true, 1.25f);

            // チョーク（武器）をにぎる場所（avatar.js の grip。手の骨の、休みの形のモデルの向きの空間）
            Grip = new GameObject("Grip").transform;
            Transform rh = bones[RH];
            if (rh != null)
            {
                Grip.SetParent(rh, false);
                Grip.localRotation = Quaternion.Inverse(rh.rotation) * model.rotation;
                Grip.localPosition = Quaternion.Inverse(rh.rotation) * model.rotation * (new Vector3(0.075f, -0.012f, 0.012f) * u);
            }
            else Grip.SetParent(Root.transform, false);

            // ---- ばね骨（Runtime をここで作る。休みの形・パーカーの当たりを足したあと）----
            // 大きさを先に決める（ばね骨は作ったときの世界の長さをおぼえるため）
            Root.transform.localScale = Vector3.one * scale;
            Grip.localScale = Vector3.one / scale; // 武器はゲームの単位のまま
            var prov = inst.AddComponent<NekoSpringProvider>();
            spring = prov.Spring;
            Vrm10Runtime rt = vrm.Runtime;
            rt.SpringBone.SetModelLevel(model, new UniGLTF.SpringBoneJobs.Blittables.BlittableModelLevel(default, false, true));

            // ふとももを少し太く（vrm-stage と同じ。パーカーを作ったあと）
            ThickThigh(bone, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg);
            ThickThigh(bone, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg);

            foreach (Material m in mats) baseEmission.Add(m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black);
            BuildPaintPool();
            blink = 2f + (float)rng.NextDouble() * 3f;
            t = (float)rng.NextDouble() * 10f;
        }

        private Vector3 Pos(int i)
        {
            return bones[i] != null ? model.InverseTransformPoint(bones[i].position) : Vector3.zero;
        }

        private static void ThickThigh(System.Func<HumanBodyBones, Transform> bone, HumanBodyBones up, HumanBodyBones lo)
        {
            Transform a = bone(up), b = bone(lo);
            if (a != null) a.localScale = new Vector3(1.12f, 1f, 1.12f);
            if (b != null) b.localScale = new Vector3(1f / 1.12f, 1f, 1f / 1.12f);
        }

        /// <summary>
        /// 写した材質を、本物らしい教室の光（リニア・ACES・ブルーム）で浮かないように少し直す。
        /// 輪郭線は描かない（Web 版と同じ。URP では輪郭線の描画を足していないので、もともと出ない）。
        /// ふちの光（リム）を少し足して、暗い黒板の前でも形が分かるようにする（キーワードは変えない）
        /// </summary>
        private static void Tune(Material m)
        {
            // トゥーンの色は「光の強さ × 色」なので、教室の強い日ざし（SUN_LUX 2.6）では白くとぶ。色を LIGHT_FIT（リニア）倍にして、
            // Web 版（光の強さ 1 くらい）と同じくらいの明るさにする（光る色はそのまま）
            if (m.HasProperty("_Color")) m.SetColor("_Color", Fit(m.GetColor("_Color")));
            if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", Fit(m.GetColor("_ShadeColor")));
            if (m.HasProperty("_RimColor"))
            {
                m.SetColor("_RimColor", new Color(0.22f, 0.21f, 0.2f, 1f));
                m.SetFloat("_RimFresnelPower", 4f);
                m.SetFloat("_RimLift", 0.05f);
                m.SetFloat("_RimLightingMix", 0.6f);
            }
            if (m.HasProperty("_GiEqualization")) m.SetFloat("_GiEqualization", 0.6f);
            // 画面の SSAO（ChalkDuel-URP_Renderer、AfterOpaque・2 サンプル）は、トゥーンのなめらかな肌の上ではざらざらの点になる。
            // 不透明のまま、不透明のあと（SSAO を合わせたあと）に描く順にして、SSAO がかからないようにする（深さは書く。影は落とす・受ける）
            m.renderQueue = RENDER_QUEUE;
        }

        /// <summary>モデル・パーカーなどを描く順（不透明のあと。2501 から透明の順。半透明の効果より先に描く）</summary>
        public const int RENDER_QUEUE = 2501;

        /// <summary>トゥーンの色を教室の光に合わせる倍率（リニアの値にかける）</summary>
        public const float LIGHT_FIT = 0.42f;

        private static Color Fit(Color c)
        {
            Color l = c.linear;
            return new Color(l.r * LIGHT_FIT, l.g * LIGHT_FIT, l.b * LIGHT_FIT, 1f).gamma;
        }

        private static Material NewToon(Material template, Color c)
        {
            var m = new Material(template) { name = "NekoProp" };
            m.SetTexture("_MainTex", NekoTex.White());
            m.SetTexture("_ShadeTex", NekoTex.White());
            m.SetColor("_Color", c);
            Color lin = c.linear;
            m.SetColor("_ShadeColor", new Color(lin.r * 0.7f, lin.g * 0.7f, lin.b * 0.74f, 1f).gamma);
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        /// <summary>形から、隠す材質の部分（submesh）を除いた写しを作る（ブレンドシェイプと骨の重みはそのまま）</summary>
        private static Mesh DropSubmeshes(Mesh src, List<int> keep)
        {
            Mesh m = Object.Instantiate(src);
            m.name = src.name + "_neko";
            var tris = new List<int[]>();
            for (int i = 0; i < keep.Count; i++) tris.Add(src.GetTriangles(keep[i]));
            m.subMeshCount = keep.Count;
            for (int i = 0; i < keep.Count; i++) m.SetTriangles(tris[i], i, false);
            m.RecalculateBounds();
            return m;
        }

        // ================= 眼帯とねこ耳（avatar.js の build の小物）=================

        private void BuildHeadProps(GameObject inst, Transform head, float u, System.Func<Color, Material> toon, Color hair)
        {
            // 左目のひとみの位置（頭から見た場所。three.js の座標）
            Vector3 headAt = Q(model.InverseTransformPoint(head.position));
            Vector3 sum = Vector3.zero;
            int n = 0;
            float front = float.NegativeInfinity;
            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = r.sharedMesh;
                if (mesh == null) continue;
                Material[] ms = r.sharedMaterials;
                Vector3[] verts = null;
                for (int s = 0; s < mesh.subMeshCount && s < ms.Length; s++)
                {
                    if (ms[s] == null || ms[s].name.IndexOf("Iris", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (verts == null) verts = mesh.vertices;
                    int[] tri = mesh.GetTriangles(s);
                    Matrix4x4 toModel = model.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    for (int i = 0; i < tri.Length; i++)
                    {
                        Vector3 v = Q(toModel.MultiplyPoint3x4(verts[tri[i]]));
                        if (v.x <= headAt.x) continue;
                        sum += v;
                        n++;
                        if (v.z > front) front = v.z;
                    }
                }
            }
            Vector3 e = n > 0 ? (new Vector3(sum.x / n, sum.y / n, front) - headAt) / u : new Vector3(0.032f, 0.066f, 0.078f);

            Material patchMat = toon(NekoColor.Hex(0x15161b));
            Material ledMat = toon(Color.black);
            ledMat.SetColor("_EmissionColor", NekoColor.Hex(LED)); // 光る（Web 版は MeshBasicMaterial）
            ledMat.renderQueue = RENDER_QUEUE;
            Material furMat = toon(hair);
            Material innerMat = toon(NekoColor.Hex(0xffc2d6));
            Tune(patchMat); Tune(furMat); Tune(innerMat);
            mats.Add(patchMat); mats.Add(ledMat); mats.Add(furMat); mats.Add(innerMat);

            var patch = new Geo();
            var led = new Geo();
            var fur = new Geo();
            var inner = new Geo();
            Matrix4x4 padM = Geo.Trs(new Vector3(e.x + 0.002f, e.y, e.z + 0.011f), new Vector3(0f, 0.3f, 0f), Vector3.one);
            patch.Add(Geo.Cylinder(1f, 1f, 1f, 24, false).Apply(padM * Geo.Trs(Vector3.zero, new Vector3(Mathf.PI / 2f, 0f, 0f), new Vector3(0.029f, 0.005f, 0.023f))));
            led.Add(Geo.Box(0.026f, 0.0022f, 0.002f).Apply(padM * Matrix4x4.Translate(new Vector3(0f, -0.0135f, 0.003f))));
            float rr = Mathf.Sqrt(e.x * e.x + (e.z + 0.011f) * (e.z + 0.011f)) + 0.001f;
            Matrix4x4 holder = Geo.Trs(new Vector3(0f, e.y + Mathf.Tan(0.6f) * (e.x + 0.002f), 0f), new Vector3(0f, 0f, -0.6f), Vector3.one * (rr / 0.1f));
            patch.Add(Geo.Torus(0.1f, 0.0026f, 5, 40).Apply(holder * Geo.Trs(Vector3.zero, new Vector3(Mathf.PI / 2f, 0f, 0f), Vector3.one)));
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                Matrix4x4 ear = Geo.Trs(new Vector3(sgn * 0.066f, 0.2f, 0f), new Vector3(0f, Mathf.PI / 4f, -sgn * 0.38f), Vector3.one);
                fur.Add(Geo.Cone(0.04f, 0.085f, 4).Apply(ear * Geo.Trs(Vector3.zero, Vector3.zero, new Vector3(1f, 1f, 0.55f))));
                inner.Add(Geo.Cone(0.024f, 0.055f, 4).Apply(ear * Geo.Trs(new Vector3(0f, -0.008f, 0.014f), Vector3.zero, new Vector3(1f, 1f, 0.5f))));
            }
            // 頭の骨の子に、休みの形のモデルの向きで置く（three-vrm の正規化した頭の骨と同じ）
            var holderT = new GameObject("NekoHeadProps").transform;
            holderT.SetParent(head, false);
            holderT.localRotation = Quaternion.Inverse(head.rotation) * model.rotation;
            holderT.localPosition = Vector3.zero;
            holderT.localScale = Vector3.one * u;
            AddMesh(holderT, patch, patchMat, "EyePatch");
            AddMesh(holderT, led, ledMat, "EyePatchLed");
            AddMesh(holderT, fur, furMat, "CatEars");
            AddMesh(holderT, inner, innerMat, "CatEarsInner");
        }

        private static void AddMesh(Transform parent, Geo g, Material mat, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        /// <summary>Unity の座標 → three.js の座標（x を反転）</summary>
        private static Vector3 Q(Vector3 p) { return new Vector3(-p.x, p.y, p.z); }

        // ================= 骨を回す =================

        /// <summary>
        /// three.js の座標の XYZ オイラー角（正規化した骨のローカル）を、Unity の元の骨の localRotation にする。
        /// x を反転した世界では、x まわりはそのまま、y と z まわりは逆回りになる。
        /// 元の骨 = 親の休みの向きの逆 × 回転 × 親の休みの向き × 休みのローカル（three-vrm の VRMHumanoidRig と同じ式）
        /// </summary>
        private static Quaternion Rot(float x, float y, float z)
        {
            return Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-z * Mathf.Rad2Deg, Vector3.forward);
        }

        private void Curl(System.Func<HumanBodyBones, Transform> bone, bool right, float amt)
        {
            float sgn = right ? 1f : -1f;
            string[] fingers = { "Index", "Middle", "Ring", "Little" };
            for (int i = 0; i < 4; i++)
            {
                float c = amt * (0.75f + 0.13f * i);
                // 先から根元の順に回す（式は親の休みの向きを使うので、親を先に回さない）
                Finger(bone, (right ? "Right" : "Left") + fingers[i] + "Distal", sgn * c * 0.7f);
                Finger(bone, (right ? "Right" : "Left") + fingers[i] + "Intermediate", sgn * c * 1.1f);
                Finger(bone, (right ? "Right" : "Left") + fingers[i] + "Proximal", sgn * c * 1f);
            }
            Transform th;
            HumanBodyBones tb;
            if (System.Enum.TryParse((right ? "Right" : "Left") + "ThumbProximal", out tb) && (th = bone(tb)) != null)
                SetRawModel(th, Rot(0f, sgn * 0.22f * amt, 0f));
        }

        private void Finger(System.Func<HumanBodyBones, Transform> bone, string name, float z)
        {
            HumanBodyBones b;
            if (!System.Enum.TryParse(name, out b)) return;
            Transform t = bone(b);
            if (t != null) SetRawModel(t, Rot(0f, 0f, z));
        }

        private void SetRawModel(Transform b, Quaternion q)
        {
            Quaternion pr = Quaternion.Inverse(model.rotation) * b.parent.rotation;
            b.localRotation = Quaternion.Inverse(pr) * q * pr * b.localRotation;
        }

        private void Set(int k, float x, float y, float z)
        {
            P[k * 3] = x;
            P[k * 3 + 1] = y;
            P[k * 3 + 2] = z;
        }

        /// <summary>目ざす回転を (x, y, z) へ w だけ寄せる（w = 1 で Set と同じ）</summary>
        private void Mix(int k, float x, float y, float z, float w)
        {
            int o = k * 3;
            P[o] += (x - P[o]) * w;
            P[o + 1] += (y - P[o + 1]) * w;
            P[o + 2] += (z - P[o + 2]) * w;
        }

        /// <summary>
        /// 斬りの形。e = 振りの進み（MotionFeel.Slash：-0.14 で引き、1.12 で行き過ぎ、1 で振りぬき）。w = 今の形へ寄せる重み。
        /// 横なぎ：腰 → 背骨 → 胸の順に大きく回し（体のうねり）、頭は相手を見たまま残す。前の足へ踏みこんで体重をのせる。
        /// 振りおろし：一瞬胸をそらせて腕を高く引き、胸を丸めながら深く沈んで振りおろす
        /// </summary>
        private void SlashPose(int combo, float e, float w)
        {
            float s = Mathf.Clamp01(e);                       // 振りぬいた量（踏みこみ・体重の移り）
            if (combo == 2)
            {
                Mix(HIPS, 0.04f + 0.28f * s, 0f, 0f, w);
                Mix(SPINE, 0.05f + 0.12f * s, 0f, 0f, w);
                Mix(CHEST, -0.3f + 0.8f * e, 0f, 0f, w);
                Mix(HEAD, -0.04f - 0.3f * s, 0f, 0f, w);
                Mix(RUA, -0.7f + 2.3f * e, 0.2f, -1.25f, w);
                Mix(RLA, 0f, 0.9f - 0.8f * e, 0f, w);
                Mix(RH, -0.3f + 0.9f * e, 0f, 0f, w);
                Mix(LUA, 0.4f - 0.5f * s, 0f, -1.0f + 0.2f * s, w);
                Mix(LUL, -0.34f - 0.7f * s, 0.3f - 0.1f * s, 0.08f, w);
                Mix(LLL, 0.46f + 0.75f * s, 0f, 0f, w);
                Mix(LF, -0.12f - 0.1f * s, 0f, 0f, w);
                Mix(RUL, 0.16f + 0.35f * s, 0.18f, -0.08f, w);
                Mix(RLL, 0.3f + 0.55f * s, 0f, 0f, w);
                Mix(RF, -0.4f - 0.15f * s, 0f, 0f, w);
                return;
            }
            float d = combo == 1 ? 1f - e : e;
            float hy = -0.18f + 0.36f * d, sy = -0.25f + 0.5f * d, cy = -0.4f + 0.8f * d;
            float body = hy + sy + cy;                        // 胸までで回った量（頭はこれを打ち消して相手を見る）
            Mix(HIPS, 0.04f + 0.16f * s, hy, 0f, w);
            Mix(SPINE, 0.05f, sy, 0f, w);
            Mix(CHEST, 0.08f + 0.06f * s, cy, 0f, w);
            Mix(NECK, 0.02f, -body * 0.35f, 0f, w);
            Mix(HEAD, -0.04f, -body * 0.45f, 0f, w);
            Mix(RUA, 0f, -0.25f + 2.0f * d, 0.2f, w);
            Mix(RLA, 0f, 0.25f + 0.3f * (1f - s), 0f, w);
            Mix(RH, 0f, 0.2f, 0f, w);
            Mix(LUA, 0.5f - 0.6f * d, 0f, -1.1f, w);
            Mix(LUL, -0.34f - 0.55f * s, 0.3f - 0.15f * s, 0.08f, w);
            Mix(LLL, 0.46f + 0.35f * s, 0f, 0f, w);
            Mix(LF, -0.12f + 0.2f * s, 0f, 0f, w);
            Mix(RUL, 0.16f + 0.4f * s, 0.18f, -0.08f, w);
            Mix(RLL, 0.3f + 0.15f * s, 0f, 0f, w);
            Mix(RF, -0.4f - 0.1f * s, 0f, 0f, w);
        }

        // ================= 毎コマ（avatar.js の sync）=================

        /// <summary>
        /// f = ゲームのキャラの状態。dt = 見た目のゲームの時間（ゆっくり再生をかけた秒。ヒットストップと一時停止では 0）。
        /// warp = 場所が飛んだ（ラウンドのはじめなど）。FighterView が体の位置と向きを決めたあとに呼ぶ
        /// </summary>
        public void Sync(Fighter f, float dt, bool warp)
        {
            dt = Mathf.Clamp(dt, 0f, 0.05f);
            t += dt;
            System.Array.Clear(P, 0, P.Length);
            float speed = Mathf.Sqrt(f.Vel.x * f.Vel.x + f.Vel.z * f.Vel.z);
            float b = Mathf.Sin(t * 1.6f) * 0.016f; // 息
            float rate = 16f;
            float hipDrop = 0f;
            bool ground = true;
            if (warp)
            {
                // ラウンドのはじめなど：前の動き（着地の沈み・振りの残り・前宙）を持ちこさない
                followT = 0f;
                landK = 0f;
                flipT = -1f;
                prevSwing = f.Swing;
                prevGround = f.OnGround;
                prevBig = f.BigJump;
                prevVelY = f.Vel.y;
            }
            airT = f.OnGround ? 0f : airT + dt;
            if (f.BigJump && !prevBig) flipT = 0f;
            prevBig = f.BigJump;
            if (flipT >= 0f)
            {
                flipT += dt;
                if (flipT > MotionFeel.BIG_FLIP_TIME || f.OnGround || f.Ko) flipT = -1f;
            }

            // 立ち（かまえ）
            Set(HIPS, 0.04f, 0f, 0f);
            Set(SPINE, b + 0.03f, -0.06f, 0f);
            Set(CHEST, b * 1.5f + 0.03f, -0.08f, 0f);
            Set(NECK, 0.02f, 0.04f, 0f);
            Set(HEAD, -0.04f, 0.1f, 0f);
            Set(LSH, 0f, 0f, -0.03f - b * 0.6f);
            Set(RSH, 0f, 0f, 0.03f + b * 0.6f);
            Set(LUA, 0.1f, -0.1f, -1.12f - b * 0.5f);
            Set(LLA, 0f, -0.75f, 0f);
            Set(LH, 0f, 0f, -0.1f);
            Set(RUA, -0.3f, 0.2f, 1.05f + b * 0.5f);
            Set(RLA, 0f, 1.0f, 0f);
            Set(RH, -1.1f, 0f, 0f);
            Set(LUL, -0.34f, 0.3f, 0.08f);
            Set(LLL, 0.46f, 0f, 0f);
            Set(LF, -0.12f, 0f, 0f);
            Set(RUL, 0.16f, 0.18f, -0.08f);
            Set(RLL, 0.3f, 0f, 0f);
            Set(RF, -0.4f, 0f, 0f);

            if (f.Ko)
            {
                // たおれる（体ごとたおすのは FighterView）
                Set(HIPS, 0f, 0f, 0f);
                Set(SPINE, -0.1f, 0f, 0f);
                Set(CHEST, -0.1f, 0f, 0f);
                Set(HEAD, -0.25f, 0.3f, 0f);
                Set(LUA, 0f, 0f, -0.35f);
                Set(LLA, 0f, -0.3f, 0f);
                Set(RUA, 0f, 0f, 0.5f);
                Set(RLA, 0f, 0.4f, 0f);
                Set(RH, 0f, 0f, 0f);
                Set(LUL, -0.1f, 0f, 0.12f);
                Set(LLL, 0.3f, 0f, 0f);
                Set(RUL, 0f, 0f, -0.1f);
                Set(RLL, 0.1f, 0f, 0f);
                Set(LF, 0.4f, 0f, 0f);
                Set(RF, 0.4f, 0f, 0f);
                ground = false;
                rate = 9f;
            }
            else if (!f.OnGround)
            {
                // ジャンプ：上がるときはひざを引き上げ、落ちるときは足を下ろす
                float up = Mathf.Clamp(f.Vel.y / 10f, -1f, 1f);
                Set(HIPS, 0.1f - 0.12f * up, 0f, 0f);
                Set(SPINE, 0.05f, 0f, 0f);
                Set(CHEST, 0.05f, 0f, 0f);
                Set(HEAD, -0.1f + 0.15f * up, 0f, 0f);
                Set(LUL, -1.0f - 0.25f * up, 0f, 0.05f);
                Set(LLL, 1.45f + 0.2f * up, 0f, 0f);
                Set(LF, 0.5f, 0f, 0f);
                Set(RUL, 0.1f - 0.35f * up, 0f, -0.05f);
                Set(RLL, 0.75f - 0.3f * up, 0f, 0f);
                Set(RF, 0.6f, 0f, 0f);
                Set(LUA, 0.2f, -0.2f, -0.55f + 0.35f * up);
                Set(LLA, 0f, -0.5f, 0f);
                Set(RUA, -0.5f, 0.5f, 0.75f);
                Set(RLA, 0f, 1.1f, 0f);
                ground = false;
                rate = 14f;

                // 落ちるとき：着地にそなえて足を下へのばし、腕を横に広げてつり合いをとる
                float fall = Mathf.Clamp01((-f.Vel.y - 2f) / 10f);
                if (fall > 0f)
                {
                    Mix(LUL, -0.4f, 0.1f, 0.06f, fall);
                    Mix(LLL, 0.55f, 0f, 0f, fall);
                    Mix(LF, -0.05f, 0f, 0f, fall);
                    Mix(RUL, -0.05f, 0f, -0.06f, fall);
                    Mix(RLL, 0.5f, 0f, 0f, fall);
                    Mix(RF, 0f, 0f, 0f, fall);
                    Mix(LUA, 0.1f, -0.2f, -0.35f, fall);
                    Mix(HEAD, -0.2f, 0f, 0f, fall);
                }
                // とびあがり：地面をけって体がのびきる（ひざ・足首をのばし、左腕を前上へ振り上げる）
                if (f.Vel.y > 0f && airT < TAKEOFF_TIME)
                {
                    float kx = 1f - airT / TAKEOFF_TIME;
                    kx = kx * kx * (3f - 2f * kx);
                    Mix(HIPS, -0.06f, 0f, 0f, kx);
                    Mix(SPINE, -0.06f, 0f, 0f, kx);
                    Mix(CHEST, -0.1f, 0f, 0f, kx);
                    Mix(HEAD, 0.08f, 0f, 0f, kx);
                    Mix(LUL, -0.2f, 0.05f, 0.04f, kx);
                    Mix(LLL, 0.12f, 0f, 0f, kx);
                    Mix(LF, 0.75f, 0f, 0f, kx);
                    Mix(RUL, 0.3f, 0f, -0.04f, kx);
                    Mix(RLL, 0.2f, 0f, 0f, kx);
                    Mix(RF, 0.85f, 0f, 0f, kx);
                    Mix(LUA, -1.0f, -0.2f, -0.55f, kx);
                    Mix(LLA, 0f, -0.3f, 0f, kx);
                    rate = 26f;
                }
                // 大ジャンプ：前宙（体ごと回すのは FighterView）。ひざを胸に引きつけて丸まる
                if (flipT >= 0f)
                {
                    float tk = Mathf.Sin(Mathf.PI * Mathf.Clamp01(flipT / MotionFeel.BIG_FLIP_TIME));
                    Mix(HIPS, 0.55f, 0f, 0f, tk);
                    Mix(SPINE, 0.3f, 0f, 0f, tk);
                    Mix(CHEST, 0.3f, 0f, 0f, tk);
                    Mix(NECK, 0.2f, 0f, 0f, tk);
                    Mix(HEAD, 0.25f, 0f, 0f, tk);
                    Mix(LUL, -1.75f, 0.1f, 0.1f, tk);
                    Mix(LLL, 2.1f, 0f, 0f, tk);
                    Mix(LF, 0.4f, 0f, 0f, tk);
                    Mix(RUL, -1.65f, -0.1f, -0.1f, tk);
                    Mix(RLL, 2.1f, 0f, 0f, tk);
                    Mix(RF, 0.4f, 0f, 0f, tk);
                    Mix(LUA, -0.7f, -0.2f, -0.9f, tk);
                    Mix(LLA, 0f, -1.3f, 0f, tk);
                    rate = 22f;
                }
            }
            else if (f.DashT > 0f || speed > 15f)
            {
                // ダッシュ：深く前のめり、腕は後ろへ流す
                Set(HIPS, 0.75f, 0f, 0f);
                Set(SPINE, 0.1f, 0f, 0f);
                Set(CHEST, 0.05f, 0f, 0f);
                Set(NECK, -0.3f, 0f, 0f);
                Set(HEAD, -0.35f, 0f, 0f);
                Set(LUA, 1.25f, 0f, -1.1f);
                Set(LLA, 0f, -0.15f, 0f);
                Set(RUA, 1.2f, 0f, 1.1f);
                Set(RLA, 0f, 0.15f, 0f);
                Set(RH, 0f, 0f, 0f);
                Set(LUL, -1.7f, 0f, 0f);
                Set(LLL, 1.3f, 0f, 0f);
                Set(LF, -0.3f, 0f, 0f);
                Set(RUL, -0.1f, 0f, 0f);
                Set(RLL, 0.5f, 0f, 0f);
                Set(RF, 0.4f, 0f, 0f);
                rate = 30f;
            }
            else if (f.GrabStance || f.Holding)
            {
                // つかみの構え・持っている：腰を少し落として、両手を前に大きく開く（相手から見える前ぶれ。JS にない）
                float w = Mathf.Sin(t * 9f) * 0.03f;
                Set(HIPS, 0.18f, 0f, 0f);
                Set(SPINE, 0.12f, 0f, 0f);
                Set(CHEST, 0.08f, 0f, 0f);
                Set(HEAD, -0.22f, 0f, 0f);
                Set(LUL, -0.7f, 0.3f, 0.2f);
                Set(LLL, 1.0f, 0f, 0f);
                Set(LF, -0.4f, 0f, 0f);
                Set(RUL, -0.7f, -0.3f, -0.2f);
                Set(RLL, 1.0f, 0f, 0f);
                Set(RF, -0.4f, 0f, 0f);
                Set(LUA, -0.15f, -0.7f, -0.75f + w);
                Set(LLA, 0f, -0.45f, 0f);
                Set(LH, 0f, 0f, 0.2f);
                Set(RUA, -0.15f, 0.7f, 0.75f - w);
                Set(RLA, 0f, 0.45f, 0f);
                Set(RH, 0f, 0f, -0.2f);
            }
            else if (f.ChargePose)
            {
                // ため：腰を落として、チョークを両手で前にかまえる
                float w = Mathf.Sin(t * 22f) * 0.012f;
                Set(HIPS, 0.22f, 0f, 0f);
                Set(SPINE, 0.08f + w, 0f, 0f);
                Set(CHEST, 0.06f, 0f, 0f);
                Set(HEAD, -0.3f, 0f, 0f);
                Set(LUL, -0.95f, 0.35f, 0.22f);
                Set(LLL, 1.35f, 0f, 0f);
                Set(LF, -0.6f, 0f, 0f);
                Set(RUL, -0.95f, -0.35f, -0.22f);
                Set(RLL, 1.35f, 0f, 0f);
                Set(RF, -0.6f, 0f, 0f);
                Set(LUA, -0.25f, -1.05f, -0.5f + w);
                Set(LLA, 0f, -1.15f, 0f);
                Set(RUA, -0.25f, 1.05f, 0.5f - w);
                Set(RLA, 0f, 1.15f, 0f);
                Set(RH, 0.9f, 0f, 0f);
            }
            else if (speed > 0.6f)
            {
                // 走る
                float r = Mathf.Clamp01(speed / Rules.MOVE);
                float p = f.Walk;
                float s = Mathf.Sin(p), c = Mathf.Cos(p);
                Set(HIPS, 0.06f + 0.24f * r, 0.1f * r * s, 0f);
                Set(SPINE, 0.04f, -0.08f * r * s, 0f);
                Set(CHEST, 0.04f, -0.14f * r * s, 0f);
                Set(NECK, -0.08f * r, 0f, 0f);
                Set(HEAD, -0.12f * r, 0f, 0f);
                Set(LUL, -0.25f * r - 0.95f * r * s, 0f, 0f);
                Set(LLL, r * (0.35f + 1.25f * Mathf.Max(0f, c)), 0f, 0f);
                Set(LF, -0.1f + 0.35f * r * Mathf.Max(0f, c), 0f, 0f);
                Set(RUL, -0.25f * r + 0.95f * r * s, 0f, 0f);
                Set(RLL, r * (0.35f + 1.25f * Mathf.Max(0f, -c)), 0f, 0f);
                Set(RF, -0.1f + 0.35f * r * Mathf.Max(0f, -c), 0f, 0f);
                Set(LUA, 0.15f + 0.85f * r * s, 0f, -1.2f);
                Set(LLA, 0f, -0.4f - 0.9f * r, 0f);
                Set(RUA, -0.25f - 0.4f * r * s, 0.15f, 1.1f);
                Set(RLA, 0f, 1.0f, 0f);
                rate = 22f;
            }

            if (!f.Ko && f.Stun > 0f)
            {
                // のけぞる
                float k = Mathf.Clamp01(f.Stun / 0.25f);
                P[HIPS * 3] -= 0.3f * k;
                P[CHEST * 3] -= 0.25f * k;
                P[HEAD * 3] -= 0.3f * k;
                Set(LUA, 0.3f, 0.3f, -0.5f);
                Set(RUA, 0.3f, -0.3f, 0.6f);
                rate = 26f;
            }
            // 振りぬいたあと：その形を少し残してから、かまえへ戻る（フォロースルー。つぎの振りがすぐ上書きするので入力は遅れない）
            if (prevSwing > 0f && f.Swing <= 0f && !f.Ko)
            {
                followT = FOLLOW_TIME;
                followCombo = f.Combo;
                followShot = f.Shot;
            }
            if (f.Swing > 0f || f.Ko || f.Stun > 0f) followT = 0f;
            followT = Mathf.Max(0f, followT - dt);
            prevSwing = f.Swing;

            if (!f.Ko && f.Swing > 0f && f.Shot)
            {
                // 矢を撃つ：はなした反動で胸と頭が少し後ろへはねる
                float k = 1f - f.Swing / Rules.SWING_TIME;
                float r = Mathf.Sin(Mathf.PI * Mathf.Sqrt(k));
                P[HIPS * 3] -= 0.05f * r;
                P[SPINE * 3] -= 0.08f * r;
                P[CHEST * 3] -= 0.18f * r;
                P[HEAD * 3] -= 0.1f * r;
                rate = Mathf.Max(rate, 30f);
            }
            else if (!f.Ko && f.Swing > 0f)
            {
                // チョークを振る。1・2発目は横なぎ（右→左、左→右）、3発目は上から振りおろす。
                // 一瞬引いて → 腰から回して踏みこみ、体重を前の足へ → 振りぬいて少し行き過ぎる
                float k = 1f - f.Swing / Rules.SWING_TIME;
                SlashPose(f.Combo, MotionFeel.Slash(k), 1f);
                rate = 60f;
            }
            else if (followT > 0f && !followShot)
            {
                float w = followT / FOLLOW_TIME;
                SlashPose(followCombo, 1f, w * w * (3f - 2f * w));
            }

            // 着地：ひざを曲げて腰が沈み、腕を少し広げる（すぐ沈んで、ゆっくり戻る。動き出したらその形に重ねる）
            if (!prevGround && f.OnGround && !f.Ko)
            {
                float imp = Mathf.Clamp01(-prevVelY / 20f);
                landK = Mathf.Max(landK, 0.4f + 0.6f * imp);
            }
            if (!f.OnGround || f.Ko) landK = 0f;
            float legRate = rate;
            if (landK > 0f)
            {
                float w = landK * landK * (3f - 2f * landK);
                P[HIPS * 3] += 0.32f * w;
                P[SPINE * 3] += 0.1f * w;
                P[HEAD * 3] -= 0.14f * w;
                P[LUL * 3] -= 0.55f * w;
                P[LLL * 3] += 1.0f * w;
                P[LF * 3] -= 0.4f * w;
                P[RUL * 3] -= 0.55f * w;
                P[RLL * 3] += 1.0f * w;
                P[RF * 3] -= 0.4f * w;
                P[LUA * 3 + 2] += 0.35f * w;
                if (f.Swing <= 0f) P[RUA * 3 + 2] -= 0.2f * w;
                if (landK > 0.6f) legRate = Mathf.Max(rate, 40f);
                landK = Mathf.Max(0f, landK - dt / LAND_TIME);
            }
            prevGround = f.OnGround;
            prevVelY = f.Vel.y;

            // 足が地面につくように腰の高さを決める（ひざを曲げたぶんだけ腰が下がる）
            if (ground)
            {
                float hx = P[HIPS * 3];
                float reachL = Reach(hx, LUL, LLL), reachR = Reach(hx, RUL, RLL);
                hipDrop = L1 + L2 - Mathf.Max(reachL, reachR);
            }
            float aUp = 1f - Mathf.Exp(-rate * dt);
            float aLeg = 1f - Mathf.Exp(-legRate * dt);
            if (first)
            {
                aUp = aLeg = 1f; // はじめは目ざす形にすぐする
            }
            for (int i = 0; i < NB; i++)
            {
                Transform bn = bones[i];
                int o = i * 3;
                float a = i >= LUL ? aLeg : aUp;
                cur[o] += (P[o] - cur[o]) * a;
                cur[o + 1] += (P[o + 1] - cur[o + 1]) * a;
                cur[o + 2] += (P[o + 2] - cur[o + 2]) * a;
                if (bn == null) continue;
                bn.localRotation = parentRestInv[i] * Rot(cur[o], cur[o + 1], cur[o + 2]) * parentRest[i] * restLocal[i];
            }
            hipY += (-hipDrop - hipY) * aLeg;
            if (bones[HIPS] != null) bones[HIPS].localPosition = hipsRestPos + parentRestInv[HIPS] * new Vector3(0f, hipY, 0f);

            // 顔
            blink -= dt;
            if (blink < -0.12f) blink = 2f + (float)rng.NextDouble() * 3.5f;
            float fa = 1f - Mathf.Exp(-20f * dt);
            if (first) fa = 1f;
            faceAngry += ((f.Swing > 0f || f.ChargePose ? 0.6f : 0f) - faceAngry) * fa;
            faceSurprised += ((f.Stun > 0f && !f.Ko ? 0.8f : 0f) - faceSurprised) * fa;
            faceBlink += ((f.Ko || blink < 0f ? 1f : 0f) - faceBlink) * fa;
            Vrm10RuntimeExpression ex = vrm.Runtime.Expression;
            ex.SetWeight(KeyAngry, faceAngry);
            ex.SetWeight(KeySurprised, faceSurprised);
            ex.SetWeight(KeyBlink, faceBlink);

            // 場所が飛んだとき（ラウンドの始まりなど）は、髪のゆれをやり直す
            bool jump = (f.Pos.x - lastX) * (f.Pos.x - lastX) + (f.Pos.z - lastZ) * (f.Pos.z - lastZ) > 9f;
            lastX = f.Pos.x;
            lastZ = f.Pos.z;
            spring.Dt = dt;
            if (jump || warp || first)
            {
                spring.Dt = 0f;
                vrm.Runtime.Process();
                vrm.Runtime.SpringBone.RestoreInitialTransform();
            }
            else vrm.Runtime.Process();
            first = false;
        }

        private float Reach(float hx, int ul, int ll)
        {
            float ux = hx + P[ul * 3];
            return L1 * Mathf.Cos(ux) * Mathf.Cos(P[ul * 3 + 2]) + L2 * Mathf.Cos(ux + P[ll * 3]);
        }

        /// <summary>
        /// 立ち（かまえ）の形のときの、にぎる点の向き（モデルの向きから見た回転）の逆。
        /// 弓のように、立っているときにまっすぐ立てて持たせたいものの向きを決めるのに使う（腰から右手までのかまえの回転をかける）
        /// </summary>
        public static Quaternion IdleGripInverse()
        {
            Quaternion n = Rot(0.04f, 0f, 0f) * Rot(0.03f, -0.06f, 0f) * Rot(0.03f, -0.08f, 0f) * Rot(0f, 0f, 0.03f)
                * Rot(-0.3f, 0.2f, 1.05f) * Rot(0f, 1.0f, 0f) * Rot(-1.1f, 0f, 0f);
            return Quaternion.Inverse(n);
        }

        /// <summary>ラウンドのはじめなど：つぎの Sync で形と髪をすぐ戻す</summary>
        public void ResetPose()
        {
            first = true;
            followT = 0f;
            landK = 0f;
            flipT = -1f;
            prevSwing = 0f;
            prevGround = true;
            prevBig = false;
            airT = 0f;
        }

        /// <summary>当たったときに白く光る（avatar.js は 0x8a8a8a）・ためで少し光る。変わったときだけ材質を変える</summary>
        public void SetFlash(float flashK, float glowK, Color mine)
        {
            float key = flashK * 0.6f + glowK * 0.12f;
            if (Mathf.Abs(key - lastFlash) < 0.004f) return;
            lastFlash = key;
            Color add = new Color(0.54f, 0.54f, 0.54f) * flashK + mine * (glowK * 0.1f);
            for (int i = 0; i < mats.Count; i++) mats[i].SetColor(EmissionId, baseEmission[i] + add);
        }

        // ================= 塗料 =================

        private void BuildCapsules(System.Func<HumanBodyBones, Transform> bone)
        {
            // 体（パーカー）・頭（髪）・腕・脚・くつ。半径はモデルの単位
            AddCap(bone, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.Neck, 0.165f, 0f);
            AddCap(bone, HumanBodyBones.Head, HumanBodyBones.Head, HumanBodyBones.Head, 0.125f, 0.1f);
            AddCap(bone, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.072f, 0f);
            AddCap(bone, HumanBodyBones.RightUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.072f, 0f);
            AddCap(bone, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.062f, 0f);
            AddCap(bone, HumanBodyBones.RightLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.062f, 0f);
            AddCap(bone, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.085f, 0f);
            AddCap(bone, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.085f, 0f);
            AddCap(bone, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.06f, 0f);
            AddCap(bone, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.06f, 0f);
            AddCap(bone, HumanBodyBones.LeftFoot, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, 0.065f, 0f);
            AddCap(bone, HumanBodyBones.RightFoot, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 0.065f, 0f);
        }

        private void AddCap(System.Func<HumanBodyBones, Transform> bone, HumanBodyBones follow, HumanBodyBones a, HumanBodyBones b, float r, float up)
        {
            Transform tf = bone(follow), ta = bone(a), tb = bone(b);
            if (tf == null || ta == null || tb == null) return;
            Vector3 wa = ta.position, wb = tb.position + model.up * up;
            caps.Add(new Capsule { T = tf, A = tf.InverseTransformPoint(wa), B = tf.InverseTransformPoint(wb), R = r });
        }

        private void BuildPaintPool()
        {
            Material paint = Prim.NewPbr(Color.white, 0.82f, 0f);
            paint.name = "NekoPaint";
            Mesh[] shapes = { PaintBlob(11), PaintBlob(23), PaintBlob(37) };
            for (int i = 0; i < PaintPool; i++)
            {
                var go = new GameObject("Paint" + i);
                go.transform.SetParent(Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = shapes[i % shapes.Length];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = paint;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
                go.SetActive(false);
                blobs[i] = go.transform;
                blobR[i] = r;
            }
        }

        /// <summary>塗料のかたまりの形（ふちがゆらいだ、少し盛り上がった円。z が上）</summary>
        private static Mesh PaintBlob(int seed)
        {
            const int N = 22, RINGS = 4;
            var rnd = new System.Random(seed);
            var rad = new float[N];
            for (int i = 0; i < N; i++) rad[i] = 0.55f + 0.6f * (float)rnd.NextDouble();
            // となりと少しならして、しぶきの形にする
            for (int pass = 0; pass < 1; pass++)
                for (int i = 0; i < N; i++) rad[i] = (rad[i] * 2f + rad[(i + 1) % N] + rad[(i + N - 1) % N]) / 4f;
            var g = new Geo();
            g.V.Add(new Vector3(0f, 0f, 0.3f));
            g.UV.Add(Vector2.zero);
            for (int r = 1; r <= RINGS; r++)
            {
                float k = r / (float)RINGS;
                for (int i = 0; i < N; i++)
                {
                    float a = i / (float)N * Mathf.PI * 2f;
                    float rr = rad[i] * k;
                    g.V.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0.3f * (1f - k * k) + 0.02f));
                    g.UV.Add(Vector2.zero);
                }
            }
            for (int i = 0; i < N; i++) { g.T.Add(0); g.T.Add(1 + i); g.T.Add(1 + (i + 1) % N); }
            for (int r = 1; r < RINGS; r++)
            {
                int o0 = 1 + (r - 1) * N, o1 = 1 + r * N;
                for (int i = 0; i < N; i++)
                {
                    int a = o0 + i, b = o0 + (i + 1) % N, c = o1 + i, d = o1 + (i + 1) % N;
                    g.T.Add(a); g.T.Add(c); g.T.Add(d);
                    g.T.Add(a); g.T.Add(d); g.T.Add(b);
                }
            }
            g.Normals(true);
            // Geo は three.js の座標の形なので、そのまま Unity に直す（x の反転で形は鏡写しになるだけ）
            return g.ToMesh("NekoPaintBlob" + seed);
        }

        /// <summary>
        /// 当たったところに塗料をのせる（体の近いところの骨に、小さな塗料のかたまりを付ける。古いものから使い回す）。
        /// チョーク人形のように体の絵に描くのは、VRM の絵（いくつもの材質と uv）では重くなるのでしない
        /// </summary>
        public void Splat(Color color, Vector3 worldPos, Vector3 dir, float size)
        {
            if (caps.Count == 0) return;
            float R = Mathf.Clamp(size * 0.4f, 0.04f, 0.2f);
            Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : -Root.transform.forward;
            Vector3 hitP, hitN;
            int ci;
            if (!Trace(worldPos - d * 2.5f, d, out hitP, out hitN, out ci)) Nearest(worldPos, out hitP, out hitN, out ci);
            Place(ci, hitP, hitN, R, color);
            // まわりの小さなしぶき
            Vector3 side = Vector3.Cross(d, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 up2 = Vector3.Cross(side, d).normalized;
            int extra = 2 + rng.Next(2);
            for (int i = 0; i < extra; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 perp = side * Mathf.Cos(ang) + up2 * Mathf.Sin(ang);
                Vector3 o2 = worldPos - d * 2.5f + perp * R * (1.2f + 1.6f * (float)rng.NextDouble());
                if (Trace(o2, d, out hitP, out hitN, out ci)) Place(ci, hitP, hitN, R * (0.22f + 0.2f * (float)rng.NextDouble()), color);
            }
        }

        /// <summary>体の塗料を全部消す（試合のはじめ）</summary>
        public void ClearPaint()
        {
            for (int i = 0; i < PaintPool; i++) if (blobs[i] != null && blobs[i].gameObject.activeSelf) blobs[i].gameObject.SetActive(false);
            nextBlob = 0;
        }

        private float Sd(int i, Vector3 p, out Vector3 nrm)
        {
            Capsule c = caps[i];
            Vector3 a = c.T.TransformPoint(c.A), b = c.T.TransformPoint(c.B);
            Vector3 ab = b - a;
            float tt = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 q = a + ab * tt;
            Vector3 dq = p - q;
            float dist = dq.magnitude;
            nrm = dist > 1e-6f ? dq / dist : Vector3.up;
            return dist - c.R * scale;
        }

        private bool Trace(Vector3 o, Vector3 d, out Vector3 hitP, out Vector3 hitN, out int ci)
        {
            float tt = 0f;
            hitP = o;
            hitN = Vector3.up;
            ci = -1;
            for (int it = 0; it < 64 && tt < 5.5f; it++)
            {
                Vector3 p = o + d * tt;
                float best = float.MaxValue;
                int bi = -1;
                Vector3 bn = Vector3.up;
                for (int i = 0; i < caps.Count; i++)
                {
                    Vector3 n;
                    float sd = Sd(i, p, out n);
                    if (sd < best) { best = sd; bi = i; bn = n; }
                }
                if (best < 0.006f)
                {
                    hitP = p;
                    hitN = bn;
                    ci = bi;
                    return true;
                }
                tt += Mathf.Max(best * 0.9f, 0.008f);
            }
            return false;
        }

        private void Nearest(Vector3 p, out Vector3 hitP, out Vector3 hitN, out int ci)
        {
            float best = float.MaxValue;
            ci = 0;
            hitN = Vector3.up;
            for (int i = 0; i < caps.Count; i++)
            {
                Vector3 n;
                float sd = Mathf.Abs(Sd(i, p, out n));
                if (sd < best) { best = sd; ci = i; hitN = n; }
            }
            Vector3 n2;
            float s2 = Sd(ci, p, out n2);
            hitP = p - n2 * s2;
        }

        private void Place(int ci, Vector3 p, Vector3 n, float R, Color color)
        {
            if (ci < 0) return;
            Transform bt = blobs[nextBlob];
            MeshRenderer r = blobR[nextBlob];
            nextBlob = (nextBlob + 1) % PaintPool;
            Transform follow = caps[ci].T;
            if (bt.parent != follow) bt.SetParent(follow, false);
            bt.SetPositionAndRotation(p - n * (R * 0.08f), Quaternion.LookRotation(n) * Quaternion.AngleAxis((float)rng.NextDouble() * 360f, Vector3.forward));
            Vector3 ls = follow.lossyScale;
            float s = Mathf.Max(1e-4f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
            bt.localScale = new Vector3(R, R, R * 0.35f) / s;
            color.a = 1f;
            mpb.SetColor(BaseColorId, color);
            r.SetPropertyBlock(mpb);
            if (!bt.gameObject.activeSelf) bt.gameObject.SetActive(true);
        }
    }
}
