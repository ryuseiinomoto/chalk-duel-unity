using System.Collections;
using System.IO;
using ChalkDuel.Core;
using ChalkDuel.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// 気の技（シールド・チョーク砲・いなずま）の見た目の確かめ用（PlayMode）。
    /// 技を出して、場面ごとにカメラの絵を PNG で保存する（保存先は ShotTests と同じ。名前は ki-*）。
    /// あわせて、動かしている間に Error・例外のログが出ないこと（シェーダーが見つからない など）を確かめる。
    /// </summary>
    public class KiShotTests
    {
        private const int W = 1280, H = 720;

        private static string Dir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Save(string name)
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "Camera.main がない");
            RenderTexture rt = new RenderTexture(W, H, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            string path = Path.Combine(Dir(), name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Debug.Log("[ChalkDuel] shot: " + path);
        }

        private static IEnumerator WaitSteps(GameRoot root, long n)
        {
            long until = root.Match.StepCount + n;
            int guard = 0;
            while (root.Match.StepCount < until && guard++ < 20000) yield return null;
        }

        [UnityTest]
        public IEnumerator KiSkills()
        {
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;
            PlayerPrefs.SetString(GameRoot.CharaPrefKey, "ken");
            yield return null;
            yield return null;
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない（Bootstrap が動いていない）");
            root.SetChara(CharaId.Ken);
            root.StartMatch(1);
            yield return WaitSteps(root, 200); // ラウンドのはじめの文字が消えるまで

            // シールド：出てすぐ（ふくらむ途中）と、おさまったあと
            root.Match.Cast(0, GestureType.Circle);
            yield return WaitSteps(root, 4);
            Save("ki-01-shield-pop");
            yield return WaitSteps(root, 30);
            Save("ki-02-shield");

            // チョーク砲：飛んでいるところ（2 人がくっついているとすぐ当たって写らないので、はなしてから撃つ）
            root.Match.Fighters[0].Pos = new Vec3(-7f, 0f, 0f);
            root.Match.Fighters[1].Pos = new Vec3(7f, 0f, 0f);
            yield return null;
            root.Match.Cast(0, GestureType.Line);
            yield return WaitSteps(root, 8);
            Save("ki-03-beam");
            yield return WaitSteps(root, 60);

            // いなずま：予告の輪 → 落ちた瞬間 → 2 度目の光 → 焦げ
            root.Match.Cast(0, GestureType.Zigzag);
            yield return WaitSteps(root, 30);
            Save("ki-04-bolt-warn");
            int guard = 0;
            while (root.Match.Bolts.Count > 0 && !root.Match.Bolts[0].Struck && guard++ < 600) yield return null;
            yield return null;
            Save("ki-05-bolt-strike");
            for (int i = 0; i < 10; i++) yield return null;
            Save("ki-06-bolt-restrike");
            yield return WaitSteps(root, 20);
            Save("ki-07-bolt-scorch");

            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
