using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace ChalkDuel.Game.View.Avatar
{
    /// <summary>
    /// パーカーと厚底のハイカット（Web 版 outfit.js の写し）。大きめのゴシックなプルオーバーのパーカー（銀色・オレンジのしるし、
    /// 背中に下ろしたフード、ひも）と、厚い底と長いベロのハイカットのくつ。どちらもオリジナルのデザイン（ブランドのロゴなどは描かない）。
    ///
    /// モデルが休みの形（T の字）のときに作る。部品はモデルの空間で骨の位置から作り、ついていく骨に渡す（骨といっしょに動く）。
    /// 数字は outfit.js のまま。形は three.js の座標で作って Geo.ToMesh で Unity に直す（NekoGeo を見てな）。
    /// 同じ骨・同じ材質の部品は1つの形にまとめる（描く回数を減らす。Web 版と同じ）。
    /// 髪がパーカーの中に入らないよう、ばね骨の当たり（フードに1つ、胴に2つ）を足す。
    /// </summary>
    internal sealed class NekoOutfit
    {
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<Material> Materials = new List<Material>();
        public bool HasHoodie, HasKicks;

        private readonly Transform root;
        private readonly Vrm10Instance vrm;
        private readonly System.Func<HumanBodyBones, Transform> bone;
        private readonly Material template;
        private readonly Dictionary<long, Geo> groups = new Dictionary<long, Geo>();
        private readonly List<Transform> groupBone = new List<Transform>();
        private readonly List<Material> groupMat = new List<Material>();

        // 材質（outfit.js の mats）
        private Material torso, sleeve, plain, cuff, cord, metal, upper, tongue, sole, lace;

        public NekoOutfit(Transform root, Vrm10Instance vrm, System.Func<HumanBodyBones, Transform> bone, Material template)
        {
            this.root = root;
            this.vrm = vrm;
            this.bone = bone;
            this.template = template;
        }

        /// <summary>モデルの空間の位置（three.js の座標。x を反転）</summary>
        private Vector3? At(HumanBodyBones b)
        {
            Transform t = bone(b);
            if (t == null) return null;
            Vector3 p = root.InverseTransformPoint(t.position);
            return new Vector3(-p.x, p.y, p.z);
        }

        /// <summary>MToon の材質（モデルの服の材質を写して、色と絵だけ変える。シェーダーのキーワードはモデルと同じなので、アプリにも入る）</summary>
        public Material Toon(Color c, Texture tex = null)
        {
            var m = new Material(template) { name = "NekoOutfit" };
            Texture t = tex != null ? tex : NekoTex.White();
            m.SetTexture("_MainTex", t);
            m.SetTexture("_ShadeTex", t);
            m.SetColor("_Color", c);
            // three の MeshToonMaterial の影（明るさ 0.7）に合わせる
            Color lin = c.linear;
            m.SetColor("_ShadeColor", new Color(lin.r * 0.7f, lin.g * 0.7f, lin.b * 0.74f, 1f).gamma);
            m.SetColor("_EmissionColor", Color.black);
            Materials.Add(m);
            return m;
        }

        private void Put(Geo g, Material mat, Transform follow)
        {
            if (follow == null) return;
            int mi = groupMat.IndexOf(mat);
            if (mi < 0) { groupMat.Add(mat); mi = groupMat.Count - 1; }
            int bi = groupBone.IndexOf(follow);
            if (bi < 0) { groupBone.Add(follow); bi = groupBone.Count - 1; }
            long key = ((long)bi << 16) | (uint)mi;
            Geo acc;
            if (!groups.TryGetValue(key, out acc)) { acc = new Geo(); groups[key] = acc; }
            acc.Add(g);
        }

        public void Build(float height, Color hoodieCol, Color emblemCol, Color kickCol)
        {
            float k = height / 1.55f;

            // ---------------- パーカー ----------------
            Vector3? hipsQ = At(HumanBodyBones.Hips), neckQ = At(HumanBodyBones.Neck), shLQ = At(HumanBodyBones.LeftUpperArm);
            Transform body = bone(HumanBodyBones.UpperChest) ?? bone(HumanBodyBones.Chest) ?? bone(HumanBodyBones.Spine);
            Transform chest = bone(HumanBodyBones.Chest) ?? body;
            float torsoKy = 1.7f, sleeveKy = 3f;
            if (hipsQ.HasValue && neckQ.HasValue && shLQ.HasValue && body != null)
            {
                Vector3 hips = hipsQ.Value, neck = neckQ.Value, shL = shLQ.Value;
                float shX = Mathf.Abs(shL.x);
                float wide = Mathf.Max(0.178f * k, shX + 0.07f * k);
                float zc = (hips.z + neck.z) / 2f;
                float hem = hips.y - 0.1f * k;
                torsoKy = 2f * Mathf.PI * wide * 0.82f / (neck.y - hem);
                // 絵の ky を先に決めてから材質を作る（Web 版の apply と同じ順）
                sleeveKy = SleeveKy(k);
                torso = Toon(Color.white, NekoTex.Torso(hoodieCol, emblemCol, torsoKy));
                sleeve = Toon(Color.white, NekoTex.Sleeve(hoodieCol, emblemCol, sleeveKy));
                plain = Toon(hoodieCol);
                cuff = Toon(NekoColor.Darken(hoodieCol, 0.2f));
                cord = Toon(NekoColor.Hex(0xe8e8ec));
                metal = Toon(NekoColor.Hex(0xc9ccd6));

                float[][] rings =
                {
                    new[] { hem, wide * 0.97f, 0.135f * k, zc },
                    new[] { hem + 0.02f * k, wide, 0.142f * k, zc },
                    new[] { (hips.y + shL.y) / 2f, wide * 1.02f, 0.146f * k, zc },
                    new[] { shL.y - 0.07f * k, wide * 1.03f, 0.146f * k, zc },
                    new[] { shL.y + 0.012f * k, shX + 0.05f * k, 0.122f * k, zc },
                    new[] { neck.y + 0.002f * k, 0.082f * k, 0.086f * k, neck.z },
                };
                Put(Geo.RingTube(rings), torso, chest);
                // 背中に下ろしたフードと、それがかかる厚いえり
                Vector3 hoodAt = new Vector3(0f, neck.y - 0.03f * k, neck.z - 0.1f * k);
                Put(Geo.Sphere(1f, 28, 18).Apply(Geo.Trs(hoodAt, new Vector3(0.45f, 0f, 0f), new Vector3(0.118f * k, 0.07f * k, 0.078f * k))), plain, body);
                Put(Geo.Torus(0.083f * k, 0.027f * k, 12, 36).Apply(Geo.Trs(new Vector3(0f, neck.y + 0.012f * k, neck.z - 0.004f * k), new Vector3(Mathf.PI / 2f + 0.3f, 0f, 0f), Vector3.one)), plain, body);
                // 髪の当たり：フードの上に横に1つ、胴の中に立てて2つ（横は服より少し内側。髪が肩より外へ広がらないように）
                var guards = new List<VRM10SpringBoneCollider>();
                guards.Add(Collider(0.084f * k, new Vector3(-0.04f * k, 0f, 0f), new Vector3(0.04f * k, 0f, 0f), hoodAt, body));
                for (int sgn = -1; sgn <= 1; sgn += 2)
                    guards.Add(Collider(0.136f * k, Vector3.zero, new Vector3(0f, shL.y - 0.1f * k - (hem + 0.12f * k), 0f), new Vector3(sgn * 0.03f * k, hem + 0.12f * k, zc), chest));
                AddGuards(guards);
                // ひもと金具
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector3 top = new Vector3(sgn * 0.034f * k, neck.y - 0.012f * k, neck.z + 0.086f * k);
                    Vector3 end = new Vector3(sgn * 0.04f * k, neck.y - 0.135f * k, neck.z + 0.12f * k);
                    Put(Geo.Span(top, end, 0.0032f * k, 0.0032f * k, 8), cord, body);
                    Put(Geo.Span(end, new Vector3(end.x, end.y - 0.02f * k, end.z + 0.002f * k), 0.0045f * k, 0.0045f * k, 8), metal, body);
                }
                // そで：肩の玉・上のそで・ひじの玉・下のそで・リブのそで口
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    Vector3? shQ = At(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    Vector3? elbQ = At(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    Vector3? wrQ = At(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    if (!shQ.HasValue || !elbQ.HasValue || !wrQ.HasValue) continue;
                    Vector3 sh = shQ.Value, elb = elbQ.Value, wr = wrQ.Value;
                    Transform up = bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    Transform lo = bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    Vector3 cuffAt = Vector3.Lerp(elb, wr, 0.84f);
                    Put(Geo.Sphere(0.073f * k, 20, 14).Apply(Matrix4x4.Translate(sh)), plain, up);
                    Put(Geo.Span(sh, elb, 0.07f * k, 0.064f * k), sleeve, up);
                    Put(Geo.Sphere(0.0645f * k, 18, 12).Apply(Matrix4x4.Translate(elb)), plain, lo);
                    Put(Geo.Span(elb, cuffAt, 0.064f * k, 0.056f * k), sleeve, lo);
                    Put(Geo.Sphere(0.056f * k, 16, 10).Apply(Matrix4x4.TRS(cuffAt, Quaternion.identity, Vector3.one * 0.98f)), plain, lo);
                    Put(Geo.Span(cuffAt, Vector3.Lerp(elb, wr, 1f), 0.044f * k, 0.041f * k, 16), cuff, lo);
                }
                HasHoodie = true;
            }

            // ---------------- ハイカット ----------------
            upper = Toon(kickCol);
            tongue = Toon(NekoColor.Lighten(kickCol, 0.05f));
            sole = Toon(NekoColor.Hex(0xf1f0ea));
            lace = Toon(NekoColor.Hex(0xf6f6f2));
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Transform foot = bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                Vector3? aQ = At(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                if (foot == null || !aQ.HasValue) continue;
                Vector3 a = aQ.Value;
                Vector3? toes = At(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                float s = toes.HasValue ? Mathf.Clamp((toes.Value.z - a.z) / 0.115f, 0.8f, 1.3f) : k;
                Matrix4x4 o = Matrix4x4.Translate(new Vector3(a.x, 0f, a.z)); // 足首の下の床
                float W = 0.092f * s;
                // 底：上の部分より広く、つま先とかかとがまるい厚い板（上から見た形。つま先が下）
                {
                    float hw = 0.057f * s, tw = hw * 1.05f;
                    float toe = -(0.2f * s - tw), heel = 0.08f * s - hw;
                    var sh = new List<Vector2> { new Vector2(-tw, toe) };
                    Geo.Arc(sh, new Vector2(0f, toe), tw, Mathf.PI, Mathf.PI * 2f, 14);
                    sh.Add(new Vector2(hw, heel));
                    Geo.Arc(sh, new Vector2(0f, heel), hw, 0f, Mathf.PI, 14);
                    Geo g = Geo.Extrude(sh, 0.044f * s, 0.004f * s, 0.004f * s, 2);
                    g.Apply(Matrix4x4.Translate(new Vector3(0f, 0.004f * s, 0f)) * Matrix4x4.Rotate(Quaternion.AngleAxis(-90f, Vector3.right)));
                    Put(g.Apply(o), sole, foot);
                }
                // 上の部分（横から見た形）
                {
                    float[] pts = { -0.064f, 0.036f, -0.07f, 0.12f, -0.066f, 0.2f, -0.02f, 0.212f, 0.012f, 0.205f, 0.034f, 0.15f, 0.085f, 0.092f, 0.14f, 0.07f, 0.172f, 0.056f, 0.186f, 0.036f };
                    var sh = new List<Vector2>();
                    for (int i = 0; i < pts.Length; i += 2) sh.Add(new Vector2(pts[i] * s, pts[i + 1] * s));
                    Geo g = Geo.Extrude(sh, W - 0.016f * s, 0.008f * s, 0.008f * s, 3);
                    g.Apply(Matrix4x4.Translate(new Vector3((W - 0.016f * s) / 2f, 0f, 0f)) * Matrix4x4.Rotate(Quaternion.AngleAxis(-90f, Vector3.up)));
                    Put(g.Apply(o), upper, foot);
                }
                // ゴムのつま先
                Put(Geo.Sphere(1f, 20, 14).Apply(o * Geo.Trs(new Vector3(0f, 0.058f * s, 0.158f * s), Vector3.zero, new Vector3(0.05f * s, 0.024f * s, 0.04f * s))), sole, foot);
                // えりの上に立つ長いベロ
                Put(Geo.Box(0.06f * s, 0.15f * s, 0.012f * s).Apply(o * Geo.Trs(new Vector3(0f, 0.185f * s, 0.03f * s), new Vector3(0.2f, 0f, 0f), Vector3.one)), tongue, foot);
                // くつひも
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 4f;
                    Put(Geo.Box(0.072f * s, 0.006f * s, 0.011f * s).Apply(o * Geo.Trs(new Vector3(0f, (0.158f - 0.062f * t) * s, (0.04f + 0.062f * t) * s), new Vector3(0.85f, 0f, 0f), Vector3.one)), lace, foot);
                }
                // かかとのつまみ
                Put(Geo.Box(0.02f * s, 0.03f * s, 0.006f * s).Apply(o * Matrix4x4.Translate(new Vector3(0f, 0.2f * s, -0.073f * s))), lace, foot);
                HasKicks = true;
            }

            // まとめた形を骨に渡す
            foreach (KeyValuePair<long, Geo> kv in groups)
            {
                Transform follow = groupBone[(int)(kv.Key >> 16)];
                Material mat = groupMat[(int)(kv.Key & 0xffff)];
                var go = new GameObject("Outfit-" + follow.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = kv.Value.ToMesh(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                go.transform.SetParent(follow, true); // 世界の場所はそのまま、骨が運ぶ
                Renderers.Add(r);
            }
            groups.Clear();
        }

        private float SleeveKy(float k)
        {
            Vector3? sh = At(HumanBodyBones.RightUpperArm), elb = At(HumanBodyBones.RightLowerArm);
            if (!sh.HasValue || !elb.HasValue) return 3f;
            return 2f * Mathf.PI * 0.063f * k / Vector3.Distance(sh.Value, elb.Value) * 2f;
        }

        /// <summary>カプセルのばね骨の当たり（位置・offset・tail は three.js の座標）</summary>
        private VRM10SpringBoneCollider Collider(float radius, Vector3 offset, Vector3 tail, Vector3 where, Transform follow)
        {
            var go = new GameObject("HoodieGuard");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(-where.x, where.y, where.z);
            var c = go.AddComponent<VRM10SpringBoneCollider>();
            c.ColliderType = VRM10SpringBoneColliderTypes.Capsule;
            c.Radius = radius;
            c.Offset = new Vector3(-offset.x, offset.y, offset.z);
            c.Tail = new Vector3(-tail.x, tail.y, tail.z);
            go.transform.SetParent(follow, true);
            return c;
        }

        /// <summary>当たりを1つの組にして、髪のばね骨に足す（Runtime を作る前に呼ぶ）</summary>
        private void AddGuards(List<VRM10SpringBoneCollider> list)
        {
            if (vrm == null) return;
            var go = new GameObject("HoodieGuards");
            go.transform.SetParent(root, false);
            var grp = go.AddComponent<VRM10SpringBoneColliderGroup>();
            grp.Name = "hoodie";
            grp.Colliders.AddRange(list);
            vrm.SpringBone.ColliderGroups.Add(grp);
            foreach (Vrm10InstanceSpringBone.Spring sp in vrm.SpringBone.Springs)
            {
                if (sp.Name != null && sp.Name.IndexOf("Hair", System.StringComparison.OrdinalIgnoreCase) >= 0) sp.ColliderGroups.Add(grp);
            }
        }
    }
}
