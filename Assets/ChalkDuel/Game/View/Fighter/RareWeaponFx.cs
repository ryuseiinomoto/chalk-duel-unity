using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// レア武器の見た目を、いま持っている武器（WeaponRig）に付ける・外す。
    /// 武器の形はそのまま。材質を写して色・金属らしさ・光を変え、まわりに光のにじみ（半透明の板 2 枚）を足す。
    /// 軽さのための決まり：粒は出さない。足すのは板 2 枚と写した材質だけで、毎コマするのは色を入れることだけ。
    /// 外すと、もとの材質にもどり、写した材質と板は消える。
    /// </summary>
    public sealed class RareWeaponFx
    {
        private struct Swap
        {
            public Renderer R;
            public Material Orig;
        }

        private readonly List<Swap> swaps = new List<Swap>();
        /// <summary>写した材質（もとの材質 1 つにつき 1 つ）</summary>
        private readonly Dictionary<Material, Material> clones = new Dictionary<Material, Material>();
        /// <summary>写した材質のうち、自分で光れるもの</summary>
        private readonly List<Material> glow = new List<Material>();
        private readonly List<Renderer> found = new List<Renderer>();
        private GameObject halo;
        private Material haloMat;
        private string id;

        /// <summary>レア武器を付けているか</summary>
        public bool Active { get { return id != null; } }

        /// <summary>
        /// w にレア武器 rareId を付ける（前に付けていたものは外す）。rareId がレア武器でなければ外すだけ。
        /// bow = 弓（光のにじみの形がちがう）、length = 剣の先までの長さ
        /// </summary>
        public void Apply(WeaponRig w, string rareId, bool bow, float length)
        {
            Clear();
            RareWeaponLook look;
            if (w == null || w.Root == null || !RareWeapons.Look(rareId, 0f, out look)) return;
            id = rareId;

            found.Clear();
            w.Root.GetComponentsInChildren(true, found);
            for (int i = 0; i < found.Count; i++)
            {
                Renderer r = found[i];
                Material orig = r.sharedMaterial;
                if (orig == null) continue;
                Material c;
                if (!clones.TryGetValue(orig, out c))
                {
                    c = new Material(orig);
                    c.SetColor("_BaseColor", look.Tint);
                    if (c.HasProperty("_Metallic")) c.SetFloat("_Metallic", Mathf.Max(c.GetFloat("_Metallic"), look.Metal));
                    clones[orig] = c;
                    // 光れるのは、はじめから「自分で光る」が入っている材質だけ（あとから入れると、アプリにそのシェーダーが無いことがある）
                    if (c.IsKeywordEnabled("_EMISSION")) glow.Add(c);
                }
                swaps.Add(new Swap { R = r, Orig = orig });
                r.sharedMaterial = c;
            }
            found.Clear();

            // まわりの光のにじみ：十字に組んだ半透明の板 2 枚（どこから見ても見える）。影は落とさない
            halo = new GameObject("RareHalo");
            halo.transform.SetParent(w.Root.transform, false);
            haloMat = Prim.NewUnlit(look.Halo, FxTex.Blob(), false, true, false);
            Mesh quad = FigMesh.Quad("FxQuad");
            for (int i = 0; i < 2; i++)
            {
                GameObject q = Prim.FromMesh(quad, halo.transform, haloMat, "Halo" + i);
                Renderer qr = q.GetComponent<Renderer>();
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                qr.receiveShadows = false;
                Transform t = q.transform;
                if (bow)
                {
                    // 弓は上下に長い弧（前にふくらむ）。横から見える板と、後ろから見える板
                    float h = ViewConfig.BOW_R * 2.3f;
                    t.localPosition = new Vector3(0f, 0f, ViewConfig.BOW_R * 0.4f);
                    if (i == 0)
                    {
                        t.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        t.localScale = new Vector3(h, 1f, ViewConfig.BOW_R * 1.5f);
                    }
                    else
                    {
                        t.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        t.localScale = new Vector3(0.55f, 1f, h);
                    }
                }
                else
                {
                    // 剣は前（+z）へのびる。刃にそった細長い板を、たてと横に
                    t.localPosition = new Vector3(0f, 0f, length * 0.56f);
                    t.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 0f : 90f);
                    t.localScale = new Vector3(0.5f, 1f, length * 1.2f);
                }
            }
        }

        /// <summary>毎コマ：光の色を入れる。extra は、ため・当たったときに足す光（ふつうの武器と同じもの）</summary>
        public void Update(float time, Color extra, out Color trail)
        {
            RareWeaponLook look;
            RareWeapons.Look(id, time, out look);
            trail = look.Trail;
            Color e = look.Emission + extra;
            for (int i = 0; i < glow.Count; i++) glow[i].SetColor("_EmissionColor", e);
            if (haloMat != null) haloMat.color = look.Halo;
        }

        /// <summary>外す（もとの材質にもどす）</summary>
        public void Clear()
        {
            for (int i = 0; i < swaps.Count; i++)
            {
                if (swaps[i].R != null) swaps[i].R.sharedMaterial = swaps[i].Orig;
            }
            swaps.Clear();
            foreach (KeyValuePair<Material, Material> kv in clones) Object.Destroy(kv.Value);
            clones.Clear();
            glow.Clear();
            if (halo != null)
            {
                // 消えるのはこのコマの終わりなので、先に武器から外しておく（すぐ付け直すときに、板を武器の部品と数えないように）
                halo.SetActive(false);
                halo.transform.SetParent(null, false);
                Object.Destroy(halo);
            }
            if (haloMat != null) Object.Destroy(haloMat);
            halo = null;
            haloMat = null;
            id = null;
        }
    }
}
