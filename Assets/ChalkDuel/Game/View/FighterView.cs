using ChalkDuel.Core;
using ChalkDuel.Game.View.Avatar;
using ChalkDuel.Game.View.Figure;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// キャラの見た目（JS: fighter.js の makeFighterMesh・makeInkParts と update.js の syncMesh）。
    /// 本物の小さな人形のように作る：
    /// - チョーク人形：石こうのチョークの体と頭（細かい粒・小さな穴・下に黒板の汚れ）、毛糸で編んだマフラー（はしは布としてゆれる）、
    ///   紙を巻いた大きな色チョーク（剣士）か、木と布の弓（弓使い）
    /// - 墨（笠の浪人、自分だけ）：漆の編み笠・黒い着物と袴（ひだ）・プレイヤーの色の帯（垂れがゆれる）・背中の赤い「墨」の印・赤い漆の鞘・刀
    /// - ねこ耳パーカー（自分だけ）：VRM のモデル（Game/View/Avatar/NekoAvatar）。武器は右手に持つ。動きは Web 版の avatar.js のまま
    /// 形の大きさと位置は Web 版と同じ（見た目のシルエットは変えない）。形と絵は Game/View/Fighter/ でその場で作る。
    ///
    /// 動き（Core の状態から決める。ルールは変えない）：振りのため（ふりかぶり）と振りぬいたあとの戻り、着地でつぶれる、
    /// 当たると後ろへのけぞってふるえる、KO で倒れてはねる、ダッシュで前へかたむいてのび残像が出る、ためで光る。
    /// ゆっくり再生とヒットストップ（GameRoot の Match）に合わせて動く。
    ///
    /// 塗料：Splat で当たったところに相手の色の塗料をのせる（体の絵に描く。ぬれたつやと盛り上がり。ClearPaint で消す）。
    /// NOTE: シールドとための輪は半透明（チョークのかすれの絵）。影は本物の影（URP）と、足元のうすいぼかし。
    /// Core の座標をそのまま Unity の座標にしている（世界は Web 版の鏡写しになる。README の NOTE を見てな）。
    /// </summary>
    public sealed class FighterView
    {
        private readonly int id;
        private readonly Transform parent;
        private readonly Transform root;     // 位置と向き（JS: m.g）
        private readonly Transform lean;     // かたむき・倒れ（足元が中心）・ふるえ
        private readonly Transform stretch;  // のび・つぶれ（ダッシュの向きにそろえる）
        private readonly Transform unrot;    // stretch の向きを戻す
        private readonly Transform fig;      // 体（上下のゆれ）
        private readonly Transform pivot;    // 武器を持つ点
        private readonly Color mine;
        private readonly uint mineHex;
        private readonly GameRoot game;
        private readonly System.Random rng;

        private SkinRig chalkRig, sumiRig, rig;
        private NekoAvatar neko;          // ねこ耳パーカー（はじめて使うときに作る）
        private SkinRig nekoRig;          // ねこ耳パーカーのときの rig（体の部品は NekoAvatar が持つので、ほぼ空）
        private bool nekoOn, nekoFailed;
        private static readonly Mesh[] NoGhost = new Mesh[0];
        private static readonly Matrix4x4[] NoGhostRel = new Matrix4x4[0];
        private WeaponRig stickW, katanaW, bowW, weapon;
        private string skinShown;
        private int skinCheck;
        // レア武器（自分だけ。武器の見た目だけを変える。Unity 版だけ）
        private readonly RareWeaponFx rareFx = new RareWeaponFx();
        private string rareShown = RareWeapons.None;
        private CharaId shownChara = (CharaId)(-1);

        private readonly KiShield shield;
        private readonly Transform chargeRing;
        private readonly Material chargeMat;
        private float ringSpin;
        private readonly Transform shadow;
        private readonly Material shadowMat;
        private readonly SwingTrail trail;
        private readonly Afterimages ghosts;
        private bool visible = true;

        // ---- 動きの状態（見た目だけ）----
        private bool first = true;
        private bool prevOnGround = true, prevKo;
        private float prevVelY, prevFlash, prevSwing, prevDashT;
        private Vector3 prevPos;
        private float sq, sqV;                 // のび（+）・つぶれ（-）
        private float lx, lxV, lz, lzV;        // かたむき（横・前）
        private float tw, twV;                 // 体のひねり
        private float px, pxV, py, pyV;        // 武器の向き
        private float hx, hxV, hz, hzV;        // 頭のゆれ
        private float koA, koAV, koSpin, koSpinV;
        private Vector2 koDir = new Vector2(0f, -1f);
        private float hitShake;
        private float charge;                  // ため（0〜1 をなめらかに）
        private float punchT, recoilT;         // つかみ攻撃：持つ側のなぐる動き・つかまれた側ののけぞり（残りの秒。JS にない）
        private const float PunchTime = 0.18f, RecoilTime = 0.24f, PunchLean = 0.35f, RecoilLean = 0.45f;
        private float dashK;                   // ダッシュののび（0〜1）
        private Vector2 dashDir = new Vector2(0f, 1f);
        private float ghostT, dashTail;
        private float blinkT = 2f;
        private float stringZ, stringV;        // 弓の弦（つがえる点の前後）
        private float lastFlashE = -1f, lastGlowE = -1f;
        private readonly float[] koSph = new float[6]; // 倒れたとき床にめりこまないための球（高さ・半径）
        private float bank, bankV, accLean, accLeanV; // 曲がるときのかたむき・前へ速くなるときの前のめり
        private float prevYaw, prevFwd;
        private float flipT = -1f;             // 大ジャンプの前宙の経過（-1 = していない）
        private bool prevBig;

        // 見た目だけの数
        private const float LEAN_SPEED = 0.018f;      // 速さ 1 あたりのかたむき（ラジアン）
        private const float LEAN_MAX = 0.2f;
        private const float DASH_LEAN = 0.42f;
        private const float KO_LIE = 1.47f;           // 倒れたときの角度（ほぼ寝る）
        private const float TRAIL_ALPHA = 0.6f;
        // 剣の属性（見た目だけ。ElementFx が SetElement で決める）：振りの残りを属性の色で明るく長くし、武器をうっすら光らせる
        private const float TRAIL_LIFE = 0.13f, ELEMENT_TRAIL_LIFE = 0.26f, ELEMENT_TRAIL_ALPHA = 0.95f, ELEMENT_TRAIL_BRIGHT = 2.4f, ELEMENT_GLOW = 1.6f;
        private Element element = Element.None;
        private bool bladeOn, bladeKnown;
        private Vector3 bladeBase, bladeTip;

        public FighterView(Transform parent, int id)
        {
            this.id = id;
            this.parent = parent;
            mineHex = (id & 1) == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2; // 色はチームで決まる（2対2 の味方 = 2 は自分と同じ色）
            mine = Prim.Hex(mineHex);
            rng = new System.Random(1234 + id * 77);
            game = parent != null ? parent.GetComponentInParent<GameRoot>() : null;

            root = new GameObject("Fighter" + id).transform;
            root.SetParent(parent, false);
            lean = new GameObject("Lean").transform;
            lean.SetParent(root, false);
            stretch = new GameObject("Stretch").transform;
            stretch.SetParent(lean, false);
            unrot = new GameObject("Unrot").transform;
            unrot.SetParent(stretch, false);
            fig = new GameObject("Figure").transform;
            fig.SetParent(unrot, false);

            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(fig, false);
            pivot.localPosition = new Vector3(ViewConfig.PIVOT_X, ViewConfig.PIVOT_Y, ViewConfig.PIVOT_Z);

            // シールド：半透明のエネルギーの膜（Fx/KiShield。JS の チョークの輪2つ から作りかえた。見た目だけ）
            shield = new KiShield(root, ViewConfig.SHIELD_Y, mine);

            // ための輪（足元にチョークで描いた円）
            Mesh quad = FigMesh.Quad("FxQuad");
            chargeMat = Prim.NewUnlit(new Color(mine.r, mine.g, mine.b, 0f), FxTex.ChalkCircle(), true, true, true);
            GameObject cr = Prim.FromMesh(quad, root, chargeMat, "ChargeRing");
            NoShadow(cr);
            chargeRing = cr.transform;
            chargeRing.localPosition = new Vector3(0f, ViewConfig.CHARGE_RING_Y, 0f);
            chargeRing.gameObject.SetActive(false);

            // 足元のうすいぼかし（本物の影に足す、床にふれているところの暗さ）
            shadowMat = Prim.NewUnlit(new Color(0f, 0f, 0f, 0.42f), FxTex.Blob(), true, false, true);
            GameObject sh = Prim.FromMesh(quad, parent, shadowMat, "Shadow" + id);
            NoShadow(sh);
            shadow = sh.transform;

            trail = new SwingTrail(parent, mine, "SwingTrail" + id);
            ghosts = new Afterimages(mine);

            ApplySkin(id == 0 ? Skins.ForChara(game != null ? game.MyChara : CharaId.Ken) : Skins.Chalk);
            // 墨の背中の字はフォントを読むので時間がかかる（200 ms ほど）。試合のはじめに止まらないよう、起動のときに作っておく
            if (id == 0) FigTex.InkGlyph();
        }

        private static void NoShadow(GameObject go)
        {
            Renderer r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>位置と向きの親（ほかの見た目から、キャラの場所を知るため）</summary>
        public Transform Root { get { return root; } }

        // ================= スキンと武器 =================

        private void ApplySkin(string s)
        {
            skinShown = s;
            bool sumi = s == Skins.Sumi && id == 0;
            bool wantNeko = s == Skins.Neko && id == 0;
            if (wantNeko && neko == null && !nekoFailed)
            {
                neko = NekoAvatar.Create(fig);
                nekoFailed = neko == null; // 読めなければチョーク人形のまま（Web 版と同じ）
                if (neko != null) nekoRig = new SkinRig { Root = neko.Root, GhostMeshes = NoGhost, GhostRel = NoGhostRel };
            }
            nekoOn = wantNeko && neko != null;
            if (sumi && sumiRig == null) sumiRig = FigureBuild.Sumi(fig, parent, mine, mineHex);
            if (!sumi && !nekoOn && chalkRig == null) chalkRig = FigureBuild.Chalk(fig, parent, mine, mineHex);
            rig = sumi ? sumiRig : nekoOn ? nekoRig : chalkRig;
            if (chalkRig != null) chalkRig.Root.SetActive(!sumi && !nekoOn);
            if (sumiRig != null) sumiRig.Root.SetActive(sumi);
            if (neko != null)
            {
                neko.Root.SetActive(nekoOn);
                neko.ResetPose();
            }
            ghosts.SetShape(rig.GhostMeshes, rig.GhostRel); // ねこ耳パーカーは残像なし（Web 版にもない）
            // 倒れたときの球（高さ, 半径）
            if (sumi)
            {
                koSph[0] = 0.35f; koSph[1] = 0.66f;  // 袴
                koSph[2] = 1.9f; koSph[3] = 0.4f;    // 頭
                koSph[4] = 2.2f; koSph[5] = 0.5f;    // 笠（ふち）
            }
            else if (nekoOn)
            {
                koSph[0] = 1.4f; koSph[1] = 0.24f;   // 腰（パーカーの厚み）
                koSph[2] = 2.2f; koSph[3] = 0.22f;   // 頭（髪）
                koSph[4] = 0.8f; koSph[5] = 0.15f;   // ひざ
            }
            else
            {
                koSph[0] = 0.6f; koSph[1] = 0.5f;
                koSph[2] = 1.95f; koSph[3] = 0.46f;
                koSph[4] = 1.3f; koSph[5] = 0.5f;
            }
            ResetDynamics();
            shownChara = (CharaId)(-1); // 武器も選び直す
        }

        private void ApplyWeapon(CharaId chara)
        {
            shownChara = chara;
            bool sumi = rig == sumiRig && sumiRig != null;
            WeaponRig w;
            if (chara == CharaId.Yumi)
            {
                if (bowW == null) bowW = FigureBuild.Bow(pivot, mine);
                w = bowW;
            }
            else if (sumi)
            {
                if (katanaW == null) katanaW = FigureBuild.Katana(pivot, mine);
                w = katanaW;
            }
            else
            {
                if (stickW == null) stickW = FigureBuild.Stick(pivot, mine);
                w = stickW;
            }
            weapon = w;
            if (katanaW != null)
            {
                // 墨の刀は、届く距離に合わせて長く見せる（弱 3.1 ÷ 剣士の斬り 2.6。docs/chara-moves-design.md の 3 章）
                // 刃は Root の +z 向き（置き場所 z 0.31、長さ 1.45）。振りの残像の先（TrailTip）も合わせてのばす
                Transform blade = katanaW.Root.transform.Find("Blade");
                if (blade != null)
                {
                    float len = chara == CharaId.Sumi ? Rules.SUMI_JAB_REACH / Rules.SLASH_REACH : 1f;
                    blade.localScale = new Vector3(blade.localScale.x, blade.localScale.y, len);
                    katanaW.TrailTip = new Vector3(0f, 0.08f, 0.31f + 1.44f * len);
                }
            }
            PlaceWeapon(stickW, HomeStick);
            PlaceWeapon(bowW, HomeBow);
            if (stickW != null) stickW.Root.SetActive(w == stickW);
            if (katanaW != null) katanaW.Root.SetActive(w == katanaW);
            if (bowW != null) bowW.Root.SetActive(w == bowW);
            // 鞘は墨で刀を持つときだけ
            if (sumiRig != null)
            {
                Transform saya = sumiRig.Root.transform.Find("Saya");
                if (saya != null) saya.gameObject.SetActive(w == katanaW);
            }
            ApplyTrailLook();
            lastGlowE = -1f;
            // レア武器：いま持つ武器に付け直す（ふつうの武器なら外すだけ。振りの残りの色は Sync が毎コマ入れる）
            rareShown = id == 0 ? RareWeapons.Current : RareWeapons.None;
            rareFx.Apply(w, rareShown, w == bowW, w == katanaW ? 1.75f : ViewConfig.STICK_LEN);
        }

        /// <summary>振りの残りの色と長さ（属性があれば属性の色、なければ自分の色。刀は白）</summary>
        private void ApplyTrailLook()
        {
            if (element != Element.None)
            {
                Color c = Elements.Core(element) * ELEMENT_TRAIL_BRIGHT; // 1 より明るくして光らせる（ブルーム）
                trail.SetColor(c, ELEMENT_TRAIL_ALPHA);
                trail.Life = ELEMENT_TRAIL_LIFE;
            }
            else
            {
                if (weapon == katanaW && katanaW != null) trail.SetColor(new Color(0.93f, 0.96f, 1f), TRAIL_ALPHA);
                else trail.SetColor(mine, TRAIL_ALPHA);
                trail.Life = TRAIL_LIFE;
            }
        }

        /// <summary>剣の属性を変える（見た目だけ）。振りの残りと武器の光が属性の色になる</summary>
        public void SetElement(Element e)
        {
            if (element == e) return;
            element = e;
            ApplyTrailLook();
            lastGlowE = -1f;
        }

        /// <summary>
        /// 刃の両はし（親の座標＝粒と同じ座標）。見えていない・止まっているコマは false。swinging = いま振っている。
        /// 属性のエフェクト（ElementFx）が、ここから粒を出す（持っているだけの間は少し、振っている間はたくさん）
        /// </summary>
        public bool Blade(out Vector3 basePt, out Vector3 tipPt, out bool swinging)
        {
            basePt = bladeBase;
            tipPt = bladeTip;
            swinging = bladeOn;
            return bladeKnown && visible;
        }

        /// <summary>
        /// 武器を持つところ：ふつうは pivot（体の右の点。振りの動きは pivot を回す）、ねこ耳パーカーは右手（avatar.js の setSkin と同じ。
        /// 大きなチョークは長さ 0.85・太さ 0.6 倍にして、にぎる点から前へ。振りの動きは腕の骨が作る）
        /// </summary>
        private void PlaceWeapon(WeaponRig w, int kind)
        {
            if (w == null) return;
            Transform t = w.Root.transform;
            if (nekoOn)
            {
                if (t.parent != neko.Grip) t.SetParent(neko.Grip, false);
                if (kind == HomeStick)
                {
                    t.localPosition = new Vector3(0f, 0f, 0.5f - ViewConfig.STICK_LEN * 0.5f * 0.85f);
                    t.localRotation = Quaternion.identity;
                    t.localScale = new Vector3(0.6f, 0.6f, 0.85f);
                }
                else
                {
                    t.localPosition = NekoBowPos;
                    t.localRotation = NekoBowRot;
                    t.localScale = Vector3.one * NekoBowScale;
                }
            }
            else
            {
                if (t.parent != pivot) t.SetParent(pivot, false);
                t.localPosition = kind == HomeBow ? new Vector3(0f, 0f, ViewConfig.BOW_Z) : Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;
            }
        }

        private const int HomeStick = 0, HomeBow = 1;

        // ねこ耳パーカーで弓を持つ形：立っているときに弓がたて（弧が前、弦が後ろ）になる向きで、弧のまん中を右手でにぎる
        private const float NekoBowScale = 0.8f;
        private static readonly Quaternion NekoBowRot = NekoAvatar.IdleGripInverse() * Quaternion.Euler(0f, 0f, -12f);
        private static readonly Vector3 NekoBowPos = NekoBowRot * new Vector3(0f, 0f, -ViewConfig.BOW_R * 0.86f * NekoBowScale);

        /// <summary>振りの残りの点を世界の場所にする（武器が pivot にあるときは pivot から、手にあるときは武器から）</summary>
        private Vector3 TrailPoint(Vector3 pivotLocal)
        {
            if (!nekoOn || weapon == null) return pivot.TransformPoint(pivotLocal);
            Vector3 home = weapon == bowW ? new Vector3(0f, 0f, ViewConfig.BOW_Z) : Vector3.zero;
            return weapon.Root.transform.TransformPoint(pivotLocal - home);
        }

        private void ResetDynamics()
        {
            if (chalkRig != null) foreach (ClothTail t in chalkRig.Tails) t.Reset();
            if (sumiRig != null) foreach (ClothTail t in sumiRig.Tails) t.Reset();
            trail.Clear();
            ghosts.Clear();
            lastFlashE = -1f;
            lastGlowE = -1f;
        }

        /// <summary>シールドの見た目（当たったときの波紋を出すのに使う）</summary>
        public KiShield Shield { get { return shield; } }

        // ================= 塗料 =================

        /// <summary>
        /// 当たったところに色を塗る（world の点のまわり、size の大きさ（半径、世界の単位））。試合のはじめに ClearPaint で消す。
        /// dir（攻撃が飛んできた向き）にそって体の表面を探し、そこに塗料のしみ・しぶき・たれを描く。まわりにも小さなしぶきを飛ばす。
        /// </summary>
        public void Splat(Color color, Vector3 worldPos, Vector3 dir, float size)
        {
            if (rig == null) return;
            if (nekoOn)
            {
                Color.RGBToHSV(color, out float nh, out float ns, out float nv);
                neko.Splat(Color.HSVToRGB(nh, Mathf.Clamp01(ns * 1.3f + 0.05f), nv * 0.93f), worldPos, dir, size);
                return;
            }
            float R = Mathf.Clamp(size * 0.5f, 0.04f, 0.42f); // size は塗料の大きさ（直径くらい）として使う
            Vector3 center = fig.TransformPoint(new Vector3(0f, 1.1f, 0f));
            Vector3 d = dir;
            if (d.sqrMagnitude < 1e-6f) d = center - worldPos;
            if (d.sqrMagnitude < 1e-6f) d = root.forward * -1f;
            d.Normalize();
            // 塗料は少しこく（うすい色のままだと白い体の上で色がとぶ）
            float hh, ss, vv;
            Color.RGBToHSV(color, out hh, out ss, out vv);
            color = Color.HSVToRGB(hh, Mathf.Clamp01(ss * 1.3f + 0.05f), vv * 0.93f);
            color.a = 1f;
            Vector3 o = worldPos - d * 2.5f;
            if (!SplatRay(o, d, R, color, true)) SplatNearest(worldPos, d, R, color);
            // まわりのしぶき
            Vector3 side = Vector3.Cross(d, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 up2 = Vector3.Cross(side, d).normalized;
            int extra = 2 + rng.Next(3);
            for (int i = 0; i < extra; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 perp = side * Mathf.Cos(a) + up2 * Mathf.Sin(a);
                Vector3 o2 = o + perp * R * (1.3f + 1.8f * (float)rng.NextDouble());
                Vector3 d2 = (d + perp * 0.2f * (float)rng.NextDouble()).normalized;
                SplatRay(o2, d2, R * (0.16f + 0.22f * (float)rng.NextDouble()), color, false);
            }
        }

        /// <summary>体に付いた塗料を全部消す（試合のはじめ）</summary>
        public void ClearPaint()
        {
            if (chalkRig != null) foreach (PaintPart p in chalkRig.Paint) p.Surf.Clear();
            if (sumiRig != null) foreach (PaintPart p in sumiRig.Paint) p.Surf.Clear();
            if (neko != null) neko.ClearPaint();
        }

        private static float ScaleOf(Transform t)
        {
            Vector3 s = t.lossyScale;
            return Mathf.Max(1e-3f, (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f);
        }

        /// <summary>光線の向きに体の表面を探して塗る（当たらなければ false）</summary>
        private bool SplatRay(Vector3 o, Vector3 d, float R, Color color, bool drips)
        {
            float t = 0f;
            for (int it = 0; it < 80 && t < 5.5f; it++)
            {
                Vector3 p = o + d * t;
                float best = float.MaxValue;
                PaintPart bp = null;
                for (int i = 0; i < rig.Paint.Count; i++)
                {
                    PaintPart pp = rig.Paint[i];
                    if (!pp.T.gameObject.activeInHierarchy && root.gameObject.activeSelf) continue;
                    float u, v, rho;
                    Vector2 tan;
                    float sd = pp.Shape.Locate(pp.T.InverseTransformPoint(p), out u, out v, out rho, out tan) * ScaleOf(pp.T);
                    if (sd < best) { best = sd; bp = pp; }
                }
                if (bp == null) return false;
                if (best < 0.006f)
                {
                    PaintAt(bp, p, d, R, color, drips);
                    return true;
                }
                t += Mathf.Max(best * 0.9f, 0.008f);
            }
            return false;
        }

        /// <summary>光線が体に当たらなかったとき：いちばん近い表面に塗る</summary>
        private void SplatNearest(Vector3 p, Vector3 d, float R, Color color)
        {
            float best = float.MaxValue;
            PaintPart bp = null;
            for (int i = 0; i < rig.Paint.Count; i++)
            {
                PaintPart pp = rig.Paint[i];
                if (!pp.T.gameObject.activeInHierarchy && root.gameObject.activeSelf) continue; // 隠れている部品（弓のときの鞘など）には塗らない
                float u, v, rho;
                Vector2 tan;
                float sd = Mathf.Abs(pp.Shape.Locate(pp.T.InverseTransformPoint(p), out u, out v, out rho, out tan)) * ScaleOf(pp.T);
                if (sd < best) { best = sd; bp = pp; }
            }
            if (bp != null) PaintAt(bp, p, d, R, color, true);
        }

        private void PaintAt(PaintPart pp, Vector3 worldP, Vector3 d, float R, Color color, bool drips)
        {
            float u, v, rho;
            Vector2 tan;
            Vector3 lp = pp.T.InverseTransformPoint(worldP);
            pp.Shape.Locate(lp, out u, out v, out rho, out tan);
            float sc = ScaleOf(pp.T);
            float a = 2f * Mathf.PI * (u - 0.5f);
            float sa = Mathf.Sin(a), ca = Mathf.Cos(a);
            Vector3 tu = new Vector3(-ca, 0f, sa);
            Vector3 tv = new Vector3(tan.x * -sa, tan.y, tan.x * -ca);
            Vector3 ld = pp.T.InverseTransformDirection(d);
            Vector2 dir2 = new Vector2(Vector3.Dot(ld, tu), Vector3.Dot(ld, tv));
            PaintSurface s = pp.Surf;
            float pxU = s.W / (2f * Mathf.PI * Mathf.Max(rho, 0.03f));
            float pxV = s.H / pp.Shape.Len;
            s.Splat(u, v, pxU, pxV, R / sc, dir2, color, rng, drips);
        }

        // ================= 毎コマ =================

        /// <summary>いま見せているか（SetVisible の値）</summary>
        public bool Visible { get { return visible; } }

        public void SetVisible(bool on)
        {
            if (on && !visible) ResetDynamics();
            visible = on;
            root.gameObject.SetActive(on);
            shadow.gameObject.SetActive(on);
            if (!on)
            {
                SetTailsVisible(false);
                trail.Clear();
                ghosts.Clear();
            }
        }

        private void SetTailsVisible(bool on)
        {
            if (chalkRig != null) foreach (ClothTail t in chalkRig.Tails) t.SetVisible(on && rig == chalkRig);
            if (sumiRig != null) foreach (ClothTail t in sumiRig.Tails) t.SetVisible(on && rig == sumiRig);
        }

        /// <summary>振りの進み（0〜1）を、ごく短い引き → 一気に振りぬいて行き過ぎる → 振りぬいた形へ落ちつく、にする（MotionFeel.Slash）</summary>
        private static float SwingCurve(float t)
        {
            return MotionFeel.Slash(t);
        }

        /// <summary>JS: syncMesh。timeMs は本当の時間（ミリ秒）、frameDt は見た目の1コマの秒</summary>
        /// <summary>つかみ攻撃でなぐった（持つ側）</summary>
        public void GrabPunch() { punchT = PunchTime; }

        /// <summary>つかみ攻撃でなぐられた（つかまれた側）</summary>
        public void GrabRecoil() { recoilT = RecoilTime; }

        /// <summary>のけぞり・なぐりの残り（確かめ用）</summary>
        public float GrabPunchLeft { get { return punchT; } }
        public float GrabRecoilLeft { get { return recoilT; } }

        public void Sync(Fighter f, float timeMs, float frameDt)
        {
            float time = timeMs * 0.001f;
            // スキン（自分だけ。タイトルで変わるので、ときどき読む）
            if (id == 0)
            {
                if (--skinCheck <= 0 || shownChara != f.Chara)
                {
                    skinCheck = 20;
                    string s = Skins.ForChara(f.Chara); // 墨はいつも墨の見た目（docs/chara-moves-design.md の 2 章）
                    if (s != skinShown) ApplySkin(s);
                    if (RareWeapons.Current != rareShown) shownChara = (CharaId)(-1); // レア武器を変えた：武器を選び直す
                }
            }
            if (shownChara != f.Chara) ApplyWeapon(f.Chara);

            // 見た目の時間：ゆっくり再生とヒットストップに合わせる（止めている間は止まる）
            float scale = 1f;
            bool frozen = false;
            if (game != null)
            {
                Sim m = game.Match;
                // ゆっくり再生とヒットストップは試合中だけ（試合が終わったあとの結果・タイトルでは、Sim が 0.25 倍のまま残っている）
                if (m != null && game.State == AppState.Play && !m.MatchOver)
                {
                    scale = m.TimeScale;
                    frozen = m.HitStop > 0f;
                }
                if (game.Paused) frozen = true;
            }
            float rdt = Mathf.Min(frameDt, 0.1f);
            float gdt = frozen ? 0f : rdt * scale;

            Vector3 pos = new Vector3(f.Pos.x, f.Pos.y, f.Pos.z);
            bool warp = first || (pos - prevPos).sqrMagnitude > 9f;
            if (warp)
            {
                // はじめて・ラウンドのはじめ（ワープ）：前の動きを持ちこさない
                first = false;
                prevOnGround = f.OnGround;
                prevVelY = f.Vel.y;
                prevFlash = f.Flash;
                prevSwing = f.Swing;
                prevDashT = f.DashT;
                prevKo = f.Ko;
                sq = sqV = lx = lxV = lz = lzV = tw = twV = hx = hxV = hz = hzV = 0f;
                koA = koAV = koSpin = koSpinV = 0f;
                bank = bankV = accLean = accLeanV = 0f;
                prevYaw = f.Yaw;
                prevFwd = 0f;
                prevBig = f.BigJump;
                flipT = -1f;
                ResetDynamics();
            }
            root.localPosition = pos;
            Quaternion yawQ = Quaternion.Euler(0f, f.Yaw * Mathf.Rad2Deg, 0f);
            root.localRotation = yawQ;
            Vector3 lv = Quaternion.Inverse(yawQ) * new Vector3(f.Vel.x, 0f, f.Vel.z); // キャラから見た速さ
            float hs = Mathf.Sqrt(f.Vel.x * f.Vel.x + f.Vel.z * f.Vel.z);

            // ---- できごと（前のコマとくらべる）----
            if (!prevOnGround && f.OnGround)
            {
                // 着地：落ちる速さに合わせてつぶれる
                float imp = Mathf.Clamp01(-prevVelY / 16f);
                sqV -= 1.6f + imp * 7f;
                hxV += 2f + imp * 5f;
            }
            if (prevOnGround && !f.OnGround && f.Vel.y > 1f) sqV += 3.5f; // とびあがり：のびる
            if (f.Flash > prevFlash + 0.01f && !f.Ko)
            {
                // 当たった：押された向きへのけぞる・つぶれる・頭がゆれる・ふるえる
                Vector2 kd = new Vector2(lv.x, lv.z);
                if (kd.sqrMagnitude < 0.01f) kd = new Vector2(0f, -1f);
                kd.Normalize();
                lxV += kd.x * 6f;
                lzV += kd.y * 6f;
                sqV -= 2.5f;
                hxV += kd.y * 9f;
                hzV += kd.x * 9f;
                hitShake = 0.2f;
            }
            if (f.Swing > prevSwing + 0.01f)
            {
                if (f.Shot)
                {
                    stringZ = -0.32f; // はなした弦がはね返る
                    stringV = 0f;
                    lzV -= 1.5f;
                }
                else
                {
                    lzV += 2.2f; // ふみこみ
                    sqV -= 1.4f; // 踏みこんだ足に体重がのって少し沈む
                    twV -= (f.Combo % 2 != 0 ? -1f : 1f) * 2f;
                    trail.Clear();
                }
            }
            if (f.Ko && !prevKo)
            {
                Vector2 kd = new Vector2(lv.x, lv.z);
                koDir = kd.sqrMagnitude > 0.25f ? kd.normalized : new Vector2(0f, -1f);
                koA = Mathf.Sqrt(lx * lx + lz * lz);
                koAV = 3.2f;
                koSpinV = (rng.NextDouble() < 0.5 ? -1f : 1f) * 2.5f;
                hitShake = 0.25f;
            }
            if (!f.Ko && prevKo)
            {
                koA = koAV = koSpin = koSpinV = 0f;
            }
            if (f.BigJump && !prevBig) flipT = 0f; // 大ジャンプ：前宙
            if (flipT >= 0f)
            {
                flipT += gdt;
                if (flipT > MotionFeel.BIG_FLIP_TIME || f.OnGround || f.Ko) flipT = -1f;
            }
            if (f.DashT > prevDashT + 0.01f)
            {
                Vector2 dd = new Vector2(lv.x, lv.z);
                dashDir = dd.sqrMagnitude > 0.01f ? dd.normalized : new Vector2(0f, 1f);
                ghostT = 0f;
            }

            // ---- ばね ----
            bool moving = hs > ViewConfig.WALK_MIN_SPEED && f.OnGround;
            charge = Mathf.MoveTowards(charge, f.ChargePose ? 1f : 0f, rdt * (f.ChargePose ? 5f : 3f));
            float dashTarget = f.DashT > 0f ? 1f : 0f;
            dashK = Mathf.MoveTowards(dashK, dashTarget, gdt * (dashTarget > dashK ? 25f : 7f));

            // のび・つぶれ（息・ため・空中）
            float sqT = 0.012f * Mathf.Sin(time * 2.3f + id * 1.7f);
            if (f.ChargePose) sqT -= 0.07f + 0.012f * Mathf.Sin(time * 40f);
            if (!f.OnGround && !f.Ko) sqT += Mathf.Clamp(f.Vel.y * 0.011f, -0.05f, 0.1f);
            FSpring.Step(ref sq, ref sqV, sqT, 17f, 0.28f, gdt);

            // かたむき（走る向きへ）
            float tx = Mathf.Clamp(lv.x * LEAN_SPEED, -LEAN_MAX, LEAN_MAX);
            float tz = Mathf.Clamp(lv.z * LEAN_SPEED, -LEAN_MAX, LEAN_MAX);
            // 曲がるときは内側へ、前へ速くなる途中は前へかたむく（走りの重さ）
            float bankT = 0f, accT = 0f;
            if (gdt > 0f && f.OnGround && !f.Ko && f.Swing <= 0f && f.DashT <= 0f && hs > ViewConfig.WALK_MIN_SPEED)
            {
                float yawRate = MotionFeel.AngleDiff(f.Yaw, prevYaw) / gdt;
                bankT = Mathf.Clamp(yawRate * hs * MotionFeel.BANK_PER, -MotionFeel.BANK_MAX, MotionFeel.BANK_MAX);
                accT = Mathf.Clamp((lv.z - prevFwd) / gdt * MotionFeel.ACCEL_LEAN_PER, -MotionFeel.ACCEL_LEAN_MAX * 0.5f, MotionFeel.ACCEL_LEAN_MAX);
            }
            FSpring.Step(ref bank, ref bankV, bankT, 9f, 0.8f, gdt);
            FSpring.Step(ref accLean, ref accLeanV, accT, 9f, 0.8f, gdt);
            tx += bank;
            tz += accLean;
            if (f.DashT > 0f) { tx = dashDir.x * DASH_LEAN; tz = dashDir.y * DASH_LEAN; }
            if (!f.OnGround) { tx *= 0.5f; tz *= 0.5f; }
            if (f.ChargePose) tz += ViewConfig.CHARGE_TILT;
            if (f.PendMove != GroundMove.None) tz -= 0.1f; // 「出るまで」：うしろへ引く
            if (f.GrabStance || f.Holding) tz += 0.12f; // つかみの構え・持っている：前のめり（JS にない）
            if (f.Swing > 0f && !f.Shot) tz += 0.1f;
            if (f.Stun > 0f) { tx *= 0.3f; tz *= 0.3f; }
            // つかみ攻撃（2026-12-03 オーナー「つかんだときに攻撃したら、実際に攻撃されるように」）：
            // 持つ側は前へ突っこむようになぐり、つかまれた側はうしろへのけぞる
            if (punchT > 0f) { punchT -= gdt; tz += PunchLean * Mathf.Clamp01(punchT / PunchTime); }
            if (recoilT > 0f) { recoilT -= gdt; tz -= RecoilLean * Mathf.Clamp01(recoilT / RecoilTime); }
            if (nekoOn)
            {
                // ねこ耳パーカーは骨で前のめり・ダッシュの形を作るので、体ごとはかたむけない（Web 版はためだけ 0.15）。当たった・着地のはずみは残す
                tx = bank;
                tz = (f.ChargePose ? ViewConfig.CHARGE_TILT : 0f) + accLean * 0.6f;
            }
            FSpring.Step(ref lx, ref lxV, tx, 11f, 0.42f, gdt);
            FSpring.Step(ref lz, ref lzV, tz, 11f, 0.42f, gdt);

            // ひねり（振りに合わせて体も回る）
            float twT = 0f;
            float swingT = 0f;
            bool swinging = f.Swing > 0f && !f.Shot;
            float sdir = f.Combo % 2 != 0 ? -1f : 1f;
            if (swinging)
            {
                swingT = SwingCurve(1f - f.Swing / Rules.SWING_TIME);
                twT = f.Combo == 2 || nekoOn ? 0f : sdir * (0.32f - swingT * 0.64f); // ねこ耳パーカーは背骨と胸でひねる
            }
            FSpring.Step(ref tw, ref twV, twT, 16f, 0.45f, gdt);

            // KO：倒れてはねる・少し回る
            if (f.Ko)
            {
                FSpring.Step(ref koA, ref koAV, KO_LIE, 8f, 0.3f, gdt);
                koA = Mathf.Min(koA, 1.62f);
                koSpinV *= Mathf.Exp(-3f * gdt);
                koSpin += koSpinV * gdt;
            }

            // 頭のゆれ（体のかたむきに少しおくれる）
            FSpring.Step(ref hx, ref hxV, -lz * 0.35f, 15f, 0.3f, gdt);
            FSpring.Step(ref hz, ref hzV, lx * 0.35f, 15f, 0.3f, gdt);

            // ---- 形に入れる ----
            Vector2 L = new Vector2(lx, lz);
            float roll = moving && !nekoOn ? Mathf.Sin(f.Walk) * ViewConfig.WALK_ROLL : 0f;
            L.x += roll;
            float liftY = 0f;
            if (f.Ko || koA > 0.01f)
            {
                L = koDir * koA;
                float ca = Mathf.Cos(koA);
                for (int i = 0; i < 3; i++) liftY = Mathf.Max(liftY, koSph[i * 2 + 1] - koSph[i * 2] * ca);
            }
            float ang = L.magnitude;
            Quaternion leanQ = Quaternion.identity;
            if (ang > 1e-4f)
            {
                Vector3 dirL = new Vector3(L.x / ang, 0f, L.y / ang);
                Vector3 up = new Vector3(dirL.x * Mathf.Sin(ang), Mathf.Cos(ang), dirL.z * Mathf.Sin(ang));
                leanQ = Quaternion.FromToRotation(Vector3.up, up);
            }
            float spinDeg = koSpin * Mathf.Rad2Deg;
            lean.localRotation = Quaternion.AngleAxis(spinDeg, Vector3.up) * leanQ * Quaternion.AngleAxis(tw * Mathf.Rad2Deg, Vector3.up);
            Vector3 jit = Vector3.zero;
            if (hitShake > 0f)
            {
                hitShake = Mathf.Max(0f, hitShake - rdt);
                float a = 0.07f * hitShake / 0.2f;
                jit = new Vector3(((float)rng.NextDouble() - 0.5f) * a, 0f, ((float)rng.NextDouble() - 0.5f) * a);
            }
            lean.localPosition = new Vector3(jit.x, liftY, jit.z);
            if (flipT >= 0f)
            {
                // 前宙：体のまんなかを中心に前へ1回転（体の形はそのまま、まわりの見た目だけ）
                Quaternion fq = Quaternion.AngleAxis(360f * MotionFeel.Flip(flipT / MotionFeel.BIG_FLIP_TIME), Vector3.right);
                Vector3 c = new Vector3(0f, MotionFeel.BIG_FLIP_CENTER_Y, 0f);
                lean.localRotation = fq * lean.localRotation;
                lean.localPosition += c - fq * c;
            }

            // のび・つぶれ（体積をたもつ）とダッシュののび
            float sy = Mathf.Max(0.6f, 1f + sq);
            float sxz = 1f / Mathf.Sqrt(sy);
            float ds = 1f + 0.24f * dashK;
            sy *= 1f - 0.07f * dashK;
            if (nekoOn) { sy = 1f; sxz = 1f; ds = 1f; } // 人の形なので、のび・つぶれはしない（Web 版と同じ）
            Quaternion dq = Quaternion.LookRotation(new Vector3(dashDir.x, 0f, dashDir.y), Vector3.up);
            stretch.localRotation = dq;
            stretch.localScale = new Vector3(sxz, sy, sxz * ds);
            unrot.localRotation = Quaternion.Inverse(dq);

            float bob = moving && !nekoOn ? Mathf.Abs(Mathf.Sin(f.Walk)) * ViewConfig.WALK_BOB : 0f;
            fig.localPosition = new Vector3(0f, bob, 0f);
            // ねこ耳パーカー：体の位置と向きを決めたあとに、骨・顔・髪を動かす（武器は右手にあるので、このあとの振りの残りも手に付いてくる）
            if (nekoOn) neko.Sync(f, gdt, warp);
            if (rig.Head != null) rig.Head.localRotation = Quaternion.Euler(hx * Mathf.Rad2Deg, 0f, -hz * Mathf.Rad2Deg);

            // まばたき（当たった・倒れたときは目を細める）
            if (rig.Eyes.Count > 0)
            {
                blinkT -= rdt;
                if (blinkT < -0.12f) blinkT = 2f + (float)rng.NextDouble() * 3.5f;
                bool shut = blinkT < 0f || f.Flash > 0f || f.Ko;
                float ey = ViewConfig.EYE_R * 2f * (shut ? 0.18f : 1f);
                for (int i = 0; i < rig.Eyes.Count; i++)
                {
                    Vector3 es = rig.Eyes[i].localScale;
                    if (es.y != ey) rig.Eyes[i].localScale = new Vector3(es.x, ey, es.z);
                }
            }

            // ---- 武器 ----
            float tpx, tpy;
            if (f.Chara == CharaId.Yumi) { tpy = ViewConfig.IDLE_YUMI_Y; tpx = ViewConfig.IDLE_YUMI_X; }
            else { tpy = ViewConfig.IDLE_KEN_Y; tpx = ViewConfig.IDLE_KEN_X; }
            tpy += 0.04f * Mathf.Sin(time * 1.7f + id);
            tpx += 0.03f * Mathf.Sin(time * 2.1f + id);
            if (f.ChargePose) { tpx = -0.85f; tpy = 0.25f; }   // ためは武器を高く
            if (f.PendMove != GroundMove.None) { tpx = -1.0f; tpy = 0.45f; } // 「出るまで」（墨）：刀を引く構え。相手が見てよけられるように
            if (f.GrabStance || f.Holding) { tpx = -0.2f; tpy = 0.7f; } // つかみ：武器をわきへよけて前を空ける（JS にない）
            if (f.Stun > 0f || f.Ko) { tpx = 0.45f; tpy = 0.9f; } // ひるみ・KO は下がる
            Vector3 bowPos = new Vector3(0f, 0f, ViewConfig.BOW_Z);
            if (f.Swing > 0f && f.Shot)
            {
                // 矢を撃つ：弓を正面にかまえて、はねる（JS と同じ）
                float t = 1f - f.Swing / Rules.SWING_TIME;
                Drive(ref px, ref pxV, 0f, gdt);
                Drive(ref py, ref pyV, 0f, gdt);
                bowPos.z = ViewConfig.BOW_Z - Mathf.Sin(t * Mathf.PI) * ViewConfig.BOW_KICK;
            }
            if (nekoOn) bowPos = NekoBowPos + NekoBowRot * new Vector3(0f, 0f, (bowPos.z - ViewConfig.BOW_Z) * 0.6f); // 手に持った弓も撃つとはねる
            else if (swinging)
            {
                // 振る：JS の dir * (1.4 - t * 2.8)。t をため → 振りぬきの曲線にする
                Drive(ref py, ref pyV, sdir * (ViewConfig.SWING_YAW_FROM - swingT * ViewConfig.SWING_YAW_SPAN), gdt);
                Drive(ref px, ref pxV, f.Combo == 2 ? ViewConfig.SWING_X_FROM + swingT * ViewConfig.SWING_X_SPAN : 0f, gdt);
            }
            else
            {
                // 振りのあとは勢いを残したまま、かまえへ戻る（少し行き過ぎる）
                FSpring.Step(ref px, ref pxV, tpx, 16f, 0.5f, gdt);
                FSpring.Step(ref py, ref pyV, tpy, 16f, 0.5f, gdt);
            }
            pivot.localRotation = FigureBuild.Rot3(px, py, 0f);
            if (weapon == bowW && bowW != null)
            {
                bowW.Root.transform.localPosition = bowPos;
                FSpring.Step(ref stringZ, ref stringV, 0f, 38f, 0.12f, gdt);
                FigureBuild.PoseString(bowW, new Vector3(0f, 0f, stringZ));
            }

            // 振りの残り
            bladeKnown = gdt > 0f && weapon != null && (swinging || element != Element.None);
            bladeOn = bladeKnown && swinging;
            if (bladeKnown)
            {
                bladeBase = parent.InverseTransformPoint(TrailPoint(weapon.TrailBase));
                bladeTip = parent.InverseTransformPoint(TrailPoint(weapon.TrailTip));
                if (bladeOn) trail.Push(bladeBase, bladeTip);
            }

            // ---- 無敵中は点滅（JS: m.g.visible。シールドとための輪もいっしょに消える）----
            bool blinkOff = f.Inv > 0f && ((int)Mathf.Floor(f.Inv * ViewConfig.INV_BLINK)) % 2 != 0;
            bool show = visible && !blinkOff;
            if (root.gameObject.activeSelf == blinkOff) root.gameObject.SetActive(!blinkOff);
            if (blinkOff) bladeOn = bladeKnown = false;
            trail.Update(gdt, show);

            // 残像（ダッシュ中とその少しあと）
            if (f.DashT > 0f) dashTail = 0.06f;
            else dashTail = Mathf.Max(0f, dashTail - gdt);
            if ((f.DashT > 0f || dashTail > 0f) && gdt > 0f)
            {
                ghostT -= gdt;
                if (ghostT <= 0f)
                {
                    ghostT = 0.028f;
                    ghosts.Spawn(fig.localToWorldMatrix);
                }
            }
            ghosts.Update(gdt, show);

            // 布（マフラー・帯のはし）
            SetTailsVisible(show);
            for (int i = 0; i < rig.Tails.Count; i++)
            {
                ClothTail ct = rig.Tails[i];
                ct.Lift = charge * 13f;
                ct.Step(gdt, time, rig.BodyT, rig.BodyR, rig.BodyY0, rig.BodyY1);
            }

            // ---- シールド（1コマ 0.08 ラジアン回る。60 fps のときと同じ速さ）----
            shield.Sync(f.Shield, frameDt);

            // ---- ため：足元のチョークの円と、体と武器の光 ----
            bool ringOn = charge > 0.02f;
            if (chargeRing.gameObject.activeSelf != ringOn) chargeRing.gameObject.SetActive(ringOn);
            if (ringOn)
            {
                ringSpin += rdt * 50f;
                float pulse = 1f + ViewConfig.CHARGE_RING_PULSE * 0.5f * Mathf.Sin(timeMs / ViewConfig.CHARGE_RING_PULSE_MS);
                float rs = ViewConfig.CHARGE_RING_OUT * 2.25f * pulse * (0.7f + 0.3f * charge);
                chargeRing.localScale = new Vector3(rs, 1f, rs);
                chargeRing.localRotation = Quaternion.Euler(0f, ringSpin, 0f);
                chargeMat.color = new Color(mine.r * 1.6f, mine.g * 1.6f, mine.b * 1.6f, charge); // 1 より明るくして光らせる（ブルーム）
            }
            float flashK = f.Flash > 0f ? Mathf.Clamp01(f.Flash / Rules.HIT_FLASH) : 0f;
            float glowK = charge * (0.65f + 0.35f * Mathf.Sin(time * 14f));
            float fe = flashK * 0.6f + glowK * 0.12f;
            if (nekoOn) neko.SetFlash(flashK, glowK, mine);
            else if (Mathf.Abs(fe - lastFlashE) > 0.004f)
            {
                lastFlashE = fe;
                Color e = rig.BaseEmission + Color.white * (flashK * 0.6f) + mine * (glowK * 0.12f);
                for (int i = 0; i < rig.FlashMats.Count; i++) rig.FlashMats[i].SetColor("_EmissionColor", e);
            }
            float ge = glowK * 1.4f + flashK * 0.4f;
            if (rareFx.Active)
            {
                // レア武器は光が強弱する（虹は色も流れる）ので、毎コマ色を入れる
                Color tc;
                rareFx.Update(time, mine * (glowK * 1.4f) + Color.white * (flashK * 0.4f), out tc);
                trail.SetColor(tc, TRAIL_ALPHA);
                lastGlowE = -1f;
            }
            else if (weapon != null && Mathf.Abs(ge - lastGlowE) > 0.004f)
            {
                lastGlowE = ge;
                Color e = mine * (glowK * 1.4f) + Color.white * (flashK * 0.4f);
                if (element != Element.None) e += Elements.Core(element) * ELEMENT_GLOW;
                for (int i = 0; i < weapon.GlowMats.Count; i++) weapon.GlowMats[i].SetColor("_EmissionColor", e);
            }

            // ---- 足元のぼかし（高いほど小さくうすい）----
            shadow.localPosition = new Vector3(f.Pos.x, ViewConfig.SHADOW_Y, f.Pos.z);
            float ss = Mathf.Max(ViewConfig.SHADOW_MIN, 1f - f.Pos.y * ViewConfig.SHADOW_PER_Y) * ViewConfig.SHADOW_R * 2.6f;
            float kos = 1f + 1.2f * Mathf.Clamp01(koA / KO_LIE);
            shadow.localScale = new Vector3(ss * (f.Ko ? kos : 1f), 1f, ss * (f.Ko ? kos : 1f));
            shadowMat.color = new Color(0f, 0f, 0f, 0.42f * Mathf.Clamp01(1f - f.Pos.y * 0.12f));

            // ---- 塗料の絵を GPU へ（変えたときだけ）----
            FlushPaint(chalkRig);
            FlushPaint(sumiRig);

            prevOnGround = f.OnGround;
            prevVelY = f.Vel.y;
            prevFlash = f.Flash;
            prevSwing = f.Swing;
            prevDashT = f.DashT;
            prevKo = f.Ko;
            prevPos = pos;
            prevYaw = f.Yaw;
            prevFwd = lv.z;
            prevBig = f.BigJump;
        }

        /// <summary>値を決めた値へ動かし、そのときの速さをおぼえる（あとのばねに勢いを渡す）</summary>
        private static void Drive(ref float x, ref float v, float target, float dt)
        {
            if (dt > 0f) v = Mathf.Clamp((target - x) / dt, -40f, 40f);
            x = target;
        }

        private static void FlushPaint(SkinRig r)
        {
            if (r == null) return;
            for (int i = 0; i < r.Paint.Count; i++) r.Paint[i].Surf.Flush();
        }
    }
}
