using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChalkDuel.Core;
using ChalkDuel.Game;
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
    /// タッチのプレイログを、本物に近い道筋で確かめる（PlayMode）。
    /// Input System に「にせのタッチ画面」を足し、指のできごと（TouchState）を流す。
    /// できごとは EnhancedTouch → InputReader（役目を決める）→ Core（試合）→ PlayLog と、ゲームと同じ道を通る。
    /// 1コマに同じ指の「動いた」を何個か流して、コマの間の点が残る（n &gt; nf）ことも見る。
    /// 本物の指ではないので、radius・pressure はテストが入れた値になる。
    /// できたログは環境変数 CHALKDUEL_TOUCHLOG のフォルダ（なければ プロジェクトの Logs/TouchLogTest）に残す。集計の道具で読める。
    /// </summary>
    public class TouchLogTests
    {
        private Touchscreen ts;
        private double clock;
        private float sw, sh;

        private static string OutDir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_TOUCHLOG");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/TouchLogTest");
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>指のできごとを1つ流す（p は左上が原点のピクセル）。時刻は少しずつ進める</summary>
        private void Send(int id, TouchPhase ph, Vector2 p)
        {
            // 本物の指と同じく、できごとの時刻はいまより少しあと（InputReader は「前に読んだ時刻より後に置いた指」を見る）
            clock = System.Math.Max(clock + 0.004, InputState.currentTime + 0.001);
            TouchState st = new TouchState();
            st.touchId = id;
            st.phase = ph;
            st.position = new Vector2(p.x, sh - p.y);
            st.pressure = 0.5f;
            st.radius = new Vector2(12f, 12f);
            InputSystem.QueueStateEvent(ts, st, clock);
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>a から b へ、frames コマかけて、1コマに perFrame 回ずつ動かす</summary>
        private IEnumerator Drag(int id, Vector2 a, Vector2 b, int frames, int perFrame)
        {
            Send(id, TouchPhase.Began, a);
            yield return null;
            int total = frames * perFrame;
            for (int f = 0; f < frames; f++)
            {
                for (int k = 1; k <= perFrame; k++)
                {
                    float u = (f * perFrame + k) / (float)total;
                    Send(id, TouchPhase.Moved, Vector2.Lerp(a, b, u));
                }
                yield return null;
            }
            Send(id, TouchPhase.Ended, b);
            yield return null;
        }

        private static List<Dictionary<string, object>> ReadLines(string path)
        {
            List<Dictionary<string, object>> r = new List<Dictionary<string, object>>();
            foreach (string l in File.ReadAllLines(path))
                if (l.Length > 0) r.Add((Dictionary<string, object>)ChalkDuel.Game.Log.JsonRead.Parse(l));
            return r;
        }

        [UnityTest]
        public IEnumerator FakeTouches_WriteTouchLog()
        {
            InputSettings set = InputSystem.settings;
            InputSettings.BackgroundBehavior oldBg = set.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode oldEd = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            ts = InputSystem.AddDevice<Touchscreen>();
            ControlMode oldMode = PadSettings.Mode;
            PadSettings.SetMode(ControlMode.Gesture, false); // このテストはジェスチャー（技パッド）の指を流す
            GameRoot root = null;
            string path = null;
            try
            {
                yield return Frames(2);
                root = Object.FindAnyObjectByType<GameRoot>();
                Assert.IsNotNull(root, "GameRoot がない");
                sw = Screen.width;
                sh = Screen.height;
                Assert.Greater(sw, 100f, "画面の大きさ");
                root.Log.Open(OutDir());
                Assert.IsTrue(root.Log.IsOpen);
                Assert.IsTrue(InputSystem.settings.disableRedundantEventsMerging, "ログの間はできごとをまとめない");
                path = root.Log.FilePath;
                clock = InputState.currentTime;

                root.SetChara(CharaId.Ken);
                root.StartMatch(0);
                float until = Time.realtimeSinceStartup + 10f;
                while (root.Match.RoundTimer > 0f && Time.realtimeSinceStartup < until) yield return null;
                Assert.LessOrEqual(root.Match.RoundTimer, 0f, "「ラウンド 1」が終わらない");
                yield return Frames(2);

                Vector2 c;
                float r;
                // 1) ジャンプのボタン：まん中から左へ半径の 0.3 倍
                TouchLayout.Button(TouchLayout.Jump, sw, sh, out c, out r);
                Vector2 pa = c + new Vector2(-0.3f * r, 0f);
                Send(11, TouchPhase.Began, pa);
                yield return null;
                Send(11, TouchPhase.Ended, pa);
                yield return Frames(2);

                // 2) ジャンプのボタンのすぐ左（半径の 1.3 倍）＝押しそこね。技パッドのタップ（弱）になるはず
                Vector2 pj = c + new Vector2(-1.3f * r, 0f);
                Send(12, TouchPhase.Began, pj);
                yield return null;
                Send(12, TouchPhase.Ended, pj + new Vector2(1f, 0f));
                yield return Frames(30); // 着地と攻撃の間を待つ

                // 3) 技パッドで長押ししてから横にまっすぐ描く（1コマに3回ずつ動かす）
                root.Match.P1.Ki = Rules.KI_MAX;
                Vector2 h0 = new Vector2(sw * 0.55f, sh * 0.4f);
                Send(13, TouchPhase.Began, h0);
                yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.45f); // 長押しになってから 0.45 秒止めておく
                Vector2 h1 = new Vector2(sw * 0.95f, sh * 0.4f);
                for (int f = 0; f < 8; f++)
                {
                    for (int k = 1; k <= 3; k++) Send(13, TouchPhase.Moved, Vector2.Lerp(h0, h1, (f * 3 + k) / 24f));
                    yield return null;
                }
                Send(13, TouchPhase.Ended, h1);
                yield return Frames(3);

                // 4) 技パッドでちょんと触る（置いて離すのが同じコマ）→ 弱
                Send(14, TouchPhase.Began, new Vector2(sw * 0.7f, sh * 0.5f));
                Send(14, TouchPhase.Ended, new Vector2(sw * 0.7f, sh * 0.5f));
                yield return Frames(3);
                // 連打の間（前のタップから 0.35 秒・弱のコンボ）を過ぎてから置く。連打中の指は長押しにならない
                yield return new WaitForSecondsRealtime(PadSettings.Cfg.MashWindow + 0.05f);
                for (int i = 0; i < 120 && root.Match.P1.ComboT > 0f; i++) yield return null;

                // 5) 技パッドで長押し（動かさない）を Core の 60 回ぶん → 気のため
                Vector2 pc = new Vector2(sw * 0.7f, sh * 0.6f);
                Send(15, TouchPhase.Began, pc);
                long stepUntil = root.Match.StepCount + 60;
                float tUntil = Time.realtimeSinceStartup + 10f;
                while (root.Match.StepCount < stepUntil && Time.realtimeSinceStartup < tUntil) yield return null;
                Send(15, TouchPhase.Ended, pc);
                yield return Frames(3);

                // 6) スティック：左下から右へ
                yield return Drag(16, new Vector2(sw * 0.15f, sh * 0.8f), new Vector2(sw * 0.15f + 80f, sh * 0.8f), 10, 2);
                yield return Frames(2);

                root.QuitMatch();
                yield return null;
                root.Log.Close();
                Assert.IsFalse(InputSystem.settings.disableRedundantEventsMerging, "閉じたら設定を戻す");
            }
            finally
            {
                if (root != null) root.Log.Close();
                if (ts != null) InputSystem.RemoveDevice(ts);
                PadSettings.SetMode(oldMode, false);
                set = InputSystem.settings;
                set.backgroundBehavior = oldBg;
                set.editorInputBehaviorInPlayMode = oldEd;
            }

            Debug.Log("[ChalkDuel] touch log: " + path);
            List<Dictionary<string, object>> ls = ReadLines(path);
            List<Dictionary<string, object>> fingers = ls.FindAll(d => (string)d["type"] == "finger");
            Dictionary<string, object> F(double tid) { return fingers.Find(d => (double)d["tid"] == tid); }

            Dictionary<string, object> fa = F(11);
            Assert.IsNotNull(fa, "ジャンプのボタンの指");
            Assert.AreEqual("jump", fa["role"]);
            Assert.AreEqual(0.3, (double)((Dictionary<string, object>)fa["btn"])["d"], 0.02);

            List<Dictionary<string, object>> pads = ls.FindAll(d => (string)d["type"] == "pad");
            Dictionary<string, object> P(Dictionary<string, object> f) { return pads.Find(d => d["fid"] != null && (double)d["fid"] == (double)f["fid"]); }

            Dictionary<string, object> fj = F(12);
            Assert.AreEqual("pad", fj["role"]);
            Assert.AreEqual("jab", fj["res"]);
            Assert.AreEqual("jump", ((Dictionary<string, object>)fj["near"])["btn"]);
            Assert.AreEqual("jab", P(fj)["result"]);

            Dictionary<string, object> fd = F(13);
            Assert.AreEqual("pad", fd["role"]);
            Assert.AreEqual("draw", fd["res"]);
            Assert.GreaterOrEqual((double)fd["n"], 24.0, "置く1 + 動く24 + 離す1");
            Assert.Greater((double)fd["n"], (double)fd["nf"], "コマの間の点も残る");
            Assert.AreEqual(12.0, (double)((List<object>)((List<object>)fd["path"])[1])[3], 0.01, "radius");
            Assert.AreEqual(0.5, (double)((List<object>)((List<object>)fd["path"])[1])[5], 0.001, "pressure");
            Dictionary<string, object> sline = ls.Find(d => (string)d["type"] == "stroke" && d["fid"] != null && (double)d["fid"] == (double)fd["fid"]);
            Assert.IsNotNull(sline, "線の行");
            Assert.AreEqual("touch", sline["src"]);
            Assert.AreEqual("line", sline["result"]);
            Assert.AreEqual("cast", sline["outcome"]);
            Assert.AreEqual("draw", P(fd)["result"]);
            Assert.Greater((double)P(fd)["stillMs"], 250.0, "長押しの間は止まっている");

            Dictionary<string, object> ft = F(14);
            Assert.AreEqual("pad", ft["role"]);
            Assert.AreEqual("jab", P(ft)["result"]);

            Dictionary<string, object> fc = F(15);
            Assert.AreEqual("pad", fc["role"]);
            Assert.AreEqual("hold", P(fc)["result"]);
            Assert.Greater((double)fc["ms"], 500.0);
            Assert.IsTrue(ls.Exists(d => (string)d["type"] == "charge" && (string)d["who"] == "player" && (string)d["phase"] == "start"), "ためが始まった行");

            Assert.AreEqual("stick", F(16)["role"]);

            foreach (string t in new[] { "session_start", "match_start", "round_start", "match_end", "session_end" })
                Assert.IsTrue(ls.Exists(d => (string)d["type"] == t), t);
            Assert.AreEqual("quit", ls.Find(d => (string)d["type"] == "match_end")["result"]);
        }
    }
}
