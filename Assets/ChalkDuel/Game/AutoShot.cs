using System.Collections;
using System.IO;
using ChalkDuel.Core;
using ChalkDuel.Game.View;
using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 確かめ用の自動撮影（開発用）。アプリを `-chalkduel-autoshot 保存先` を付けて起動したときだけ動く。
    /// 文字やボタン（IMGUI）もふくめた画面を、タイトル → 試合（CPU どうし）→ メニュー → 結果 の順に PNG で保存して、アプリを閉じる。
    /// `-chalkduel-skin chalk|sumi|neko` でスキンを、`-chalkduel-chara ken|yumi` でキャラを、`-chalkduel-element none|fire|ice|thunder` で剣の属性を決められる。
    /// </summary>
    public sealed class AutoShot : MonoBehaviour
    {
        public const string Flag = "-chalkduel-autoshot";
        private string dir;

        /// <summary>起動の引数に Flag があれば保存先を返す（なければ null）</summary>
        public static string DirFromArgs()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == Flag) return i + 1 < a.Length ? a[i + 1] : "autoshot";
            }
            return null;
        }

        private static string Arg(string name)
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++)
            {
                if (a[i] == name) return a[i + 1];
            }
            return null;
        }

        private IEnumerator Start()
        {
            // 自動撮影は裏で動かすので、音は出さない
            AudioListener.volume = 0f;
            // 窓が前に出ていなくても止まらないようにする（裏で動かすと、はじめの絵も出ないまま止まっていた）
            Application.runInBackground = true;
            dir = DirFromArgs();
            Directory.CreateDirectory(dir);
            GameRoot root = GetComponent<GameRoot>();
            string skin = Arg("-chalkduel-skin");
            if (skin != null) Skins.Current = skin;
            string element = Arg("-chalkduel-element");
            if (element != null) Elements.Current = Elements.Parse(element);
            string chara = Arg("-chalkduel-chara");
            if (chara != null) root.SetChara(chara == "yumi" ? CharaId.Yumi : CharaId.Ken);
            string mode = Arg("-chalkduel-mode"); // 1v1 か 2v2（付けなければ、アプリが覚えているモード）
            if (mode != null) root.SetTeamSize(mode == "2v2" ? 2 : 1);

            yield return Wait(2f);
            yield return Shot("a1-title");

            root.StartMatch(1);
            root.Match.CpuP1 = true; // 自分も CPU にして、当たりを出す
            yield return Wait(1.0f);
            yield return Shot("a2-round-intro");
            yield return Wait(4f);
            yield return Shot("a3-fight");
            // 当たったすぐあと（HIT の文字・体力の減り）をねらう
            int hp = Hp(root);
            float t = 0f;
            while (Hp(root) == hp && t < 20f && root.State == AppState.Play)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Wait(0.15f);
            yield return Shot("a4-hit");

            root.OpenMenu();
            yield return Wait(0.5f);
            yield return Shot("a5-menu");
            root.CloseMenu();
            root.Match.CpuP1 = true;

            // 試合が終わるまで待つ（長くても 240 秒）
            t = 0f;
            while (root.State == AppState.Play && t < 240f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Wait(1.5f);
            yield return Shot("a6-result");
            Debug.Log("[ChalkDuel] autoshot done: " + dir);
            Application.Quit();
        }

        private static int Hp(GameRoot root)
        {
            Fighter a = root.Match.Fighters[0], b = root.Match.Fighters[1];
            return Mathf.RoundToInt(a.Hp * 1000f + b.Hp);
        }

        private static IEnumerator Wait(float sec)
        {
            float t = 0f;
            while (t < sec)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(dir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            Debug.Log("[ChalkDuel] autoshot: " + path);
        }
    }
}
