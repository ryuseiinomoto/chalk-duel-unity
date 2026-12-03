using System.Collections;
using System.IO;
using ChalkDuel.Core;
using ChalkDuel.Game;
using ChalkDuel.Game.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// スキン「ねこ耳パーカー」（VRM）の見た目の確かめ（PlayMode）。保存先は ShotTests と同じ（40 番台）。
    /// 止めて前・後ろの近く、塗料、ため、CPU どうしで動かして走る・振る・ダッシュ・ジャンプ・倒れる、弓、ふつうのカメラの試合。
    /// モデルが読めない（girl.vrm の読みこみ失敗）ときは失敗にする。
    /// </summary>
    public class NekoShotTests
    {
        private const int W = 960, H = 720;

        private static string Dir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Save(Camera cam, string name, int w = W, int h = H)
        {
            RenderTexture rt = new RenderTexture(w, h, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            string path = Path.Combine(Dir(), name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Debug.Log("[ChalkDuel] shot: " + path);
        }

        /// <summary>キャラ（root）の向きから見て、前 fwd・横 side・高さ up のところから、高さ lookY を見るカメラ</summary>
        private static Camera Cam(Transform fighter, float fwd, float side, float up, float lookY, float fov)
        {
            GameObject go = new GameObject("NekoTestCam");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.fieldOfView = fov;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 200f;
            Vector3 f = fighter.forward, r = fighter.right, p = fighter.position;
            Vector3 pos = p + f * fwd + r * side + Vector3.up * up;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(p + Vector3.up * lookY - pos, Vector3.up);
            Camera main = Camera.main;
            if (main != null)
            {
                c.clearFlags = main.clearFlags;
                c.backgroundColor = main.backgroundColor;
            }
            return c;
        }

        private static void Snap(Transform me, string name, float fwd, float side, float up, float lookY, float fov)
        {
            Camera c = Cam(me, fwd, side, up, lookY, fov);
            Save(c, name);
            Object.Destroy(c.gameObject);
        }

        private static IEnumerator WaitSteps(GameRoot root, long n)
        {
            long until = root.Match.StepCount + n;
            int guard = 0;
            while (root.Match.StepCount < until && guard++ < 100000) yield return null;
        }

        private static bool NekoShown(Transform fighter)
        {
            foreach (Transform t in fighter.GetComponentsInChildren<Transform>(false))
                if (t.name == "Neko") return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Neko()
        {
            Skins.Current = Skins.Neko;
            PlayerPrefs.SetString(GameRoot.CharaPrefKey, "ken");
            yield return null;
            yield return null;
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root);
            root.SetTeamSize(1); // モードは PlayerPrefs に残るので、1対1 に戻す
            root.SetChara(CharaId.Ken);
            root.StartMatch(0);
            yield return WaitSteps(root, 80); // はじめの無敵（点滅）が終わるまで
            FighterView v = root.ViewOf(0);
            Transform me = v.Root;
            Assert.IsTrue(NekoShown(me), "ねこ耳パーカーのモデルが出ていない（girl.vrm の読みこみを確かめる）");

            // 止めて前・後ろ
            root.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            Snap(me, "40-neko-front", 3.0f, 0.8f, 1.8f, 1.35f, 40f);
            Snap(me, "40-neko-back", -3.0f, -1.0f, 2.0f, 1.35f, 40f);
            Snap(me, "40-neko-face", 1.1f, 0.15f, 2.15f, 2.05f, 32f);

            // 塗料（前・横・後ろ・上）
            Color pink = new Color(1f, 0.56f, 0.72f);
            v.Splat(pink, me.position + Vector3.up * 1.3f + me.forward * 0.4f, -me.forward, 0.38f);
            v.Splat(pink, me.position + Vector3.up * 1.7f + me.right * 0.4f, -me.right, 0.3f);
            v.Splat(pink, me.position + Vector3.up * 0.7f - me.forward * 0.4f, me.forward, 0.6f);
            v.Splat(new Color(0.62f, 0.85f, 1f), me.position + Vector3.up * 2.4f, Vector3.down + me.forward * 0.3f, 0.3f);
            for (int i = 0; i < 2; i++) yield return null;
            Snap(me, "41-neko-paint", 2.6f, 1.4f, 1.9f, 1.3f, 40f);
            root.CloseMenu();
            v.ClearPaint();

            // ため（状態だけ入れる。見た目だけの確かめ）
            Fighter p1 = root.Match.P1;
            p1.Charging = true;
            for (int i = 0; i < 30; i++) yield return null;
            Snap(me, "42-neko-charge", 3.6f, 1.6f, 2.2f, 1.1f, 42f);
            p1.Charging = false;

            // CPU どうしで動かして、走る・振る（3発目も）・ダッシュ・ジャンプの瞬間を撮る
            root.Match.CpuP1 = true;
            bool gotRun = false, gotSwing = false, gotSwing3 = false, gotDash = false, gotJump = false;
            long limit = root.Match.StepCount + 60 * 40;
            while ((!gotRun || !gotSwing || !gotSwing3 || !gotDash || !gotJump) && root.Match.StepCount < limit)
            {
                yield return null;
                Fighter f = root.Match.P1;
                if (f.Inv > 0f || f.Ko) continue;
                float sp = Mathf.Sqrt(f.Vel.x * f.Vel.x + f.Vel.z * f.Vel.z);
                if (!gotRun && f.OnGround && f.Swing <= 0f && f.DashT <= 0f && !f.Charging && sp > 5f)
                {
                    gotRun = true;
                    Snap(me, "43-neko-run", 0.6f, 3.6f, 1.8f, 1.2f, 45f);
                }
                if (!gotSwing && !f.Shot && f.Combo != 2 && f.Swing > 0.04f && f.Swing < 0.12f)
                {
                    gotSwing = true;
                    Snap(me, "44-neko-swing", 3.2f, 2.6f, 2.4f, 1.3f, 50f);
                }
                if (!gotSwing3 && !f.Shot && f.Combo == 2 && f.Swing > 0.04f && f.Swing < 0.12f)
                {
                    gotSwing3 = true;
                    Snap(me, "44-neko-swing3", 1.0f, 3.6f, 2.0f, 1.4f, 50f);
                }
                if (!gotDash && f.DashT > 0.02f && f.DashT < 0.12f)
                {
                    gotDash = true;
                    Snap(me, "45-neko-dash", 0.5f, 5f, 2.4f, 1.0f, 50f);
                }
                if (!gotJump && !f.OnGround && f.Pos.y > 1.2f)
                {
                    gotJump = true;
                    Snap(me, "46-neko-jump", 1.0f, 4.5f, 2.0f, 2.0f, 50f);
                }
            }
            // 倒れる：CPU を止めて、大きなダメージを入れる（Sim.Damage。無敵・ダッシュ中は入らないので、入るまで待つ）
            root.Match.CpuP1 = false;
            long koAt = -1;
            limit = root.Match.StepCount + 60 * 10;
            while (root.Match.StepCount < limit)
            {
                yield return null;
                Fighter f = root.Match.P1;
                if (koAt < 0 && !f.Ko && !root.Match.RoundOver && f.Inv <= 0f && f.DashT <= 0f)
                    root.Match.Damage(0, 1, 9999f, true, new Vec3(-f.Pos.x * 0.3f, 3f, -f.Pos.z * 0.3f), HitKind.Slash);
                if (f.Ko && koAt < 0) koAt = root.Match.StepCount;
                if (koAt >= 0 && root.Match.StepCount > koAt + 110) break;
            }
            Assert.IsTrue(koAt >= 0, "倒れなかった");
            Snap(me, "47-neko-ko", 2.4f, 3.2f, 2.6f, 0.5f, 50f);
            root.Match.CpuP1 = false;

            // 弓
            root.SetChara(CharaId.Yumi);
            root.StartMatch(0);
            yield return WaitSteps(root, 80);
            root.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            Snap(me, "48-neko-yumi-front", 3.0f, 0.8f, 1.8f, 1.35f, 40f);
            Snap(me, "48-neko-yumi-back", -3.0f, -1.0f, 2.0f, 1.35f, 40f);
            root.CloseMenu();

            // ふつうのカメラで試合
            root.SetChara(CharaId.Ken);
            root.StartMatch(1);
            yield return WaitSteps(root, 260);
            Camera cam = Camera.main;
            Assert.IsNotNull(cam);
            Save(cam, "49-neko-match", 1280, 720);

            Skins.Current = Skins.Chalk;
            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
