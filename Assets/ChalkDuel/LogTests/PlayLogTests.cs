using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChalkDuel.Core;
using ChalkDuel.EditorTools;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.Log;
using NUnit.Framework;
using UnityEngine;

namespace ChalkDuel.LogTests
{
    /// <summary>
    /// プレイログ（Game/Log）の EditMode テスト。ファイルに書いて読み戻し、1行の形・点の列・上限を確かめる。
    /// 指は EnhancedTouch を通さず、PlayLog の FingerDown/Move/Up を直接呼ぶ（本物の指の道筋は PlayTests の TouchLogTests）。
    /// </summary>
    public class PlayLogTests
    {
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "chalkduel-logtest-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static List<Dictionary<string, object>> ReadLines(string path)
        {
            List<Dictionary<string, object>> r = new List<Dictionary<string, object>>();
            foreach (string l in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (l.Length == 0) continue;
                r.Add(JsonRead.Obj(JsonRead.Parse(l)));
            }
            return r;
        }

        private static List<Dictionary<string, object>> All(List<Dictionary<string, object>> ls, string type)
        {
            return ls.FindAll(d => (string)d["type"] == type);
        }

        private static Dictionary<string, object> One(List<Dictionary<string, object>> ls, string type)
        {
            List<Dictionary<string, object>> a = All(ls, type);
            Assert.AreEqual(1, a.Count, type + " の行の数");
            return a[0];
        }

        private PlayLog OpenLog()
        {
            PlayLog log = new PlayLog();
            log.Open(root);
            Assert.IsTrue(log.IsOpen, "ログが開けない");
            return log;
        }

        // ================= JSON の書き方 =================

        [Test]
        public void JsonOut_Numbers()
        {
            StringBuilder sb = new StringBuilder();
            JsonOut j = new JsonOut(sb);
            j.BeginArray()
                .Num(0, 2).Num(3.0, 2).Num(-1.5, 1).Num(0.125, 2).Num(-0.004, 2).Num(1e-7, 3)
                .Num(double.NaN, 1).Num(12345.678, 1).Int(-42).Int(0).Num(0.1, 3).Num(2.5, 0)
                .EndArray();
            Assert.AreEqual("[0,3,-1.5,0.13,0,0,null,12345.7,-42,0,0.1,3]", sb.ToString());
        }

        [Test]
        public void JsonOut_StringsRoundTrip()
        {
            StringBuilder sb = new StringBuilder();
            JsonOut j = new JsonOut(sb);
            string tricky = "a\"b\\c\nd\te\u0001ふ";
            j.BeginObject().Prop("s", tricky).Prop("b", true).PropNull("n").Key("o").BeginObject().EndObject().Key("a").BeginArray().EndArray().EndObject();
            Dictionary<string, object> d = JsonRead.Obj(JsonRead.Parse(sb.ToString()));
            Assert.AreEqual(tricky, d["s"]);
            Assert.AreEqual(true, d["b"]);
            Assert.IsNull(d["n"]);
            Assert.AreEqual(0, JsonRead.Obj(d["o"]).Count);
            Assert.AreEqual(0, JsonRead.Arr(d["a"]).Count);
        }

        // ================= 1行の形 =================

