using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// キャラの見た目（JS: fighter.js の makeFighterMesh と update.js の syncMesh）。
    /// チョーク人形：カプセルの体・球の頭・目・マフラー・大きなチョーク（剣士）か弓（弓使い）。
    /// NOTE: シールドとための輪は、透明のかわりに小さな箱を並べた輪にした（不透明）。影も半透明ではなく暗い色の円。
    /// NOTE: スキン（墨・ねこ耳パーカー）はまだない。いつもチョーク人形。
    /// Core の座標をそのまま Unity の座標にしている（世界は Web 版の鏡写しになる。README の NOTE を見てな）。
    /// </summary>
    public sealed class FighterView
    {
        private readonly Transform root;     // 位置と向き（JS: m.g）
        private readonly Transform tilt;     // たおれ・前かがみ・歩きのかたむき
        private readonly Transform body;
        private readonly Transform pivot;    // 武器を持つ点
        private readonly GameObject stick;   // 大きなチョーク（剣士）
        private readonly Transform bow;      // 弓（弓使い）
        private readonly Transform shield;
        private readonly Transform chargeRing;
        private readonly Transform shadow;
        private readonly Material skinMat;   // 体と頭（当たると白く光る）
        private float shieldSpin;
        private CharaId shownChara = (CharaId)(-1);

        public FighterView(Transform parent, int id)
        {
            Color mine = Prim.Hex(id == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2);
            Color chalk = Prim.Hex(ViewConfig.C_CHALK);

            root = new GameObject("Fighter" + id).transform;
            root.SetParent(parent, false);
            tilt = new GameObject("Tilt").transform;
            tilt.SetParent(root, false);

            // 体：CapsuleGeometry(0.5, 0.7) → 高さ 1.7。Unity のカプセルは高さ 2・半径 0.5
            GameObject b = Prim.Make(PrimitiveType.Capsule, tilt, chalk, "Body");
            float bodyH = ViewConfig.BODY_LEN + ViewConfig.BODY_R * 2f;
            b.transform.localScale = new Vector3(ViewConfig.BODY_R * 2f, bodyH / 2f, ViewConfig.BODY_R * 2f);
            b.transform.localPosition = new Vector3(0f, ViewConfig.BODY_Y, 0f);
            body = b.transform;
            Renderer br = b.GetComponent<Renderer>();
            skinMat = Prim.OwnMat(br);
            skinMat.color = chalk;

            GameObject head = Prim.Make(PrimitiveType.Sphere, tilt, chalk, "Head");
            head.transform.localScale = Vector3.one * ViewConfig.HEAD_R * 2f;
            head.transform.localPosition = new Vector3(0f, ViewConfig.HEAD_Y, 0f);
            head.GetComponent<Renderer>().sharedMaterial = skinMat;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                GameObject e = Prim.Make(PrimitiveType.Sphere, tilt, Prim.Hex(ViewConfig.C_EYE), "Eye");
                e.transform.localScale = new Vector3(ViewConfig.EYE_R * 2f, ViewConfig.EYE_R * 2f, ViewConfig.EYE_R); // JS: e.scale.z = 0.5
                e.transform.localPosition = new Vector3(sx * ViewConfig.EYE_X, ViewConfig.EYE_Y, ViewConfig.EYE_Z);
            }

            // マフラー（JS はトーラス。ここでは平たい円柱）
            GameObject scarf = Prim.Make(PrimitiveType.Cylinder, tilt, mine, "Scarf");
            float sr = ViewConfig.SCARF_R + ViewConfig.SCARF_TUBE;
            scarf.transform.localScale = new Vector3(sr * 2f, ViewConfig.SCARF_TUBE, sr * 2f);
            scarf.transform.localPosition = new Vector3(0f, ViewConfig.SCARF_Y, 0f);

            // 武器を持つ点
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(tilt, false);
            pivot.localPosition = new Vector3(ViewConfig.PIVOT_X, ViewConfig.PIVOT_Y, ViewConfig.PIVOT_Z);

            // 大きなチョーク：前（+z）に長い円柱
            stick = Prim.Make(PrimitiveType.Cylinder, pivot, mine, "Stick");
            stick.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            stick.transform.localScale = new Vector3(ViewConfig.STICK_R * 2f, ViewConfig.STICK_LEN / 2f, ViewConfig.STICK_R * 2f);
            stick.transform.localPosition = new Vector3(0f, 0f, ViewConfig.STICK_Z);

            // 弓：上下に長く、前（+z）にふくらむ半円の弧（箱を並べる）と、弦
            bow = new GameObject("Bow").transform;
            bow.SetParent(pivot, false);
            bow.localPosition = new Vector3(0f, 0f, ViewConfig.BOW_Z);
            const int bowSegs = 9; // 見た目だけ
            for (int i = 0; i < bowSegs; i++)
            {
                float a0 = Mathf.PI * i / bowSegs, a1 = Mathf.PI * (i + 1) / bowSegs;
                Vector3 p0 = new Vector3(0f, Mathf.Cos(a0) * ViewConfig.BOW_R, Mathf.Sin(a0) * ViewConfig.BOW_R);
                Vector3 p1 = new Vector3(0f, Mathf.Cos(a1) * ViewConfig.BOW_R, Mathf.Sin(a1) * ViewConfig.BOW_R);
                GameObject s = Prim.Make(PrimitiveType.Cube, bow, mine, "BowSeg");
                Vector3 d = p1 - p0;
                s.transform.localPosition = (p0 + p1) * 0.5f;
                s.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.right);
                s.transform.localScale = new Vector3(ViewConfig.BOW_TUBE * 2f, ViewConfig.BOW_TUBE * 2f, d.magnitude * 1.1f);
            }
            GameObject str = Prim.Make(PrimitiveType.Cube, bow, chalk, "BowString");
            str.transform.localScale = new Vector3(ViewConfig.BOW_STRING_R * 2f, ViewConfig.BOW_STRING, ViewConfig.BOW_STRING_R * 2f);

            // シールド：縦の輪2つを十字に（JS: shield と shield2）
            shield = new GameObject("Shield").transform;
            shield.SetParent(root, false);
            shield.localPosition = new Vector3(0f, ViewConfig.SHIELD_Y, 0f);
            Color sc = Prim.Hex(ViewConfig.C_SHIELD);
            Prim.Ring(shield, "RingA", ViewConfig.SHIELD_R, ViewConfig.SHIELD_TUBE * 2f, 40, sc, 1);
            Prim.Ring(shield, "RingB", ViewConfig.SHIELD_R, ViewConfig.SHIELD_TUBE * 2f, 40, sc, 2);
            shield.gameObject.SetActive(false);

            // ための輪（足元）
            chargeRing = Prim.Ring(root, "ChargeRing", (ViewConfig.CHARGE_RING_IN + ViewConfig.CHARGE_RING_OUT) / 2f,
                ViewConfig.CHARGE_RING_OUT - ViewConfig.CHARGE_RING_IN, 32, mine, 0);
            chargeRing.localPosition = new Vector3(0f, ViewConfig.CHARGE_RING_Y, 0f);
            chargeRing.gameObject.SetActive(false);

            // 影（JS は半透明の黒い円。ここではふち線の色の平たい円柱）
            GameObject sh = Prim.Make(PrimitiveType.Cylinder, parent, Prim.Hex(ViewConfig.C_OUTLINE), "Shadow" + id);
            sh.transform.localScale = new Vector3(ViewConfig.SHADOW_R * 2f, 0.005f, ViewConfig.SHADOW_R * 2f); // 厚さは見た目だけ
            shadow = sh.transform;
        }

        public void SetVisible(bool on)
        {
            root.gameObject.SetActive(on);
            shadow.gameObject.SetActive(on);
        }

        /// <summary>JS: syncMesh。timeMs は本当の時間（ミリ秒）、frameDt は見た目の1コマの秒</summary>
        public void Sync(Fighter f, float timeMs, float frameDt)
        {
            if (shownChara != f.Chara)
            {
                shownChara = f.Chara;
                bool isBow = f.Chara == CharaId.Yumi;
                stick.SetActive(!isBow);
                bow.gameObject.SetActive(isBow);
            }

            root.localPosition = new Vector3(f.Pos.x, f.Pos.y, f.Pos.z);
            root.localRotation = Quaternion.Euler(0f, f.Yaw * Mathf.Rad2Deg, 0f);

            bool moving = Mathf.Sqrt(f.Vel.x * f.Vel.x + f.Vel.z * f.Vel.z) > ViewConfig.WALK_MIN_SPEED && f.OnGround;
            float bob = moving ? Mathf.Abs(Mathf.Sin(f.Walk)) * ViewConfig.WALK_BOB : 0f;
            body.localPosition = new Vector3(0f, ViewConfig.BODY_Y + bob, 0f);
            float roll = moving ? Mathf.Sin(f.Walk) * ViewConfig.WALK_ROLL : 0f;
            float pitch = f.Ko ? ViewConfig.KO_TILT : (f.Charging ? ViewConfig.CHARGE_TILT : 0f);
            tilt.localRotation = Quaternion.Euler(pitch * Mathf.Rad2Deg, 0f, roll * Mathf.Rad2Deg);

            // 振りのアニメ
            float py, px;
            Vector3 bowPos = new Vector3(0f, 0f, ViewConfig.BOW_Z);
            if (f.Swing > 0f && f.Shot)
            {
                // 矢を撃つ：弓を正面にかまえて、はねる
                float t = 1f - f.Swing / Rules.SWING_TIME;
                py = 0f;
                px = 0f;
                bowPos.z = ViewConfig.BOW_Z - Mathf.Sin(t * Mathf.PI) * ViewConfig.BOW_KICK;
            }
            else if (f.Swing > 0f)
            {
                float t = 1f - f.Swing / Rules.SWING_TIME;
                float dir = f.Combo % 2 != 0 ? -1f : 1f;
                py = dir * (ViewConfig.SWING_YAW_FROM - t * ViewConfig.SWING_YAW_SPAN);
                px = f.Combo == 2 ? ViewConfig.SWING_X_FROM + t * ViewConfig.SWING_X_SPAN : 0f;
            }
            else if (f.Chara == CharaId.Yumi)
            {
                py = ViewConfig.IDLE_YUMI_Y;
                px = ViewConfig.IDLE_YUMI_X;
            }
            else
            {
                py = ViewConfig.IDLE_KEN_Y;
                px = ViewConfig.IDLE_KEN_X;
            }
            pivot.localRotation = Quaternion.Euler(px * Mathf.Rad2Deg, py * Mathf.Rad2Deg, 0f);
            bow.localPosition = bowPos;

            // シールド（1コマ 0.08 ラジアン回る。60 fps のときと同じ速さにする）
            bool sh = f.Shield > 0f;
            if (shield.gameObject.activeSelf != sh) shield.gameObject.SetActive(sh);
            if (sh)
            {
                shieldSpin += ViewConfig.SHIELD_SPIN_PER_FRAME * 60f * frameDt;
                shield.localRotation = Quaternion.Euler(0f, shieldSpin * Mathf.Rad2Deg, 0f);
            }

            // ための輪
            if (chargeRing.gameObject.activeSelf != f.Charging) chargeRing.gameObject.SetActive(f.Charging);
            if (f.Charging) chargeRing.localScale = Vector3.one * (1f + ViewConfig.CHARGE_RING_PULSE * Mathf.Sin(timeMs / ViewConfig.CHARGE_RING_PULSE_MS));

            // 無敵中は点滅（JS: m.g.visible。シールドとための輪もいっしょに消える）
            bool blinkOff = f.Inv > 0f && ((int)Mathf.Floor(f.Inv * ViewConfig.INV_BLINK)) % 2 != 0;
            if (root.gameObject.activeSelf == blinkOff) root.gameObject.SetActive(!blinkOff);

            // 当たると白く光る
            skinMat.color = Prim.Hex(f.Flash > 0f ? ViewConfig.C_FLASH : ViewConfig.C_CHALK);

            // 影
            shadow.localPosition = new Vector3(f.Pos.x, ViewConfig.SHADOW_Y, f.Pos.z);
            float ss = Mathf.Max(ViewConfig.SHADOW_MIN, 1f - f.Pos.y * ViewConfig.SHADOW_PER_Y) * ViewConfig.SHADOW_R * 2f;
            shadow.localScale = new Vector3(ss, 0.005f, ss);
        }
    }
}
