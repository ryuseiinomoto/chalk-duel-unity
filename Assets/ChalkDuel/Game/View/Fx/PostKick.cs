using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 大きな当たりで、あとから画面にかける効果（Bloom・色ずれ・まわりを暗く・明るさ・ゆがみ）を一瞬強める。
    /// 舞台（StageRig）の Volume は変えず、優先度の高い自分の Volume を2つ足して、その重み（weight）だけを動かす。
    /// 重み 0 で何もしない（もとの見た目）、1 で下の値になる。URP が下の Volume の値とまぜてくれる。
    /// - hit：当たった瞬間（すぐ戻る）
    /// - ko：KO のゆっくり再生の間（まわりが暗く、少し色ずれ）
    /// カメラであとから画面にかける効果を切っていると何も起きない（画面のフラッシュは CameraJuice が別に出す）。
    /// </summary>
    public sealed class PostKick
    {
        private readonly Volume hit, ko;
        private float hitW;

        public PostKick(Transform parent)
        {
            hit = MakeVolume(parent, "PostKickHit", FxConfig.POST_PRIORITY + 1f, true);
            ko = MakeVolume(parent, "PostKickKo", FxConfig.POST_PRIORITY, false);
        }

        private static Volume MakeVolume(Transform parent, string name, float priority, bool forHit)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Volume v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = 0f;
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = name;
            if (forHit)
            {
                Bloom b = p.Add<Bloom>();
                b.intensity.Override(FxConfig.POST_HIT_BLOOM);
                ChromaticAberration ca = p.Add<ChromaticAberration>();
                ca.intensity.Override(FxConfig.POST_HIT_CHROMA);
                ColorAdjustments c = p.Add<ColorAdjustments>();
                c.postExposure.Override(FxConfig.POST_HIT_EXPOSURE);
                LensDistortion l = p.Add<LensDistortion>();
                l.intensity.Override(FxConfig.POST_HIT_LENS);
            }
            else
            {
                Vignette vg = p.Add<Vignette>();
                vg.intensity.Override(FxConfig.POST_KO_VIGNETTE);
                vg.smoothness.Override(0.45f);
                vg.color.Override(Color.black);
                ChromaticAberration ca = p.Add<ChromaticAberration>();
                ca.intensity.Override(FxConfig.POST_KO_CHROMA);
                ColorAdjustments c = p.Add<ColorAdjustments>();
                c.contrast.Override(FxConfig.POST_KO_CONTRAST);
            }
            v.sharedProfile = p;
            v.enabled = false;
            return v;
        }

        /// <summary>一瞬強める（0〜1。強いほうが勝つ）</summary>
        public void Kick(float amount)
        {
            hitW = Mathf.Max(hitW, Mathf.Clamp01(amount));
        }

        public void Reset()
        {
            hitW = 0f;
            Set(hit, 0f);
            Set(ko, 0f);
        }

        /// <summary>毎コマ。dt は本当の時間</summary>
        public void Update(Sim sim, float dt)
        {
            hitW = Mathf.Max(0f, hitW - dt * FxConfig.POST_HIT_FADE);
            Set(hit, hitW * hitW * (3f - 2f * hitW));
            float kw = 0f;
            if (sim != null && sim.RoundOver && !sim.MatchOver)
            {
                // ゆっくり（TimeScale が 1 → 0.25）になるほど強く、次のラウンドの前に戻る
                float slow = Mathf.Clamp01((1f - sim.TimeScale) / (1f - Rules.KO_TIME_SCALE));
                kw = slow * Mathf.Clamp01(sim.RoundTimer / FxConfig.KO_OUT_SEC);
            }
            Set(ko, kw);
        }

        private static void Set(Volume v, float w)
        {
            bool on = w > 0.001f;
            if (v.enabled != on) v.enabled = on;
            v.weight = w;
        }
    }
}
