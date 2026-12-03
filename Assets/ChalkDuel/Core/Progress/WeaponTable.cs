namespace ChalkDuel.Core
{
    /// <summary>武器の1段ぶんの数値</summary>
    public struct WeaponLevel
    {
        /// <summary>武器の名前</summary>
        public string Name;
        /// <summary>この段を解放するのに使うポイント（1段目は 0）</summary>
        public int Cost;
        /// <summary>ダメージの倍率（剣：斬り、弓：矢）</summary>
        public float DmgMul;
        /// <summary>剣だけ：斬りの届く距離に足す長さ</summary>
        public float ReachAdd;
        /// <summary>弓だけ：矢の速さの倍率</summary>
        public float SpeedMul;

        public WeaponLevel(string name, int cost, float dmgMul, float reachAdd, float speedMul)
        {
            Name = name;
            Cost = cost;
            DmgMul = dmgMul;
            ReachAdd = reachAdd;
            SpeedMul = speedMul;
        }
    }

    /// <summary>
    /// 武器のレベルの表（剣士の剣・弓使いの弓、それぞれ 5 段）。Unity 版だけのもの（JS にない）。
    /// 1段目は Web 版 v0.12.6 と同じ強さ（倍率 1・足す長さ 0）なので、JS と並べたテストは 1 段目で動かす。
    /// 上の段ほど少しずつ強い。強さの差は小さめ（5段目でダメージ +32%）にして、腕の差がひっくり返らないようにしている。
    /// 効くのは武器の攻撃だけ（剣：3連コンボ、弓：矢）。はたき・空中のチョーク弾・描く技・体力は変わらない。
    /// </summary>
    public static class WeaponTable
    {
        /// <summary>いちばん上の段</summary>
        public const int MAX_LV = 5;

        private static readonly WeaponLevel[] KEN =
        {
            new WeaponLevel("チョークの剣", 0, 1.00f, 0.0f, 1f),
            new WeaponLevel("削りたての剣", 300, 1.08f, 0.1f, 1f),
            new WeaponLevel("鉄芯の剣", 800, 1.16f, 0.2f, 1f),
            new WeaponLevel("黒板斬り", 2000, 1.24f, 0.3f, 1f),
            new WeaponLevel("白墨丸", 5000, 1.32f, 0.4f, 1f),
        };

        private static readonly WeaponLevel[] YUMI =
        {
            new WeaponLevel("チョークの弓", 0, 1.00f, 0f, 1.00f),
            new WeaponLevel("しなる竹の弓", 300, 1.08f, 0f, 1.05f),
            new WeaponLevel("鉄芯の弓", 800, 1.16f, 0f, 1.10f),
            new WeaponLevel("黒板貫き", 2000, 1.24f, 0f, 1.15f),
            new WeaponLevel("白墨の大弓", 5000, 1.32f, 0f, 1.20f),
        };

        /// <summary>段を 1〜MAX_LV に収める</summary>
        public static int Clamp(int lv)
        {
            return lv < 1 ? 1 : lv > MAX_LV ? MAX_LV : lv;
        }

        /// <summary>キャラの武器の lv 段目（1〜5。外の数は収める）</summary>
        public static WeaponLevel Get(CharaId chara, int lv)
        {
            return (chara == CharaId.Yumi ? YUMI : KEN)[Clamp(lv) - 1];
        }

        /// <summary>武器の種類の名前</summary>
        public static string KindName(CharaId chara)
        {
            return chara == CharaId.Yumi ? "弓" : "剣";
        }

        /// <summary>保存するときの名前に使う字（Profile の名前の一部）</summary>
        public static string KeyOf(CharaId chara)
        {
            return chara == CharaId.Yumi ? "yumi" : "ken";
        }

        /// <summary>画面に出す説明（例：「ダメージ +16%・届く距離 +0.2」）。1段目は「ふつうの強さ」</summary>
        public static string Describe(CharaId chara, int lv)
        {
            WeaponLevel w = Get(chara, lv);
            int pct = (int)((w.DmgMul - 1f) * 100f + 0.5f);
            if (pct == 0) return "ふつうの強さ";
            if (chara == CharaId.Yumi)
            {
                int sp = (int)((w.SpeedMul - 1f) * 100f + 0.5f);
                return "矢のダメージ +" + pct + "%・矢の速さ +" + sp + "%";
            }
            int reach10 = (int)(w.ReachAdd * 10f + 0.5f);
            return "斬りのダメージ +" + pct + "%・届く距離 +0." + reach10;
        }
    }
}
