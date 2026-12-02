using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Cameras;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.Sounds;
using ChalkDuel.Game.Ui;
using ChalkDuel.Game.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChalkDuel.Game
{
    /// <summary>画面（JS: state = 'title' / 'play' / 'result'）</summary>
    public enum AppState
    {
        Title,
        Play,
        Result,
    }

    /// <summary>
    /// ゲーム全体（JS: main.js の loop、match.js の startMatch、menu.js、screens.js の Unity 版）。
    /// Core（Sim）を 1/60 秒ごとに進め、起きたこと（Events）から音・粒・ゆれ・文字を出し、見た目を Core の状態に合わせる。
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const string CharaPrefKey = "chalkduel-chara";
        /// <summary>
        /// 1コマで進める Core の回数の上限（これより遅い画面ではゲームがゆっくりになる）。Unity 版の決まり。
        /// NOTE: JS は1コマの時間を 0.033 秒で頭打ちにする（30 fps より遅いとゆっくり）。Unity 版は 5 回（12 fps）まで追いつく
        /// </summary>
        private const int MaxStepsPerFrame = 5;

        public AppState State { get; private set; }
        /// <summary>いまの試合（まだ1回もしていなければ null）</summary>
        public Sim Match { get; private set; }
        public int Difficulty { get; private set; }
        public CharaId MyChara { get; private set; }
        /// <summary>メニューで止めている（JS: paused）</summary>
        public bool Paused { get; private set; }
        /// <summary>技の表を出す（JS: showCmd。H で切りかえ）</summary>
        public bool ShowCmd { get; private set; }

        public OrbitCamera CamRig { get; private set; }
        public InputReader Reader { get; private set; }
        public Popups PopupList { get; private set; }

        private ArenaView arena;
        private EffectsView fx;
        private FighterView[] fviews;
        private SfxPlayer sfx;
        private GameGui gui;
        private float acc;
        private bool wasLocked;
        private uint matchCounter;
        private readonly System.Random viewRnd = new System.Random();

        private void Awake()
        {
            Camera cam = SetupCameraAndLight();
            arena = new ArenaView(transform);
            fx = new EffectsView(transform);
            fviews = new FighterView[] { new FighterView(transform, 0), new FighterView(transform, 1) };
            fviews[0].SetVisible(false);
            fviews[1].SetVisible(false);
            CamRig = new OrbitCamera(cam);
            Reader = new InputReader();
            PopupList = new Popups();
            sfx = new SfxPlayer(gameObject);
            gui = new GameGui(this);
            MyChara = PlayerPrefs.GetString(CharaPrefKey, "ken") == "yumi" ? CharaId.Yumi : CharaId.Ken;
            Difficulty = 1;
            ShowCmd = true;
            State = AppState.Title;
        }

        /// <summary>カメラと光（JS: stage.js）。シーンにあればそれを使う</summary>
        private Camera SetupCameraAndLight()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Prim.Hex(ViewConfig.C_SKY);
            cam.nearClipPlane = CamConfig.NEAR;
            cam.farClipPlane = CamConfig.FAR;
            cam.fieldOfView = CamConfig.FOV;

            if (FindAnyObjectByType<Light>() == null)
            {
                GameObject lg = new GameObject("Sun");
                lg.transform.SetParent(transform, false);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = ViewConfig.SUN_INTENSITY;
                // 光は (8, 20, 6) から原点に向かう
                lg.transform.rotation = Quaternion.LookRotation(-new Vector3(ViewConfig.SUN_X, ViewConfig.SUN_Y, ViewConfig.SUN_Z));
            }
            // 空の光（JS: HemisphereLight）のかわりに、空・横・地面の3色のまわりの光
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            Color sky = Color.white * ViewConfig.HEMI_INTENSITY;
            Color ground = Prim.Hex(ViewConfig.C_HEMI_GROUND) * ViewConfig.HEMI_INTENSITY;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = Color.Lerp(sky, ground, 0.5f);
            RenderSettings.ambientGroundColor = ground;
            // 霧（JS: Fog(0x14261d, 30, 70)）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Prim.Hex(ViewConfig.C_SKY);
            RenderSettings.fogStartDistance = ViewConfig.FOG_NEAR;
            RenderSettings.fogEndDistance = ViewConfig.FOG_FAR;
            return cam;
        }

        // ================= 画面の切りかえ（JS: match.js・menu.js・screens.js）=================

        /// <summary>JS: startMatch（1人用。相手は CPU の剣士）</summary>
        public void StartMatch(int difficulty)
        {
            Difficulty = difficulty;
            matchCounter++;
            uint seed = unchecked((uint)System.Environment.TickCount * 2654435761u + matchCounter);
            Match = new Sim(difficulty, MyChara, seed);
            fx.Clear();
            PopupList.Clear();
            Reader.Reset();
            CamRig.Shake = 0f;
            Paused = false;
            State = AppState.Play;
            acc = 0f;
            fviews[0].SetVisible(true);
            fviews[1].SetVisible(true);
            HandleEvents(Match.Events); // 1ラウンド目の RoundStart（カメラを戻す）
            InputReader.Lock();
            wasLocked = false;
        }

        public void SetChara(CharaId c)
        {
            MyChara = c;
            PlayerPrefs.SetString(CharaPrefKey, c == CharaId.Yumi ? "yumi" : "ken");
            PlayerPrefs.Save();
        }

        public void ToggleAim()
        {
            CamRig.SetAimAssist(!CamRig.AimAssist);
        }

        /// <summary>JS: openMenu</summary>
        public void OpenMenu()
        {
            if (State != AppState.Play) return;
            Paused = true;
            InputReader.Unlock();
            Reader.Reset();
        }

        /// <summary>JS: closeMenu（止めている間に押したキーで動き出さない）</summary>
        public void CloseMenu()
        {
            Paused = false;
            Reader.Reset();
            if (Match != null) Match.ClearPending(0);
            acc = 0f;
            InputReader.Lock();
            wasLocked = false;
        }

        /// <summary>JS: quitMatch（タイトルへ。キャラはそのまま止まって見えている）</summary>
        public void QuitMatch()
        {
            Paused = false;
            State = AppState.Title;
            Reader.Reset();
            InputReader.Unlock();
        }

        /// <summary>結果の画面の「もう一回」</summary>
        public void Again()
        {
            StartMatch(Difficulty);
        }

        /// <summary>結果の画面の「タイトルへ」</summary>
        public void BackToTitle()
        {
            State = AppState.Title;
            InputReader.Unlock();
        }

        public void ToggleCommands()
        {
            ShowCmd = !ShowCmd;
        }

        // ================= 毎コマ（JS: main.js の loop）=================

        private void Update()
        {
            float raw = Time.unscaledDeltaTime;
            float dt = Mathf.Min(CamConfig.VIEW_DT_CAP, raw); // 見た目の1コマ（JS と同じく 0.033 で頭打ち）
            float nowMs = Time.unscaledTime * 1000f;
            sfx.Update();
            HandleGlobalKeys();

            bool running = State == AppState.Play && Match != null && !Paused;
            if (running)
            {
                Reader.Poll(CamRig);
                acc += raw;
                float maxAcc = MaxStepsPerFrame * Rules.STEP_DT;
                if (acc > maxAcc) acc = maxAcc;
                int n = 0;
                while (acc >= Rules.STEP_DT && n < MaxStepsPerFrame)
                {
                    FrameInput fi = Reader.BuildFrameInput(CamRig.CamYaw);
                    Match.Step(fi);
                    HandleEvents(Match.Events);
                    acc -= Rules.STEP_DT;
                    n++;
                    if (State != AppState.Play) break;
                }
            }
            else
            {
                acc = 0f;
            }

            // 文字・粒・ゆれは止めている間も動く（JS: update のはじめ）
            PopupList.Update(dt);
            fx.UpdateDust(dt);
            CamRig.Shake = Mathf.Max(0f, CamRig.Shake - dt * ViewConfig.SHAKE_DECAY);

            if (Match != null)
            {
                bool stepping = State == AppState.Play && !Paused;
                for (int i = 0; i < 2; i++)
                {
                    Fighter f = Match.Fighters[i];
                    fviews[i].Sync(f, nowMs, dt);
                    // ため中の粒（JS: updateFighter の Math.random() < 0.4）
                    if (stepping && f.Charging && viewRnd.NextDouble() < ViewConfig.CHARGE_DUST_CHANCE)
                    {
                        Vector3 p = new Vector3(f.Pos.x + RandS(0.8f), 0.1f, f.Pos.z + RandS(0.8f)); // JS: rand(-0.8, 0.8)、0.1
                        fx.Dust(p, ColorOf(i), 1, 0.5f, 5f); // JS: dust(..., 1, 0.5, 5)
                    }
                }
                fx.SyncShots(Match, nowMs, stepping);
                bool assist = State == AppState.Play && !Paused && !Reader.StrokeActive;
                CamRig.UpdatePlay(Match, dt, assist, Reader.LastMoveX, Reader.LastMoveZ, viewRnd);
            }
            else
            {
                CamRig.UpdateTitle();
            }
        }

        /// <summary>Esc・P・M でメニュー、H で技の表（JS: menu.js・hud.js のキー）</summary>
        private void HandleGlobalKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) ToggleCommands();
            if (State != AppState.Play)
            {
                wasLocked = false;
                return;
            }
            // Esc でカーソルの固定が外れたら、そのままメニューを開く（エディタでは Esc で外れる）
            bool locked = InputReader.IsLocked;
            if (wasLocked && !locked && !Paused) OpenMenu();
            wasLocked = locked;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame && !Paused) OpenMenu();
            if (kb.pKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame)
            {
                if (Paused) CloseMenu();
                else OpenMenu();
            }
        }

        private float RandS(float s)
        {
            return ((float)viewRnd.NextDouble() * 2f - 1f) * s;
        }

        private static uint ColorOf(int id)
        {
            return id == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2;
        }

        private static Vector3 V(Vec3 v, float y)
        {
            return new Vector3(v.x, y, v.z);
        }

        private static Vector3 V(Vec3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        /// <summary>Core で起きたことから、音・粒・ゆれ・文字を出す（JS ではルールの関数の中に直接書いてあった）</summary>
        private void HandleEvents(List<SimEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent e = events[i];
                switch (e.Type)
                {
                    case SimEventType.RoundStart:
                        CamRig.ResetForRound(Match.P1.Pos);
                        Reader.CancelStroke();
                        break;
                    case SimEventType.Hit:
                        CamRig.Shake = Mathf.Min(ViewConfig.SHAKE_HIT_MAX, ViewConfig.SHAKE_HIT_BASE + e.Value * ViewConfig.SHAKE_HIT_PER_DMG);
                        sfx.Play("hit");
                        fx.Dust(V(e.Pos, 1.2f), ColorOf(e.Who), 12, 8f); // JS: dust(t.pos.setY(1.2), t.color, 12, 8)
                        PopupList.Add(new Vector3(e.Pos.x + RandS(ViewConfig.DMG_POPUP_JITTER), e.Pos.y + ViewConfig.DMG_POPUP_Y, e.Pos.z),
                            "-" + Mathf.RoundToInt(e.Value), Popups.ColorOf(PopupColor.Chalk), ViewConfig.DMG_POPUP_LIFE, ViewConfig.DMG_POPUP_SIZE);
                        break;
                    case SimEventType.Blocked:
                        if (e.Reason == BlockReason.Shield)
                        {
                            sfx.Play("block");
                            fx.Dust(V(e.Pos, 1.2f), ViewConfig.C_SHIELD, 6); // JS: dust(t.pos.setY(1.2), C.shield, 6)
                        }
                        break;
                    case SimEventType.Reflect:
                        sfx.Play("block");
                        break;
                    case SimEventType.Ko:
                        CamRig.Shake = ViewConfig.SHAKE_KO;
                        sfx.Play("ko");
                        fx.Dust(V(e.Pos, 1f), ColorOf(e.Who), 40, 12f, 8f); // JS: dust(t.pos.setY(1), t.color, 40, 12, 8)
                        break;
                    case SimEventType.RoundEnd:
                        sfx.PlayLater("point", 0.3f); // JS: setTimeout(() => sfx('point'), 300)
                        break;
                    case SimEventType.MatchEnd:
                        State = AppState.Result;
                        Reader.Reset();
                        InputReader.Unlock();
                        break;
                    case SimEventType.Cast:
                        sfx.Play("cast");
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 14, 7f); // JS: dust(f.pos.setY(1), f.color, 14, 7)
                        break;
                    case SimEventType.Shot:
                        if (e.Kind == HitKind.Air || e.Kind == HitKind.Arrow) sfx.Play("shot");
                        break;
                    case SimEventType.Swing:
                        sfx.Play("swing");
                        break;
                    case SimEventType.Jump:
                        sfx.Play("jump");
                        break;
                    case SimEventType.BigJump:
                        sfx.Play("cast");
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 18, 6f, 2f); // JS: dust(f.pos, f.color, 18, 6, 2)
                        break;
                    case SimEventType.Dash:
                        sfx.Play("dash");
                        fx.Dust(V(e.Pos, 0.2f), ViewConfig.C_CHALK, 6, 3f, 1f); // JS: dust(f.pos.setY(0.2), C.chalk, 6, 3, 1)
                        break;
                    case SimEventType.Land:
                        sfx.Play("land");
                        break;
                    case SimEventType.BigLand:
                        CamRig.Shake = ViewConfig.SHAKE_BIG_LAND;
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 30, 10f, 4f); // JS: dust(f.pos, f.color, 30, 10, 4)
                        break;
                    case SimEventType.BulletGone:
                        if (e.End == BulletEnd.Ground || e.End == BulletEnd.Out)
                            fx.Dust(V(e.Pos), ColorOf(e.Who), 6, 3f); // JS: dust(bp, color, 6, 3)
                        break;
                    case SimEventType.BoltStrike:
                        sfx.Play("zap");
                        CamRig.Shake = ViewConfig.SHAKE_BOLT;
                        fx.Dust(V(e.Pos, 0.2f), ViewConfig.C_BOLT, 22, 10f, 6f); // JS: dust((b.x, 0.2, b.z), C.bolt, 22, 10, 6)
                        break;
                    case SimEventType.Popup:
                        PopupList.Add(new Vector3(e.Pos.x, e.Pos.y + ViewConfig.POPUP_Y, e.Pos.z), e.Text, Popups.ColorOf(e.Color), ViewConfig.POPUP_LIFE, e.Size);
                        break;
                    case SimEventType.Fizzle:
                        sfx.Play("fizzle");
                        break;
                }
            }
        }

        private void OnGUI()
        {
            gui.Draw();
        }
    }
}