        [Test]
        public void Envelope_SessionStartAndEnd()
        {
            PlayLog log = OpenLog();
            string path = log.FilePath;
            StringAssert.EndsWith(Path.Combine(log.SessionId, PlayLog.FileName), path); // logs/<時刻>_<sid>/events.jsonl
            StringAssert.StartsWith(root, path);
            log.Close();
            List<Dictionary<string, object>> ls = ReadLines(path);
            Assert.GreaterOrEqual(ls.Count, 2);
            Assert.AreEqual("session_start", ls[0]["type"]);
            Assert.AreEqual("session_end", ls[ls.Count - 1]["type"]);
            foreach (Dictionary<string, object> d in ls)
            {
                foreach (string k in new[] { "t", "f", "sid", "mid", "r", "type" }) Assert.IsTrue(d.ContainsKey(k), "どの行にも " + k);
                Assert.AreEqual(log.SessionId, d["sid"]);
            }
            Dictionary<string, object> s0 = ls[0];
            Assert.AreEqual((double)PlayLog.FormatVersion, s0["v"]);
            Assert.AreEqual(Rules.VERSION, s0["rules"]);
            Dictionary<string, object> env = JsonRead.Obj(s0["env"]);
            foreach (string k in new[] { "model", "os", "screen", "dpi", "cssPx", "hz", "safe" }) Assert.IsTrue(env.ContainsKey(k), "env." + k);
            Assert.IsFalse(env.ContainsKey("name"), "持ち主が付けた端末の名前は書かない");
            Assert.AreEqual((double)ls.Count, ls[ls.Count - 1]["lines"]);
        }

        [Test]
        public void Finger_PathRoundTrip()
        {
            PlayLog log = OpenLog();
            double t = Time.realtimeSinceStartupAsDouble;
            Vector2[] ps = { new Vector2(100, 200), new Vector2(103.4f, 205), new Vector2(110, 212.6f), new Vector2(120, 220) };
            log.FingerDown(7, ps[0], t, new Vector2(20.5f, 20.5f), 0.25f);
            log.FingerMove(7, ps[1], t + 0.008, new Vector2(21f, 21f), 0.5f);
            log.FingerMove(7, ps[2], t + 0.0167, new Vector2(22f, 22f), 0.75f);
            log.FingerUp(7, ps[3], t + 0.025, new Vector2(0f, 0f), 0f, false);
            log.Frame();
            log.Close();
            Dictionary<string, object> f = One(ReadLines(log.FilePath), "finger");
            Assert.AreEqual(7.0, f["tid"]);
            Assert.AreEqual("idle", f["role"]); // InputReader が役目を知らせていない
            Assert.AreEqual(100.0, f["x"]);
            Assert.AreEqual(200.0, f["y"]);
            Assert.AreEqual("ended", f["end"]);
            Assert.AreEqual(4.0, f["n"]);
            Assert.AreEqual(false, f["trunc"]);
            Assert.AreEqual(25.0, (double)f["ms"], 0.05);
            List<object> path = JsonRead.Arr(f["path"]);
            Assert.AreEqual(4, path.Count);
            double[][] want =
            {
                new double[] { 100, 200, 0, 20.5, 20.5, 0.25 },
                new double[] { 103, 205, 8, 21, 21, 0.5 },
                new double[] { 110, 213, 16.7, 22, 22, 0.75 },
                new double[] { 120, 220, 25, 0, 0, 0 },
            };
            for (int i = 0; i < 4; i++)
            {
                List<object> p = JsonRead.Arr(path[i]);
                Assert.AreEqual(6, p.Count);
                for (int c = 0; c < 6; c++) Assert.AreEqual(want[i][c], (double)p[c], 0.051, "点 " + i + " の " + c + " 番目");
            }
        }

        [Test]
        public void Finger_PathCap()
        {
            PlayLog log = new PlayLog();
            log.MaxPathPoints = 5;
            log.Open(root);
            double t = Time.realtimeSinceStartupAsDouble;
            log.FingerDown(3, new Vector2(0, 0), t, Vector2.zero, 0f);
            for (int i = 1; i < 11; i++) log.FingerMove(3, new Vector2(i, i), t + i * 0.008, Vector2.zero, 0f);
            log.FingerUp(3, new Vector2(11, 11), t + 0.1, Vector2.zero, 0f, true);
            log.Frame();
            log.Close();
            Dictionary<string, object> f = One(ReadLines(log.FilePath), "finger");
            Assert.AreEqual(12.0, f["n"], "点の数は上限を超えても数え続ける");
            Assert.AreEqual(5, JsonRead.Arr(f["path"]).Count);
            Assert.AreEqual(true, f["trunc"]);
            Assert.AreEqual("canceled", f["end"]);
        }

