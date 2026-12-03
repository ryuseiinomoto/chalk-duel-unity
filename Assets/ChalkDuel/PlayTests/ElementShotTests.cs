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
    /// 剣の属性（炎・氷・雷）のエフェクトの確かめ（PlayMode）。
    /// 属性ごとに試合を始め、相手の体に「しめの一撃」のはじけを決まった形で出して、粒が出たこと・体に残ることを確かめ、カメラの絵を保存する。
    /// そのあと自分を CPU にして、本当に斬って当てた瞬間も撮る（保存先は ShotTests と同じ）。
    /// </summary>
    public class ElementShotTests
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

        /// <summary>確かめ用のカメラ（ゲームのカメラは動かさない）</summary>
        private static Camera ViewCam(Vector3 pos, Vector3 look, float fov)
        {
            GameObject go = new GameObject("ElementTestCam");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.fieldOfView = fov;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 200f;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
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

        [Test]
        public void NamesRoundTrip()
        {
            for (int i = 0; i < Elements.All.Length; i++)
            {
                Element e = Elements.All[i];
                Assert.AreEqual(e, Elements.Parse(Elements.Id(e)), "名前から戻らない: " + e);
                Assert.IsFalse(string.IsNullOrEmpty(Elements.Label(e)));
            }
            Assert.AreEqual(Element.None, Elements.Parse("知らない名前"));
            Assert.AreEqual(Element.None, Elements.Parse(null));
            // なし → 炎 → 氷 → 雷 → なし
            Element c = Element.None;
            for (int i = 0; i < Elements.All.Length; i++) c = Elements.Next(c);
            Assert.AreEqual(Element.None, c);
        }

        [UnityTest]
        public IEnumerator ElementBursts()
        {
            Element saved = Elements.Current;
            Skins.Current = Skins.Chalk;
            yield return null;
            yield return null;
            GameRoot root = Root();
            root.SetChara(CharaId.Ken);
            Element[] els = { Element.Fire, Element.Ice, Element.Thunder };

            // 属性なし：はじけを呼んでも何も出ない
            Elements.Current = Element.None;
            root.StartMatch(2);
            yield return null;
            int none0 = root.Impact.Count;
            root.Elem.Burst(Element.None, Vector3.up, Vector3.forward, Vector3.zero, 1, true, 1f);
            Assert.AreEqual(none0, root.Impact.Count, "属性なしなのに粒が出た");
            Assert.AreEqual(0, root.Elem.LingerCount, "属性なしなのに体に残った");

            for (int k = 0; k < els.Length; k++)
            {
                Element el = els[k];
                Elements.Current = el;
                Assert.AreEqual(el, Elements.ForFighter(0), "自分の属性が選んだものになっていない");
                Assert.AreEqual(Element.None, Elements.ForFighter(1), "相手（CPU）に属性が付いている");
                root.StartMatch(2);
                yield return null;
                yield return null;

                // 決まった形：相手の体に、自分の方から「しめの一撃」が当たったことにする
                Vector3 p1 = new Vector3(root.Match.P1.Pos.x, 0f, root.Match.P1.Pos.z);
                Vector3 p2 = new Vector3(root.Match.P2.Pos.x, 0f, root.Match.P2.Pos.z);
                Vector3 dir = (p2 - p1).normalized;
                int before = root.Impact.Count;
                root.Elem.Burst(el, p2 + Vector3.up * 1.1f - dir * 0.35f, dir, p2, 1, true, 1f);
                int burst = root.Impact.Count - before;
                Assert.Greater(burst, 20, "はじけの粒が少なすぎる: " + el);
                Assert.Less(burst, 250, "はじけの粒が多すぎる（重くなる）: " + el);
                Assert.AreEqual(1, root.Elem.LingerCount, "体に残っていない: " + el);
                // 同じ相手にもう一度：体に残るものは増えない
                root.Elem.Burst(el, p2 + Vector3.up * 1.1f - dir * 0.35f, dir, p2, 1, false, 1f);
                Assert.AreEqual(1, root.Elem.LingerCount, "同じ相手に重ねたら体に残るものが増えた: " + el);
                yield return null;
                yield return null;
                Save(Camera.main, "2" + k + "-element-burst-" + Elements.Id(el));
                // 近くから（相手の横ななめ前。はじけの形と色を見る）
                Camera near = ViewCam(p2 + Vector3.up * 1.6f - dir * 4.5f + Vector3.Cross(Vector3.up, dir) * 2.2f, p2 + Vector3.up * 1.3f, 50f);
                Save(near, "2" + k + "-element-burst-near-" + Elements.Id(el));
                Object.Destroy(near.gameObject);
                // 自分の剣（持っているだけで属性が分かるか）。ラウンドのはじめの無敵（点滅で消える）が終わって、粒がたまるまで待つ
                long swordLimit = root.Match.StepCount + 60 * 5;
                while (root.Match.P1.Inv > 0f && root.Match.StepCount < swordLimit) yield return null;
                yield return WaitSteps(root, 30);
                p1 = new Vector3(root.Match.P1.Pos.x, root.Match.P1.Pos.y, root.Match.P1.Pos.z);
                float yaw = root.Match.P1.Yaw;
                Vector3 front = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                Camera sword = ViewCam(p1 + Vector3.up * 1.5f + front * 3.2f + Vector3.Cross(Vector3.up, front) * 1.6f, p1 + Vector3.up * 1.2f, 45f);
                Save(sword, "2" + k + "-element-sword-" + Elements.Id(el));
                Object.Destroy(sword.gameObject);
                Debug.Log("[ChalkDuel] element test: " + Elements.Id(el) + " burst=" + burst + " fx=" + root.Impact.Count);

                // 本当に斬って当てる：自分も CPU にして、相手の体力が減った直後を撮る（技で減ることもある）
                root.Match.CpuP1 = true;
                yield return WaitSteps(root, 90); // ラウンドのはじめ（無敵）が終わるまで
                float hp0 = root.Match.P2.Hp;
                long limit = root.Match.StepCount + 60 * 40;
                while (root.Match.P2.Hp >= hp0 && !root.Match.RoundOver && root.Match.StepCount < limit) yield return null;
                yield return WaitSteps(root, 4);
                Save(Camera.main, "2" + k + "-element-live-" + Elements.Id(el));
                Assert.Less(root.Impact.Count, 701, "粒が上限をこえた");
            }

            // ラウンドのはじめに、体に残っているものが消える
            root.StartMatch(2);
            yield return null;
            Assert.AreEqual(0, root.Elem.LingerCount, "試合のはじめに体に残るものが消えていない");

            Elements.Current = saved;
            root.BackToTitle();
            for (int i = 0; i < 5; i++) yield return null;
        }
    }
}
