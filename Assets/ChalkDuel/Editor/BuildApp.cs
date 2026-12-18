using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// Mac 用のアプリを作る（手元で遊んで確かめる用）。できたものは Builds/ChalkDuel.app（git には入らない）。
    /// バッチ: Unity -batchmode -projectPath . -executeMethod ChalkDuel.EditorTools.BuildApp.Mac -quit
    /// ブラウザ版（公開ページ用）は WebGL。できたものは Builds/WebGL（index.html と Build/ と TemplateData/）。
    /// バッチ: Unity -batchmode -projectPath . -buildTarget WebGL -executeMethod ChalkDuel.EditorTools.BuildApp.WebGL -quit
    /// </summary>
    public static class BuildApp
    {
        public const string MacPath = "Builds/ChalkDuel.app";
        public const string WebGLPath = "Builds/WebGL";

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

        [MenuItem("ChalkDuel/開発/ブラウザ用（WebGL）を作る")]
        public static void WebGL()
        {
            // GitHub Pages は .gz に Content-Encoding を付けないので、gzip で小さくしたうえで
            // 読みこみ側（JS）でほどく「Decompression Fallback」を入れる。設定は作ったあと元にもどす
            var oldComp = PlayerSettings.WebGL.compressionFormat;
            var oldFallback = PlayerSettings.WebGL.decompressionFallback;
            BuildReport r;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                var opt = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Main.unity" },
                    locationPathName = WebGLPath,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None,
                };
                r = BuildPipeline.BuildPlayer(opt);
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = oldComp;
                PlayerSettings.WebGL.decompressionFallback = oldFallback;
            }
            Debug.Log("[ChalkDuel] ブラウザ用: " + r.summary.result + " " + WebGLPath + "（" + (r.summary.totalSize / (1024 * 1024)) + " MB）");
            if (Application.isBatchMode && r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
