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
    /// 見た目の確かめ用（PlayMode）。ゲームを動かして、場面ごとにカメラの絵を PNG で保存する。
    /// 保存先は環境変数 CHALKDUEL_SHOTS（なければ プロジェクトの Logs/ChalkDuelShots）。
    /// IMGUI（文字・ボタン・バー）はカメラの絵に入らないので、ここでは写らない。
    /// あわせて、動かしている間に Error・例外のログが出ないことを確かめる。
    /// </summary>
    public class ShotTests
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

        private static GameRoot Root()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない（Bootstrap が動いていない）");
            return root;
        }

        /// <summary>Core が n 回（1/60 秒ごと）進むまで待つ</summary>
        private static IEnumerator WaitSteps(GameRoot root, long n)
        {
            long until = root.Match.StepCount + n;
            int guard = 0;
            while (root.Match.StepCount < until && guard++ < 20000) yield return null;
        }

        [UnityTest]
        public IEnumerator Scenes()
        {
            // スキンなどの選択は PlayerPrefs に残るので、はじめに既定へ戻す
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;
            ChalkDuel.Game.View.MangaLook.On = true;
            PlayerPrefs.SetString(GameRoot.CharaPrefKey, "ken");
            yield return null;
            yield return null;
            GameRoot root = Root();
            root.SetTeamSize(1); // モードは PlayerPrefs に残るので、1対1 に戻す
            root.SetChara(CharaId.Ken);
            for (int i = 0; i < 10; i++) yield return null;
            Save("01-title");

            root.StartMatch(1);
            yield return WaitSteps(root, 30);
            Save("02-round-intro");
            yield return WaitSteps(root, 240);
            Save("03-fight-4s");
            yield return WaitSteps(root, 300);
            Save("04-fight-9s");

            // 弓使い
            root.SetChara(CharaId.Yumi);
            root.StartMatch(2);
            yield return WaitSteps(root, 200);
            Save("05-yumi");

            // スキン「墨」（chalkduel-skin = sumi。スキンのないころは見た目が変わらない）
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Sumi;
            root.SetChara(CharaId.Ken);
            root.StartMatch(1);
            yield return WaitSteps(root, 200);
            Save("06-skin-sumi");
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;

            // 見た目「マンガ」の描く手順が用意できている（シェーダーが読めて動く）
            Assert.IsNotNull(root.Manga, "MangaLook がない");
            Assert.IsTrue(root.Manga.Ready, "MangaLook のシェーダーが読めない・動かない");

            // 見た目「ふつう」（比べる用）。終わったらマンガに戻す
            ChalkDuel.Game.View.MangaLook.On = false;
            root.StartMatch(1);
            yield return WaitSteps(root, 240);
            Save("07-look-plain");
            ChalkDuel.Game.View.MangaLook.On = true;

            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
