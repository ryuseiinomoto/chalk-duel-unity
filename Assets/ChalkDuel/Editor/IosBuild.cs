using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// iPhone 向けの Xcode プロジェクトを書き出す（tools/ios-build.sh から呼ぶ。そのあと xcodebuild でビルドする）。
    /// バッチ: Unity -batchmode -projectPath . -executeMethod ChalkDuel.EditorTools.IosBuild.Export -quit
    /// 環境変数:
    ///   CHALKDUEL_IOS_OUT     書き出し先（なければ Builds/ios-xcode。Builds/ は git に入らない）
    ///   CHALKDUEL_IOS_SDK     device（実機用。はじめの値）／ simulator（シミュレータ用）
    ///   CHALKDUEL_IOS_BUNDLE  bundle identifier を変えたいとき（なければ ProjectSettings の値。それも無ければ DefaultBundle）。
    ///                         この値は書き出しの間だけ使い、終わったら ProjectSettings を元に戻す（人ごとの値をリポジトリに入れないため）
    /// 署名のチームはここでは入れない（ProjectSettings に残るとリポジトリに入ってしまうので、xcodebuild に DEVELOPMENT_TEAM でわたす）。
    /// 横持ち固定（左右どちらの横向きにも回る。縦にはならない）。
    /// </summary>
    public static class IosBuild
    {
        /// <summary>ProjectSettings に bundle identifier が無いときの仮の名前</summary>
        public const string DefaultBundle = "jp.chalkduel.game";
        public const string DefaultOut = "Builds/ios-xcode";

        [MenuItem("ChalkDuel/開発/iPhone 向けの Xcode プロジェクトを書き出す")]
        public static void Export()
        {
            string outDir = Env("CHALKDUEL_IOS_OUT", DefaultOut);
            bool sim = Env("CHALKDUEL_IOS_SDK", "device") == "simulator";
            NamedBuildTarget nt = NamedBuildTarget.iOS;

            // bundle identifier（Unity のはじめの値「com.DefaultCompany.…」は、ほかの人とかぶりやすいので使わない）
            string bundle = Env("CHALKDUEL_IOS_BUNDLE", "");
            string cur = PlayerSettings.GetApplicationIdentifier(nt);
            bool fromEnv = bundle.Length > 0;
            if (!fromEnv) bundle = string.IsNullOrEmpty(cur) || cur.StartsWith("com.DefaultCompany", StringComparison.Ordinal) || cur.StartsWith("com.Company", StringComparison.Ordinal) ? DefaultBundle : cur;
            if (bundle != cur) PlayerSettings.SetApplicationIdentifier(nt, bundle);

            // 横持ち固定
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // 自動署名（チームは xcodebuild に DEVELOPMENT_TEAM でわたす）
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;

            // 実機用かシミュレータ用か（終わったら元に戻す。ProjectSettings が毎回変わらないように）
            iOSSdkVersion sdk0 = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = sim ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;

            BuildReport r;
            try
            {
                var opt = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Main.unity" },
                    locationPathName = outDir,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None,
                };
                r = BuildPipeline.BuildPlayer(opt);
            }
            finally
            {
                PlayerSettings.iOS.sdkVersion = sdk0;
                // CHALKDUEL_IOS_BUNDLE でわたした名前は人ごとの値なので、ProjectSettings には残さない（元に戻す）
                if (fromEnv && bundle != cur) PlayerSettings.SetApplicationIdentifier(nt, cur);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("[ChalkDuel] iPhone 向けの Xcode プロジェクト: " + r.summary.result + " " + outDir
                      + "（" + (sim ? "シミュレータ用" : "実機用") + "、bundle " + bundle + "、警告 " + r.summary.totalWarnings + "、エラー " + r.summary.totalErrors + "）");
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static string Env(string key, string def)
        {
            string v = Environment.GetEnvironmentVariable(key);
            return string.IsNullOrEmpty(v) ? def : v;
        }
    }
}
