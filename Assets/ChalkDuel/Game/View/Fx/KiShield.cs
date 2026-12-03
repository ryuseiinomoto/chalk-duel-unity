using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 気の技のシールドの見た目：半透明のエネルギーの膜（ふちが光る・六角形の模様が流れる）。
    /// 出るとき少し大きくふくらんでおさまり、当たると当たったところから波紋が広がる。
    /// のこりが短いとちらつき、切れるとほどけて消える。
    /// 守る時間・はね返しは Core（f.Shield）のまま。ここは見た目だけ
    /// </summary>
    public sealed class KiShield
    {
        private static readonly int HitId0 = Shader.PropertyToID("_Hit0");
        private static readonly int HitId1 = Shader.PropertyToID("_Hit1");
        private static readonly int HitId2 = Shader.PropertyToID("_Hit2");
        private static readonly int HitId3 = Shader.PropertyToID("_Hit3");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        private readonly Transform t;
        private readonly Material mat;
        private readonly Vector4[] hits = new Vector4[4];
        private int next;
        private bool wasOn;
        private float appear;
        private float vanish = -1f;
        private float time;

        public KiShield(Transform parent, float y, Color team)
        {
            Color fill = new Color(((KiConfig.SHIELD_COLOR >> 16) & 0xff) / 255f, ((KiConfig.SHIELD_COLOR >> 8) & 0xff) / 255f, (KiConfig.SHIELD_COLOR & 0xff) / 255f, 1f);
            Color rim = Color.Lerp(fill, team, KiConfig.SHIELD_TEAM_RIM);
            mat = KiFx.Shield(fill, rim);
            t = KiFx.Place(KiFx.Sphere(), mat, parent, "Shield").transform;
            t.localPosition = new Vector3(0f, y, 0f);
            for (int i = 0; i < hits.Length; i++) hits[i] = new Vector4(0f, 0f, 1f, 9f);
            t.gameObject.SetActive(false);
        }

        /// <summary>見えているか（出ている・ほどけている最中）</summary>
        public bool Visible { get { return t.gameObject.activeSelf; } }

        /// <summary>毎コマ。left = シールドののこり秒（Core の f.Shield）、dt = 本当の時間</summary>
        public void Sync(float left, float dt)
        {
            time += dt;
            bool on = left > 0f;
            if (on && !wasOn)
            {
                appear = 0f;
                vanish = -1f;
            }
            if (!on && wasOn) vanish = 0f;
            wasOn = on;

            bool show = on || vanish >= 0f;
            if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
            if (!show) return;

            for (int i = 0; i < hits.Length; i++) hits[i].w += dt;
            mat.SetVector(HitId0, hits[0]);
            mat.SetVector(HitId1, hits[1]);
            mat.SetVector(HitId2, hits[2]);
            mat.SetVector(HitId3, hits[3]);

            float scale, alpha, dissolve = 0f;
            if (on)
            {
                appear += dt;
                float k = Mathf.Clamp01(appear / KiConfig.SHIELD_POP);
                // 0 から少し行きすぎて 1 へ（ふわっとふくらむ。ease out back）
                float b = k - 1f;
                scale = Mathf.Max(0.05f, 1f + 2.70158f * b * b * b + 1.70158f * b * b);
                alpha = Mathf.Lerp(0.4f, 1f, k);
                if (left < KiConfig.SHIELD_WARN) alpha *= 0.55f + 0.45f * Mathf.Cos(time * 42f);
            }
            else
            {
                vanish += dt;
                float k = vanish / KiConfig.SHIELD_VANISH;
                if (k >= 1f)
                {
                    vanish = -1f;
                    t.gameObject.SetActive(false);
                    return;
                }
                scale = 1f + 0.12f * k;
                alpha = 1f;
                dissolve = k;
            }
            t.localScale = new Vector3(KiConfig.SHIELD_RX * scale, KiConfig.SHIELD_RY * scale, KiConfig.SHIELD_RX * scale);
            mat.SetFloat(AlphaId, alpha);
            mat.SetFloat(DissolveId, dissolve);
        }

        /// <summary>当たった（point = 当たった点。ワールドの座標）。そこから波紋が広がる</summary>
        public void Hit(Vector3 point)
        {
            if (!t.gameObject.activeSelf) return;
            Vector3 d = t.InverseTransformPoint(point);
            if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            d.Normalize();
            hits[next] = new Vector4(d.x, d.y, d.z, 0f);
            next = (next + 1) % hits.Length;
        }

        public void Destroy()
        {
            Object.Destroy(mat);
        }
    }
}