        [Test]
        public void ByteCap_StopsAndMarks()
        {
            PlayLog log = new PlayLog();
            log.MaxBytes = 4000;
            log.Open(root);
            double t = Time.realtimeSinceStartupAsDouble;
            for (int k = 0; k < 40; k++)
            {
                log.FingerDown(100 + k, new Vector2(k, k), t, Vector2.zero, 0f);
                for (int i = 1; i < 10; i++) log.FingerMove(100 + k, new Vector2(k + i, k), t + i * 0.01, Vector2.zero, 0f);
                log.FingerUp(100 + k, new Vector2(k + 10, k), t + 0.1, Vector2.zero, 0f, false);
                log.Frame();
            }
            log.Close();
            Assert.IsTrue(log.Capped);
            List<Dictionary<string, object>> ls = ReadLines(log.FilePath);
            Assert.AreEqual(1, All(ls, "log_cap").Count);
            Assert.AreEqual("session_end", ls[ls.Count - 1]["type"], "上限のあとも session_end は書く");
            Assert.AreEqual(true, ls[ls.Count - 1]["capped"]);
            Assert.Less(All(ls, "finger").Count, 40);
            long size = new FileInfo(log.FilePath).Length;
            Assert.Less(size, 4000 + 1500, "上限 + log_cap と session_end のぶんまで");
        }

        // ================= 線・タップ・ボタン =================

        private static StrokeLogInfo MakeStroke(List<Vec2> pts, string src, int touchId, double t0)
        {
            List<double> times = new List<double>();
            for (int i = 0; i < pts.Count; i++) times.Add(t0 + i * 0.016);
            StrokeLogInfo info = new StrokeLogInfo();
            info.Src = src;
            info.TouchId = touchId;
            info.Points = pts;
            info.Times = times;
            info.T0 = t0;
            info.TEnd = t0 + pts.Count * 0.016 + 0.05;
            info.ScreenW = 1600;
            info.ScreenH = 900;
            info.Result = Gesture.Recognize(pts, info.ScreenW, info.ScreenH);
            return info;
        }

        [Test]
        public void Stroke_OutcomeAndPointsReRecognize()
        {
            PlayLog log = OpenLog();
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            log.MatchStarted(sim, 1, CharaId.Ken);
            log.OnStep(sim); // 1ラウンド目の RoundStart
            List<Vec2> pts = new List<Vec2>();
            for (int i = 0; i <= 30; i++) pts.Add(new Vec2(100.37f + i * 20f, 300.21f + (i % 2) * 1.3f));
            StrokeLogInfo info = MakeStroke(pts, "touch", -1, 10.0);
            Assert.AreEqual(GestureType.Line, info.Result.Type);
            sim.P1.Ki = 80f;
            log.StrokeFinished(info);
            sim.Events.Clear();
            StrokeOutcome oc = sim.TryStroke(0, info.Result.Type, false);
            Assert.AreEqual(StrokeOutcome.Cast, oc);
            log.OnStep(sim);
            log.Close();
            List<Dictionary<string, object>> ls = ReadLines(log.FilePath);
            Dictionary<string, object> s = One(ls, "stroke");
            Assert.AreEqual("touch", s["src"]);
            Assert.AreEqual("line", s["result"]);
            Assert.AreEqual("cast", s["outcome"]);
            Assert.IsNull(s["m"]);
            Assert.AreEqual(31.0, s["n"]);
            Assert.AreEqual(80.0, (double)s["ki"], 0.01);
            Assert.AreEqual(480.0, (double)s["ms"], 1.0);
            Assert.AreEqual(546.0, (double)s["holdMs"], 1.0);
            Assert.AreEqual((double)s["holdMs"] - (double)s["ms"], (double)s["stillMs"], 1.0);
            Assert.IsTrue(s.ContainsKey("st") && s["st"] != null);
            // 書いた点で見分け直すと、同じ答えになる
            List<object> jp = JsonRead.Arr(s["pts"]);
            List<Vec2> back = new List<Vec2>();
            foreach (object o in jp)
            {
                List<object> p = JsonRead.Arr(o);
                back.Add(new Vec2((float)JsonRead.Num(p[0]), (float)JsonRead.Num(p[1])));
            }
            List<object> scr = JsonRead.Arr(s["screen"]);
            Assert.AreEqual(info.Result.Type, Gesture.Recognize(back, (float)JsonRead.Num(scr[0]), (float)JsonRead.Num(scr[1])).Type);
            Assert.AreEqual(pts[3].x, back[3].x, 0.006);
            // 試合とラウンドの行
            Assert.AreEqual(1.0, One(ls, "round_start")["round"]);
            Dictionary<string, object> me = One(ls, "match_end");
            Assert.AreEqual("quit", me["result"], "試合の途中で閉じたら quit");
            Assert.AreEqual(One(ls, "match_start")["matchId"], One(ls, "round_start")["mid"]);
        }

