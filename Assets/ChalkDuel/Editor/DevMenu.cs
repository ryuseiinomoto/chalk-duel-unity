using System.IO;
using ChalkDuel.Game;
using UnityEditor;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// 開発用のメニュー（エディタだけ。ビルドには入らない）。
    /// エディタを前に出さなくても、メニューから試合を始めたり、Game の画面を保存したりできる。
    /// </summary>
    public static class DevMenu
    {
        /// <summary>画面を保存する場所（プロジェクトの Logs。git には入らない）</summary>
        public const string ShotDir = "Logs/ChalkDuelShots";

        [MenuItem("ChalkDuel/開発/試合を始める（ふつう）")]
        private static void StartNormal()
        {
            GameRoot root = FindRoot();
            if (root != null) root.StartMatch(1);
        }

        [MenuItem("ChalkDuel/開発/タイトルへ")]
        private static void ToTitle()
        {
            GameRoot root = FindRoot();
            if (root != null) root.BackToTitle();
        }

        [MenuItem("ChalkDuel/開発/Game の画面を保存")]
        private static void Capture()
        {
            Directory.CreateDirectory(ShotDir);
            string path = Path.Combine(ShotDir, System.DateTime.Now.ToString("HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[ChalkDuel] 画面を保存: " + Path.GetFullPath(path));
        }

        [MenuItem("ChalkDuel/開発/試合を始める（ふつう）", true)]
        [MenuItem("ChalkDuel/開発/タイトルへ", true)]
        [MenuItem("ChalkDuel/開発/Game の画面を保存", true)]
        private static bool InPlay()
        {
            return EditorApplication.isPlaying;
        }

        private static GameRoot FindRoot()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            if (root == null) Debug.LogWarning("[ChalkDuel] GameRoot が見つからない（Play 中か確かめる）");
            return root;
        }
    }
}
