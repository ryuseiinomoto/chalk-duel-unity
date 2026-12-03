using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ChalkDuel.Game.Feel
{
    /// <summary>
    /// 振動（JS にない。docs/thumb-pad-design.md）。ための段が上がったときに、段ごとに 軽い・中くらい・重い で返す。
    /// iPhone だけ（Assets/Plugins/iOS/ChalkHaptics.mm の UIImpactFeedbackGenerator）。エディタ・ほかの端末では何もしない。
    /// メニューで切れる（PlayerPrefs の chalkduel-haptics。はじめは ON）。
    /// </summary>
    public static class Haptics
    {
        private const string Pref = "chalkduel-haptics";
        private static bool loaded;
        private static bool enabled = true;

        /// <summary>振動を出した回数（テスト用。エディタでも数える）</summary>
        public static int Count { get; private set; }
        /// <summary>最後に頼んだ強さ（0〜2。テスト用）</summary>
        public static int LastStyle { get; private set; } = -1;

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

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ChalkHapticImpact(int style);
#endif
    }
}
