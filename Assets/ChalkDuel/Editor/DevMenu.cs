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

        // ---- レア武器（ふだんは試合のあとに低い確率で落ちる。見た目を確かめるための近道）----

        [MenuItem("ChalkDuel/開発/レア武器：次の試合でかならず落とす")]
        private static void ForceDrop()
        {
            ChalkDuel.Game.View.RareWeapons.ForceNextDrop = true;
            Debug.Log("[ChalkDuel] 次に終わった試合で、まだ持っていないレア武器が 1 つ落ちる");
        }

        [MenuItem("ChalkDuel/開発/レア武器：全部もらう")]
        private static void GrantAllRare()
        {
            foreach (string id in ChalkDuel.Game.View.RareWeapons.Ids) ChalkDuel.Game.View.RareWeapons.Grant(id);
            Debug.Log("[ChalkDuel] レア武器を全部もらった（タイトルの「レア武器」の行で付けられる）");
        }

        [MenuItem("ChalkDuel/開発/レア武器：全部なくす")]
        private static void RevokeAllRare()
        {
            ChalkDuel.Game.View.RareWeapons.RevokeAll();
            Debug.Log("[ChalkDuel] レア武器を全部なくした");
        }

        [MenuItem("ChalkDuel/開発/レア武器：次の試合でかならず落とす", true)]
        [MenuItem("ChalkDuel/開発/レア武器：全部もらう", true)]
        [MenuItem("ChalkDuel/開発/レア武器：全部なくす", true)]
        private static bool InPlayForRare()
        {
            return EditorApplication.isPlaying;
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
