using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.Cameras
{
    /// <summary>
    /// 自分の後ろからのカメラと、エイム補助（JS: camera.js、input.js の rotateCam、stage.js の resize の視野）。
    /// 向き（yaw）の決まりは Core と同じ：前 = (sin yaw, 0, cos yaw)。
    /// NOTE: Core の座標をそのまま Unity に写しているので、世界は Web 版の鏡写しになる。
    ///       マウスを右に動かしたとき右を向くように、カメラを回す向きを JS と逆（camYaw += dx）にした。
    /// </summary>
    public sealed class OrbitCamera
    {
        public readonly Camera Cam;

        /// <summary>カメラの向き（JS: camYaw）</summary>
        public float CamYaw = CamConfig.YAW0;
        /// <summary>見下ろし（JS: camPitch）</summary>
        public float CamPitch = CamConfig.PITCH0;
        /// <summary>距離（JS: camDist）</summary>
        public float CamDist = CamConfig.DIST0;
        /// <summary>カメラが見る点（JS: camTarget）</summary>
        public Vector3 CamTarget = new Vector3(-Rules.START_X, CamConfig.TARGET_Y_ADD, 0f);
        /// <summary>画面のゆれ（JS: shake）</summary>
        public float Shake;

        /// <summary>エイム補助の ON／OFF（JS: aimAssist。PlayerPrefs の chalkduel-aim に保存）</summary>
        public bool AimAssist { get; private set; }
        public const string AimPrefKey = "chalkduel-aim";

        // エイム補助の状態（JS: lastManualCam・aimPrevBearing・aimVel・aimManualOff・aimAwayUntil）。時間は秒
        private float lastManualCam = -1e9f;
        private bool hasPrevBearing;
        /// <summary>エイム補助がいまねらっている相手（チーム戦で変わる）</summary>
        private int aimFoeId = -1;
        private float aimPrevBearing;
        private float aimVel;
        private bool aimManualOff;
        private float aimAwayUntil;

        /// <summary>ロックオンの ON／OFF（タッチのときだけ効く。PlayerPrefs の chalkduel-lockon に保存。はじめは ON）</summary>
        public bool LockOn { get; private set; }
        /// <summary>いまロックオンで回している（タッチで遊んでいて、ロックオンが ON）</summary>
        public bool LockOnActive { get { return LockOn && TouchDevice; } }
        /// <summary>ロックオンの見る点の高さのずれ（相手が高いところにいるとき上へ）</summary>
        private float lockLookY;
        private float lockTurnSign = 1f;

        public OrbitCamera(Camera cam)
        {
            Cam = cam;
            AimAssist = PlayerPrefs.GetString(AimPrefKey, "on") != "off";
            LockOn = PlayerPrefs.GetString(CamConfig.LOCK_PREF, "on") != "off";
        }

        public void SetLockOn(bool on)
        {
            LockOn = on;
            PlayerPrefs.SetString(CamConfig.LOCK_PREF, on ? "on" : "off");
            PlayerPrefs.Save();
        }

        public void SetAimAssist(bool on)
        {
            AimAssist = on;
            hasPrevBearing = false;
            PlayerPrefs.SetString(AimPrefKey, on ? "on" : "off");
            PlayerPrefs.Save();
        }

        /// <summary>
        /// エイム補助の数値をタッチ用にする（JS: camDev = 'touch'、AIM.dev.touch）。GameRoot が毎コマ InputReader.TouchUI を入れる。
        /// NOTE: JS は最後にカメラを回した道具（markManualCam(dev)）で決める。Unity 版はタッチの表示を出しているかで決める
        /// </summary>
        public bool TouchDevice;

        /// <summary>手で回したと覚える（JS: markManualCam）</summary>
        private void MarkManualCam(float now)
        {
            lastManualCam = now;
            aimVel = 0f;
        }

        /// <summary>カメラの指を置いている間、エイム補助を止めておく（JS: aimAssistStep の markManualCam('touch')）。GameRoot が毎コマ呼ぶ</summary>
        public void HoldManual()
        {
            MarkManualCam(Time.unscaledTime);
        }

        /// <summary>
        /// カメラを回す（JS: rotateCam）。dx は右へ動かすと +、dy は下へ動かすと +（JS の movementX/Y と同じ向き）。
        /// manual = 手で回した（エイム補助を止める）。
        /// </summary>
        public void RotateCam(float dx, float dy, bool manual)
        {
            dx = Mathf.Clamp(dx, -CamConfig.ROT_MAX_DX, CamConfig.ROT_MAX_DX);
            dy = Mathf.Clamp(dy, -CamConfig.ROT_MAX_DY, CamConfig.ROT_MAX_DY);
            if (manual && Mathf.Abs(dx) > CamConfig.MANUAL_MIN_DX) MarkManualCam(Time.unscaledTime);
            CamYaw += dx; // NOTE: JS は camYaw -= dx（鏡写しのため逆）
            CamPitch = Mathf.Clamp(CamPitch + dy, CamConfig.PITCH_MIN, CamConfig.PITCH_MAX);
        }

        /// <summary>寄る・引く（JS: wheel の camDist）。steps が + なら引く</summary>
        public void Zoom(float steps)
        {
            CamDist = Mathf.Clamp(CamDist + steps * CamConfig.WHEEL_STEP, CamConfig.DIST_MIN, CamConfig.DIST_MAX);
        }

        /// <summary>ラウンドのはじめ（JS: startRound のカメラとエイム補助のところ）</summary>
        public void ResetForRound(Vec3 p0Pos)
        {
            CamYaw = p0Pos.x < 0f ? Mathf.PI / 2f : -Mathf.PI / 2f;
            CamTarget = new Vector3(p0Pos.x, CamConfig.TARGET_Y_ADD, p0Pos.z);
            hasPrevBearing = false;
            aimVel = 0f;
            aimManualOff = false;
            lockLookY = 0f;
        }

        /// <summary>画面の大きさから縦の視野を決める（JS: stage.js の resize）</summary>
        private void UpdateFov()
        {
            float sw = Mathf.Max(1f, Screen.width), sh = Mathf.Max(1f, Screen.height);
            float fov = CamConfig.FOV;
            if (sw < sh)
            {
                fov = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(CamConfig.FOV_PORTRAIT_BASE * Mathf.Deg2Rad) * sh / sw) * Mathf.Rad2Deg, CamConfig.FOV, CamConfig.FOV_MAX);
            }
            if (Mathf.Abs(Cam.fieldOfView - fov) > 0.01f) Cam.fieldOfView = fov;
        }

        /// <summary>タイトル画面（まだ試合がない）：まわりをゆっくり回る（JS: updateCamera の fighters が空のとき）</summary>
        public void UpdateTitle()
        {
            UpdateFov();
            float t = Time.unscaledTime / CamConfig.TITLE_ORBIT_SEC;
            Cam.transform.position = new Vector3(Mathf.Cos(t) * CamConfig.TITLE_ORBIT_R, CamConfig.TITLE_ORBIT_Y, Mathf.Sin(t) * CamConfig.TITLE_ORBIT_R);
            Cam.transform.LookAt(Vector3.zero);
        }

        /// <summary>
        /// 試合中（JS: updateCamera）。dt は見た目の1コマの秒（0.033 で頭打ち）。
        /// assistActive = エイム補助を動かしてよい（試合中・止めていない・線を描いていない）。
        /// move = 最後の人の入力の動く向き（JS: lastPInp）。
        /// </summary>
        public void UpdatePlay(Sim sim, float dt, bool assistActive, float moveX, float moveZ, System.Random viewRnd)
        {
            UpdateFov();
            Fighter p = sim.P1;
            // チーム戦で自分が倒れたら、味方を追う（次のラウンドで自分にもどる）
            if (p.Ko && sim.TeamSize > 1) p = sim.Fighters[2];
            Vector3 want = new Vector3(p.Pos.x, p.Pos.y * CamConfig.TARGET_Y_MUL + CamConfig.TARGET_Y_ADD, p.Pos.z);
            CamTarget = Vector3.Lerp(CamTarget, want, Mathf.Min(1f, dt * CamConfig.FOLLOW_RATE));
            if (LockOnActive) LockOnStep(sim, p, dt, assistActive);
            else
            {
                AimAssistStep(sim, dt, assistActive, moveX, moveZ);
                lockLookY = Mathf.MoveTowards(lockLookY, 0f, dt * 4f);
            }
            float fx = Mathf.Sin(CamYaw), fz = Mathf.Cos(CamYaw), cp = Mathf.Cos(CamPitch), sp = Mathf.Sin(CamPitch);
            // 肩ごし：カメラと見る点を、画面の右（= (fz, 0, -fx)）へずらす（JS にない。見た目だけ）
            float sx = fz * CamConfig.SHOULDER, sz = -fx * CamConfig.SHOULDER;
            Vector3 pos = new Vector3(CamTarget.x - fx * CamDist * cp + sx, CamTarget.y + CamDist * sp + CamConfig.CAM_UP, CamTarget.z - fz * CamDist * cp + sz);
            if (Shake > 0f)
            {
                pos += new Vector3(RandS(viewRnd, Shake), RandS(viewRnd, Shake), RandS(viewRnd, Shake));
            }
            Cam.transform.position = pos;
            Cam.transform.LookAt(new Vector3(CamTarget.x + fx * CamConfig.LOOK_AHEAD + sx, CamTarget.y + CamConfig.LOOK_UP + lockLookY, CamTarget.z + fz * CamConfig.LOOK_AHEAD + sz));
        }

        /// <summary>
        /// ロックオン（タッチのとき。JS にない）。カメラを、自分の後ろから相手を見る向きへなめらかに回す。
        /// 暴れないように：すぐ近く・真上では回らない、真後ろでは前の回と同じ向きに回り続ける、速さに上限がある。
        /// 相手が高いところにいるときは、見る点を上へ寄せる。
        /// active = false（線を描いている・止めている）のときは回さない。
        /// p = カメラが追っている人（いつもは P1。チーム戦で P1 が倒れて味方を追っているときはその味方）。
        /// 向く相手は p から見た sim.FoeOf(p)（チーム戦では、いちばん近い立っている相手。1対1 ではいつも P2）。
        /// 相手がいない・どちらかが倒れているときは回さない。
        /// </summary>
        private void LockOnStep(Sim sim, Fighter p, float dt, bool active)
        {
            Fighter o = sim.FoeOf(p);
            float wantY = 0f;
            if (active && o != null && !p.Ko && !o.Ko)
            {
                float ox = o.Pos.x - p.Pos.x, oz = o.Pos.z - p.Pos.z;
                float d = Mathf.Sqrt(ox * ox + oz * oz);
                float w = Mathf.Clamp01((d - CamConfig.LOCK_NEAR_MIN) / (CamConfig.LOCK_NEAR - CamConfig.LOCK_NEAR_MIN));
                w = w * w * (3f - 2f * w);
                if (w > 0f)
                {
                    float err = M.WrapAngle(Mathf.Atan2(ox, oz) - CamYaw);
                    // ほぼ真後ろ：ずれの向き（左右）が毎コマ入れかわらないよう、前の回と同じ向きに回る
                    if (Mathf.Abs(err) > CamConfig.LOCK_BACK) err = lockTurnSign * Mathf.Abs(err);
                    else if (Mathf.Abs(err) > 0.001f) lockTurnSign = Mathf.Sign(err);
                    float turn = err * Mathf.Min(1f, dt * PadSettingsLockRate()) * w;
                    float maxT = CamConfig.LOCK_MAX_SPD * dt;
                    CamYaw += Mathf.Clamp(turn, -maxT, maxT);
                }
                // 相手が高いところ：見る点を上へ（自分より高いぶんの半分）
                wantY = Mathf.Max(0f, o.Pos.y - p.Pos.y) * CamConfig.LOCK_LOOK_Y;
            }
            lockLookY += (wantY - lockLookY) * Mathf.Min(1f, dt * CamConfig.LOCK_LOOK_RATE);
        }

        /// <summary>ロックオンの回る速さ（メニューの「調整」の値）</summary>
        private static float PadSettingsLockRate()
        {
            return ChalkDuel.Game.Inputs.PadSettings.LockRate;
        }

        private static float RandS(System.Random r, float s)
        {
            return ((float)r.NextDouble() * 2f - 1f) * s;
        }

        /// <summary>
        /// エイム補助（JS: aimAssistStep）。ロックオンではなく「画面に入れておく」程度の手伝い。左右だけ回す。
        /// ① 追う：相手が照準から離れる向きに動いたら、その一部だけついていく
        /// ② 戻す：相手が keep の線より外に出たら、その線までゆっくり戻す
        /// 道具ごとの値は TouchDevice で選ぶ（AIM.dev.touch / AIM.dev.mouse）。
        /// </summary>
        private void AimAssistStep(Sim sim, float dt, bool assistActive, float moveX, float moveZ)
        {
            Fighter p = sim.P1, o = sim.FoeOf(p); // チーム戦では、いちばん近い立っている相手
            float now = Time.unscaledTime;
            if (o.Id != aimFoeId)
            {
                // ねらう相手が変わった：前の向きとくらべない（急に回らないように）
                aimFoeId = o.Id;
                hasPrevBearing = false;
            }
            if (!AimAssist || !assistActive || p.Ko || o.Ko)
            {
                hasPrevBearing = false;
                aimVel = 0f;
                return;
            }
            AimDevice D = TouchDevice ? CamConfig.AIM_TOUCH : CamConfig.AIM_MOUSE;
            float ox = o.Pos.x - p.Pos.x, oz = o.Pos.z - p.Pos.z, d = Mathf.Sqrt(ox * ox + oz * oz);
            float bearingP = Mathf.Atan2(ox, oz); // 自分から見た相手の向き
            float dB = hasPrevBearing ? M.WrapAngle(bearingP - aimPrevBearing) : 0f;
            aimPrevBearing = bearingP;
            hasPrevBearing = true;
            float fx = Mathf.Sin(CamYaw), fz = Mathf.Cos(CamYaw), cp = Mathf.Cos(CamPitch);
            float cx = CamTarget.x - fx * CamDist * cp + fz * CamConfig.SHOULDER, cz = CamTarget.z - fz * CamDist * cp - fx * CamConfig.SHOULDER; // 肩ごしのずれもふくめたカメラの位置
            float errP = M.WrapAngle(bearingP - CamYaw);
            // 相手が自分より後ろにいるときは、自分から見た向きで回す
            float err = ox * fx + oz * fz < 0f ? errP : M.WrapAngle(Mathf.Atan2(o.Pos.x - cx, o.Pos.z - cz) - CamYaw);
            float halfH = Mathf.Atan(Mathf.Tan(Cam.fieldOfView * Mathf.PI / 360f) * Cam.aspect), tH = Mathf.Tan(halfH);
            float u = Mathf.Abs(err) >= Mathf.PI / 2f - 0.01f ? CamConfig.AIM_OFFSCREEN_U : Mathf.Tan(Mathf.Abs(err)) / tH;
            float keepRad = Mathf.Max(Mathf.Atan(CamConfig.AIM_KEEP * tH), Mathf.Min(CamConfig.AIM_KEEP_HALF * halfH, CamConfig.AIM_KEEP_MIN));
            float since = now - lastManualCam;
            if (since < CamConfig.AIM_MANUAL_RECENT) aimManualOff = u > 1f; // 手で回している最中に相手を画面の外に出した＝わざと目をそらした
            float mm = Mathf.Sqrt(moveX * moveX + moveZ * moveZ);
            float dot = mm > CamConfig.AIM_MOVE_MIN && d > 0.01f ? (moveX * ox + moveZ * oz) / (mm * d) : 0f;
            if (dot > CamConfig.AIM_TOWARD_DOT) aimManualOff = false;
            if (dot < CamConfig.AIM_AWAY_DOT || (mm > CamConfig.AIM_MOVE_MIN && Mathf.Abs(errP) > CamConfig.AIM_BACK_TURN)) aimAwayUntil = now + CamConfig.AIM_AWAY_HOLD;
            float wF = Ramp(d, CamConfig.AIM_FAR) * Mathf.Clamp((since - D.Quiet) / D.Fade, 0f, 1f);
            float wP = now < aimAwayUntil ? 0f : Ramp(d, CamConfig.AIM_FAR_PULL) * Mathf.Clamp((since - (aimManualOff ? CamConfig.AIM_LOOK_AWAY : D.Quiet)) / D.Fade, 0f, 1f);
            float turn = 0f;
            if (u < 1f && dB * err > 0f) turn += Mathf.Clamp(dB, -CamConfig.AIM_FOLLOW_MAX, CamConfig.AIM_FOLLOW_MAX) * D.Follow * wF; // ①
            float over = Mathf.Abs(err) - keepRad; // ②
            float target = over > 0f ? Mathf.Sign(err) * Mathf.Min(Mathf.Abs(err) > CamConfig.AIM_BACK_ANGLE ? CamConfig.AIM_MAX_SPD_BACK : CamConfig.AIM_MAX_SPD, over * D.Pull) * wP : 0f;
            aimVel += Mathf.Clamp(target - aimVel, -CamConfig.AIM_ACCEL * dt, CamConfig.AIM_ACCEL * dt);
            turn += aimVel * dt;
            CamYaw += turn;
        }

        /// <summary>near から far にかけて 0 → 1 になめらかに上がる（JS: ramp）</summary>
        private static float Ramp(float d, float far)
        {
            float k = Mathf.Clamp((d - CamConfig.AIM_NEAR) / (far - CamConfig.AIM_NEAR), 0f, 1f);
            return k * k * (3f - 2f * k);
        }
    }
}