        [Test]
        public void Stroke_FailKeepsMeasures()
        {
            PlayLog log = OpenLog();
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            List<Vec2> pts = new List<Vec2>();
            // 大きな「L」の字：まっすぐでも、まるでも、ジグザグでもない
            for (int i = 0; i <= 20; i++) pts.Add(new Vec2(200f, 100f + i * 20f));
            for (int i = 1; i <= 20; i++) pts.Add(new Vec2(200f + i * 20f, 500f));
            StrokeLogInfo info = MakeStroke(pts, "right-drag", -1, 5.0);
            Assert.AreEqual(GestureType.None, info.Result.Type);
            log.StrokeFinished(info);
            sim.Events.Clear();
            sim.TryStroke(0, info.Result.Type, false);
            log.OnStep(sim);
            log.Close();
            Dictionary<string, object> s = One(ReadLines(log.FilePath), "stroke");
            Assert.AreEqual("none", s["result"]);
            Assert.AreEqual("fail", s["outcome"]);
            Dictionary<string, object> m = JsonRead.Obj(s["m"]);
            Assert.AreEqual(info.Result.Corners, (int)JsonRead.Num(m["corners"]));
            Assert.AreEqual(info.Result.Straight, JsonRead.Num(m["straight"]), 1e-9);
        }

        [Test]
        public void Stroke_TapBecomesTapAttack()
        {
            PlayLog log = OpenLog();
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            List<Vec2> pts = new List<Vec2> { new Vec2(500, 200), new Vec2(504, 201) };
            StrokeLogInfo info = MakeStroke(pts, "touch", -1, 1.0);
            Assert.AreEqual(GestureType.Tap, info.Result.Type);
            log.StrokeFinished(info);
            sim.Events.Clear();
            sim.TryStroke(0, GestureType.Tap, false);
            log.OnStep(sim);
            log.Close();
            List<Dictionary<string, object>> ls = ReadLines(log.FilePath);
            Assert.AreEqual("tap", One(ls, "stroke")["outcome"]);
            Dictionary<string, object> ta = One(ls, "tap_attack");
            Assert.AreEqual("draw", ta["src"]);
            Assert.IsNull(ta["fid"]);
        }

        [Test]
        public void Stroke_DroppedOnReset()
        {
            PlayLog log = OpenLog();
            List<Vec2> pts = new List<Vec2>();
            for (int i = 0; i < 20; i++) pts.Add(new Vec2(100 + i * 30, 100));
            log.StrokeFinished(MakeStroke(pts, "q-key", -1, 1.0));
            log.InputReset();
            log.Close();
            Dictionary<string, object> s = One(ReadLines(log.FilePath), "stroke");
            Assert.AreEqual("dropped", s["outcome"]);
            Assert.AreEqual("q-key", s["src"]);
        }

