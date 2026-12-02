namespace ChalkDuel.Core
{
    /// <summary>弾（空中のチョーク弾・チョーク砲・矢）。JS: addBullet の b（形の位置 b.m.position を Pos に持つ）</summary>
    public sealed class Bullet
    {
        /// <summary>見た目と結びつけるための番号</summary>
        public readonly int Id;
        public Vec3 Pos;
        public Vec3 V;
        /// <summary>いまの持ち主（はね返すと変わる）</summary>
        public int Owner;
        /// <summary>はじめに撃った人（JS: b.src）</summary>
        public readonly int Src;
        public readonly float Dmg;
        public readonly float R;
        public readonly HitKind Kind;
        public float Life;
        /// <summary>消えたわけ。消えるまでは Expired のまま（JS: b.end）</summary>
        public BulletEnd End;
        /// <summary>消えるわけが決まったか</summary>
        public bool EndSet;

        public Bullet(int id, int owner, Vec3 pos, Vec3 v, float dmg, float r, HitKind kind, float life)
        {
            Id = id;
            Owner = owner;
            Src = owner;
            Pos = pos;
            V = v;
            Dmg = dmg;
            R = r;
            Kind = kind;
            Life = life;
            End = BulletEnd.Expired;
        }
    }

    /// <summary>いなずま。JS: addBolt の b（予告の輪 → 落ちる → 光ってから消える）</summary>
    public sealed class Bolt
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Z;
        public readonly int Owner;
        /// <summary>落ちるまでの秒（ゆっくり再生がかかる）</summary>
        public float T;
        /// <summary>落ちたか（JS: b.line がある）</summary>
        public bool Struck;
        /// <summary>落ちたあと光っているのこり（本当の時間）</summary>
        public float Flash;

        public Bolt(int id, int owner, float x, float z, float t)
        {
            Id = id;
            Owner = owner;
            X = x;
            Z = z;
            T = t;
        }
    }
}
