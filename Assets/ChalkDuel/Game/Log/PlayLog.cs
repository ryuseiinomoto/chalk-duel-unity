using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ChalkDuel.Core;
using ChalkDuel.Game.Inputs;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using EFinger = UnityEngine.InputSystem.EnhancedTouch.Finger;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ChalkDuel.Game.Log
{
    /// <summary>
    /// タッチのプレイログ（設計: docs/touch-log-design.md）。1行1件の JSONL を
    /// Application.persistentDataPath/logs/&lt;始めた時刻&gt;_&lt;sid&gt;/events.jsonl に書く。
    ///  - 指の点：EnhancedTouch の onFingerDown / onFingerMove / onFingerUp（入力のできごと1件ごと）で足す
    ///  - 指の役目・カメラのタップ・線：InputReader が IInputLogSink で知らせる（入力の動きは変えない）
    ///  - 線の結果・試合とラウンド・ため：Core の Events と Fighter の状態を Step のあとに読む
    /// 文字にするのは、できごとのときだけ（毎コマは作らない）。約3秒おきに LogWriter（別スレッド）にわたす。
    /// ログのまちがいでゲームが止まらないように、外から呼ばれる入口はすべて例外を受け止め、あればログを閉じる。
    /// </summary>
    public sealed class PlayLog : IInputLogSink
    {
        /// <summary>このログの形の版（session_start.v）</summary>
        public const int FormatVersion = 1;
        /// <summary>環境変数。"0" ならログを取らない</summary>
        public const string EnvSwitch = "CHALKDUEL_LOG";
        public const string FileName = "events.jsonl";
        public const int MaxFingers = 10;
        /// <summary>「おしい」とみなす範囲（ボタンの半径の何倍か）。下は押せたかの判定（TouchLayout.HIT_SCALE）</summary>
        public const float NearMin = TouchLayout.HIT_SCALE, NearMax = 1.6f;

        /// <summary>1セッションのファイルの上限（文字数。中身はほぼ英数字なのでバイト数とほぼ同じ）</summary>
        public long MaxBytes = 48L * 1024 * 1024;
        /// <summary>1本の指でためる点の上限（120 Hz で約 50 秒）</summary>
        public int MaxPathPoints = 6000;
        /// <summary>
        /// 離した指の行を書くのを、Frame() 何回ぶん待つか。
        /// 同じコマで置いて離した指は、InputReader には1〜2コマおくれて「離した」と見える。
        /// すぐ書くと、あとから来る役目の結果（線・タップ攻撃）と結びつけられないので少し待つ。
        /// </summary>
        public int EndWaitFrames = 3;
        /// <summary>この秒ごとに書き出し用のスレッドにわたす</summary>
        public double FlushSec = 3.0;

        private struct Sample
        {
            public float X, Y, Ms, Rx, Ry, P;
        }

        private struct St
        {
            public float Ki, Hp, Dist;
            public bool Busy, Air;
        }

        private sealed class FingerRec
        {
            public bool Used;
            public int TouchId;
            public int Fid;
            public TouchRole Role;
            public Vector2 Down;
            public double Start, Last;
            public bool Ended, Canceled;
            public int EndWait;
            public readonly List<Sample> Path = new List<Sample>(256);
            public int N, Nf, LastFrame;
            public float MaxMovePx;
            public bool HasSt;
            public St St;
            public string Res;
            public int BtnIdx, NearIdx;
            public float BtnDx, BtnDy, BtnD, NearD;
        }

        private bool open;
        private bool failed;
        private string sid;
        private string dirName;
        private LogWriter writer;
        private double t0;
        private readonly StringBuilder line = new StringBuilder(4096);
        private readonly StringBuilder pending = new StringBuilder(64 * 1024);
        private readonly JsonOut j;
        private char[] chars = new char[64 * 1024];
        private double lastFlush;
        private long charsTotal;
        private bool capped;
        private long lines, droppedLines;

        private readonly FingerRec[] fingers = new FingerRec[MaxFingers];
        private int nextFid = 1;
        private bool subscribed;
        // Input System の「同じ指の動きを1コマにまとめる」設定を、ログを開いている間だけ切る（5章）
        private UnityEngine.InputSystem.InputSettings mergeOrig, mergeCopy, mergeFlipped;

        /// <summary>
        /// true なら、ログを開いている間 Input System の disableRedundantEventsMerging を true にする（閉じたら戻す。やり方は DisableEventMerging）。
        /// 既定（false）のままだと、1コマの中の同じ指の「動いた」できごとは最後の1つにまとめられ、コマの間の点が取れない。
        /// まとめても切っても、InputReader が読む値（指はそのコマの最後の位置、マウスの動き量とホイールはコマの中の合計）は変わらない。
        /// </summary>
        public bool KeepSubFrameMoves = true;
        private Action<EFinger> onDown, onMove, onUp;

        // 試合
        private Sim sim;
        private string mid;
        private int round;
        private int matchCount;
        private bool matchOpen;
        private double matchT0, roundT0;
        private readonly HitKind[] lastHitKind = new HitKind[2];
        private readonly bool[] hadHit = new bool[2];
        private readonly bool[] wasCharging = new bool[2];
        private readonly float[] chargeKi0 = new float[2];
        private readonly int[] chargeSteps = new int[2];

        // つかみ（自分の1回ぶん。指で出してから、外れる・投げる・ふりほどかれるまで。docs/thumb-pad-design.md の 9 章）
        private bool grabOpen, grabHasPinch;
        private GrabPinchInfo grabPinch;
        // 右側の2本目の指の数（試合ごと。match_end に書く）
        private int gfStance, gfTooClose, gfHolding, gfExtra, gfCancel, gfTooSlow;

        // 描き終えて、Core の結果を待っている線
        private bool hasPendingStroke;
        private string psSrc;
        private int psFid;
        private GestureResult psResult;
        private readonly List<float> psX = new List<float>(256), psY = new List<float>(256), psMs = new List<float>(256);
        private double psHoldMs, psMs0;
        private float psSw, psSh, psCssPx, psKi, psTapDist;
        private double psTapMs;
        private bool psHasSt;
        private St psSt;

        // 画面
        private int lastW, lastH;
        private Rect lastSafe;
        private ScreenOrientation lastOri;

        public PlayLog()
        {
            j = new JsonOut(line);
            for (int i = 0; i < MaxFingers; i++) fingers[i] = new FingerRec();
            onDown = OnFingerDown;
            onMove = OnFingerMove;
            onUp = OnFingerUp;
        }

        public bool IsOpen { get { return open; } }
        public string SessionId { get { return sid; } }
        /// <summary>events.jsonl の場所（開いていなければ null）</summary>
        public string FilePath { get; private set; }
        public long LinesWritten { get { return lines; } }
        public bool Capped { get { return capped; } }

        /// <summary>何もしないで開いてよいか：バッチモード（テスト）ではなく、環境変数 CHALKDUEL_LOG が "0" でない</summary>
        public static bool AutoEnabled()
        {
            if (Application.isBatchMode) return false;
            string v = Environment.GetEnvironmentVariable(EnvSwitch);
            return v != "0";
        }

        /// <summary>ログのフォルダの親（Application.persistentDataPath/logs）</summary>
        public static string DefaultRoot()
        {
            return Path.Combine(Application.persistentDataPath, "logs");
        }

        private static double Now()
        {
            return Time.realtimeSinceStartupAsDouble;
        }

        // ================= 開く・閉じる =================

        /// <summary>root の下に新しいセッションのフォルダを作って書きはじめる。開いていれば何もしない</summary>
        public void Open(string root)
        {
            if (open) return;
            try
            {
                failed = false;
                capped = false;
                charsTotal = 0;
                lines = 0;
                droppedLines = 0;
                pending.Length = 0;
                sid = NewSid();
                dirName = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + sid;
                string dir = Path.Combine(root, dirName);
                Directory.CreateDirectory(dir);
                FilePath = Path.Combine(dir, FileName);
                writer = new LogWriter(FilePath);
                t0 = Now();
                lastFlush = t0;
                open = true;
                mid = null;
                round = 0;
                matchOpen = false;
                for (int i = 0; i < MaxFingers; i++) fingers[i].Used = false;
                nextFid = 1;
                recentNext = 0;
                recentCount = 0;
                WriteSessionStart();
                RememberScreen();
                TrySubscribe();
                if (KeepSubFrameMoves) DisableEventMerging();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>残りを書き切って閉じる（何回呼んでもよい）</summary>
        public void Close()
        {
            if (!open) return;
            try
            {
                for (int i = 0; i < MaxFingers; i++)
                {
                    if (!fingers[i].Used) continue;
                    WriteFinger(fingers[i]);
                    fingers[i].Used = false;
                }
                if (hasPendingStroke) WritePendingStroke("dropped");
                if (matchOpen) WriteMatchEnd("quit");
                Begin("session_end");
                j.Prop("lines", lines + 1);
                j.Prop("bytes", charsTotal);
                j.Prop("droppedLines", droppedLines);
                j.Prop("capped", capped);
                j.Prop("sec", Now() - t0, 1);
                End(true);
                FlushToWriter();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChalkDuel] ログを閉じるときのエラー: " + e.Message);
            }
            open = false;
            Unsubscribe();
            RestoreEventMerging();
            if (writer != null)
            {
                writer.Dispose();
                writer = null;
            }
        }

        /// <summary>
        /// できごとをまとめないようにする。
        ///  - いまの設定が一時もの（HideAndDontSave。プロジェクトに設定のファイルが無いときの既定）なら、その場で切りかえて、閉じたら戻す。
        ///    NOTE: 一時ものを InputSystem.settings の差しかえで外すと、Input System がそれを消してしまう（InputManager.settings）ので差しかえない
        ///  - ファイルの設定なら書きかえず、写し（一時もの）に差しかえる。戻すときに元のファイルの設定を入れれば、写しは Input System が消す
        /// </summary>
        private void DisableEventMerging()
        {
            UnityEngine.InputSystem.InputSettings cur = UnityEngine.InputSystem.InputSystem.settings;
            if (cur == null || cur.disableRedundantEventsMerging || mergeCopy != null || mergeFlipped != null) return;
            if (cur.hideFlags == HideFlags.HideAndDontSave)
            {
                cur.disableRedundantEventsMerging = true;
                mergeFlipped = cur;
                return;
            }
            mergeOrig = cur;
            mergeCopy = UnityEngine.Object.Instantiate(cur);
            mergeCopy.hideFlags = HideFlags.HideAndDontSave;
            mergeCopy.disableRedundantEventsMerging = true;
            UnityEngine.InputSystem.InputSystem.settings = mergeCopy;
        }

        private void RestoreEventMerging()
        {
            try
            {
                if (mergeFlipped != null) mergeFlipped.disableRedundantEventsMerging = false;
                if (mergeCopy != null)
                {
                    if (UnityEngine.InputSystem.InputSystem.settings == mergeCopy && mergeOrig != null) UnityEngine.InputSystem.InputSystem.settings = mergeOrig;
                    else if (UnityEngine.InputSystem.InputSystem.settings != mergeCopy) UnityEngine.Object.DestroyImmediate(mergeCopy);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ChalkDuel] Input System の設定を戻せなかった: " + e.Message);
            }
            mergeFlipped = null;
            mergeCopy = null;
            mergeOrig = null;
        }

        /// <summary>たまっている分を、いまのスレッドでその場で書き切る（アプリが裏に回るときなど）</summary>
        public void FlushNow()
        {
            if (!open) return;
            try
            {
                FlushToWriter();
                writer.DrainNow();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void Fail(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogWarning("[ChalkDuel] プレイログを止めた: " + e);
            open = false;
            Unsubscribe();
            RestoreEventMerging();
            if (writer != null)
            {
                try { writer.Dispose(); }
                catch (Exception) { }
                writer = null;
            }
        }

        private static string NewSid()
        {
            const string abc = "0123456789abcdefghijklmnopqrstuvwxyz";
            long v = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond;
            StringBuilder s = new StringBuilder(12);
            while (v > 0)
            {
                s.Insert(0, abc[(int)(v % 36)]);
                v /= 36;
            }
            System.Random r = new System.Random();
            for (int i = 0; i < 4; i++) s.Append(abc[r.Next(36)]);
            return s.ToString();
        }

        // ================= 毎コマ =================

        /// <summary>GameRoot の Update の終わりに毎コマ呼ぶ。離した指を書き、画面の変化を見て、ときどき書き出す</summary>
        public void Frame()
        {
            if (!open) return;
            try
            {
                TrySubscribe();
                for (int i = 0; i < MaxFingers; i++)
                {
                    FingerRec f = fingers[i];
                    if (!f.Used || !f.Ended) continue;
                    if (f.EndWait++ < EndWaitFrames) continue;
                    WriteFinger(f);
                    f.Used = false;
                }
                CheckScreen();
                if (Now() - lastFlush >= FlushSec) FlushToWriter();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>アプリが裏に回った・戻った</summary>
        public void AppPause(bool paused)
        {
            if (!open) return;
            try
            {
                Begin("app_pause");
                j.Prop("paused", paused);
                End();
            }
            catch (Exception e)
            {
                Fail(e);
                return;
            }
            if (paused) FlushNow();
        }

        private void FlushToWriter()
        {
            int len = pending.Length;
            lastFlush = Now();
            if (len == 0 || writer == null) return;
            if (chars.Length < len) chars = new char[Math.Max(len, chars.Length * 2)];
            pending.CopyTo(0, chars, 0, len);
            pending.Length = 0;
            writer.Enqueue(Encoding.UTF8.GetBytes(chars, 0, len));
        }

        // ================= 1行を作る =================

        private void Begin(string type)
        {
            line.Length = 0;
            j.ResetState();
            j.BeginObject();
            j.Prop("t", (Now() - t0) * 1000.0, 1);
            j.Prop("f", Time.frameCount);
            j.Prop("sid", sid);
            if (mid != null) j.Prop("mid", mid);
            else j.PropNull("mid");
            if (round > 0) j.Prop("r", round);
            else j.PropNull("r");
            j.Prop("type", type);
            if (matchOpen && sim != null && sim.Practice != null)
            {
                j.Prop("practice", true); // 練習モードの試合の行
                j.Prop("dummy", DummyName(sim.Practice.Dummy)); // そのときの練習の相手（none / stand / shield / charge）
            }
        }

        /// <summary>練習の相手の種類の、ログでの名前</summary>
        public static string DummyName(DummyMode m)
        {
            return m == DummyMode.None ? "none" : m == DummyMode.Shield ? "shield" : m == DummyMode.Charge ? "charge" : "stand";
        }

        /// <summary>行を閉じて、書く分にためる。上限を超えたら log_cap を1回だけ書いて、以後はためない</summary>
        private void End(bool force = false)
        {
            j.EndObject();
            line.Append('\n');
            if (capped && !force)
            {
                droppedLines++;
                return;
            }
            if (!force && charsTotal + line.Length > MaxBytes)
            {
                capped = true;
                droppedLines++;
                Begin("log_cap");
                j.Prop("maxBytes", MaxBytes);
                j.Prop("bytes", charsTotal);
                j.EndObject();
                line.Append('\n');
            }
            pending.Append(line);
            charsTotal += line.Length;
            lines++;
        }

        private void WriteSessionStart()
        {
            Begin("session_start");
            j.Prop("v", FormatVersion);
            j.Prop("app", Application.version);
            j.Prop("unity", Application.unityVersion);
            j.Prop("rules", Rules.VERSION);
            j.Prop("tempo", PadSettings.Tempo, 2); // 全体の速さ（StepClock）
            j.Key("env").BeginObject();
            j.Prop("model", SystemInfo.deviceModel); // 持ち主が付けた名前（deviceName）は使わない
            j.Prop("os", SystemInfo.operatingSystem);
            j.Prop("platform", Application.platform.ToString());
            j.Key("screen").BeginArray().Int(Screen.width).Int(Screen.height).EndArray();
            j.Prop("dpi", Screen.dpi, 1);
            j.Prop("cssPx", TouchLayout.CssPx, 3);
            j.Prop("hz", Screen.currentResolution.refreshRateRatio.value, 2);
            WriteSafe();
            j.Prop("touch", UnityEngine.InputSystem.Touchscreen.current != null);
            j.Prop("mobile", Application.isMobilePlatform);
            j.Prop("cores", SystemInfo.processorCount);
            j.Prop("memMB", SystemInfo.systemMemorySize);
            j.Prop("tzMin", (long)TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalMinutes);
            j.EndObject();
            j.Prop("dir", dirName);
            End();
        }

        /// <summary>セーフエリア（左上が原点に直した x, y, 幅, 高さ）</summary>
        private void WriteSafe()
        {
            Rect s = Screen.safeArea;
            j.Key("safe").BeginArray()
                .Int(Mathf.RoundToInt(s.x)).Int(Mathf.RoundToInt(Screen.height - s.yMax))
                .Int(Mathf.RoundToInt(s.width)).Int(Mathf.RoundToInt(s.height)).EndArray();
        }

        private void RememberScreen()
        {
            lastW = Screen.width;
            lastH = Screen.height;
            lastSafe = Screen.safeArea;
            lastOri = Screen.orientation;
        }

        private void CheckScreen()
        {
            if (Screen.width == lastW && Screen.height == lastH && Screen.safeArea == lastSafe && Screen.orientation == lastOri) return;
            RememberScreen();
            Begin("screen");
            j.Key("screen").BeginArray().Int(lastW).Int(lastH).EndArray();
            WriteSafe();
            j.Prop("orientation", lastOri.ToString());
            j.Prop("cssPx", TouchLayout.CssPx, 3);
            End();
        }

        private St Snap(int who)
        {
            St s = new St();
            Fighter f = sim.Fighters[who];
            Fighter o = sim.Fighters[1 - who];
            s.Ki = f.Ki;
            s.Hp = f.Hp;
            s.Dist = Vec3.Distance(f.Pos, o.Pos);
            s.Busy = f.Stun > 0f || (sim.RoundTimer > 0f && !sim.RoundOver); // Core の UpdateFighter と同じ式
            s.Air = !f.OnGround;
            return s;
        }

        private void WriteSt(bool has, St s)
        {
            if (!has)
            {
                j.PropNull("st");
                return;
            }
            j.Key("st").BeginObject();
            j.Prop("ki", s.Ki, 2);
            j.Prop("hp", s.Hp, 1);
            j.Prop("dist", s.Dist, 2);
            j.Prop("busy", s.Busy);
            j.Prop("air", s.Air);
            j.EndObject();
        }

        // ================= 試合とラウンド・ため・線の結果（Core）=================

        /// <summary>試合を始めた（GameRoot.StartMatch の Sim を作った直後）</summary>
        public void MatchStarted(Sim s, int difficulty, CharaId chara)
        {
            if (!open) return;
            try
            {
                if (matchOpen) WriteMatchEnd("quit");
                sim = s;
                matchCount++;
                mid = sid + "-" + matchCount;
                round = 0;
                matchOpen = true;
                matchT0 = Now();
                roundT0 = matchT0;
                for (int i = 0; i < 2; i++)
                {
                    wasCharging[i] = false;
                    hadHit[i] = false;
                    chargeSteps[i] = 0;
                }
                grabOpen = false;
                grabHasPinch = false;
                gfStance = gfTooClose = gfHolding = gfExtra = gfCancel = gfTooSlow = 0;
                Begin("match_start");
                j.Prop("difficulty", difficulty);
                j.Prop("mode", s.Practice != null ? "practice" : "match");
                j.Prop("matchId", mid);
                j.Prop("chara", chara == CharaId.Yumi ? "yumi" : "ken");
                j.Prop("input", InputReader.TouchUI ? "touch" : "mouse");
                j.Prop("controls", PadSettings.Mode == ControlMode.Button ? "button" : "gesture"); // スマホの右手の操作
                j.Prop("tempo", PadSettings.Tempo, 2);
                End();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>試合を途中でやめた（メニューの「タイトルへ」）</summary>
        public void MatchQuit()
        {
            if (!open) return;
            try
            {
                if (matchOpen) WriteMatchEnd("quit");
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void WriteMatchEnd(string result)
        {
            Begin("match_end");
            j.Prop("result", result);
            WriteScore();
            // 右側に2本目を置いた数：構えになった・近すぎた・持っている間・3本目・取り消した・遅すぎた
            j.Key("grabFingers").BeginObject();
            j.Prop("stance", gfStance);
            j.Prop("tooClose", gfTooClose);
            j.Prop("holding", gfHolding);
            j.Prop("extra", gfExtra);
            j.Prop("cancel", gfCancel);
            j.Prop("tooSlow", gfTooSlow);
            j.EndObject();
            j.Prop("sec", Now() - matchT0, 1);
            End();
            matchOpen = false;
            mid = null;
            round = 0;
        }

        private void WriteScore()
        {
            if (sim == null)
            {
                j.PropNull("score");
                return;
            }
            j.Key("score").BeginArray().Int(sim.Score[0]).Int(sim.Score[1]).EndArray();
        }

        /// <summary>Core を1回進めたあと（と試合を始めたとき）に呼ぶ。Events と「ため」を読む</summary>
        public void OnStep(Sim s)
        {
            if (!open || s == null) return;
            try
            {
                sim = s;
                List<SimEvent> evs = s.Events;
                for (int i = 0; i < evs.Count; i++)
                {
                    SimEvent e = evs[i];
                    switch (e.Type)
                    {
                        case SimEventType.RoundStart:
                            round = e.Who;
                            roundT0 = Now();
                            hadHit[0] = hadHit[1] = false;
                            Begin("round_start");
                            j.Prop("round", round);
                            WriteScore();
                            End();
                            break;
                        case SimEventType.Hit:
                            if (e.Who == 0 || e.Who == 1)
                            {
                                lastHitKind[e.Who] = e.Kind;
                                hadHit[e.Who] = true;
                                WriteHit(s, e);
                            }
                            break;
                        // ---- 戦いのログ（2026-12-03 オーナー「僕の戦うときのログは取っておく」）----
                        case SimEventType.Blocked:
                            if (e.Who == 0 || e.Who == 1) WriteBlocked(s, e);
                            break;
                        case SimEventType.Swing:
                            // 剣士の斬り（コンボの何段目か）・弓使いのはたき。自分も CPU も
                            WriteAttack(s, e.Who, e.Kind == HitKind.Bash ? "bash" : "slash" + ((int)e.Value + 1));
                            break;
                        case SimEventType.Dash:
                            // ダッシュが出た（自分のぶんだけ。2026-12-03 設計の指示：ダッシュ攻撃の決まりを決める前に数える）
                            if (e.Who == 0 && !s.CpuP1) WriteDash(s);
                            break;
                        case SimEventType.Shot:
                            // 空中のチョーク弾・矢（チョーク砲は Cast で書く）
                            if (e.Kind == HitKind.Air || e.Kind == HitKind.Arrow) WriteAttack(s, e.Who, KindName(e.Kind));
                            break;
                        case SimEventType.Cast:
                            WriteAttack(s, e.Who, e.Skill == GestureType.Line ? "cannon" : e.Skill == GestureType.Circle ? "shield" : e.Skill == GestureType.Zigzag ? "bolt" : "?");
                            break;
                        case SimEventType.RoundEnd:
                        {
                            int w = e.Who, l = 1 - w;
                            Begin("round_end");
                            j.Prop("winner", w == 0 ? "player" : "cpu");
                            if (l >= 0 && l < 2 && hadHit[l]) j.Prop("koBy", KindName(lastHitKind[l]));
                            else j.PropNull("koBy");
                            j.Prop("hpLeft", s.Fighters[w].Hp, 1);
                            WriteScore();
                            j.Prop("sec", Now() - roundT0, 1);
                            End();
                            break;
                        }
                        case SimEventType.GroundMove:
                            WriteMove(s, e, "fire");
                            break;
                        case SimEventType.SmashCancel:
                            WriteMove(s, e, "cancel");
                            break;
                        case SimEventType.MoveDropped:
                            WriteMove(s, e, "dropped");
                            break;
                        case SimEventType.MatchEnd:
                            if (matchOpen) WriteMatchEnd(e.Who == 0 ? "win" : "lose");
                            break;
                        // ---- つかみ（自分が出したものだけ）----
                        case SimEventType.GrabMiss:
                            if (e.Who == 0) WriteGrab(s, "miss", e);
                            break;
                        case SimEventType.GrabDropped:
                            if (e.Who == 0) WriteGrab(s, "dropped", e);
                            break;
                        case SimEventType.GrabHit:
                            if (e.Who == 0)
                            {
                                grabOpen = true;
                            }
                            break;
                        case SimEventType.Throw:
                            if (e.Who == 0 && grabOpen) WriteGrab(s, "throw", e);
                            break;
                        case SimEventType.GrabBreak:
                            if (e.Who == 0 && grabOpen) WriteGrab(s, "break", e);
                            break;
                        case SimEventType.Stroke:
                            if (e.Who == 0 && hasPendingStroke)
                            {
                                bool tap = e.Outcome == StrokeOutcome.TapAttack;
                                string src = psSrc;
                                int fid = psFid;
                                float dist = psTapDist;
                                double ms = psTapMs;
                                WritePendingStroke(OutcomeName(e.Outcome));
                                if (tap) WriteTapAttack(src == "touch" ? "draw" : src, fid, dist, ms, true, Snap(0));
                            }
                            break;
                    }
                }
                for (int i = 0; i < 2; i++) CheckCharge(s, i);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void CheckCharge(Sim s, int who)
        {
            Fighter f = s.Fighters[who];
            bool c = f.Charging;
            if (c && !wasCharging[who])
            {
                chargeKi0[who] = f.Ki;
                chargeSteps[who] = 0;
                Begin("charge");
                j.Prop("who", who == 0 ? "player" : "cpu");
                j.Prop("phase", "start");
                j.Prop("ki", f.Ki, 2);
                WriteSt(true, Snap(who));
                End();
            }
            if (c) chargeSteps[who]++;
            if (!c && wasCharging[who])
            {
                Begin("charge");
                j.Prop("who", who == 0 ? "player" : "cpu");
                j.Prop("phase", "end");
                j.Prop("sec", chargeSteps[who] * Rules.STEP_DT, 3);
                j.Prop("kiGain", f.Ki - chargeKi0[who], 2);
                j.Prop("ki", f.Ki, 2);
                j.Prop("steps", chargeSteps[who]);
                WriteSt(true, Snap(who));
                End();
            }
            wasCharging[who] = c;
        }

        public static string KindName(HitKind k)
        {
            switch (k)
            {
                case HitKind.Slash: return "slash";
                case HitKind.Bash: return "bash";
                case HitKind.Air: return "air";
                case HitKind.Arrow: return "arrow";
                case HitKind.Land: return "land";
                case HitKind.Line: return "line";
                case HitKind.Zigzag: return "zigzag";
                case HitKind.Tilt: return "tilt";
                case HitKind.Smash: return "smash";
                case HitKind.DashAttack: return "dash-attack";
                case HitKind.GrabAttack: return "grab-attack";
                case HitKind.Throw: return "throw";
            }
            return "?";
        }

        /// <summary>stroke.outcome の文字（Web 版と同じ。ignored・dropped は Unity で足した）</summary>
        public static string OutcomeName(StrokeOutcome o)
        {
            switch (o)
            {
                case StrokeOutcome.Cast: return "cast";
                case StrokeOutcome.Fail: return "fail";
                case StrokeOutcome.NoKi: return "no-ki";
                case StrokeOutcome.TapAttack: return "tap";
                case StrokeOutcome.TapKeyHint: return "tap";
                case StrokeOutcome.Ignored: return "ignored";
            }
            return "?";
        }

        public static string GestureName(GestureType t)
        {
            switch (t)
            {
                case GestureType.Line: return "line";
                case GestureType.Circle: return "circle";
                case GestureType.Zigzag: return "zigzag";
                case GestureType.Tap: return "tap";
            }
            return "none";
        }

        public static string RoleName(TouchRole r)
        {
            switch (r)
            {
                case TouchRole.None: return "none";
                case TouchRole.Ui: return "ui";
                case TouchRole.Attack: return "attack";
                case TouchRole.Jump: return "jump";
                case TouchRole.Dash: return "dash";
                case TouchRole.Charge: return "charge";
                case TouchRole.Draw: return "draw";
                case TouchRole.DrawBusy: return "draw-busy";
                case TouchRole.Stick: return "stick";
                case TouchRole.Cam: return "cam";
                case TouchRole.Pad: return "pad";
                case TouchRole.Grab: return "grab";
            }
            return "idle";
        }

        /// <summary>TouchLayout のボタンの番号 → 名前</summary>
        public static string ButtonName(int i)
        {
            switch (i)
            {
                case TouchLayout.Jump: return "jump";
            }
            return "?";
        }

        private static int ButtonOf(TouchRole r)
        {
            switch (r)
            {
                case TouchRole.Jump: return TouchLayout.Jump;
                case TouchRole.Attack: return TouchLayout.Attack; // ボタン操作のときだけ
                case TouchRole.Dash: return TouchLayout.Dash;
                case TouchRole.Charge: return TouchLayout.Charge;
            }
            return -1;
        }

        // ================= 指の点（EnhancedTouch）=================

        private void TrySubscribe()
        {
            if (subscribed || !EnhancedTouchSupport.enabled) return;
            ETouch.onFingerDown += onDown;
            ETouch.onFingerMove += onMove;
            ETouch.onFingerUp += onUp;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            try
            {
                ETouch.onFingerDown -= onDown;
                ETouch.onFingerMove -= onMove;
                ETouch.onFingerUp -= onUp;
            }
            catch (Exception)
            {
                // EnhancedTouch がもう止まっている（TouchOverlay が先に消えた）。呼ばれることもないので放っておく
            }
        }

        private static Vector2 TopLeft(Vector2 sp)
        {
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        private void OnFingerDown(EFinger finger)
        {
            ETouch t = finger.lastTouch;
            if (!t.valid) return;
            FingerDown(t.touchId, TopLeft(t.screenPosition), t.time, t.radius, t.pressure);
        }

        private void OnFingerMove(EFinger finger)
        {
            ETouch t = finger.lastTouch;
            if (!t.valid) return;
            FingerMove(t.touchId, TopLeft(t.screenPosition), t.time, t.radius, t.pressure);
        }

        private void OnFingerUp(EFinger finger)
        {
            ETouch t = finger.lastTouch;
            if (!t.valid) return;
            FingerUp(t.touchId, TopLeft(t.screenPosition), t.time, t.radius, t.pressure, t.phase == TouchPhase.Canceled);
        }

        /// <summary>指を置いた（p は左上が原点のピクセル、time は入力のできごとの時刻＝realtimeSinceStartup の秒）</summary>
        public void FingerDown(int touchId, Vector2 p, double time, Vector2 radius, float pressure)
        {
            if (!open) return;
            try
            {
                FingerRec old = Find(touchId);
                if (old != null)
                {
                    WriteFinger(old);
                    old.Used = false;
                }
                FingerRec f = NewFinger(touchId, p, time);
                AddSample(f, p, time, radius, pressure);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void FingerMove(int touchId, Vector2 p, double time, Vector2 radius, float pressure)
        {
            if (!open) return;
            try
            {
                FingerRec f = Find(touchId) ?? NewFinger(touchId, p, time);
                AddSample(f, p, time, radius, pressure);
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void FingerUp(int touchId, Vector2 p, double time, Vector2 radius, float pressure, bool canceled)
        {
            if (!open) return;
            try
            {
                FingerRec f = Find(touchId) ?? NewFinger(touchId, p, time);
                AddSample(f, p, time, radius, pressure);
                f.Ended = true;
                f.Canceled = canceled;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // もう行を書いた指（待っても間に合わなかったとき用）。touchId → fid と動いた量・時間
        private const int RecentN = 16;
        private readonly int[] recentTid = new int[RecentN], recentFid = new int[RecentN];
        private readonly float[] recentMove = new float[RecentN];
        private readonly double[] recentMs = new double[RecentN];
        private int recentNext, recentCount;

        private void Remember(FingerRec f)
        {
            int i = recentNext;
            recentTid[i] = f.TouchId;
            recentFid[i] = f.Fid;
            recentMove[i] = f.MaxMovePx;
            recentMs[i] = (f.Last - f.Start) * 1000.0;
            recentNext = (i + 1) % RecentN;
            if (recentCount < RecentN) recentCount++;
        }

        private int FindRecent(int touchId)
        {
            for (int n = 1; n <= recentCount; n++)
            {
                int i = (recentNext - n + RecentN) % RecentN;
                if (recentTid[i] == touchId) return i;
            }
            return -1;
        }

        private FingerRec Find(int touchId)
        {
            for (int i = 0; i < MaxFingers; i++)
                if (fingers[i].Used && fingers[i].TouchId == touchId) return fingers[i];
            return null;
        }

        private FingerRec NewFinger(int touchId, Vector2 p, double time)
        {
            FingerRec f = null;
            for (int i = 0; i < MaxFingers; i++)
            {
                if (!fingers[i].Used)
                {
                    f = fingers[i];
                    break;
                }
            }
            if (f == null)
            {
                // 入れ物が足りない：いちばん古い指を「受け取れなかった」として書いて空ける
                f = fingers[0];
                for (int i = 1; i < MaxFingers; i++)
                    if (fingers[i].Start < f.Start) f = fingers[i];
                WriteFinger(f);
            }
            f.Used = true;
            f.TouchId = touchId;
            f.Fid = nextFid++;
            f.Role = TouchRole.Idle;
            f.Down = p;
            f.Start = time;
            f.Last = time;
            f.Ended = false;
            f.Canceled = false;
            f.EndWait = 0;
            f.Path.Clear();
            f.N = 0;
            f.Nf = 0;
            f.LastFrame = -1;
            f.MaxMovePx = 0f;
            f.HasSt = false;
            f.Res = null;
            f.BtnIdx = -1;
            f.NearIdx = -1;
            return f;
        }

        private void AddSample(FingerRec f, Vector2 p, double time, Vector2 radius, float pressure)
        {
            f.N++;
            if (time > f.Last) f.Last = time;
            int fc = Time.frameCount;
            if (fc != f.LastFrame)
            {
                f.Nf++;
                f.LastFrame = fc;
            }
            float mv = (p - f.Down).magnitude;
            if (mv > f.MaxMovePx) f.MaxMovePx = mv;
            if (f.Path.Count >= MaxPathPoints) return;
            Sample s;
            s.X = p.x;
            s.Y = p.y;
            s.Ms = (float)((time - f.Start) * 1000.0);
            s.Rx = radius.x;
            s.Ry = radius.y;
            s.P = pressure;
            f.Path.Add(s);
        }

        private void WriteFinger(FingerRec f)
        {
            float k = Mathf.Max(1e-3f, TouchLayout.CssPx);
            Remember(f);
            Begin("finger");
            j.Prop("fid", f.Fid);
            j.Prop("tid", f.TouchId);
            j.Prop("role", RoleName(f.Role));
            j.Prop("x", Mathf.RoundToInt(f.Down.x));
            j.Prop("y", Mathf.RoundToInt(f.Down.y));
            j.Prop("t0", (f.Start - t0) * 1000.0, 1);
            j.Prop("ms", (f.Last - f.Start) * 1000.0, 1);
            j.Prop("end", f.Ended ? (f.Canceled ? "canceled" : "ended") : "lost");
            if (f.Res != null) j.Prop("res", f.Res);
            else j.PropNull("res");
            j.Prop("move", f.MaxMovePx / k, 1);
            j.Prop("n", f.N);
            j.Prop("nf", f.Nf);
            j.Prop("trunc", f.N > f.Path.Count);
            if (f.BtnIdx >= 0)
            {
                j.Key("btn").BeginObject();
                j.Prop("dx", f.BtnDx, 3);
                j.Prop("dy", f.BtnDy, 3);
                j.Prop("d", f.BtnD, 3);
                j.EndObject();
            }
            if (f.NearIdx >= 0)
            {
                j.Key("near").BeginObject();
                j.Prop("btn", ButtonName(f.NearIdx));
                j.Prop("d", f.NearD, 3);
                j.EndObject();
            }
            WriteSt(f.HasSt, f.St);
            j.Key("path").BeginArray();
            for (int i = 0; i < f.Path.Count; i++)
            {
                Sample s = f.Path[i];
                j.BeginArray()
                    .Int(Mathf.RoundToInt(s.X)).Int(Mathf.RoundToInt(s.Y))
                    .Num(s.Ms, 1).Num(s.Rx, 1).Num(s.Ry, 1).Num(s.P, 3)
                    .EndArray();
            }
            j.EndArray();
            End();
        }

        // ================= InputReader から（IInputLogSink）=================

        public void TouchRoleDecided(int touchId, TouchRole role, Vector2 p)
        {
            if (!open) return;
            try
            {
                FingerRec f = Find(touchId) ?? NewFinger(touchId, p, Now());
                f.Role = role;
                if (sim != null)
                {
                    f.St = Snap(0);
                    f.HasSt = true;
                }
                // ボタンのまん中からのずれと「おしい」（判定と同じ画面の大きさ・セーフエリアで測る）
                float sw = Screen.width, sh = Screen.height;
                int pressed = ButtonOf(role);
                f.BtnIdx = -1;
                f.NearIdx = -1;
                float best = float.MaxValue;
                for (int i = 0; i < TouchLayout.ButtonCount; i++)
                {
                    Vector2 c;
                    float r;
                    TouchLayout.Button(i, sw, sh, out c, out r);
                    if (r <= 0f) continue;
                    Vector2 d = (p - c) / r;
                    float dm = d.magnitude;
                    if (i == pressed)
                    {
                        f.BtnIdx = i;
                        f.BtnDx = d.x;
                        f.BtnDy = d.y;
                        f.BtnD = dm;
                    }
                    else if (dm >= NearMin && dm < NearMax && dm < best)
                    {
                        best = dm;
                        f.NearIdx = i;
                        f.NearD = dm;
                    }
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>技パッドの指1本ぶんの結果（"pad" の行。docs/thumb-pad-design.md）</summary>
        public void PadFinished(PadLogInfo info)
        {
            if (!open) return;
            try
            {
                FingerRec f = Find(info.TouchId);
                if (f != null) f.Res = info.Result;
                Begin("pad");
                if (f != null && f.Fid > 0) j.Prop("fid", f.Fid);
                else j.PropNull("fid");
                j.Prop("result", info.Result ?? "none");
                if (info.Dir != null) j.Prop("dir", info.Dir);
                else j.PropNull("dir");
                if (info.Move != GroundMove.None) j.Prop("move", MoveName(info.Move));
                else j.PropNull("move");
                j.Prop("peak", info.PeakSpeed, 0);
                j.Prop("decide", info.DecideSpeed, 0);
                j.Prop("dist", info.MaxDist, 1);
                j.Prop("path", info.PathLen, 1);
                j.Prop("ms", info.Ms, 1);
                if (info.PhaseMs >= 0) j.Prop("phaseMs", info.PhaseMs, 1);
                else j.PropNull("phaseMs");
                j.Prop("stillMs", info.StillMs, 1);
                if (info.Stage >= 0) j.Prop("stage", info.Stage);
                else j.PropNull("stage");
                if (info.StageMs != null)
                {
                    j.Key("stageMs").BeginArray();
                    for (int i = 0; i < info.StageMs.Length; i++) j.Num(info.StageMs[i], 1);
                    j.EndArray();
                }
                else j.PropNull("stageMs");
                j.Prop("mash", info.Mash);
                j.Prop("mashHold", info.MashHold); // 連打中の指が MashTapMax をこえて長押しになった
                j.Prop("endDist", info.EndDist, 1); // 離した点と置いた点の間（取り消しの見直し用）
                j.Prop("canceled", info.Canceled);
                WriteSt(sim != null, sim != null ? Snap(0) : default(St));
                End();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>つかみの2本指：つまんで出した（Core の答えを待つ）か、出さずに離した（すぐ書く）</summary>
        public void GrabPinch(GrabPinchInfo info)
        {
            if (!open) return;
            try
            {
                gfStance++;
                if (info.Result == "fired")
                {
                    grabPinch = info;
                    grabHasPinch = true;
                    return;
                }
                if (info.Result == "too-slow") gfTooSlow++;
                else gfCancel++;
                grabPinch = info;
                grabHasPinch = true;
                WriteGrab(sim, info.Result, default(SimEvent));
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>右側に2本目を置いたが構えにしなかった</summary>
        public void GrabStray(string why)
        {
            if (!open) return;
            if (why == "too-close") gfTooClose++;
            else if (why == "holding") gfHolding++;
            else gfExtra++;
        }

        /// <summary>
        /// つかみ1回ぶんの "grab" の行。result は "cancel"・"too-slow"（指だけ）、"miss"・"dropped"（Core が出さなかった・外した）、
        /// "throw"・"break"（つかんだあと）。
        /// </summary>
        private void WriteGrab(Sim s, string result, SimEvent e)
        {
            Begin("grab");
            j.Prop("result", result);
            if (grabHasPinch)
            {
                j.Prop("startDist", grabPinch.StartDist, 1);
                j.Prop("shrink", grabPinch.Shrink, 3);
                j.Prop("pinchMs", grabPinch.Ms, 1);
                j.Prop("lateShrink", grabPinch.LateShrink);
            }
            else
            {
                j.PropNull("startDist");
                j.PropNull("shrink");
                j.PropNull("pinchMs");
                j.PropNull("lateShrink");
            }
            bool tried = result == "miss" || result == "throw" || result == "break";
            if (tried) j.Prop("hit", result != "miss");
            else j.PropNull("hit");
            if (result == "miss") j.Prop("missWhy", e.Reason.ToString());
            else j.PropNull("missWhy");
            Fighter me = s != null ? s.Fighters[0] : null;
            bool held = (result == "throw" || result == "break") && me != null;
            if (held)
            {
                j.Prop("holdMs", (result == "throw" ? me.GrabThrowTime : e.Value) * 1000.0, 1);
                j.Prop("attacks", me.GrabAttacks);
                j.Prop("recenterMs", me.GrabRecenterTime >= 0f ? me.GrabRecenterTime * 1000.0 : -1.0, 1);
            }
            else
            {
                j.PropNull("holdMs");
                j.PropNull("attacks");
                j.PropNull("recenterMs");
            }
            if (result == "throw")
            {
                j.Prop("throw", e.Throw.ToString().ToLowerInvariant());
                j.Prop("throwMs", e.Value * 1000.0, 1);
            }
            else
            {
                j.PropNull("throw");
                j.PropNull("throwMs");
            }
            j.Prop("brokeFree", result == "break");
            if (result == "break") j.Prop("end", e.GrabEnd.ToString().ToLowerInvariant());
            else j.PropNull("end");
            j.Prop("canceled", result == "cancel" || result == "too-slow");
            WriteSt(s != null, s != null ? Snap(0) : default(St));
            End();
            grabOpen = false;
            grabHasPinch = false;
        }

        /// <summary>技の名前（記録用の英字）</summary>
        public static string MoveName(GroundMove m)
        {
            switch (m)
            {
                case GroundMove.Jab: return "jab";
                case GroundMove.TiltSide: return "tilt-side";
                case GroundMove.TiltUp: return "tilt-up";
                case GroundMove.TiltDown: return "tilt-down";
                case GroundMove.SmashSide: return "smash-side";
                case GroundMove.SmashUp: return "smash-up";
                case GroundMove.SmashDown: return "smash-down";
                case GroundMove.DashAttack: return "dash-attack";
            }
            return "none";
        }

        /// <summary>Core が技を出した・取り消した・出せなかった（"move" の行）</summary>
        private static string WhoName(int id)
        {
            return id == 0 ? "player" : id == 1 ? "cpu" : null;
        }

        /// <summary>当たった（hit）。who = 当てた側、target = 受けた側</summary>
        private void WriteHit(Sim s, SimEvent e)
        {
            Begin("hit");
            string by = WhoName(e.Other);
            if (by != null) j.Prop("who", by);
            else j.PropNull("who");
            j.Prop("target", WhoName(e.Who));
            j.Prop("kind", KindName(e.Kind));
            j.Prop("dmg", e.Value, 1);
            j.Prop("hpAfter", s.Fighters[e.Who].Hp, 1);
            if (e.Count >= 0) j.Prop("stage", (long)e.Count); // スマッシュのための段
            else j.PropNull("stage");
            j.Prop("intoCharge", e.IntoCharge); // 受けた側がスマッシュの振りかぶり・ための最中だった
            End();
        }

        /// <summary>止められた（blocked）。who = 受けた側（止めた側）、by = 当てようとした側</summary>
        private void WriteBlocked(Sim s, SimEvent e)
        {
            Begin("blocked");
            j.Prop("who", WhoName(e.Who));
            j.Prop("target", WhoName(e.Who));
            string by = WhoName(e.Other);
            if (by != null) j.Prop("by", by);
            else j.PropNull("by");
            j.Prop("kind", KindName(e.Kind));
            j.Prop("why", BlockName(e.Reason));
            if (e.Reason == BlockReason.Armor) j.Prop("armorLeft", (long)e.Count);
            else j.PropNull("armorLeft");
            j.Prop("dmg", e.Value, 1);
            End();
        }

        private static string BlockName(BlockReason r)
        {
            switch (r)
            {
                case BlockReason.Shield: return "shield";
                case BlockReason.Dash: return "dash";
                case BlockReason.Invincible: return "invincible";
                case BlockReason.Armor: return "armor";
            }
            return r.ToString().ToLowerInvariant();
        }

        /// <summary>技パッドでない攻撃（斬り・はたき・弾・矢・描く技）を move の fire として書く。自分も CPU も</summary>
        private void WriteAttack(Sim s, int who, string name)
        {
            string w = WhoName(who);
            if (w == null) return;
            Begin("move");
            j.Prop("who", w);
            j.Prop("phase", "fire");
            j.Prop("move", name);
            j.PropNull("stage");
            WriteSt(true, Snap(who));
            End();
        }

        /// <summary>
        /// 自分のダッシュが出た。src はタッチの画面なら "stick"（左のスティックのはじき。タッチではほかにダッシュの出し方はない）、
        /// それ以外は "key"（キーボード）
        /// </summary>
        private void WriteDash(Sim s)
        {
            Begin("dash");
            j.Prop("who", "player");
            j.Prop("src", InputReader.TouchUI ? "stick" : "key");
            WriteSt(true, Snap(0));
            End();
        }

        /// <summary>テンポ（全体の速さ）を変えた</summary>
        public void TempoChanged(float tempo)
        {
            if (!open) return;
            try
            {
                Begin("tempo");
                j.Prop("tempo", tempo, 2);
                End();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void WriteMove(Sim s, SimEvent e, string phase)
        {
            if (e.Who != 0 && e.Who != 1) return;
            Begin("move");
            j.Prop("who", e.Who == 0 ? "player" : "cpu");
            j.Prop("phase", phase);
            j.Prop("move", MoveName(e.Move));
            if (phase == "fire" && Rules.IsSmash(e.Move)) j.Prop("stage", (long)e.Value);
            else j.PropNull("stage");
            WriteSt(true, Snap(e.Who));
            End();
        }

        private void WriteTapAttack(string src, int fid, float dist, double ms, bool hasSt, St st)
        {
            Begin("tap_attack");
            j.Prop("src", src);
            if (fid > 0) j.Prop("fid", fid);
            else j.PropNull("fid");
            j.Prop("dist", dist, 1);
            j.Prop("ms", ms, 1);
            WriteSt(hasSt, st);
            End();
        }

        public void StrokeFinished(StrokeLogInfo info)
        {
            if (!open) return;
            try
            {
                if (hasPendingStroke) WritePendingStroke("dropped");
                hasPendingStroke = true;
                psSrc = info.Src;
                psResult = info.Result;
                psSw = info.ScreenW;
                psSh = info.ScreenH;
                psCssPx = TouchLayout.CssPx;
                float k = Mathf.Max(1e-3f, psCssPx);
                psX.Clear();
                psY.Clear();
                psMs.Clear();
                int n = info.Points != null ? info.Points.Count : 0;
                float maxMove = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vec2 v = info.Points[i];
                    psX.Add(v.x);
                    psY.Add(v.y);
                    double tm = info.Times != null && i < info.Times.Count ? info.Times[i] : info.T0;
                    psMs.Add((float)((tm - info.T0) * 1000.0));
                    float dx = v.x - info.Points[0].x, dy = v.y - info.Points[0].y;
                    float m = Mathf.Sqrt(dx * dx + dy * dy);
                    if (m > maxMove) maxMove = m;
                }
                psMs0 = n > 0 ? psMs[n - 1] : 0.0;
                psHoldMs = (info.TEnd - info.T0) * 1000.0;
                psFid = -1;
                psTapDist = maxMove / k;
                psTapMs = psHoldMs;
                if (info.TouchId >= 0)
                {
                    FingerRec f = Find(info.TouchId);
                    int ri = f == null ? FindRecent(info.TouchId) : -1;
                    if (f != null)
                    {
                        psFid = f.Fid;
                        psTapDist = f.MaxMovePx / k;
                        psTapMs = ((f.Ended ? f.Last : Now()) - f.Start) * 1000.0;
                    }
                    else if (ri >= 0)
                    {
                        psFid = recentFid[ri];
                        psTapDist = recentMove[ri] / k;
                        psTapMs = recentMs[ri];
                    }
                }
                psHasSt = sim != null;
                if (psHasSt)
                {
                    psSt = Snap(0);
                    psKi = sim.P1.Ki;
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void StrokeDropped()
        {
            if (!open || !hasPendingStroke) return;
            try
            {
                WritePendingStroke("dropped");
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void InputReset()
        {
            StrokeDropped();
        }

        private void WritePendingStroke(string outcome)
        {
            hasPendingStroke = false;
            Begin("stroke");
            j.Prop("src", psSrc);
            j.Prop("result", GestureName(psResult.Type));
            j.Prop("outcome", outcome);
            if (psResult.Type == GestureType.None)
            {
                j.Key("m").BeginObject();
                j.Prop("len", psResult.Len, 0);
                j.Prop("straight", psResult.Straight, 2);
                j.Prop("closeRatio", psResult.CloseRatio, 2);
                j.Prop("corners", psResult.Corners);
                j.Prop("turnDeg", psResult.TurnDeg, 0);
                j.EndObject();
            }
            else j.PropNull("m");
            j.Prop("n", psX.Count);
            j.Prop("ms", psMs0, 0);
            j.Prop("holdMs", psHoldMs, 0);
            j.Prop("stillMs", psHoldMs - psMs0, 0);
            if (psHasSt) j.Prop("ki", psKi, 2);
            else j.PropNull("ki");
            j.Key("screen").BeginArray().Int(Mathf.RoundToInt(psSw)).Int(Mathf.RoundToInt(psSh)).EndArray();
            j.Prop("cssPx", psCssPx, 3);
            if (psFid > 0) j.Prop("fid", psFid);
            else j.PropNull("fid");
            WriteSt(psHasSt, psSt);
            // 見分けにわたした点（小数2桁に丸める。Recognize に入れ直して同じ答えになるかは集計の道具で数える）
            j.Key("pts").BeginArray();
            for (int i = 0; i < psX.Count; i++)
                j.BeginArray().Num(psX[i], 2).Num(psY[i], 2).Num(psMs[i], 0).EndArray();
            j.EndArray();
            End();
        }
    }
}
