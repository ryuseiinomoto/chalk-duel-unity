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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (started) return;
            started = true;
            if (GameObject.Find(RootName) != null) return;
            GameObject root = new GameObject(RootName);
            Object.DontDestroyOnLoad(root);
            root.AddComponent<GameRoot>();
        }
    }
}
