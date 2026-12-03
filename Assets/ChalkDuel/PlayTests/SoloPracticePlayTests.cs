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
    /// 練習の「相手：なし」（ひとりの闘技場。docs/thumb-pad-design.md の 7.1）を、ゲームの画面ごと確かめる（PlayMode）。
    /// れんしゅうに入るとひとりで始まり、相手の体が出ず、床の「×」が出る。「立っているだけ」に切りかえると体が出る。
    /// ゲームのカメラ（ロックオン）から見た絵を 52・53 番に残す（CHALKDUEL_SHOTS のフォルダ）。
    /// </summary>
    public class SoloPracticePlayTests
    {
        private GameRoot root;
        private bool oldLock;

        private Sim Sim { get { return root.Match; } }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator Practice_StartsAlone_WithMark_ThenStandBringsTheFoe()
        {
            yield return Frames(2);
            root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない");
            oldLock = root.CamRig.LockOn;
            try
            {
                if (!oldLock) root.CamRig.SetLockOn(true);
                root.SetChara(CharaId.Ken);
                root.StartPractice();
                Assert.AreEqual(DummyMode.None, root.PracticeCfg.Dummy, "入ったときは相手なし");
                float until = Time.realtimeSinceStartup + 10f;
                while (Sim.RoundTimer > 0f && Time.realtimeSinceStartup < until) yield return null;
                Assert.LessOrEqual(Sim.RoundTimer, 0f, "「ラウンド 1」が終わらない");

                Assert.IsTrue(Sim.FoeAbsent);
                Transform mark = root.transform.Find("SoloMark");
                Assert.IsNotNull(mark, "床の印がない");
                // 自分を印の手前に置いて（まっすぐ前。ロックオンで自分と的が一直線になる、いちばん隠れやすい置き方）、カメラが落ち着くのを待つ
                Vec3 h = Sim.PracticeHome;
                for (int i = 0; i < 60; i++)
                {
                    Sim.P1.Pos = new Vec3(h.x - 4f, 0f, h.z);
                    Sim.P1.Vel = Vec3.Zero;
                    yield return null;
                }
                Assert.IsFalse(root.ViewOf(1).Visible, "相手の体は出さない");
                Assert.IsTrue(mark.gameObject.activeSelf, "床の印が出ている");
                Assert.AreEqual(h.x, mark.position.x, 1e-3f);
                Assert.AreEqual(h.z, mark.position.z, 1e-3f);
                Transform post = mark.Find("Post");
                Assert.IsNotNull(post, "柱がない");
                Assert.IsNull(post.GetComponent<Collider>(), "柱は見た目だけ");
                // ゲームのカメラから柱のてっぺんが見えるか（画面の中・カメラの前）
                Vector3 top = new Vector3(h.x, 1.8f, h.z);
                Vector3 vp = Camera.main.WorldToViewportPoint(top);
                Debug.Log("[SoloPractice] 柱のてっぺんの画面の位置 " + vp);
                Assert.Greater(vp.z, 0f, "カメラの前");
                Assert.IsTrue(vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f, "画面の中 " + vp);
                SaveShot("52-solo-arena");
                SaveTopShot("52-solo-mark-top", mark.position);

                // 「立っているだけ」に切りかえる：その場で印の場所に体が出る
                root.CyclePracticeDummy();
                Assert.AreEqual(DummyMode.Stand, root.PracticeCfg.Dummy);
                yield return Frames(3);
                Assert.IsTrue(root.ViewOf(1).Visible, "体が出る");
                Assert.IsFalse(mark.gameObject.activeSelf, "印は消える");
                Assert.Less(Vec3.Distance(Sim.P2.Pos, h), 1e-3f, "印の場所に出る");
                SaveShot("53-solo-stand");

                // ひとまわりして「なし」に戻ると、また消える
                root.CyclePracticeDummy();
                root.CyclePracticeDummy();
                root.CyclePracticeDummy();
                Assert.AreEqual(DummyMode.None, root.PracticeCfg.Dummy);
                yield return Frames(2);
                Assert.IsFalse(root.ViewOf(1).Visible);
                Assert.IsTrue(mark.gameObject.activeSelf);
            }
            finally
            {
                if (root != null && root.Match != null) root.QuitMatch();
                if (root != null) root.PracticeCfg.Dummy = DummyMode.None;
                if (root != null && !oldLock) root.CamRig.SetLockOn(false);
            }
        }

        // ---- 絵：ゲームのカメラから見たまま ----

        private const int W = 960, H = 540;

        /// <summary>印の真上ななめから見た絵（印の形を見るため）</summary>
        private static void SaveTopShot(string name, Vector3 at)
        {
            GameObject go = new GameObject("SoloTopCam");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.fieldOfView = 40f;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 100f;
            go.transform.position = at + new Vector3(-2.2f, 3.2f, 0f);
            go.transform.rotation = Quaternion.LookRotation(at - go.transform.position, Vector3.up);
            Camera main = Camera.main;
            if (main != null)
            {
                c.clearFlags = main.clearFlags;
                c.backgroundColor = main.backgroundColor;
            }
            Write(c, name);
            Object.Destroy(go);
        }

        private static void SaveShot(string name)
        {
            Camera c = Camera.main;
            Assert.IsNotNull(c, "カメラがない");
            Write(c, name);
        }

        private static void Write(Camera c, string name)
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            RenderTexture rt = new RenderTexture(W, H, 24);
            RenderTexture old = c.targetTexture;
            float oldAspect = c.aspect;
            c.targetTexture = rt;
            c.aspect = W / (float)H;
            c.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            c.targetTexture = old;
            c.aspect = oldAspect;
            c.ResetAspect();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(d, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}
