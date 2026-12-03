using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>剣の属性（見た目だけ。ダメージ・当たり・技は変えない）</summary>
    public enum Element
    {
        None,
        Fire,
        Ice,
        Thunder,
    }

    /// <summary>
    /// 剣の属性の選び方と色。Unity 版の決まり（Web 版にない）。
    /// いまは仮の選び方：タイトルの「剣の属性」の行か、試合中の T キーで自分の属性を変える（PlayerPrefs の chalkduel-element）。相手（CPU）は属性なし。
    /// NOTE: 将来は武器のレベルから決める。そのときは <see cref="ForFighter"/> と <see cref="PowerOf"/> の中だけを変えればよい
    /// （見た目の側は、キャラごとの属性と強さをここから読むだけ）。
    /// </summary>
    public static class Elements
    {
        public const string PrefKey = "chalkduel-element";

        /// <summary>選べる属性（タイトルに並べる順）</summary>
        public static readonly Element[] All = { Element.None, Element.Fire, Element.Ice, Element.Thunder };

        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに読むので）
        private static bool loaded;
        private static Element cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = false;
        }

        /// <summary>PlayerPrefs や起動の引数に書く名前</summary>
        public static string Id(Element e)
        {
            switch (e)
            {
                case Element.Fire: return "fire";
                case Element.Ice: return "ice";
                case Element.Thunder: return "thunder";
                default: return "none";
            }
        }

        /// <summary>名前から属性（知らない名前は「なし」）</summary>
        public static Element Parse(string s)
        {
            switch (s)
            {
                case "fire": return Element.Fire;
                case "ice": return Element.Ice;
                case "thunder": return Element.Thunder;
                default: return Element.None;
            }
        }

        /// <summary>ボタンに出す名前</summary>
        public static string Label(Element e)
        {
            switch (e)
            {
                case Element.Fire: return "炎";
                case Element.Ice: return "氷";
                case Element.Thunder: return "雷";
                default: return "なし";
            }
        }

        /// <summary>自分が選んでいる属性</summary>
        public static Element Current
        {
            get
            {
                if (!loaded)
                {
                    cached = Parse(PlayerPrefs.GetString(PrefKey, "none"));
                    loaded = true;
                }
                return cached;
            }
            set
            {
                cached = value;
                loaded = true;
                PlayerPrefs.SetString(PrefKey, Id(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>次の属性（なし → 炎 → 氷 → 雷 → なし）</summary>
        public static Element Next(Element e)
        {
            int i = System.Array.IndexOf(All, e);
            return All[(i + 1) % All.Length];
        }

        /// <summary>キャラ（0 = 自分、1 = 相手）の剣の属性。いまは自分だけが選んだ属性を持つ</summary>
        public static Element ForFighter(int id)
        {
            return id == 0 ? Current : Element.None;
        }

        /// <summary>キャラの属性の強さ（0〜1。粒の数と大きさにかける）。いまはいつも 1。将来は武器のレベルで変える</summary>
        public static float PowerOf(int id)
        {
            return 1f;
        }

        // ---- 色（ふつうの色。粒にするときに ImpactFx が描く空間に直す）----

        /// <summary>属性の中心の色</summary>
        public static Color Core(Element e)
        {
            switch (e)
            {
                case Element.Fire: return new Color(1f, 0.42f, 0.08f);
                case Element.Ice: return new Color(0.3f, 0.72f, 1f);
                case Element.Thunder: return new Color(1f, 0.8f, 0.12f);
                default: return Color.white;
            }
        }

        /// <summary>明るいところの色（芯）</summary>
        public static Color Hot(Element e)
        {
            switch (e)
            {
                case Element.Fire: return new Color(1f, 0.85f, 0.4f);
                case Element.Ice: return new Color(0.88f, 0.98f, 1f);
                case Element.Thunder: return new Color(1f, 0.95f, 0.6f);
                default: return Color.white;
            }
        }

        /// <summary>うすい煙・きりの色</summary>
        public static Color Haze(Element e)
        {
            switch (e)
            {
                case Element.Fire: return new Color(0.16f, 0.12f, 0.1f);
                case Element.Ice: return new Color(0.55f, 0.82f, 1f);
                case Element.Thunder: return new Color(0.75f, 0.7f, 1f);
                default: return Color.white;
            }
        }
    }
}
