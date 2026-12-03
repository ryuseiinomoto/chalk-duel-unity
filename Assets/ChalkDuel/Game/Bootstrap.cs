using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// どのシーンで Play を押しても（空のシーンでも）ゲームを始める。
    /// シーンを読んだあとに1回だけ動き、ChalkDuelRoot がまだなければ作る。
    /// </summary>
    public static class Bootstrap
    {
        public const string RootName = "ChalkDuelRoot";
        private static bool started;

        // ドメインの読み直しを切っていても、Play のたびに最初からやり直す
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            started = false;
        }

        // 画面なし（-batchmode。tools/unity-check.sh の自動テストや自動撮影）で動くときは音を出さない。
        // 裏で確かめているあいだに Mac から効果音だけが鳴るのを止める（利用者の指示 2026-12-03）。ふつうに遊ぶときは変わらない
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MuteWhenBatchMode()
        {
            if (!Application.isBatchMode) return;
            AudioListener.volume = 0f;
            Debug.Log("[ChalkDuel] 画面なしで動いているので、音を消した");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (started) return;
            started = true;
            if (GameObject.Find(RootName) != null) return;
            GameObject root = new GameObject(RootName);
            Object.DontDestroyOnLoad(root);
            root.AddComponent<GameRoot>();
            root.AddComponent<Inputs.TouchOverlay>(); // タッチの操作の絵と指の読み取り（GameRoot のあと＝Reader ができてから）
            if (AutoShot.DirFromArgs() != null) root.AddComponent<AutoShot>(); // 確かめ用の自動撮影（起動の引数があるときだけ）
        }
    }
}
