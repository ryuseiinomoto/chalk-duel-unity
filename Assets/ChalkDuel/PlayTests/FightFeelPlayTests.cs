using System.Collections;
using ChalkDuel.Core;
using ChalkDuel.Game;
using ChalkDuel.Game.Feel;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// iPhone に入れる前の通しの確認（docs/thumb-pad-design.md の 10 章。2026-12-03 の設計の指示）。
    /// (c) 5 回タップしてから 0.7 秒置く → 0.45 秒の時点から気ため。
    /// (d) つかんで 3 回タップ → 体力 −9、毎回なぐる動きと数字。
    /// (e) アプリを開いたら、タイトルを出さずに相手なしの練習場。
    /// (a)(b) は Core だけで決まるので EditMode（SmashArmorTests）で見る。
    /// 指のできごとは EnhancedTouch → InputReader → Core と、ゲームと同じ道を通る。本物の指・本物の振動ではない。
    /// </summary>
    public class FightFeelPlayTests
    {
        private Touchscreen ts;
        private GameRoot root;
        private float sw, sh, k;
        private double last;
        private InputSettings.BackgroundBehavior oldBg;
        private InputSettings.EditorInputBehaviorInPlayMode oldEd;
        private bool oldLock;
        private ControlMode oldMode;

        private Sim Sim { get { return root.Match; } }

        private void Send(int id, TouchPhase ph, Vector2 p, double at)
        {
            if (at <= last) at = last + 0.001;
            last = at;
            TouchState st = new TouchState();
            st.touchId = id;
            st.phase = ph;
            st.position = new Vector2(p.x, sh - p.y);
            st.pressure = 0.5f;
            st.radius = new Vector2(12f, 12f);
            InputSystem.QueueStateEvent(ts, st, at);
        }

        private double Now() { return System.Math.Max(InputState.currentTime + 0.001, last + 0.001); }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private Vector2 PadPos { get { return new Vector2(sw * 0.66f, sh * 0.5f); } }
        private Vector2 Css(float dx, float dy) { return new Vector2(dx * k, dy * k); }
        private Vector2 StickPos { get { return new Vector2(sw * 0.15f, sh * 0.7f); } }

        private IEnumerator Setup(DummyMode dummy)
        {
            InputSettings set = InputSystem.settings;
            oldBg = set.backgroundBehavior;
            oldEd = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            ts = InputSystem.AddDevice<Touchscreen>();
            yield return Frames(2);
            root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない");
            sw = Screen.width;
            sh = Screen.height;
            k = TouchLayout.CssPx;
            last = InputState.currentTime;
            PadSettings.Load();
            PadSettings.Cfg.Reset();
            oldMode = PadSettings.Mode; // あとで戻す（Teardown）
            PadSettings.SetMode(ControlMode.Gesture, false); // このテストはジェスチャー（技パッド・2本指のつかみ）の確認。はじめの操作はボタンなので切りかえる（端末には書かない）
            PadSettings.LockRate = CamConfig.LOCK_RATE;
            oldLock = root.CamRig.LockOn;
            if (!oldLock) root.CamRig.SetLockOn(true);
            root.SetChara(CharaId.Ken);
            root.StartPractice();
            root.PracticeCfg.Dummy = dummy;
            float until = Time.realtimeSinceStartup + 10f;
            while (Sim.RoundTimer > 0f && Time.realtimeSinceStartup < until) yield return null;
            Assert.LessOrEqual(Sim.RoundTimer, 0f, "「ラウンド 1」が終わらない");
            Send(90, TouchPhase.Began, StickPos, Now());
            yield return null;
            Send(90, TouchPhase.Ended, StickPos, Now());
            yield return Frames(2);
            Assert.IsTrue(InputReader.TouchUI);
        }

        private void Teardown()
        {
            if (root != null && root.Match != null) root.QuitMatch();
            if (ts != null) InputSystem.RemoveDevice(ts);
            ts = null;
            InputSettings set = InputSystem.settings;
            set.backgroundBehavior = oldBg;
            set.editorInputBehaviorInPlayMode = oldEd;
            if (root != null && !oldLock) root.CamRig.SetLockOn(false);
            PadSettings.SetMode(oldMode, false); // 前の操作に戻す（端末には書かない）
        }

        private IEnumerator Tap(int id)
        {
            Send(id, TouchPhase.Began, PadPos, Now());
            yield return new WaitForSecondsRealtime(0.06f);
            Send(id, TouchPhase.Ended, PadPos, Now());
            yield return null;
        }

        [UnityTest]
        public IEnumerator C_FiveTaps_ThenHold07_ChargesFrom045()
        {
            try
            {
                yield return Setup(DummyMode.None);
                Assert.AreEqual(0.45f, PadSettings.Cfg.MashTapMax, 1e-4f);
                for (int i = 0; i < 5; i++)
                {
                    yield return Tap(40 + i);
                    yield return new WaitForSecondsRealtime(0.08f);
                }
                Sim.P1.Ki = 0f;
                float down = Time.realtimeSinceStartup;
                Send(50, TouchPhase.Began, PadPos, Now());
                yield return null;
                float chargeAt = -1f;
                while (Time.realtimeSinceStartup - down < 0.7f)
                {
                    if (chargeAt < 0f && root.Reader.PadCharging) chargeAt = Time.realtimeSinceStartup - down;
                    yield return null;
                }
                Debug.Log("[FightFeel c] 気ためが始まった時間 " + chargeAt + " 秒、気 " + Sim.P1.Ki);
                Assert.GreaterOrEqual(chargeAt, 0.45f - 0.03f, "0.45 秒より前には気ためにならない（連打の指。ふつうの指なら HoldTime " + PadSettings.Cfg.HoldTime + " 秒で気ため）");
                Assert.LessOrEqual(chargeAt, 0.45f + 0.1f, "0.45 秒の時点から気ため");
                Assert.IsTrue(Sim.P1.Charging, "Core も気ため");
                Assert.Greater(Sim.P1.Ki, 0f, "気がたまっている");
                Send(50, TouchPhase.Ended, PadPos, Now());
                yield return Frames(3);
                Assert.IsFalse(root.Reader.PadCharging);
            }
            finally
            {
                Teardown();
            }
        }

        [UnityTest]
        public IEnumerator D_Grab_ThreeTaps_Minus9_PunchAndNumberEachTime()
        {
            try
            {
                yield return Setup(DummyMode.Stand);
                for (int i = 0; i < 120; i++)
                {
                    Fighter p = Sim.P1;
                    if (p.Lag <= 0f && p.AtkCd <= 0f && p.OnGround && Sim.HitStop <= 0f) break;
                    yield return null;
                }
                Fighter a = Sim.P1, b = Sim.P2;
                b.Pos = Sim.PracticeHome;
                b.Vel = Vec3.Zero;
                a.Yaw = Mathf.PI / 2f;
                for (int i = 0; i < 40; i++)
                {
                    a.Pos = new Vec3(b.Pos.x - 1.6f, 0f, b.Pos.z);
                    a.Vel = Vec3.Zero;
                    yield return null;
                }
                // 2 本指でつかむ（GrabPlayTests と同じ）
                Send(10, TouchPhase.Began, PadPos, Now());
                yield return Frames(2);
                Send(11, TouchPhase.Began, PadPos + Css(120f, 0f), Now());
                yield return Frames(3);
                Send(11, TouchPhase.Moved, PadPos + Css(95f, 0f), Now());
                yield return null;
                Send(11, TouchPhase.Moved, PadPos + Css(70f, 0f), Now());
                yield return Frames(3);
                Assert.IsTrue(Sim.P1.Holding, "つかんだ");
                Send(10, TouchPhase.Ended, PadPos, Now());
                Send(11, TouchPhase.Ended, PadPos + Css(70f, 0f), Now());
                yield return Frames(2);

                float hp0 = Sim.P2.Hp;
                for (int n = 1; n <= 3; n++)
                {
                    int pops0 = CountPopups("-" + Mathf.RoundToInt(Rules.GRAB_ATTACK_DMG));
                    yield return Tap(60 + n);
                    yield return Frames(1);
                    Assert.AreEqual(n, Sim.P1.GrabAttacks, n + " 回目のつかみ攻撃が出た");
                    Assert.Greater(root.ViewOf(0).GrabPunchLeft, 0f, n + " 回目のなぐる動き");
                    Assert.Greater(root.ViewOf(1).GrabRecoilLeft, 0f, n + " 回目ののけぞり");
                    Assert.Greater(CountPopups("-" + Mathf.RoundToInt(Rules.GRAB_ATTACK_DMG)), pops0, n + " 回目のダメージの数字");
                    Assert.IsTrue(Sim.P1.Holding, n + " 回目のあとも持ったまま");
                    yield return new WaitForSecondsRealtime(0.4f); // GRAB_ATTACK_INTERVAL（0.25 秒）をテンポ 0.8 でもこえる
                }
                Debug.Log("[FightFeel d] 体力 " + hp0 + " → " + Sim.P2.Hp);
                Assert.AreEqual(hp0 - 3f * Rules.GRAB_ATTACK_DMG, Sim.P2.Hp, 1e-3f, "体力 −9");
            }
            finally
            {
                Teardown();
            }
        }

        private int CountPopups(string text)
        {
            int n = 0;
            foreach (Popups.Item it in root.PopupList.Items) if (it.Text == text) n++;
            return n;
        }

        [Test]
        public void Flick_Old650_OnTheDevice_IsNotUsed()
        {
            // 版 2 の端末：はじきの速さ 650 が残っている。読みこむと 1400 になる（オーナーの決定 2026-12-03）
            const string P = "chalkduel-pad-";
            bool hadVer = PlayerPrefs.HasKey(P + "ver"), hadFlick = PlayerPrefs.HasKey(P + "flick"), hadCancel = PlayerPrefs.HasKey(P + "cancel");
            int oldVer = PlayerPrefs.GetInt(P + "ver", 0);
            float oldFlick = PlayerPrefs.GetFloat(P + "flick", 0f), oldCancel = PlayerPrefs.GetFloat(P + "cancel", 0f);
            try
            {
                PlayerPrefs.SetInt(P + "ver", 2);
                PlayerPrefs.SetFloat(P + "flick", 650f);
                PlayerPrefs.SetFloat(P + "cancel", 20f);
                PadSettings.Reload();
                Assert.AreEqual(1400f, PadSettings.Cfg.FlickSpeed, "古い 650 は使わない");
                Assert.AreEqual(20f, PadSettings.Cfg.CancelDist, "版 2 のあとに変えた取り消しの距離は残す");
                Assert.AreEqual(3, PlayerPrefs.GetInt(P + "ver", 0));
                PlayerPrefs.SetFloat(P + "flick", 1200f);
                PadSettings.Reload();
                Assert.AreEqual(1200f, PadSettings.Cfg.FlickSpeed, "版 3 のあと「調整」で変えた値は使う");
            }
            finally
            {
                if (hadVer) PlayerPrefs.SetInt(P + "ver", oldVer); else PlayerPrefs.DeleteKey(P + "ver");
                if (hadFlick) PlayerPrefs.SetFloat(P + "flick", oldFlick); else PlayerPrefs.DeleteKey(P + "flick");
                if (hadCancel) PlayerPrefs.SetFloat(P + "cancel", oldCancel); else PlayerPrefs.DeleteKey(P + "cancel");
                PlayerPrefs.Save();
                PadSettings.Reload();
            }
        }

        [Test]
        public void J_OldCancelDist30_OnTheDevice_IsNotUsed()
        {
            // 前の版の端末：取り消しの距離 30 が残っていて、保存の版がない。読みこむと 15 になる
            const string P = "chalkduel-pad-";
            bool hadVer = PlayerPrefs.HasKey(P + "ver"), hadCancel = PlayerPrefs.HasKey(P + "cancel");
            int oldVer = PlayerPrefs.GetInt(P + "ver", 0);
            float oldCancel = PlayerPrefs.GetFloat(P + "cancel", 0f);
            try
            {
                PlayerPrefs.DeleteKey(P + "ver");
                PlayerPrefs.SetFloat(P + "cancel", 30f);
                PadSettings.Reload();
                Assert.AreEqual(PadConfig.CANCEL_DIST, PadSettings.Cfg.CancelDist, "古い 30 は使わない");
                Assert.AreEqual(15f, PadSettings.Cfg.CancelDist);
                Assert.AreEqual(3, PlayerPrefs.GetInt(P + "ver", 0));
                // 版 2 のあと「調整」で変えた値は残る
                PlayerPrefs.SetFloat(P + "cancel", 22f);
                PadSettings.Reload();
                Assert.AreEqual(22f, PadSettings.Cfg.CancelDist, "新しい版で変えた値は使う");
            }
            finally
            {
                if (hadVer) PlayerPrefs.SetInt(P + "ver", oldVer); else PlayerPrefs.DeleteKey(P + "ver");
                if (hadCancel) PlayerPrefs.SetFloat(P + "cancel", oldCancel); else PlayerPrefs.DeleteKey(P + "cancel");
                PlayerPrefs.Save();
                PadSettings.Reload();
            }
        }

        [UnityTest]
        public IEnumerator E_Launch_ShowsHome_ThenChoosePracticeOrMatch()
        {
            // アプリを開いたときと同じ作り方（Bootstrap.Boot）で、もう一度 GameRoot を作る
            GameObject old = GameObject.Find(Bootstrap.RootName);
            if (old != null) Object.Destroy(old);
            yield return null;
            GameObject g = new GameObject(Bootstrap.RootName);
            Object.DontDestroyOnLoad(g);
            root = g.AddComponent<GameRoot>();
            g.AddComponent<TouchOverlay>();
            yield return Frames(2);
            // 起動したらホーム（オーナーの指示 2026-12-03：ここで一人でするかどうかを決める）
            Assert.AreEqual(AppState.Title, root.State, "ホームを出す");
            // ホームの「れんしゅう（ひとり）」と同じ入口
            root.StartPractice();
            yield return Frames(2);
            Assert.AreEqual(AppState.Play, root.State);
            Assert.IsNotNull(Sim.Practice, "練習");
            Assert.IsTrue(Sim.FoeAbsent, "相手なし");
            Assert.AreEqual(DummyMode.None, root.PracticeCfg.Dummy);
            Assert.IsTrue(Sim.PadRules, "技パッドの決まりが入っている");
            Assert.IsFalse(root.Paused, "メニューも出ていない");
            // ホームへもどって、CPU と試合
            root.QuitMatch();
            yield return Frames(1);
            Assert.AreEqual(AppState.Title, root.State);
            root.StartMatch(1);
            yield return Frames(2);
            Assert.AreEqual(AppState.Play, root.State);
            Assert.IsNull(Sim.Practice, "試合は練習ではない");
            Assert.IsFalse(Sim.FoeAbsent, "相手（CPU）がいる");
        }
    }
}
