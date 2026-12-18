using System;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 行ごとに分けて作る処理の入口。ふつうは Parallel.For で手分けする。
    /// WebGL（ブラウザ版）にはスレッドが無いので、同じ中身を順番に回す（止まったり落ちたりしないように）。
    /// </summary>
    public static class Par
    {
        /// <summary>fromInclusive から toExclusive-1 まで body を呼ぶ（Parallel.For と同じ並び）</summary>
        public static void For(int fromInclusive, int toExclusive, Action<int> body)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            for (int i = fromInclusive; i < toExclusive; i++) body(i);
#else
            System.Threading.Tasks.Parallel.For(fromInclusive, toExclusive, body);
#endif
        }
    }
}
