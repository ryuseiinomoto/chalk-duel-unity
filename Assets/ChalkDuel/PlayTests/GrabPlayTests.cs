using System.Collections;
using System.IO;
using ChalkDuel.Core;
using ChalkDuel.Game;
using ChalkDuel.Game.Feel;
using ChalkDuel.Game.Inputs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// つかみ（右側の2本指）を、にせのタッチで確かめる（PlayMode。docs/thumb-pad-design.md の 9 章）。
    /// 指のできごとは EnhancedTouch → InputReader（Pinch で見分ける）→ Core と、ゲームと同じ道を通る。
    /// 練習モード（相手は立っているだけ）で試す。本物の指・本物の振動ではない（手ざわりはこのテストでは分からない）。
    /// 構えの見た目を 50 番台の絵に残す（CHALKDUEL_SHOTS のフォルダ）。
    /// </summary>
    public class GrabPlayTests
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

        private IEnumerator Setup()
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
            root.PracticeCfg.Dummy = DummyMode.Stand; // 入ったときは「相手なし」なので、つかめる相手を立たせる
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

        /// <summary>相手（練習の相手。立っているだけ）の 1.6 手前で、相手の方を向いて立つ。カメラが回りきるのを待つ</summary>
        private IEnumerator StandInFront()
        {
            for (int i = 0; i < 120; i++)
            {
                Fighter p = Sim.P1;
                if (p.Lag <= 0f && p.AtkCd <= 0f && p.OnGround && Sim.HitStop <= 0f && !p.InGrab && !Sim.P2.InGrab && !Sim.P2.Thrown) break;
                yield return null;
            }
            Fighter a = Sim.P1, b = Sim.P2;
            b.Pos = Sim_PracticeHome();
            b.Vel = Vec3.Zero;
            a.Pos = new Vec3(b.Pos.x - 1.6f, 0f, b.Pos.z);
            a.Vel = Vec3.Zero;
            a.Yaw = Mathf.PI / 2f; // +x（相手の方）
            for (int i = 0; i < 40; i++)
            {
                a.Pos = new Vec3(b.Pos.x - 1.6f, 0f, b.Pos.z);
                yield return null;
            }
        }

        private static Vec3 Sim_PracticeHome() { return ChalkDuel.Core.Sim.PracticeHome; }

        private string State()
        {
            Fighter p = Sim.P1, c = Sim.P2;
            return "（構え " + p.GrabStance + "、持つ " + p.Holding + "、持たれる " + c.Held + "、のこり " + p.HoldLeft + "、すき " + p.Lag
                + "、入力の構え " + root.Reader.GrabStanceActive + "、間 " + Vec3.Distance(p.Pos, c.Pos) + "、投げ " + p.LastThrow + "）";
        }

        /// <summary>右側に2本：1本目を置き、2本目を 120 CSS px 右に置く（構え）</summary>
        private IEnumerator TwoFingers(int a, int b)
        {
            Send(a, TouchPhase.Began, PadPos, Now());
            yield return Frames(2);
            Send(b, TouchPhase.Began, PadPos + Css(120f, 0f), Now());
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator Stance_Pinch_Grab_ThenStickThrows()
        {
            try
            {
                yield return Setup();
                yield return StandInFront();
                int hit0 = Haptics.CueCount(HapticCue.GrabHit);
                int stance0 = Haptics.CueCount(HapticCue.StanceEnter);
                yield return TwoFingers(10, 11);
                Assert.IsTrue(root.Reader.GrabStanceActive, "2本目で構え" + State());
                Assert.IsTrue(Sim.P1.GrabStance, "Core も構え" + State());
                if (Haptics.Enabled) Assert.AreEqual(stance0 + 1, Haptics.CueCount(HapticCue.StanceEnter), "構えの「トッ」");
                SaveShot("50-grab-stance");

                // 2本目を 1本目の方へ 50 px（120 → 70：42% ちぢむ）
                Send(11, TouchPhase.Moved, PadPos + Css(95f, 0f), Now());
                yield return null;
                Send(11, TouchPhase.Moved, PadPos + Css(70f, 0f), Now());
                yield return Frames(3);
                Assert.IsTrue(Sim.P1.Holding, "つかんだ" + State());
                Assert.IsTrue(Sim.P2.Held, "相手は持たれている");
                if (Haptics.Enabled) Assert.AreEqual(hit0 + 1, Haptics.CueCount(HapticCue.GrabHit), "つかんだ振動");
                SaveShot("51-grab-hold");

                // 指を離しても持ったまま
                Send(10, TouchPhase.Ended, PadPos, Now());
                Send(11, TouchPhase.Ended, PadPos + Css(70f, 0f), Now());
                yield return Frames(2);
                Assert.IsTrue(Sim.P1.Holding, "指を離しても持ったまま" + State());
                Assert.IsFalse(root.Reader.GrabStanceActive);

                // 持ったまま右側をタップ → つかみ攻撃（何が出るかをログと絵に残す。2026-12-03 オーナー「実際に攻撃されるように」）
                float hpBefore = Sim.P2.Hp;
                int atk0 = Haptics.CueCount(HapticCue.GrabAttack);
                Send(12, TouchPhase.Began, PadPos, Now());
                yield return null;
                Send(12, TouchPhase.Ended, PadPos, Now());
                yield return Frames(2);
                Debug.Log("[GrabAttackLook] 攻撃の回数 " + Sim.P1.GrabAttacks + "、体力 " + hpBefore + " → " + Sim.P2.Hp
                    + "、持つ側の振り Swing " + Sim.P1.Swing + "、つかまれた側のひるみ Stun " + Sim.P2.Stun + "・点滅 Flash " + Sim.P2.Flash
                    + "、振動（つかみ攻撃）" + (Haptics.CueCount(HapticCue.GrabAttack) - atk0) + "、ヒットストップ " + Sim.HitStop);
                SaveShot("54-grab-attack");
                Assert.AreEqual(1, Sim.P1.GrabAttacks, "つかみ攻撃が出た" + State());
                Assert.Greater(root.ViewOf(0).GrabPunchLeft, 0f, "持つ側のなぐる動き");
                Assert.Greater(root.ViewOf(1).GrabRecoilLeft, 0f, "つかまれた側ののけぞり");
                Assert.Greater(Sim.P2.Flash, 0f, "つかまれた側の点滅");
                Assert.AreEqual(hpBefore - Rules.GRAB_ATTACK_DMG, Sim.P2.Hp, 1e-3f, "ダメージが入った");
                Assert.IsTrue(Sim.P1.Holding, "つかみ攻撃のあとも持ったまま" + State());

                // 左のスティックを前（画面の上）へ倒す → 前投げ（つかんだときスティックはまん中だった）
                float r0 = TouchLayout.StickRadius(sw, sh);
                Send(20, TouchPhase.Began, StickPos, Now());
                yield return null;
                Send(20, TouchPhase.Moved, StickPos + new Vector2(0f, -r0), Now());
                yield return Frames(3);
                Assert.AreEqual(ThrowDir.Forward, Sim.P1.LastThrow, "前に倒したら前投げ" + State());
                Assert.IsFalse(Sim.P1.Holding, "投げたら持っていない");
                Send(20, TouchPhase.Ended, StickPos + new Vector2(0f, -r0), Now());
                float until = Time.realtimeSinceStartup + 3f;
                while (Sim.P2.Thrown && Time.realtimeSinceStartup < until) yield return null;
                Assert.IsFalse(Sim.P2.Thrown, "投げた相手が落ちた");
                Assert.Greater(Vec3.Distance(Sim.P1.Pos, Sim.P2.Pos), 2.5f, "前へ飛んだ" + State());
            }
            finally
            {
                Teardown();
            }
        }

        [UnityTest]
        public IEnumerator Stance_ReleaseWithoutPinch_Cancels_AndDropsTheThumbCharge()
        {
            try
            {
                yield return Setup();
                yield return StandInFront();
                // 1本目で長押し（気ため）にしてから 2本目を置く → 気ためは捨てる
                Send(30, TouchPhase.Began, PadPos, Now());
                yield return new WaitForSecondsRealtime(PadSettings.Cfg.HoldTime + 0.15f);
                yield return Frames(2);
                Assert.IsTrue(root.Reader.PadCharging, "はじめは長押しの気ため");
                Send(31, TouchPhase.Began, PadPos + Css(120f, 0f), Now());
                yield return Frames(3);
                Assert.IsTrue(root.Reader.GrabStanceActive, "構え");
                Assert.IsFalse(root.Reader.PadCharging, "構えに入ったら気ためは捨てる");
                Assert.IsFalse(Sim.P1.Charging, "Core も気ためしていない" + State());

                // ちぢめずに離す → 取り消し（短いすき）
                Send(31, TouchPhase.Ended, PadPos + Css(118f, 0f), Now());
                yield return Frames(2);
                Assert.IsFalse(root.Reader.GrabStanceActive);
                Assert.IsFalse(Sim.P1.GrabStance, "構えが終わった" + State());
                Assert.IsFalse(Sim.P1.Holding, "つかんでいない");
                Assert.Greater(Sim.P1.Lag, 0f, "取り消しの短いすき" + State());
                // 残った1本目は、離すまで何もしない（タップにも長押しにもならない）
                Send(30, TouchPhase.Ended, PadPos, Now());
                yield return Frames(3);
                Assert.IsFalse(root.Reader.PadCharging);
                Assert.AreEqual(PadPhase.Idle, root.Reader.PadPhase);
            }
            finally
            {
                Teardown();
            }
        }

        // ---- 絵（FighterLookTests と同じやり方）----

        private const int W = 960, H = 720;

        private void SaveShot(string name)
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            Transform me = root.ViewOf(0).Root;
            GameObject go = new GameObject("GrabShotCam");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.fieldOfView = 45f;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 200f;
            Vector3 mid = (me.position + root.ViewOf(1).Root.position) * 0.5f;
            Vector3 side = Vector3.Cross(root.ViewOf(1).Root.position - me.position, Vector3.up).normalized;
            go.transform.position = mid + side * 4.2f + Vector3.up * 1.8f;
            go.transform.rotation = Quaternion.LookRotation(mid + Vector3.up * 1.0f - go.transform.position, Vector3.up);
            Camera main = Camera.main;
            if (main != null)
            {
                c.clearFlags = main.clearFlags;
                c.backgroundColor = main.backgroundColor;
            }
            RenderTexture rt = new RenderTexture(W, H, 24);
            c.targetTexture = rt;
            c.aspect = W / (float)H;
            c.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            c.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(d, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(go);
        }
    }
}