        [Test]
        public void Buttons_OffsetNearMissAndPadLine()
        {
            float sw = Screen.width, sh = Screen.height;
            Vector2 cj;
            float rj;
            TouchLayout.Button(TouchLayout.Jump, sw, sh, out cj, out rj);
            if (rj <= 1f) Assert.Inconclusive("画面の大きさが取れない（" + sw + "x" + sh + "）");

            PlayLog log = OpenLog();
            double t = Time.realtimeSinceStartupAsDouble;
            // ジャンプのボタンのまん中から左へ半径の 0.5 倍
            Vector2 pa = cj + new Vector2(-0.5f * rj, 0f);
            log.FingerDown(1, pa, t, Vector2.zero, 0f);
            log.TouchRoleDecided(1, TouchRole.Jump, pa);
            log.FingerUp(1, pa, t + 0.05, Vector2.zero, 0f, false);
            // ジャンプのボタンの左、半径の 1.3 倍（押せていない＝おしい）
            Vector2 pj = cj + new Vector2(-1.3f * rj, 0f);
            log.FingerDown(2, pj, t, Vector2.zero, 0f);
            log.TouchRoleDecided(2, TouchRole.None, pj);
            log.FingerUp(2, pj, t + 0.05, Vector2.zero, 0f, false);
            // 技パッドの指：横スマッシュ（ため 50%）
            Vector2 pc = new Vector2(sw * 0.7f, sh * 0.6f);
            log.FingerDown(3, pc, t, Vector2.zero, 0f);
            log.FingerUp(3, pc + new Vector2(60f, 0f), t + 0.6, Vector2.zero, 0f, false);
            log.TouchRoleDecided(3, TouchRole.Pad, pc);
            PadLogInfo pi = new PadLogInfo();
            pi.TouchId = 3;
            pi.Result = "smash";
            pi.Dir = "side";
            pi.Move = GroundMove.SmashSide;
            pi.PeakSpeed = 900f;
            pi.DecideSpeed = 700f;
            pi.MaxDist = 40f;
            pi.PathLen = 45f;
            pi.Ms = 600.0;
            pi.PhaseMs = 520.0;
            pi.StillMs = 480.0;
            pi.Stage = 2;
            pi.StageMs = new float[] { 250f, 550f };
            pi.Mash = false;
            pi.Canceled = false;
            log.PadFinished(pi);
            log.Frame();
            log.Close();

            List<Dictionary<string, object>> ls = ReadLines(log.FilePath);
            List<Dictionary<string, object>> fs = All(ls, "finger");
            Assert.AreEqual(3, fs.Count);
            Dictionary<string, object> fa = fs.Find(d => (double)d["tid"] == 1);
            Assert.AreEqual("jump", fa["role"]);
            Dictionary<string, object> btn = JsonRead.Obj(fa["btn"]);
            Assert.AreEqual(0.5, JsonRead.Num(btn["d"]), 0.01);
            Assert.AreEqual(-0.5, JsonRead.Num(btn["dx"]), 0.01);
            Assert.AreEqual(0.0, JsonRead.Num(btn["dy"]), 0.01);
            Dictionary<string, object> fj = fs.Find(d => (double)d["tid"] == 2);
            Assert.AreEqual("none", fj["role"]);
            Dictionary<string, object> near = JsonRead.Obj(fj["near"]);
            Assert.AreEqual("jump", near["btn"]);
            Assert.AreEqual(1.3, JsonRead.Num(near["d"]), 0.01);
            Dictionary<string, object> fc = fs.Find(d => (double)d["tid"] == 3);
            Assert.AreEqual("pad", fc["role"]);
            Assert.AreEqual("smash", fc["res"]);
            Dictionary<string, object> pad = One(ls, "pad");
            Assert.AreEqual(fc["fid"], pad["fid"]);
            Assert.AreEqual("smash", pad["result"]);
            Assert.AreEqual("side", pad["dir"]);
            Assert.AreEqual("smash-side", pad["move"]);
            Assert.AreEqual(2.0, JsonRead.Num(pad["stage"]), 0.001);
            List<object> sms = JsonRead.Arr(pad["stageMs"]);
            Assert.AreEqual(2, sms.Count, "届いた段の数だけ");
            Assert.AreEqual(250.0, JsonRead.Num(sms[0]), 0.1);
            Assert.AreEqual(550.0, JsonRead.Num(sms[1]), 0.1);
            Assert.AreEqual(false, pad["mash"]);
            Assert.AreEqual(900.0, JsonRead.Num(pad["peak"]), 0.5);
            Assert.AreEqual(480.0, JsonRead.Num(pad["stillMs"]), 0.1);
            Assert.AreEqual(false, pad["canceled"]);
        }

