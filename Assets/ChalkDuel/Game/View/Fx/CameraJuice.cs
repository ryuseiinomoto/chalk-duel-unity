using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 当たったときのカメラの手ごたえ。OrbitCamera が毎コマ位置と向きを決めたあとに、上から少しだけ足す
    /// （OrbitCamera の状態は変えないので、次のコマには残らない）。
    /// - パンチ：当たった向きへカメラがぐっと押され、ばねで戻る（少し行きすぎて戻る）
    /// - かたむき：画面が少し回って戻る
    /// - 寄り：視野をせまくして（ズーム）戻る
    /// - KO：ゆっくり再生の間、KO された側へカメラを向けて寄る
    /// - 画面のフラッシュ：カメラの前の四角を光らせる（あとから画面にかける効果がなくても見える）
    /// 時間は本当の時間（ゆっくり再生でも速さは変わらない）。
    /// </summary>
    public sealed class CameraJuice
    {
        private Vector3 off, offVel;
        private float roll, rollVel;
        private float fovKick;
        private float lastBase = -1f, lastApplied;
        private float koT = -1f;
        private Vector3 koPos;
        private float flash;
        private Color flashColor = Color.white;
        private Renderer flashR;
        private Material flashMat;
        private Transform flashT;
        private readonly System.Random rnd = new System.Random();

        /// <summary>当たった向きへ押す。amount は強さ（m/秒 のはじめの速さ）</summary>
        public void Punch(Vector3 dir, float amount)
        {
            if (dir.sqrMagnitude > 1e-6f) offVel += dir.normalized * amount;
            rollVel += ((float)rnd.NextDouble() < 0.5f ? -1f : 1f) * amount * FxConfig.ROLL_PER_PUNCH;
        }

        /// <summary>寄る（deg ぶん視野をせまくして戻る）。強いほうが勝つ</summary>
        public void Zoom(float deg)
        {
            fovKick = Mathf.Min(fovKick, -deg);
        }

        /// <summary>画面を光らせる（a は 0〜1）</summary>
        public void Flash(Color c, float a)
        {
            if (a >= flash)
            {
                flash = a;
                flashColor = c;
            }
        }

        /// <summary>KO の場面の始まり（ゆっくり再生の間、pos へ寄る）</summary>
        public void Ko(Vector3 pos)
        {
            koT = 0f;
            koPos = pos;
        }

        /// <summary>試合のはじめ・ラウンドのはじめ：全部やめる</summary>
        public void Reset()
        {
            off = offVel = Vector3.zero;
            roll = rollVel = 0f;
            fovKick = 0f;
            koT = -1f;
            flash = 0f;
        }

        /// <summary>OrbitCamera の Update のあとに呼ぶ。dt は本当の時間</summary>
        public void Apply(Camera cam, Sim sim, float dt)
        {
            // ばね（小さい刻みで、コマの速さによらず同じ動き）
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.004f), 1, 12);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                offVel += (-FxConfig.PUNCH_K * off - FxConfig.PUNCH_DAMP * offVel) * h;
                off += offVel * h;
                rollVel += (-FxConfig.ROLL_K * roll - FxConfig.ROLL_DAMP * rollVel) * h;
                roll += rollVel * h;
            }
            if (off.magnitude > FxConfig.PUNCH_MAX) off = off.normalized * FxConfig.PUNCH_MAX;
            roll = Mathf.Clamp(roll, -FxConfig.ROLL_MAX, FxConfig.ROLL_MAX);
            fovKick *= Mathf.Exp(-FxConfig.FOV_RETURN * dt);
            if (fovKick > -0.01f) fovKick = 0f;

            // KO：ゆっくり再生の間、KO された側へ寄って向く
            float koW = 0f;
            if (koT >= 0f && sim != null)
            {
                koT += dt;
                float inW = Mathf.Clamp01(koT / FxConfig.KO_IN_SEC);
                inW = inW * inW * (3f - 2f * inW);
                float outW = sim.RoundOver ? Mathf.Clamp01(sim.RoundTimer / FxConfig.KO_OUT_SEC) : 0f;
                koW = Mathf.Min(inW, outW);
                if (!sim.RoundOver && koT > 0.1f) koT = -1f;
            }

            Transform t = cam.transform;
            Vector3 pos = t.position;
            Quaternion rot = t.rotation;
            if (koW > 0f)
            {
                Vector3 look = koPos + Vector3.up * FxConfig.KO_LOOK_Y;
                Vector3 toward = look - pos;
                float dist = toward.magnitude;
                if (dist > 1e-3f)
                {
                    pos += toward / dist * Mathf.Max(0f, dist - FxConfig.KO_MIN_DIST) * FxConfig.KO_DOLLY * koW;
                    Quaternion want = Quaternion.LookRotation(look - pos, Vector3.up);
                    rot = Quaternion.Slerp(rot, want, FxConfig.KO_TURN * koW);
                }
            }
            t.SetPositionAndRotation(pos + off, rot * Quaternion.Euler(0f, 0f, roll));

            // 視野：OrbitCamera は変わったときだけ書くので、自分で足した分を覚えておいてもとの値を知る
            float cur = cam.fieldOfView;
            float baseFov = (lastBase > 0f && Mathf.Abs(cur - (lastBase + lastApplied)) < 1e-3f) ? lastBase : cur;
            float kick = fovKick - FxConfig.KO_FOV * koW;
            cam.fieldOfView = baseFov + kick;
            lastBase = baseFov;
            lastApplied = kick;

            UpdateFlash(cam, dt);
        }

        private void UpdateFlash(Camera cam, float dt)
        {
            flash = Mathf.Max(0f, flash - dt * FxConfig.FLASH_FADE);
            if (flashR == null)
            {
                if (flash <= 0f) return;
                Shader sh = Resources.Load<Shader>("Shaders/PaintFx");
                if (sh == null) return;
                flashMat = new Material(sh);
                flashMat.SetTexture("_MainTex", Texture2D.whiteTexture);
                flashMat.SetFloat("_DstBlend", (float)BlendMode.One);
                flashMat.SetFloat("_Boost", 1f);
                flashMat.SetFloat("_ZTest", (float)CompareFunction.Always);
                flashMat.renderQueue = (int)RenderQueue.Overlay;
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "ScreenFlash";
                Object.Destroy(q.GetComponent<Collider>());
                flashT = q.transform;
                flashR = q.GetComponent<Renderer>();
                flashR.sharedMaterial = flashMat;
                flashR.shadowCastingMode = ShadowCastingMode.Off;
                flashR.receiveShadows = false;
            }
            if (flashT.parent != cam.transform) flashT.SetParent(cam.transform, false);
            bool on = flash > 0.002f;
            if (flashR.enabled != on) flashR.enabled = on;
            if (!on) return;
            float d = cam.nearClipPlane + 0.02f;
            float hgt = 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.3f;
            flashT.localPosition = new Vector3(0f, 0f, d);
            flashT.localRotation = Quaternion.identity;
            flashT.localScale = new Vector3(hgt * Mathf.Max(1f, cam.aspect), hgt, 1f);
            Color c = FloorPaint.Work(flashColor);
            c.a = flash * flash;
            // 色は頂点の色で渡す（PaintFx は頂点の色 × 絵。絵は白）
            Mesh m = flashT.GetComponent<MeshFilter>().mesh;
            Color[] cols = flashCols ?? (flashCols = new Color[m.vertexCount]);
            for (int i = 0; i < cols.Length; i++) cols[i] = c;
            m.colors = cols;
        }

        private Color[] flashCols;
    }
}
