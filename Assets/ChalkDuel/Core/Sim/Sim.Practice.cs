namespace ChalkDuel.Core
{
    /// <summary>練習モードの相手のようす（JS にない）</summary>
    public enum DummyMode
    {
        /// <summary>立っているだけ</summary>
        Stand,
        /// <summary>まるのシールドを張りつづける</summary>
        Shield,
        /// <summary>気をためつづける</summary>
        Charge,
        /// <summary>
        /// 相手なし（ひとりの闘技場。オーナーの指示 2026-12-03）。相手の体・当たり・やられ判定はなく、動かず攻撃もしない。
        /// Core の中では相手 P2 を「元の場所（床の印）に止めたまま、当たりを全部とばす」形で持つ（IsAbsent）。
        /// ロックオンの的は P2 の位置（＝床の印）のまま使える
        /// </summary>
        None,
    }

    /// <summary>練習モードの決まり（JS にない。docs/thumb-pad-design.md の「練習モード」）。試合の途中で変えてよい</summary>
    public sealed class PracticeConfig
    {
        public DummyMode Dummy = DummyMode.Stand;
        /// <summary>自分の気を、使っても少しして満タンに戻す</summary>
        public bool KeepKi = true;
    }

    /// <summary>
    /// 練習モード（JS にない）。Practice が null（ふつうの試合）のときは、ここは何もしない。
    ///  - 相手は CPU が動かさない（DummyMode のとおり立つ・シールド・ため）
    ///  - 体力は 0 にならない（1 で止まる）。PRACTICE_HEAL_WAIT 秒 攻撃が当たらなければ満タンに戻る（自分も相手も）
    ///  - KO・点数・試合の終わりはない
    ///  - 自分の気は、減ってから PRACTICE_KI_WAIT 秒で満タンに戻る（KeepKi のとき）
    ///  - 相手がふっとんで元の場所から離れたら、落ち着いて PRACTICE_RETURN_WAIT 秒で元の場所に立ち直る
    ///  - DummyMode.None（相手なし）のときは、相手は元の場所に止めたまま、どの攻撃も当たらない・相手からも当たらない
    /// </summary>
    public sealed partial class Sim
    {
        /// <summary>
        /// 技パッドの決まり（JS にない。設計側の追加 2026-12-03、docs/thumb-pad-design.md の 10.I）。
        /// true のとき、剣士の斬りのダメージと当てたときに増える気を Rules.PAD_SLASH_DMG・PAD_SLASH_KI にする（2 人とも）。
        /// ゲーム（GameRoot）は試合も練習も true にする。はじめは false（JS と同じ数字。JsParityTests はこのまま）
        /// </summary>
        public bool PadRules;

        /// <summary>練習モードの決まり。null ならふつうの試合</summary>
        public PracticeConfig Practice { get; private set; }

        private readonly float[] practiceQuiet = new float[2];
        private float practiceKiQuiet;
        private float practiceLastKi;
        private float practiceSettle;

        /// <summary>練習モードにする（試合をつくった直後に呼ぶ）</summary>
        public void StartPractice(PracticeConfig cfg)
        {
            Practice = cfg ?? new PracticeConfig();
            practiceQuiet[0] = practiceQuiet[1] = 0f;
            practiceKiQuiet = 0f;
            practiceLastKi = P1.Ki;
            practiceSettle = 0f;
            RoundMsg = "れんしゅう";
        }

        /// <summary>
        /// この人が「いない」扱いか（練習の相手なし）。いないあいだは、ダメージ・弾・つかみ・押し合いのどれにも出てこない。
        /// ふつうの試合（Practice が null）では必ず false なので、JS と同じ動きは変わらない
        /// </summary>
        public bool IsAbsent(Fighter f)
        {
            return Practice != null && Practice.Dummy == DummyMode.None && f.Id == 1;
        }

        /// <summary>練習の相手がいない（ひとりの闘技場）</summary>
        public bool FoeAbsent { get { return Practice != null && Practice.Dummy == DummyMode.None; } }

        /// <summary>練習の相手の元の場所</summary>
        public static Vec3 PracticeHome { get { return new Vec3(Rules.START_X, 0f, 0f); } }

        /// <summary>練習の相手の入力</summary>
        private FighterInput PracticeInput(Fighter c)
        {
            FighterInput r = FighterInput.Zero;
            if (RoundTimer > 0f) return r;
            if (Practice.Dummy == DummyMode.Charge) r.Charge = true;
            return r;
        }

        /// <summary>攻撃が当たった（Damage から）</summary>
        private void PracticeHit(Fighter t)
        {
            practiceQuiet[t.Id] = 0f;
        }

        /// <summary>毎回の最後（Step の中）。rawDt は本当の秒</summary>
        private void UpdatePractice(float rawDt)
        {
            PracticeConfig cfg = Practice;
            for (int i = 0; i < 2; i++)
            {
                Fighter f = Fighters[i];
                // つかまれている間は体力を戻さない（減ったのが見えるように。離れてから今までの決まりで戻す）
                if (f.Held) practiceQuiet[i] = 0f;
                else practiceQuiet[i] += rawDt;
                if (practiceQuiet[i] >= Rules.PRACTICE_HEAL_WAIT && f.Hp < f.MaxHp) f.Hp = f.MaxHp;
            }
            // 自分の気
            Fighter p = P1;
            if (p.Ki < practiceLastKi - 0.001f) practiceKiQuiet = 0f;
            else practiceKiQuiet += rawDt;
            if (cfg.KeepKi && practiceKiQuiet >= Rules.PRACTICE_KI_WAIT && p.Ki < Rules.KI_MAX) p.Ki = Rules.KI_MAX;
            practiceLastKi = p.Ki;
            // 相手
            Fighter c = P2;
            if (IsAbsent(c))
            {
                KeepAbsent(c, p);
                practiceSettle = 0f;
                return;
            }
            if (cfg.Dummy == DummyMode.Shield && !c.Ko && !c.Held) c.Shield = M.Max(c.Shield, Rules.PRACTICE_SHIELD_KEEP);
            Vec3 home = PracticeHome;
            float away = M.Hypot(c.Pos.x - home.x, c.Pos.z - home.z);
            if (away > Rules.PRACTICE_RETURN_DIST && c.Stun <= 0f && c.OnGround && c.Lag <= 0f && !c.InGrab && !c.Thrown) practiceSettle += rawDt;
            else practiceSettle = 0f;
            if (practiceSettle >= Rules.PRACTICE_RETURN_WAIT)
            {
                practiceSettle = 0f;
                c.Pos = home;
                c.Vel = Vec3.Zero;
                c.Yaw = M.Atan2(p.Pos.x - c.Pos.x, p.Pos.z - c.Pos.z);
                Popup(c, "もどった", PopupColor.Chalk, 18f);
            }
        }

        /// <summary>
        /// 相手なしのあいだ、相手を元の場所に止めておく（毎回）。「立つ」などに切りかえたら、この場所にそのまま出てくる。
        /// 途中で「なし」にしたときに、つかみ・投げ・ため・シールドが残らないようにここで片づける
        /// </summary>
        private void KeepAbsent(Fighter c, Fighter p)
        {
            if (c.Held) EndHold(p, c, GrabEndReason.Interrupted);
            c.ThrownDir = ThrowDir.None;
            c.GrabStance = false;
            c.Charging = false;
            c.Shield = 0f;
            c.Stun = 0f;
            c.Lag = 0f;
            c.Hp = c.MaxHp;
            c.Pos = PracticeHome;
            c.Vel = Vec3.Zero;
            c.OnGround = true;
            c.Yaw = M.Atan2(p.Pos.x - c.Pos.x, p.Pos.z - c.Pos.z);
        }
    }
}
