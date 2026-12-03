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
    /// キャラの見た目の確かめ（PlayMode）。試合を止めて、キャラの近くから前・後ろを撮る（チョーク人形・塗料・墨・弓）。
    /// 保存先は ShotTests と同じ（20 番台）。
    /// </summary>
    public class FighterLookTests
    {
        private const int W = 960, H = 720;

        private static string Dir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Save(Camera cam, string name)
        {
            RenderTexture rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Dir(), name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }

        /// <summary>キャラ（root）の向きから見て、前 fwd・横 side・高さ up のところから、高さ lookY を見るカメラ</summary>
        private static Camera Cam(Transform fighter, float fwd, float side, float up, float lookY, float fov)
        {
            GameObject go = new GameObject("LookTestCam");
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

        private static IEnumerator WaitSteps(GameRoot root, long n)
        {
            long until = root.Match.StepCount + n;
            int guard = 0;
            while (root.Match.StepCount < until && guard++ < 100000) yield return null;
        }

        private static IEnumerator Shots(GameRoot root, string prefix)
        {
            Transform me = root.ViewOf(0).Root;
            Camera a = Cam(me, 3.6f, 1.2f, 2.0f, 1.2f, 40f);
            Save(a, prefix + "-front");
            Object.Destroy(a.gameObject);
            Camera b = Cam(me, -3.4f, -1.4f, 2.2f, 1.2f, 40f);
            Save(b, prefix + "-back");
            Object.Destroy(b.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Looks()
        {
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;
            PlayerPrefs.SetString(GameRoot.CharaPrefKey, "ken");
            yield return null;
            yield return null;
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root);
            root.SetTeamSize(1); // モードは PlayerPrefs に残るので、1対1 に戻す
            root.SetChara(CharaId.Ken);
            root.StartMatch(0);
            yield return WaitSteps(root, 80); // はじめの無敵（点滅）が終わるまで
            root.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shots(root, "20-chalk");

            // 塗料：前・横・上から、相手の色
            FighterView v = root.ViewOf(0);
            Transform t = v.Root;
            Color pink = new Color(1f, 0.56f, 0.72f);
            v.Splat(pink, t.position + Vector3.up * 1.1f + t.forward * 0.4f, -t.forward, 0.38f);
            v.Splat(pink, t.position + Vector3.up * 1.6f + t.right * 0.4f, -t.right, 0.3f);
            v.Splat(pink, t.position + Vector3.up * 0.6f - t.forward * 0.4f, t.forward, 0.6f);
            v.Splat(new Color(0.62f, 0.85f, 1f), t.position + Vector3.up * 2.1f, Vector3.down + t.forward * 0.3f, 0.3f);
            for (int i = 0; i < 2; i++) yield return null;
            yield return Shots(root, "21-paint");
            Transform me = v.Root;
            Camera c = Cam(me, 1.7f, 0.5f, 1.5f, 1.3f, 35f);
            Save(c, "22-paint-close");
            Object.Destroy(c.gameObject);

            // ためとシールド（止めたまま状態だけ入れる。見た目だけの確かめ）
            Fighter p1 = root.Match.P1;
            p1.Charging = true;
            p1.Shield = 3f;
            for (int i = 0; i < 20; i++) yield return null;
            Camera cs = Cam(me, 4.5f, 2f, 3.2f, 0.9f, 45f);
            Save(cs, "25-charge-shield");
            Object.Destroy(cs.gameObject);
            p1.Charging = false;
            p1.Shield = 0f;
            root.CloseMenu();

            // CPU どうしで動かして、振り・ダッシュの瞬間を撮る
            root.Match.CpuP1 = true;
            bool gotSwing = false, gotDash = false;
            long limit = root.Match.StepCount + 60 * 30;
            while ((!gotSwing || !gotDash) && root.Match.StepCount < limit)
            {
                yield return null;
                Fighter f = root.Match.P1;
                if (f.Inv > 0f) continue;
                if (!gotSwing && !f.Shot && f.Swing > 0.02f && f.Swing < 0.09f)
                {
                    gotSwing = true;
                    Camera sw = Cam(v.Root, 3.2f, 2.6f, 2.6f, 1.2f, 50f);
                    Save(sw, "26-swing");
                    Object.Destroy(sw.gameObject);
                }
                if (!gotDash && f.DashT > 0.02f && f.DashT < 0.12f)
                {
                    gotDash = true;
                    Camera ds = Cam(v.Root, 0.5f, 5f, 2.6f, 1.0f, 50f);
                    Save(ds, "27-dash");
                    Object.Destroy(ds.gameObject);
                }
            }
            root.Match.CpuP1 = false;

            // 弓
            root.SetChara(CharaId.Yumi);
            root.StartMatch(0);
            yield return WaitSteps(root, 80);
            root.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            yield return Shots(root, "23-yumi");
            root.CloseMenu();

            // 墨
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Sumi;
            root.SetChara(CharaId.Ken);
            root.StartMatch(0);
            yield return WaitSteps(root, 80);
            root.OpenMenu();
            for (int i = 0; i < 25; i++) yield return null;
            yield return Shots(root, "24-sumi");
            root.CloseMenu();
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;

            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
