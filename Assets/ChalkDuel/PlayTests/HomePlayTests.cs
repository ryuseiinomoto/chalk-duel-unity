using System.Collections;
using System.IO;
using ChalkDuel.Game;
using ChalkDuel.Game.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// 起動画面（docs/home-screen.md）を、ゲームの画面ごと確かめる（PlayMode）。
    /// タイトル（2人がにらみ合う → 一閃 → ロゴ）→ タップでホーム（自分のキャラだけが左に立つ）→ さわると一振り。
    /// 試合からやめたときは、タイトルを通らずホームに戻る。
    /// カメラから見た絵を 60〜62 番に残す（CHALKDUEL_SHOTS のフォルダ。文字とボタンは写らない。3D だけ）。
    /// </summary>
    public class HomePlayTests
    {
        private const int W = 1280, H = 720;

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private static string Dir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "ChalkDuelShots");
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Save(string name)
        {
            Camera cam = Camera.main;
            Assert.IsNotNull(cam, "Camera.main がない");
            RenderTexture rt = new RenderTexture(W, H, 24);
            RenderTexture prev = cam.targetTexture;
            float oldAspect = cam.aspect;
            cam.targetTexture = rt;
            cam.aspect = W / (float)H;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            cam.aspect = oldAspect;
            cam.ResetAspect();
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
            Assert.IsNotNull(root, "GameRoot がない");
            if (root.State != AppState.Title)
            {
                if (root.State == AppState.Play) root.QuitMatch();
                else root.BackToTitle();
            }
            return root;
        }

        /// <summary>タイトルを最後まで見る：2人が出て、すれちがい、集中線が出て、ロゴの時刻をこえる。タップするとホーム</summary>
        [UnityTest]
        public IEnumerator Intro_PlaysThrough_ThenTapGoesHome()
        {
            yield return Frames(2);
            GameRoot root = Root();
            HomeStage home = root.Home;
            Assert.IsNotNull(home, "HomeStage がない");
            home.Enter(true);
            Assert.AreEqual(HomeStage.Phase.Intro, home.Now, "タイトルから始まる");
            yield return Frames(3);
            Assert.IsTrue(root.ViewOf(0).Visible && root.ViewOf(1).Visible, "にらみ合いは2人");
            float x0 = root.ViewOf(0).Root.position.x;
            Assert.Less(x0, 0f, "自分は左から");
            Save("60-home-intro-stare");

            // ロゴが出きるまで待つ（時間は見た目のコマで進むので、状態で待つ）
            float maxLines = 0f;
            float until = Time.realtimeSinceStartup + 20f;
            while (home.IntroT < HomeStage.LOGO_AT + HomeStage.LOGO_IN + 0.05f && Time.realtimeSinceStartup < until)
            {
                maxLines = Mathf.Max(maxLines, root.Lines.Level);
                yield return null;
            }
            Assert.GreaterOrEqual(home.IntroT, HomeStage.LOGO_AT + HomeStage.LOGO_IN, "ロゴの時刻まで進まない");
            Assert.Greater(root.ViewOf(0).Root.position.x, 0f, "すれちがって右へ抜けた");
            if (root.Lines.Ready) Assert.Greater(maxLines, 0.3f, "一閃で集中線が出る");
            Save("61-home-intro-logo");

            Assert.IsTrue(home.Tap(), "ロゴのあとのタップでホームへ");
            Assert.AreEqual(HomeStage.Phase.Home, home.Now);
            Assert.AreEqual(AppState.Title, root.State, "画面は Title のまま（試合は始まらない）");
        }

        /// <summary>ロゴの前のタップは演出を飛ばすだけ。ホームでは自分だけが立ち、さわると一振りする</summary>
        [UnityTest]
        public IEnumerator EarlyTap_Skips_AndPokeSwings()
        {
            yield return Frames(2);
            GameRoot root = Root();
            HomeStage home = root.Home;
            home.Enter(true);
            yield return Frames(2);
            Assert.IsFalse(home.Tap(), "ロゴの前のタップではホームに行かない");
            Assert.AreEqual(HomeStage.Phase.Intro, home.Now);
            Assert.GreaterOrEqual(home.IntroT, HomeStage.LOGO_AT, "ロゴの時刻まで飛ぶ");
            float until = Time.realtimeSinceStartup + 20f;
            while (home.IntroT < HomeStage.LOGO_AT + HomeStage.LOGO_IN + 0.05f && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(home.Tap());

            yield return Frames(5);
            Assert.IsTrue(root.ViewOf(0).Visible, "自分は出ている");
            Assert.IsFalse(root.ViewOf(1).Visible, "ホームに相手は出さない");
            Camera cam = Camera.main;
            Vector3 vp = cam.WorldToViewportPoint(new Vector3(0f, 1.2f, 0f));
            Debug.Log("[Home] キャラの画面の位置 " + vp + " aspect " + cam.aspect);
            Assert.Greater(vp.z, 0f, "カメラの前");
            Assert.IsTrue(vp.y > 0f && vp.y < 1f, "画面の中 " + vp);
            if (cam.aspect >= 1f) Assert.IsTrue(vp.x > 0.05f && vp.x < 0.45f, "横持ちでは画面の左がわ " + vp);

            int pokes = home.Pokes, swings = home.Swings;
            home.Poke();
            Assert.AreEqual(pokes + 1, home.Pokes);
            Assert.AreEqual(swings + 1, home.Swings);
            Assert.Greater(home.Me.Swing, 0f, "振っている");
            home.Poke();
            Assert.AreEqual(pokes + 1, home.Pokes, "続けてさわっても、少しの間は数えない");
            yield return Frames(4);
            Save("62-home");
        }

        /// <summary>試合をやめたら、タイトルを通らずホームに戻る（相手の見た目は消える）</summary>
        [UnityTest]
        public IEnumerator QuitMatch_ReturnsToHome_NotIntro()
        {
            yield return Frames(2);
            GameRoot root = Root();
            try
            {
                root.StartMatch(1);
                yield return Frames(5);
                Assert.AreEqual(AppState.Play, root.State);
                root.QuitMatch();
                Assert.AreEqual(AppState.Title, root.State);
                Assert.AreEqual(HomeStage.Phase.Home, root.Home.Now, "タイトル（一閃）は起動のときだけ");
                yield return Frames(3);
                Assert.IsTrue(root.ViewOf(0).Visible);
                Assert.IsFalse(root.ViewOf(1).Visible, "相手の見た目は消える");
            }
            finally
            {
                if (root != null && root.State == AppState.Play) root.QuitMatch();
            }
        }
    }
}