        [Test]
        public void Move_LineFromCoreEvents()
        {
            PlayLog log = OpenLog();
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            log.MatchStarted(sim, 0, CharaId.Ken);
            sim.Events.Clear();
            SimEvent e = SimEvent.Make(SimEventType.GroundMove, 0, sim.P1.Pos);
            e.Move = GroundMove.SmashUp;
            e.Value = 3f;
            sim.Events.Add(e);
            SimEvent c = SimEvent.Make(SimEventType.SmashCancel, 1, sim.P2.Pos);
            c.Move = GroundMove.SmashDown;
            sim.Events.Add(c);
            log.OnStep(sim);
            log.Close();
            List<Dictionary<string, object>> ms = All(ReadLines(log.FilePath), "move");
            Assert.AreEqual(2, ms.Count);
            Assert.AreEqual("player", ms[0]["who"]);
            Assert.AreEqual("fire", ms[0]["phase"]);
            Assert.AreEqual("smash-up", ms[0]["move"]);
            Assert.AreEqual(3.0, JsonRead.Num(ms[0]["stage"]), 0.001);
            Assert.AreEqual("cpu", ms[1]["who"]);
            Assert.AreEqual("cancel", ms[1]["phase"]);
        }

        // ================= Info.plist =================

        private const string PlistSample =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
            "<plist version=\"1.0\">\n<dict>\n" +
            "\t<key>CFBundleName</key>\n\t<string>chalk-duel-unity</string>\n" +
            "\t<key>UIFileSharingEnabled</key>\n\t<false/>\n" +
            "\t<key>UISupportedInterfaceOrientations</key>\n\t<array>\n\t\t<string>UIInterfaceOrientationLandscapeLeft</string>\n\t</array>\n" +
            "</dict>\n</plist>\n";

        private static int Count(string s, string sub)
        {
            int n = 0, i = 0;
            while ((i = s.IndexOf(sub, i, StringComparison.Ordinal)) >= 0)
            {
                n++;
                i += sub.Length;
            }
            return n;
        }

        [Test]
        public void Plist_AddsFileSharingKeys()
        {
            string o = IosFileSharing.AddTrueKeys(PlistSample, IosFileSharing.Keys);
            StringAssert.Contains("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">", o);
            StringAssert.DoesNotContain("[]", o);
            StringAssert.Contains("<string>chalk-duel-unity</string>", o);
            StringAssert.Contains("UIInterfaceOrientationLandscapeLeft", o);
            StringAssert.DoesNotContain("<false", o);
            Assert.AreEqual(1, Count(o, "<key>UIFileSharingEnabled</key>"));
            Assert.AreEqual(1, Count(o, "<key>LSSupportsOpeningDocumentsInPlace</key>"));
            // key のすぐ次が <true />
            System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
            System.Xml.XmlReaderSettings rs = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null };
            using (System.Xml.XmlReader r = System.Xml.XmlReader.Create(new StringReader(o), rs)) doc.Load(r);
            System.Xml.XmlElement dict = doc.DocumentElement["dict"];
            foreach (string key in IosFileSharing.Keys)
            {
                System.Xml.XmlNode k = null;
                foreach (System.Xml.XmlNode n in dict.ChildNodes)
                    if (n.Name == "key" && n.InnerText == key) k = n;
                Assert.IsNotNull(k, key);
                Assert.AreEqual("true", k.NextSibling.Name, key + " の値");
            }
            // 2回かけても同じ
            Assert.AreEqual(o, IosFileSharing.AddTrueKeys(o, IosFileSharing.Keys));
        }
    }
}
