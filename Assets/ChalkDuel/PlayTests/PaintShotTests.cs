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
    /// 床の塗料と当たったときの手ごたえの確かめ（PlayMode）。強い CPU が止まっている自分をなぐる試合を動かし、
    /// 当たった瞬間・KO の瞬間・床の塗料のようす（上から）をカメラの絵で保存する（保存先は ShotTests と同じ）。
    /// 塗料の絵の向き（上下が逆になっていないか）は、決まった場所に黄色を押して、上からの絵で確かめる。
    /// </summary>
    public class PaintShotTests
    {
        private const int W = 1280, H = 720;

        private static string Dir()
        {
            string d = System.Environment.GetEnvironmentVariable("CHALKDUEL_SHOTS");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath("Logs/ChalkDuelShots");
            Directory.CreateDirectory(d);
            return d;
        }

        private static void Save(Camera cam, string name)
        {
            Assert.IsNotNull(cam, "カメラがない");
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

        /// <summary>上や横から見る、確かめ用のカメラ（ゲームのカメラは動かさない）</summary>
        private static Camera ViewCam(Vector3 pos, Vector3 look, Vector3 up, float fov)
        {
            GameObject go = new GameObject("PaintTestCam");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.black;
            c.fieldOfView = fov;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 200f;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(look - pos, up);
            return c;
        }

        private static GameRoot Root()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない（Bootstrap が動いていない）");
            return root;
        }

        private static IEnumerator WaitSteps(GameRoot root, long n)
        {
            long until = root.Match.StepCount + n;
            int guard = 0;
            while (root.Match.StepCount < until && guard++ < 1000000) yield return null;
        }

        [UnityTest]
        public IEnumerator PaintAndImpact()
        {
            ChalkDuel.Game.View.Skins.Current = ChalkDuel.Game.View.Skins.Chalk;
            yield return null;
            yield return null;
            GameRoot root = Root();
            root.SetTeamSize(1); // モードは PlayerPrefs に残るので、1対1 に戻す
            root.SetChara(CharaId.Ken);
            root.StartMatch(2);
            Assert.AreEqual(0, root.Paint.StampCount, "試合のはじめに床の塗料が消えていない");

            // 向きの確かめ：右上（x = +8, z = +6）に黄色を押す。上から見て右上に出れば正しい
            root.Paint.Burst(new Vector3(8f, 0f, 6f), new Color(1f, 0.89f, 0.42f), 1.6f, 8);
            yield return null;
            Camera orient = ViewCam(new Vector3(0f, 40f, 0f), Vector3.zero, Vector3.forward, 50f);
            Save(orient, "09-paint-orient");
            Object.Destroy(orient.gameObject);

            // 当たるまで待って、当たった直後を撮る（ゲームのカメラ）
            yield return WaitSteps(root, 90); // ラウンドのはじめ（無敵）が終わるまで
            int stamps0 = root.Paint.StampCount;
            float hp0 = root.Match.P1.Hp;
            // 上限は Core の回数で決める（バッチでは1コマがとても短いので、コマの数では足りない）
            long limit = root.Match.StepCount + 60 * 40;
            while (root.Match.P1.Hp >= hp0 && root.Match.StepCount < limit) yield return null;
            yield return WaitSteps(root, 5);
            Save(Camera.main, "10-paint-hit");
            Debug.Log("[ChalkDuel] paint test: stamps=" + root.Paint.StampCount + " fx=" + root.Impact.Count
                + " p1=" + root.Match.P1.Pos.x.ToString("0.0") + "," + root.Match.P1.Pos.y.ToString("0.0") + "," + root.Match.P1.Pos.z.ToString("0.0")
                + " p2=" + root.Match.P2.Pos.x.ToString("0.0") + "," + root.Match.P2.Pos.z.ToString("0.0") + " cam=" + Camera.main.transform.position);
            Assert.Greater(root.Paint.StampCount, stamps0, "当たったのに床に塗料が押されていない");

            // KO まで待つ（KO のゆっくり再生の中で2枚）
            limit = root.Match.StepCount + 60 * 90;
            while (!root.Match.RoundOver && root.Match.StepCount < limit) yield return null;
            Assert.IsTrue(root.Match.RoundOver, "90 秒たっても KO にならない");
            for (int i = 0; i < 4; i++) yield return null;
            Save(Camera.main, "11-paint-ko");
            yield return WaitSteps(root, 40);
            Save(Camera.main, "12-paint-ko-slowmo");

            // 次のラウンドからは自分も CPU にして（CPU どうし）、両方の色の塗料がたまるのを待つ
            root.Match.CpuP1 = true;
            yield return WaitSteps(root, 60 * 25);
            Camera top = ViewCam(new Vector3(0f, 40f, 0f), Vector3.zero, Vector3.forward, 50f);
            Save(top, "13-paint-top");
            // 床の塗料の近く（P1 の足元をななめ上から）
            Vector3 p = new Vector3(root.Match.P1.Pos.x, 0f, root.Match.P1.Pos.z);
            Camera near = ViewCam(p + new Vector3(3.5f, 3f, -3.5f), p, Vector3.up, 50f);
            Save(near, "14-paint-close");
            Object.Destroy(top.gameObject);
            Object.Destroy(near.gameObject);

            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
