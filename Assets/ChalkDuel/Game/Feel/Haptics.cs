using System.Collections.Generic;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ChalkDuel.Game.Feel
{
    /// <summary>つかみまわりの振動の種類（つかみの設計 4 章）</summary>
    public enum HapticCue
    {
        /// <summary>構えに入る：とても軽い1回</summary>
        StanceEnter,
        /// <summary>つかめた瞬間：鋭く短い「カチッ」のすぐあとに、低く重い「ズン」</summary>
        GrabHit,
        /// <summary>持っている間の脈：低く弱い1回。間（ま）は呼ぶ側が HoldPulseInterval で決める</summary>
        HoldPulse,
        /// <summary>つかみ攻撃1回：短く固い振動</summary>
        GrabAttack,
        /// <summary>投げ：スティックを倒した瞬間の軽い1回</summary>
        ThrowStart,
        /// <summary>投げ：相手が地面に落ちた瞬間の重い1回</summary>
        ThrowLand,
        /// <summary>つかまれた側：強めの短い2連</summary>
        GrabbedHit,
        /// <summary>つかまれた側：ふりほどきの操作1回ごとのごく軽い1回</summary>
        EscapeTick,
        /// <summary>スマッシュのアーマーで弱い当たりをはじいた（自分がはじいたときだけ）：軽く固い1回</summary>
        ArmorBlock,
    }

    /// <summary>
    /// 振動の1つぶん。Time は始まりからの秒、Intensity（強さ）と Sharpness（鋭さ）は 0〜1。
    /// Duration が 0 なら短い1回（transient）、0 より大きければその秒数だけ続く振動（continuous）。
    /// </summary>
    public readonly struct HapticEvent
    {
        public readonly float Time;
        public readonly float Intensity;
        public readonly float Sharpness;
        public readonly float Duration;

        public HapticEvent(float time, float intensity, float sharpness, float duration = 0f)
        {
            Time = time;
            Intensity = intensity;
            Sharpness = sharpness;
            Duration = duration;
        }
    }

    /// <summary>
    /// 振動（JS にない。docs/thumb-pad-design.md、つかみの設計 4 章）。
    /// - Stage: ための段が上がったときに、段ごとに 軽い・中くらい・重い で返す（UIImpactFeedbackGenerator）。
    /// - Play / Transient: 強さと鋭さを指定する振動（Core Haptics。使えない端末では UIKit で代わりに出す）。
    /// iPhone だけ（Assets/Plugins/iOS/ChalkHaptics.mm）。エディタ・ほかの端末では振動は出さず、数えるだけ。
    /// メニューで切れる（PlayerPrefs の chalkduel-haptics。はじめは ON）。切ったときは数えもしない。
    /// </summary>
    public static class Haptics
    {
        private const string Pref = "chalkduel-haptics";
        private static bool loaded;
        private static bool enabled = true;

        // ---- 振動の表（値は仮。実機でさわって決める） ----

        public static readonly HapticEvent[] StanceEnterEvents =
        {
            new HapticEvent(0f, 0.25f, 0.6f),
        };

        // 鋭く短い「カチッ」→ 約 0.04 秒あとに低く重い「ズン」
        public static readonly HapticEvent[] GrabHitEvents =
        {
            new HapticEvent(0f, 0.8f, 0.9f),
            new HapticEvent(0.04f, 1.0f, 0.1f, 0.08f),
        };

        // 低く弱い脈1回。urgency（0〜1）で HoldPulseUrgencyBoost まで強くなる
        public static readonly HapticEvent[] HoldPulseEvents =
        {
            new HapticEvent(0f, 0.35f, 0.1f, 0.05f),
        };

        public static readonly HapticEvent[] GrabAttackEvents =
        {
            new HapticEvent(0f, 0.75f, 0.7f, 0.05f),
        };

        public static readonly HapticEvent[] ThrowStartEvents =
        {
            new HapticEvent(0f, 0.4f, 0.5f),
        };

        // 重い1回のあとに、低くて短い揺れ
        public static readonly HapticEvent[] ThrowLandEvents =
        {
            new HapticEvent(0f, 1.0f, 0.15f),
            new HapticEvent(0.01f, 0.7f, 0.05f, 0.12f),
        };

        public static readonly HapticEvent[] GrabbedHitEvents =
        {
            new HapticEvent(0f, 0.9f, 0.6f),
            new HapticEvent(0.07f, 0.9f, 0.6f),
        };

        public static readonly HapticEvent[] ArmorBlockEvents =
        {
            new HapticEvent(0f, 0.4f, 0.85f),
        };

        public static readonly HapticEvent[] EscapeTickEvents =
        {
            new HapticEvent(0f, 0.18f, 0.7f),
        };

        /// <summary>HoldPulse で urgency = 1 のときに足す強さ（仮）</summary>
        public static float HoldPulseUrgencyBoost = 0.25f;
        /// <summary>持っている間の脈の間。持てる時間がまるまる残っているとき（秒。仮）</summary>
        public static float HoldPulseIntervalMax = 0.35f;
        /// <summary>持っている間の脈の間。ふりほどかれる直前（秒。仮）</summary>
        public static float HoldPulseIntervalMin = 0.10f;

        private static readonly int CueKinds = System.Enum.GetValues(typeof(HapticCue)).Length;
        private static readonly int[] cueCounts = new int[CueKinds];

        /// <summary>振動を出した回数（テスト用。エディタでも数える）</summary>
        public static int Count { get; private set; }
        /// <summary>最後に頼んだ強さ（0〜2。テスト用。Stage だけが変える）</summary>
        public static int LastStyle { get; private set; } = -1;
        /// <summary>最後に頼んだ種類（テスト用。Play だけが変える。まだなければ null）</summary>
        public static HapticCue? LastCue { get; private set; }
        /// <summary>最後の Play に渡した urgency（テスト用）</summary>
        public static float LastUrgency { get; private set; }

        /// <summary>種類ごとに Play した回数（テスト用）</summary>
        public static int CueCount(HapticCue cue)
        {
            int i = (int)cue;
            return i >= 0 && i < CueKinds ? cueCounts[i] : 0;
        }

        /// <summary>テスト用に数をはじめに戻す</summary>
        public static void ResetCounters()
        {
            Count = 0;
            LastStyle = -1;
            LastCue = null;
            LastUrgency = 0f;
            for (int i = 0; i < cueCounts.Length; i++) cueCounts[i] = 0;
        }

        /// <summary>種類ごとの振動の並び（表そのもの）</summary>
        public static IReadOnlyList<HapticEvent> Events(HapticCue cue)
        {
            switch (cue)
            {
                case HapticCue.StanceEnter: return StanceEnterEvents;
                case HapticCue.GrabHit: return GrabHitEvents;
                case HapticCue.HoldPulse: return HoldPulseEvents;
                case HapticCue.GrabAttack: return GrabAttackEvents;
                case HapticCue.ThrowStart: return ThrowStartEvents;
                case HapticCue.ThrowLand: return ThrowLandEvents;
                case HapticCue.GrabbedHit: return GrabbedHitEvents;
                case HapticCue.EscapeTick: return EscapeTickEvents;
                case HapticCue.ArmorBlock: return ArmorBlockEvents;
                default: return System.Array.Empty<HapticEvent>();
            }
        }

        /// <summary>
        /// 持っている間の脈の間（秒）。remainingFrac は、ふりほどかれるまでに残っている割合（1 = まるまる、0 = 直前）。
        /// 残りが少ないほど間がつまる。
        /// </summary>
        public static float HoldPulseInterval(float remainingFrac)
        {
            return Mathf.Lerp(HoldPulseIntervalMin, HoldPulseIntervalMax, Mathf.Clamp01(remainingFrac));
        }

        public static bool Enabled
        {
            get
            {
                Load();
                return enabled;
            }
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            enabled = PlayerPrefs.GetString(Pref, "on") != "off";
        }

        public static void SetEnabled(bool on)
        {
            Load();
            enabled = on;
            PlayerPrefs.SetString(Pref, on ? "on" : "off");
            PlayerPrefs.Save();
        }

        /// <summary>段（1〜3）に合わせた振動。1 = 軽い、2 = 中くらい、3 = 重い</summary>
        public static void Stage(int stage)
        {
            if (stage <= 0 || !Enabled) return;
            int style = Mathf.Clamp(stage - 1, 0, 2);
            Count++;
            LastStyle = style;
#if UNITY_IOS && !UNITY_EDITOR
            ChalkHapticImpact(style);
#endif
        }

        /// <summary>
        /// 種類を決めて振動を出す。urgency（0〜1）は HoldPulse だけが使う（残りが少ないほど 1 に近づけて渡す）。
        /// </summary>
        public static void Play(HapticCue cue, float urgency = 0f)
        {
            if (!Enabled) return;
            int ci = (int)cue;
            if (ci < 0 || ci >= CueKinds) return;
            urgency = Mathf.Clamp01(urgency);
            Count++;
            LastCue = cue;
            LastUrgency = urgency;
            cueCounts[ci]++;
#if UNITY_IOS && !UNITY_EDITOR
            var list = Events(cue);
            int n = Mathf.Min(list.Count, MaxEvents);
            if (n <= 0) return;
            float boost = cue == HapticCue.HoldPulse ? urgency * HoldPulseUrgencyBoost : 0f;
            for (int i = 0; i < n; i++)
            {
                var e = list[i];
                times[i] = e.Time;
                intensities[i] = Mathf.Clamp01(e.Intensity + boost);
                sharpnesses[i] = Mathf.Clamp01(e.Sharpness);
                durations[i] = Mathf.Max(0f, e.Duration);
            }
            ChalkHapticPlay(n, times, intensities, sharpnesses, durations);
#endif
        }

        /// <summary>強さ・鋭さ（0〜1）を直接指定した短い1回</summary>
        public static void Transient(float intensity, float sharpness)
        {
            if (!Enabled) return;
            Count++;
#if UNITY_IOS && !UNITY_EDITOR
            ChalkHapticTransient(Mathf.Clamp01(intensity), Mathf.Clamp01(sharpness));
#endif
        }

        /// <summary>いま鳴っている並び（Play）を止める。エディタでは何もしない</summary>
        public static void Stop()
        {
#if UNITY_IOS && !UNITY_EDITOR
            ChalkHapticStop();
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        // ChalkHaptics.mm の kMaxEvents と合わせる
        private const int MaxEvents = 16;
        // 毎回の配列づくりをさけるための置き場（メインスレッドからだけ使う。ネイティブ側が写すので使い回してよい）
        private static readonly float[] times = new float[MaxEvents];
        private static readonly float[] intensities = new float[MaxEvents];
        private static readonly float[] sharpnesses = new float[MaxEvents];
        private static readonly float[] durations = new float[MaxEvents];

        [DllImport("__Internal")]
        private static extern void ChalkHapticImpact(int style);

        [DllImport("__Internal")]
        private static extern void ChalkHapticTransient(float intensity, float sharpness);

        [DllImport("__Internal")]
        private static extern void ChalkHapticPlay(int n, float[] times, float[] intensities, float[] sharpnesses, float[] durations);

        [DllImport("__Internal")]
        private static extern void ChalkHapticStop();
#endif
    }
}
