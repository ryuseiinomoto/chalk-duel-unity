using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// Mac 用のアプリを作る（手元で遊んで確かめる用）。できたものは Builds/ChalkDuel.app（git には入らない）。
    /// バッチ: Unity -batchmode -projectPath . -executeMethod ChalkDuel.EditorTools.BuildApp.Mac -quit
    /// </summary>
    public static class BuildApp
    {
        public const string MacPath = "Builds/ChalkDuel.app";

        [MenuItem("ChalkDuel/開発/Mac 用のアプリを作る")]
        public static void Mac()
        {
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Main.unity" },
                locationPathName = MacPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            };
            BuildReport r = BuildPipeline.BuildPlayer(opt);
            Debug.Log("[ChalkDuel] Mac 用のアプリ: " + r.summary.result + " " + MacPath + "（" + (r.summary.totalSize / (1024 * 1024)) + " MB）");
            if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
