using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// 技パッドとロックオンの「調整」の値（docs/thumb-pad-design.md）。端末（PlayerPrefs）に覚えさせる。
    /// メニューの「調整」のスライダーがこの Items を読んで書く。
    /// </summary>
    /// <summary>スマホの右手の操作のしかた</summary>
    public enum ControlMode
    {
        /// <summary>ボタン：攻撃・ジャンプ・ダッシュ・ためのボタン＋右側をなぞると描く技（Web 版に近い）</summary>
        Button,
        /// <summary>ジェスチャー：右側の技パッド（タップ・なでる・はじく・長押し・長押しして描く）</summary>
        Gesture,
    }

    public static class PadSettings
    {
        /// <summary>技パッド・スティックの分け目の数字（InputReader が使う）</summary>
        public static readonly PadConfig Cfg = new PadConfig();
        /// <summary>ロックオンの回る速さ（ずれを1秒にこれだけの割合で縮める）（OrbitCamera が使う）</summary>
        public static float LockRate = CamConfig.LOCK_RATE;
        /// <summary>全体の速さ（テンポ）。Core を進める時間にかける倍率（StepClock）。はじめは 0.8（仮）</summary>
        public static float Tempo = StepClock.TEMPO_DEFAULT;

        private const string Prefix = "chalkduel-pad-";
        private const string ModeKey = Prefix + "mode";
        private static bool loaded;
        private static ControlMode mode = ControlMode.Button;

        /// <summary>
        /// スマホの右手の操作（はじめはボタン。iPhone で「ボタンを戻してみよ」(2026-12-03)）。メニューで切りかえ、端末に覚えさせる。
        /// テストは SetMode(m, false) で、端末に書かずに切りかえる。
        /// </summary>
        public static ControlMode Mode
        {
            get
            {
                Load();
                return mode;
            }
        }

        public static void SetMode(ControlMode m, bool save = true)
        {
            Load();
            mode = m;
            if (!save) return;
            PlayerPrefs.SetInt(ModeKey, (int)m);
            PlayerPrefs.Save();
        }

        /// <summary>スライダー1つぶん</summary>
        public sealed class Item
        {
            public readonly string Key, Label, Unit;
            public readonly float Min, Max, Step, Default;
            public readonly System.Func<float> Get;
            public readonly System.Action<float> Set;

            public Item(string key, string label, string unit, float min, float max, float step, float def, System.Func<float> get, System.Action<float> set)
            {
                Key = key;
                Label = label;
                Unit = unit;
                Min = min;
                Max = max;
                Step = step;
                Default = def;
                Get = get;
                Set = set;
            }
        }

        public static readonly Item[] Items =
        {
            new Item("flick", "はじきの速さ", "px/秒", 200f, 2000f, 10f, PadConfig.FLICK_SPEED, () => Cfg.FlickSpeed, v => Cfg.FlickSpeed = v),
            new Item("tapdist", "タップの長さ", "px", 4f, 40f, 1f, PadConfig.TAP_DIST, () => Cfg.TapDist, v => Cfg.TapDist = v),
            new Item("taptime", "タップの時間", "秒", 0.08f, 0.6f, 0.01f, PadConfig.TAP_TIME, () => Cfg.TapTime, v => Cfg.TapTime = v),
            new Item("hold", "長押しの時間", "秒", 0.15f, 1.0f, 0.01f, PadConfig.HOLD_TIME, () => Cfg.HoldTime, v => Cfg.HoldTime = v),
            new Item("mash", "連打とみなす間", "秒", 0.1f, 1.0f, 0.01f, PadConfig.MASH_WINDOW, () => Cfg.MashWindow, v => Cfg.MashWindow = v),
            new Item("mashtap", "連打中に長押しになる時間", "秒", 0.3f, 1.2f, 0.01f, PadConfig.MASH_TAP_MAX, () => Cfg.MashTapMax, v => Cfg.MashTapMax = v),
            new Item("stage1", "ため1段の時間", "秒", 0.05f, 0.6f, 0.01f, PadConfig.STAGE1_TIME, () => Cfg.Stage1Time, v => Cfg.Stage1Time = v),
            new Item("stage2", "ため2段の時間", "秒", 0.1f, 1.0f, 0.01f, PadConfig.STAGE2_TIME, () => Cfg.Stage2Time, v => Cfg.Stage2Time = v),
            new Item("stagefull", "ため満タンの時間", "秒", 0.3f, 2.0f, 0.05f, PadConfig.STAGE_FULL_TIME, () => Cfg.StageFullTime, v => Cfg.StageFullTime = v),
            // 鍵を "cancel2" にした：前の版で覚えた 30 px が残って、戻すと取り消しになるのを防ぐ（はじめは 0＝取り消しなし）
            new Item("cancel2", "取り消しの距離（0＝なし）", "px", 0f, 80f, 1f, PadConfig.CANCEL_DIST, () => Cfg.CancelDist, v => Cfg.CancelDist = v),
            new Item("pinch", "つかみのちぢめる割合", "", 0.1f, 0.7f, 0.01f, PadConfig.PINCH_SHRINK, () => Cfg.PinchShrink, v => Cfg.PinchShrink = v),
            new Item("pinchtime", "つかみの時間", "秒", 0.2f, 1.5f, 0.05f, PadConfig.PINCH_TIMEOUT, () => Cfg.PinchTimeout, v => Cfg.PinchTimeout = v),
            new Item("pinchmin", "つかみの2本の最小の間", "px", 10f, 120f, 1f, PadConfig.PINCH_MIN_START, () => Cfg.PinchMinStart, v => Cfg.PinchMinStart = v),
            new Item("stickt", "ダッシュ：はじく時間", "秒", 0.08f, 0.4f, 0.01f, PadConfig.STICK_FLICK_TIME, () => Cfg.StickFlickTime, v => Cfg.StickFlickTime = v),
            new Item("stickf", "ダッシュ：倒す深さ", "（輪の割合）", 0.55f, 1.0f, 0.05f, PadConfig.STICK_FLICK_FRAC, () => Cfg.StickFlickFrac, v => Cfg.StickFlickFrac = v),
            new Item("lock", "ロックオンの回る速さ", "/秒", 1f, 20f, 0.5f, CamConfig.LOCK_RATE, () => LockRate, v => LockRate = v),
            new Item("tempo", "全体の速さ（テンポ）", "倍", StepClock.TEMPO_MIN, StepClock.TEMPO_MAX, StepClock.TEMPO_STEP, StepClock.TEMPO_DEFAULT, () => Tempo, v => Tempo = StepClock.Clamp(v)),
        };

        /// <summary>端末から読む（はじめの1回だけ）</summary>
        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Migrate();
            int m = PlayerPrefs.GetInt(ModeKey, (int)ControlMode.Button);
            mode = m == (int)ControlMode.Gesture ? ControlMode.Gesture : ControlMode.Button;
            for (int i = 0; i < Items.Length; i++)
            {
                Item it = Items[i];
                it.Set(Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + it.Key, it.Default), it.Min, it.Max));
            }
        }

        /// <summary>端末の値を読み直す（テスト用。ふだんは Load が 1 回だけ読む）</summary>
        public static void Reload()
        {
            loaded = false;
            Load();
        }

        /// <summary>
        /// 端末に残っている古い値のあつかい。保存の版（Prefix + "ver"）が古ければ、はじめの値を変えた項目の古い値を消す。
        /// 版 2（2026-12-03）：取り消しの距離のはじめの値を 30 → 15 にした。前の版で残った値（30 のままのことが多い）が効いて
        /// 直らないことがないように、cancel の古い値は読まずに消す（「調整」で 15 以外にしていた人も 15 に戻る）。
        /// 版 3（2026-12-03）：はじきの速さのはじめの値を 650 → 1400 にした（オーナーの決定）。同じ理由で flick の古い値を消す
        /// </summary>
        private static void Migrate()
        {
            const int Ver = 3;
            int v = PlayerPrefs.GetInt(Prefix + "ver", 1);
            if (v >= Ver) return;
            if (v < 2) PlayerPrefs.DeleteKey(Prefix + "cancel");
            if (v < 3) PlayerPrefs.DeleteKey(Prefix + "flick");
            PlayerPrefs.SetInt(Prefix + "ver", Ver);
            PlayerPrefs.Save();
        }

        /// <summary>1つ変えて端末に書く</summary>
        public static void SetValue(Item it, float v)
        {
            v = Mathf.Clamp(Mathf.Round(v / it.Step) * it.Step, it.Min, it.Max);
            it.Set(v);
            PlayerPrefs.SetFloat(Prefix + it.Key, v);
        }

        /// <summary>メニューを閉じたときなど、まとめて書き出す</summary>
        public static void Save()
        {
            PlayerPrefs.Save();
        }

        /// <summary>「はじめにもどす」</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < Items.Length; i++)
            {
                Items[i].Set(Items[i].Default);
                PlayerPrefs.DeleteKey(Prefix + Items[i].Key);
            }
            Cfg.Reset();
            LockRate = CamConfig.LOCK_RATE;
            Tempo = StepClock.TEMPO_DEFAULT;
            PlayerPrefs.Save();
        }
    }
}
