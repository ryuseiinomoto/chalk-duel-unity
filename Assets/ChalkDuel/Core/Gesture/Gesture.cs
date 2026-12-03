using System;
using System.Collections.Generic;

namespace ChalkDuel.Core
{
    /// <summary>見分けた答えと、しっぱいしたときの測った値（JS: recognize の { type, m }）</summary>
    public struct GestureResult
    {
        public GestureType Type;
        /// <summary>正規化したあとの長さ（JS: m.len）</summary>
        public double Len;
        /// <summary>はじめと終わりの距離 ÷ 長さ（JS: m.straight）</summary>
        public double Straight;
        /// <summary>はじめと終わりの距離 ÷ 大きさ（JS: m.closeRatio）</summary>
        public double CloseRatio;
        /// <summary>角の数（JS: m.corners）</summary>
        public int Corners;
        /// <summary>曲がった角度の合計（度）（JS: m.turnDeg）</summary>
        public double TurnDeg;

        public static GestureResult Of(GestureType type)
        {
            GestureResult r = new GestureResult();
            r.Type = type;
            return r;
        }
    }

    /// <summary>
    /// 描いた線の形を見分ける（JS: gesture.js の recognize をそのまま写したもの）。
    /// 点は画面の座標（ピクセル）。画面の大きさで正規化するので、画面の大きさも引数でわたす。
    /// 左右・上下を反転しても答えは変わらない（長さと角度の大きさだけを見る）。
    /// 計算は JS と同じく double で行う。
    /// </summary>
    public static class Gesture
    {
        public static GestureResult Recognize(IReadOnlyList<Vec2> raw, float screenW, float screenH)
        {
            int n = raw == null ? 0 : raw.Count;
            if (n == 0) return GestureResult.Of(GestureType.Tap);

            double k = GestureConfig.NORM_WIDTH / Math.Max(Math.Max((double)screenW, screenH * GestureConfig.NORM_ASPECT), 1.0);
            double[] xs = new double[n];
            double[] ys = new double[n];
            for (int i = 0; i < n; i++)
            {
                xs[i] = raw[i].x * k;
                ys[i] = raw[i].y * k;
            }

            double len = 0;
            for (int i = 1; i < n; i++) len += Dist(xs, ys, i, i - 1);
            if (len < GestureConfig.TAP_LEN) return GestureResult.Of(GestureType.Tap);

            double d = Dist(xs, ys, 0, n - 1);
            double minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
            for (int i = 0; i < n; i++)
            {
                minX = Math.Min(minX, xs[i]);
                maxX = Math.Max(maxX, xs[i]);
                minY = Math.Min(minY, ys[i]);
                maxY = Math.Max(maxY, ys[i]);
            }
            double size = Math.Max(maxX - minX, maxY - minY);
            if (d / len > GestureConfig.LINE_STRAIGHT) return GestureResult.Of(GestureType.Line);

            // 曲がった角度の合計（左回りと右回りで打ち消し合う）
            double turn = 0;
            for (int i = 2; i < n; i++)
            {
                double a1 = Math.Atan2(ys[i - 1] - ys[i - 2], xs[i - 1] - xs[i - 2]);
                double a2 = Math.Atan2(ys[i] - ys[i - 1], xs[i] - xs[i - 1]);
                double da = a2 - a1;
                while (da > Math.PI) da -= Math.PI * 2;
                while (da < -Math.PI) da += Math.PI * 2;
                turn += da;
            }
            bool roundish = Math.Min(maxX - minX, maxY - minY) > size * GestureConfig.ROUND_MIN_RATIO && len > GestureConfig.ROUND_MIN_LEN;
            if (roundish && (d < size * GestureConfig.CIRCLE_CLOSE || Math.Abs(turn) > Math.PI * GestureConfig.CIRCLE_TURN))
                return GestureResult.Of(GestureType.Circle);

            // 22 ずつに点を取り直して、角を数える
            List<int> rs = new List<int>();
            rs.Add(0);
            double acc = 0;
            for (int i = 1; i < n; i++)
            {
                acc += Dist(xs, ys, i, i - 1);
                if (acc >= GestureConfig.RESAMPLE)
                {
                    rs.Add(i);
                    acc = 0;
                }
            }
            int corners = 0, lastC = -9;
            for (int i = 2; i < rs.Count - 2; i++)
            {
                int p0 = rs[i - 2], p1 = rs[i], p2 = rs[i + 2];
                double a1 = Math.Atan2(ys[p1] - ys[p0], xs[p1] - xs[p0]);
                double a2 = Math.Atan2(ys[p2] - ys[p1], xs[p2] - xs[p1]);
                double da = Math.Abs(a2 - a1);
                if (da > Math.PI) da = Math.PI * 2 - da;
                if (da > GestureConfig.CORNER_ANGLE && i - lastC > GestureConfig.CORNER_GAP)
                {
                    corners++;
                    lastC = i;
                }
            }
            if (corners >= GestureConfig.ZIG_MIN_CORNERS || (corners >= 1 && d / len < GestureConfig.ZIG_STRAIGHT && len > GestureConfig.ZIG_LEN))
            {
                // 角の数も返す（JS にない。技パッドで長押しせずに描いた線を、行って戻っただけの指と分けるのに使う）
                GestureResult zig = GestureResult.Of(GestureType.Zigzag);
                zig.Corners = corners;
                return zig;
            }

            GestureResult none = GestureResult.Of(GestureType.None);
            none.Len = Math.Round(len);
            none.Straight = Math.Round(d / len, 2);
            none.CloseRatio = size > 0 ? Math.Round(d / size, 2) : 0;
            none.Corners = corners;
            none.TurnDeg = Math.Round(turn * 180 / Math.PI);
            return none;
        }

        private static double Dist(double[] xs, double[] ys, int a, int b)
        {
            double dx = xs[a] - xs[b], dy = ys[a] - ys[b];
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
