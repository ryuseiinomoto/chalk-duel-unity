using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>レア武器の見た目（いま持っている武器の材質にかける色・光と、振りの残りの色）</summary>
    public struct RareWeaponLook
    {
        /// <summary>武器の色（材質の色をこれに置きかえる）</summary>
        public Color Tint;
        /// <summary>金属らしさ（もとより低くはしない）</summary>
        public float Metal;
        /// <summary>武器が自分で光る色（1 より大きい値で、まわりににじむ）</summary>
        public Color Emission;
        /// <summary>武器のまわりの光の色（a は濃さ）</summary>
        public Color Halo;
        /// <summary>振りの残りの色</summary>
        public Color Trail;
    }

    /// <summary>
    /// レア武器（Unity 版だけ。Web 版にない）：試合が終わったときに低い確率で手に入る、武器の見た目。
    /// 剣（大きなチョーク・墨の刀）にも弓にも、いま持っている武器にそのままかかる。強さ・当たり・技は変わらない。
    /// キャラ（スキン）の見た目は変えない。相手（CPU）には付かない。
    /// 確率と選び方は Core の RareDrop。持っているものは PlayerPrefs の 'chalkduel-rare-weapons'（id をカンマでつなぐ）、
    /// いま付けているものは 'chalkduel-rare-weapon'（空ならふつうの武器）。
    /// タイトルの画面（GameGui）が変え、キャラの見た目（FighterView と RareWeaponFx）が読む。
    /// </summary>
    public static class RareWeapons
    {
        public const string PrefKey = "chalkduel-rare-weapon";
        public const string OwnedPrefKey = "chalkduel-rare-weapons";
        /// <summary>ふつうの武器（レア武器を付けない）</summary>
        public const string None = "";
        /// <summary>黄金：金の武器。金色に光る</summary>
        public const string Kin = "kin";
        /// <summary>鬼火：青い火をまとう</summary>
        public const string Onibi = "onibi";
        /// <summary>虹：光の色が流れる（いちばん珍しい）</summary>
        public const string Niji = "niji";

        /// <summary>レア武器の id（RareDrop.IDS と同じ並び）</summary>
        public static string[] Ids { get { return RareDrop.IDS; } }

        /// <summary>開発用：次に終わった試合で、かならずレア武器を落とす</summary>
        public static bool ForceNextDrop;

        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに、キャラの見た目もときどき読むので）
        private static string cached;
        private static HashSet<string> owned;
        private static string[] ownedList;
        private static readonly string[] Empty = new string[0];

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
            return id != null && System.Array.IndexOf(RareDrop.IDS, id) >= 0;
        }

        private static string Valid(string s)
        {
            return IsRare(s) && Owned(s) ? s : None; // 持っていないレア武器は付けられない
        }

        /// <summary>いま付けているレア武器（付けていない・持っていないなら None）</summary>
        public static string Current
        {
            get
            {
                if (cached == null) cached = Valid(PlayerPrefs.GetString(PrefKey, None));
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

        /// <summary>ボタンに出す名前</summary>
        public static string Label(string id)
        {
            if (id == Kin) return "★黄金";
            if (id == Onibi) return "★鬼火";
            if (id == Niji) return "★虹";
            return "ふつう";
        }

        // ================= 持っているもの =================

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

        /// <summary>そのレア武器を持っているか</summary>
        public static bool Owned(string id)
        {
            return id != null && OwnedSet().Contains(id);
        }

        /// <summary>持っているレア武器（Ids の順）。タイトルの画面が毎コマ読むので、変わるまで同じ配列を返す</summary>
        public static string[] OwnedList
        {
            get
            {
                if (ownedList != null) return ownedList;
                HashSet<string> set = OwnedSet();
                if (set.Count == 0)
                {
                    ownedList = Empty;
                    return ownedList;
                }
                var list = new List<string>();
                string[] ids = RareDrop.IDS;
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
            PlayerPrefs.SetString(OwnedPrefKey, string.Join(",", OwnedList));
            PlayerPrefs.Save();
        }

        /// <summary>レア武器を手に入れる。新しく手に入ったら true（もう持っていた・レア武器でないなら false）</summary>
        public static bool Grant(string id)
        {
            if (!IsRare(id) || !OwnedSet().Add(id)) return false;
            SaveOwned();
            return true;
        }

        /// <summary>開発用：レア武器を全部なくす（付けていたら、ふつうの武器にもどす）</summary>
        public static void RevokeAll()
        {
            OwnedSet().Clear();
            SaveOwned();
            Current = None;
        }

        /// <summary>
        /// 試合が終わったときに呼ぶ。低い確率（RareDrop）で、まだ持っていないレア武器を 1 つ手に入れる。
        /// 手に入れたものの id を返す（何も落ちなければ null）。
        /// </summary>
        public static string RollAfterMatch(bool win, System.Random rnd)
        {
            string[] ids = RareDrop.IDS;
            bool[] has = new bool[ids.Length];
            for (int i = 0; i < ids.Length; i++) has[i] = Owned(ids[i]);
            float pick = (float)rnd.NextDouble();
            int got;
            if (ForceNextDrop)
            {
                ForceNextDrop = false;
                got = RareDrop.Pick(has, pick);
            }
            else
            {
                got = RareDrop.Roll(win, has, (float)rnd.NextDouble(), pick);
            }
            if (got < 0) return null;
            Grant(ids[got]);
            return ids[got];
        }

        // ================= 見た目 =================

        /// <summary>レア武器の色と光（time は秒。光はゆっくり強弱し、虹は色が流れる）。レア武器でなければ false</summary>
        public static bool Look(string id, float time, out RareWeaponLook look)
        {
            look = new RareWeaponLook { Tint = Color.white, Emission = Color.black, Halo = Color.clear, Trail = Color.white };
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 3.2f);
            if (id == Kin)
            {
                look.Tint = new Color(1f, 0.76f, 0.22f);
                look.Metal = 0.7f;
                float k = 0.45f + 0.25f * pulse;
                look.Emission = new Color(1.5f * k, 0.95f * k, 0.15f * k);
                look.Halo = new Color(1.6f, 1.15f, 0.35f, 0.2f + 0.1f * pulse);
                look.Trail = new Color(1f, 0.86f, 0.35f);
                return true;
            }
            if (id == Onibi)
            {
                look.Tint = new Color(0.3f, 0.5f, 0.95f);
                look.Metal = 0.3f;
                // 火らしく、速いゆらぎを少し足す
                float k = 0.6f + 0.3f * pulse + 0.1f * Mathf.Sin(time * 17f);
                look.Emission = new Color(0.15f * k, 0.8f * k, 2.2f * k);
                look.Halo = new Color(0.35f, 1.1f, 2f, 0.24f + 0.12f * pulse);
                look.Trail = new Color(0.45f, 0.85f, 1f);
                return true;
            }
            if (id == Niji)
            {
                Color c = Color.HSVToRGB(Mathf.Repeat(time * 0.35f, 1f), 0.75f, 1f);
                look.Tint = new Color(0.95f, 0.95f, 1f);
                look.Metal = 0.5f;
                float k = 1.1f + 0.3f * pulse;
                look.Emission = new Color(c.r * k, c.g * k, c.b * k);
                look.Halo = new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f, 0.24f + 0.1f * pulse);
                look.Trail = c;
                return true;
            }
            return false;
        }
    }
}
