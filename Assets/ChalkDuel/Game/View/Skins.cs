using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>レアスキンの色（もとのスキンの形に、色・光・粒を足す）</summary>
    public struct SkinLook
    {
        /// <summary>体の色にかける色（白ならもとのまま）</summary>
        public Color Tint;
        /// <summary>金属らしさ（0 ならもとのまま）</summary>
        public float Metal;
        /// <summary>いつも足す光</summary>
        public Color Emission;
        /// <summary>体のまわりに出る粒の色（0 なら出さない）と、1 コマに出る確率</summary>
        public uint Aura;
        public float AuraChance;
        /// <summary>時間で色が変わる（毎コマ塗り直す）</summary>
        public bool Animated;

        /// <summary>ふつうのスキン（何も足さない）</summary>
        public static readonly SkinLook Plain = new SkinLook { Tint = Color.white, Emission = Color.black };
    }

    /// <summary>
    /// 自分のキャラのスキン（見た目だけ。動き・当たり・技は同じ）。JS: mySkin と localStorage 'chalkduel-skin'。
    /// チョーク・ねこ耳パーカー（VRM のモデル。Web 版と同じ id の neko）・墨。相手（CPU）はいつもチョーク。
    /// タイトルの画面（GameGui）が変え、キャラの見た目（FighterView）が読む。
    ///
    /// レアスキン（Unity 版だけ）：試合が終わったときに低い確率で手に入る（確率と選び方は Core の SkinDrop）。
    /// 手に入れたものだけタイトルで選べる。形はもとのスキン（BaseOf）と同じで、色・光・粒がちがう（Look）。
    /// 持っているものは PlayerPrefs の 'chalkduel-rare-skins' に、id をカンマでつないで覚える。
    /// </summary>
    public static class Skins
    {
        public const string PrefKey = "chalkduel-skin";
        public const string OwnedPrefKey = "chalkduel-rare-skins";
        public const string Chalk = "chalk";
        public const string Neko = "neko";
        public const string Sumi = "sumi";
        /// <summary>レア：金のチョーク（チョーク人形の金色）</summary>
        public const string Kin = "kin";
        /// <summary>レア：鬼火の浪人（墨の青い火）</summary>
        public const string Onibi = "onibi";
        /// <summary>レア：虹のチョーク（チョーク人形。色が流れる。いちばん珍しい）</summary>
        public const string Niji = "niji";

        /// <summary>はじめから選べるスキン（タイトルに並べる順。Web 版の SKINS と同じ）</summary>
        public static readonly string[] All = { Chalk, Neko, Sumi };

        /// <summary>レアスキン（SkinDrop.IDS と同じ並び）</summary>
        public static string[] Rare { get { return SkinDrop.IDS; } }

        /// <summary>開発用：次に終わった試合で、かならずレアスキンを落とす</summary>
        public static bool ForceNextDrop;

        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに、キャラの見た目もときどき読むので）
        private static string cached;
        private static HashSet<string> owned;
        private static string[] ownedList;
        private static readonly string[] NoSkins = new string[0];

        /// <summary>虹のチョークの粒の色（材質を使い回せるよう、決まった 6 色だけ）</summary>
        private static readonly uint[] RainbowAura = { 0xff6b6b, 0xffb86b, 0xffe36b, 0x7be08a, 0x6fc8ff, 0xc79bff };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cached = null;
            owned = null;
            ownedList = null;
            ForceNextDrop = false;
        }

        public static bool IsRare(string id)
        {
            return System.Array.IndexOf(SkinDrop.IDS, id) >= 0;
        }

        /// <summary>形のもとになるスキン（レアスキンは色ちがい。ふつうのスキンはそのまま）</summary>
        public static string BaseOf(string id)
        {
            if (id == Onibi) return Sumi;
            if (id == Kin || id == Niji) return Chalk;
            return id;
        }

        private static string Valid(string s)
        {
            if (IsRare(s)) return Owned(s) ? s : Chalk; // 持っていないレアスキンは選べない
            return s == Sumi ? Sumi : s == Neko ? Neko : Chalk;
        }

        /// <summary>いまのスキン（知らない値・持っていないレアスキンならチョーク）</summary>
        public static string Current
        {
            get
            {
                if (cached == null) cached = Valid(PlayerPrefs.GetString(PrefKey, Chalk));
                return cached;
            }
            set
            {
                cached = Valid(value);
                PlayerPrefs.SetString(PrefKey, cached);
                PlayerPrefs.Save();
            }
        }

        /// <summary>PlayerPrefs を外から変えたとき（テストなど）に読み直させる</summary>
        public static void Reload()
        {
            cached = null;
            owned = null;
            ownedList = null;
        }

        /// <summary>ボタンに出す名前（JS: スキンのボタン）</summary>
        public static string Label(string id)
        {
            if (id == Kin) return "★金のチョーク";
            if (id == Onibi) return "★鬼火の浪人";
            if (id == Niji) return "★虹のチョーク";
            return id == Sumi ? "墨（笠の浪人）" : id == Neko ? "ねこ耳パーカー" : "チョーク";
        }

        // ================= レアスキン：持っているもの =================

        private static HashSet<string> OwnedSet()
        {
            if (owned != null) return owned;
            owned = new HashSet<string>();
            string[] parts = PlayerPrefs.GetString(OwnedPrefKey, "").Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                if (IsRare(parts[i])) owned.Add(parts[i]);
            }
            return owned;
        }

        /// <summary>そのレアスキンを持っているか</summary>
        public static bool Owned(string id)
        {
            return OwnedSet().Contains(id);
        }

        /// <summary>持っているレアスキン（Rare の順）。タイトルの画面が毎コマ読むので、変わるまで同じ配列を返す</summary>
        public static string[] OwnedRare
        {
            get
            {
                if (ownedList != null) return ownedList;
                HashSet<string> set = OwnedSet();
                if (set.Count == 0)
                {
                    ownedList = NoSkins;
                    return ownedList;
                }
                var list = new List<string>();
                string[] ids = SkinDrop.IDS;
                for (int i = 0; i < ids.Length; i++)
                {
                    if (set.Contains(ids[i])) list.Add(ids[i]);
                }
                ownedList = list.ToArray();
                return ownedList;
            }
        }

        private static void SaveOwned()
        {
            ownedList = null;
            PlayerPrefs.SetString(OwnedPrefKey, string.Join(",", OwnedRare));
            PlayerPrefs.Save();
        }

        /// <summary>レアスキンを手に入れる。新しく手に入ったら true（もう持っていた・レアスキンでないなら false）</summary>
        public static bool Grant(string id)
        {
            if (!IsRare(id) || !OwnedSet().Add(id)) return false;
            SaveOwned();
            return true;
        }

        /// <summary>開発用：レアスキンを全部なくす（選んでいたらチョークにもどす）</summary>
        public static void RevokeAll()
        {
            OwnedSet().Clear();
            SaveOwned();
            if (IsRare(Current)) Current = Chalk;
        }

        /// <summary>
        /// 試合が終わったときに呼ぶ。低い確率（SkinDrop）で、まだ持っていないレアスキンを 1 つ手に入れる。
        /// 手に入れたスキンの id を返す（何も落ちなければ null）。
        /// </summary>
        public static string RollAfterMatch(bool win, System.Random rnd)
        {
            string[] ids = SkinDrop.IDS;
            bool[] has = new bool[ids.Length];
            for (int i = 0; i < ids.Length; i++) has[i] = Owned(ids[i]);
            float pick = (float)rnd.NextDouble();
            int got;
            if (ForceNextDrop)
            {
                ForceNextDrop = false;
                got = SkinDrop.Pick(has, pick);
            }
            else
            {
                got = SkinDrop.Roll(win, has, (float)rnd.NextDouble(), pick);
            }
            if (got < 0) return null;
            Grant(ids[got]);
            return ids[got];
        }

        // ================= レアスキン：見た目 =================

        /// <summary>レアスキンの色・光・粒（time は秒。虹は時間で色が流れる）。レアスキンでなければ false</summary>
        public static bool Look(string id, float time, out SkinLook look)
        {
            look = SkinLook.Plain;
            if (id == Kin)
            {
                look.Tint = new Color(1f, 0.8f, 0.28f);
                look.Metal = 0.35f;
                look.Emission = new Color(0.2f, 0.13f, 0.02f);
                look.Aura = 0xffe9a0;
                look.AuraChance = 0.3f;
                return true;
            }
            if (id == Onibi)
            {
                look.Tint = new Color(0.8f, 0.9f, 1f);
                look.Emission = new Color(0.02f, 0.07f, 0.16f);
                look.Aura = 0x6fd0ff;
                look.AuraChance = 0.35f;
                return true;
            }
            if (id == Niji)
            {
                float h = Mathf.Repeat(time * 0.25f, 1f);
                Color c = Color.HSVToRGB(h, 0.5f, 1f);
                look.Tint = c;
                look.Emission = new Color(c.r * 0.07f, c.g * 0.07f, c.b * 0.07f);
                look.Aura = RainbowAura[Mathf.Clamp((int)(h * RainbowAura.Length), 0, RainbowAura.Length - 1)];
                look.AuraChance = 0.4f;
                look.Animated = true;
                return true;
            }
            return false;
        }
    }
}
