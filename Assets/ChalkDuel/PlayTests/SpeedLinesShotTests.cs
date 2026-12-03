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
    /// 集中線（SpeedLines）の確かめ（PlayMode）。試合を始めて、一本・ダッシュの強さで線を出した瞬間と、消えたあとをカメラの絵で保存する（保存先は ShotTests と同じ）。
    /// あわせて、線が決まった時間で消えること（出しっぱなしにならない）と、Error・例外のログが出ないことを確かめる。
    /// </summary>
    public class SpeedLinesShotTests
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

        [Test]
        public void EnvelopeEnds()
        {
            Assert.AreEqual(0f, SpeedLines.Envelope(0f, 0.5f), 1e-4f, "出した瞬間は 0 から始まる");
            Assert.Greater(SpeedLines.Envelope(SpeedLines.ATTACK, 0.5f), 0.9f, "出はじめですぐ強くなる");
            Assert.AreEqual(0f, SpeedLines.Envelope(0.5f, 0.5f), 1e-4f, "長さのぶんたったら消える");
            Assert.Less(SpeedLines.Envelope(0.45f, 0.5f), 0.25f, "終わりぎわは弱い");
        }

        [UnityTest]
        public IEnumerator Bursts()
        {
            Skins.Current = Skins.Chalk;
            PlayerPrefs.SetString(GameRoot.CharaPrefKey, "ken");
            yield return null;
            yield return null;
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない（Bootstrap が動いていない）");
            root.SetChara(CharaId.Ken);
            root.StartMatch(1);
            // ラウンドのはじめの無敵（点滅でキャラが消えるコマがある）が切れるまで待つ。線がキャラを隠していないかを絵で見るため
            long limit = root.Match.StepCount + 60 * 5;
            while ((root.Match.P1.Inv > 0f || root.Match.P2.Inv > 0f) && root.Match.StepCount < limit) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(root.Lines.Ready, "集中線のシェーダーが読めない");
            // 試合はそのまま動く（CPU が当ててくる）ので、試合からの線は止めて、テストで出した線だけを見る
            root.Lines.Listen = false;
            try
            {
                Assert.AreEqual(0f, root.Lines.Level, 1e-4f, "試合のはじめから線が出ている");

                // 一本（相手の場所へ向かう、いちばん強い線）
                Vector3 p2 = new Vector3(root.Match.P2.Pos.x, root.Match.P2.Pos.y + 1f, root.Match.P2.Pos.z);
                root.Lines.Burst(p2, SpeedLines.KO_POWER, SpeedLines.KO_LIFE);
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 0.12f) yield return null;
                Assert.Greater(root.Lines.Level, 0.5f, "一本の線が出ていない");
                Save("30-speedlines-ippon");

                // 長さのぶんたったら消える。見た目の 1 コマは 0.033 秒で頭打ちなので（絵を書く重いコマでも線は 0.033 秒しか進まない）、
                // 本当の時間ではなく「消えるまで」待つ。上限は本当の時間で長さ + 5 秒（出しっぱなしなら落ちる）
                yield return WaitGone(root, SpeedLines.KO_LIFE);
                Assert.AreEqual(0f, root.Lines.Level, 1e-4f, "一本の線が消えない");
                Save("31-speedlines-gone");

                // ダッシュ（画面のまん中へ、弱い線）
                root.Lines.Burst(null, SpeedLines.DASH_POWER, SpeedLines.DASH_LIFE);
                t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 0.07f) yield return null;
                Assert.Greater(root.Lines.Level, 0.1f, "ダッシュの線が出ていない");
                Save("32-speedlines-dash");
                yield return WaitGone(root, SpeedLines.DASH_LIFE);
                Assert.AreEqual(0f, root.Lines.Level, 1e-4f, "ダッシュの線が消えない");
            }
            finally
            {
                root.Lines.Listen = true;
            }
        }

        private static IEnumerator WaitGone(GameRoot root, float life)
        {
            float t0 = Time.unscaledTime;
            while (root.Lines.Level > 0f && Time.unscaledTime - t0 < life + 5f) yield return null;
        }
    }
}
