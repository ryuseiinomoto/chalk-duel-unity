using System;
using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>線の見分け（JS: recognize）のテスト。点は画面の座標（左上が原点）</summary>
    public class GestureTests
    {
        private const float W = 1600f;
        private const float H = 900f;

        /// <summary>a から b まで、step ピクセルおきに点を足す（はじめの点は足さない）</summary>
        private static void AddSegment(List<Vec2> pts, float ax, float ay, float bx, float by, float step)
        {
            float len = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int n = Math.Max(1, (int)Math.Round(len / step));
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n;
                pts.Add(new Vec2(ax + (bx - ax) * t, ay + (by - ay) * t));
            }
        }

        private static List<Vec2> Polyline(float step, params float[] xy)
        {
            List<Vec2> pts = new List<Vec2>();
            pts.Add(new Vec2(xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) AddSegment(pts, xy[i - 2], xy[i - 1], xy[i], xy[i + 1], step);
            return pts;
        }

        private static List<Vec2> Circle(float cx, float cy, float r, int n)
        {
            List<Vec2> pts = new List<Vec2>();
            for (int i = 0; i <= n; i++)
            {
                double a = Math.PI * 2 * i / n;
                pts.Add(new Vec2(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r)));
            }
            return pts;
        }

        private static List<Vec2> Zigzag()
        {
            // 4本の線でできたジグザグ（角が3つ）
            return Polyline(5f, 100, 300, 250, 100, 400, 300, 550, 100, 700, 300);
        }

        private static List<Vec2> Transform(List<Vec2> src, Func<Vec2, Vec2> f)
        {
            List<Vec2> r = new List<Vec2>();
            foreach (Vec2 p in src) r.Add(f(p));
            return r;
        }

        [Test]
        public void StraightLine_IsLine()
        {
            List<Vec2> pts = Polyline(5f, 100, 100, 600, 100);
            Assert.AreEqual(GestureType.Line, Gesture.Recognize(pts, W, H).Type);
        }

        [Test]
        public void ClosedLoop_IsCircle()
        {
            Assert.AreEqual(GestureType.Circle, Gesture.Recognize(Circle(800, 450, 150, 48), W, H).Type);
        }

        [Test]
        public void Zigzag_IsZigzag()
        {
            Assert.AreEqual(GestureType.Zigzag, Gesture.Recognize(Zigzag(), W, H).Type);
        }

        [Test]
        public void Tiny_IsTap()
        {
            List<Vec2> pts = Polyline(4f, 500, 500, 520, 510, 530, 500);
            Assert.AreEqual(GestureType.Tap, Gesture.Recognize(pts, W, H).Type);
            Assert.AreEqual(GestureType.Tap, Gesture.Recognize(new List<Vec2>(), W, H).Type);
            Assert.AreEqual(GestureType.Tap, Gesture.Recognize(new List<Vec2> { new Vec2(10, 10) }, W, H).Type);
        }

        [Test]
        public void RotatedAndFlippedLine_IsLine_OnPortraitScreen()
        {
            // ななめで、下から上へ描いた線。縦長の画面（スマホを立てた大きさ）でも見分けられる
            List<Vec2> pts = Polyline(4f, 50, 800, 300, 300);
            Assert.AreEqual(GestureType.Line, Gesture.Recognize(pts, 390, 844).Type);
            // 左右を反転
            List<Vec2> flipped = Transform(pts, p => new Vec2(390 - p.x, p.y));
            Assert.AreEqual(GestureType.Line, Gesture.Recognize(flipped, 390, 844).Type);
        }

        [Test]
        public void MirroredShapes_KeepTheirType()
        {
            // 上下・左右を反転しても答えは変わらない（Unity の画面は下が原点なので大事）
            List<List<Vec2>> shapes = new List<List<Vec2>> { Circle(800, 450, 150, 48), Zigzag(), Polyline(5f, 100, 100, 600, 400) };
            foreach (List<Vec2> s in shapes)
            {
                GestureType t = Gesture.Recognize(s, W, H).Type;
                Assert.AreEqual(t, Gesture.Recognize(Transform(s, p => new Vec2(p.x, H - p.y)), W, H).Type);
                Assert.AreEqual(t, Gesture.Recognize(Transform(s, p => new Vec2(W - p.x, p.y)), W, H).Type);
            }
        }

        [Test]
        public void Scribble_IsNone()
        {
            // U の字（半円。角はなめらか、閉じていない、まっすぐでもない）は見分けられない
            // JS の recognize でも 'none'（len 628, straight 0.64, corners 0）になるのを確かめた
            List<Vec2> pts = new List<Vec2>();
            for (int i = 0; i <= 40; i++)
            {
                double a = Math.PI * i / 40;
                pts.Add(new Vec2(400 + (float)(Math.Cos(a) * 200), 300 + (float)(Math.Sin(a) * 200)));
            }
            GestureResult r = Gesture.Recognize(pts, W, H);
            Assert.AreEqual(GestureType.None, r.Type);
        }

        /// <summary>ジグザグは角の数も返す（技パッドで長押しせずに描いた線の見分けに使う）。行って戻っただけは角1つ</summary>
        [Test]
        public void Zigzag_ReturnsCorners()
        {
            GestureResult z = Gesture.Recognize(Zigzag(), W, H);
            Assert.AreEqual(GestureType.Zigzag, z.Type);
            Assert.GreaterOrEqual(z.Corners, 2);
            GestureResult back = Gesture.Recognize(Polyline(4f, 300, 400, 700, 400, 320, 400), W, H);
            if (back.Type == GestureType.Zigzag) Assert.Less(back.Corners, 2, "行って戻っただけは角1つ");
        }
    }
}
