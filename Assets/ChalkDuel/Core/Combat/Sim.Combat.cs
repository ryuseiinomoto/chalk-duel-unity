namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        // ================= 攻撃（JS: updateFighter の if (inp.attack) のところ）=================

        /// <summary>
        /// 攻撃ボタン。空中ならチョーク弾、地上なら弓使いは矢かはたき、剣士は3連コンボ。
        /// 斬りとはたきは、押した瞬間に当たりを決める（振っている間の当たりはない）。
        /// </summary>
        private void Attack(Fighter f, Fighter o, float toO, float dO)
        {
            if (!f.OnGround)
            {
                if (f.AirCd <= 0f)
                {
                    f.AirCd = IsCpu(f) ? Rules.CPU_AIR_CD[Difficulty] : Rules.AIR_CD;
                    f.Yaw = toO;
                    SpawnBullet(f, o, Rules.AIR_SPEED, Rules.AIR_DMG, Rules.AIR_R, HitKind.Air, 0f);
                }
                return;
            }
            if (f.AtkCd > 0f) return;

            if (f.Chara == CharaId.Yumi)
            {
                // 弓使い：自動で相手を向く。近い（高さもふくめた距離 2.6 より近く、高さの差 1.6 より小さい）ときははたく、それ以外は矢
                // NOTE: ranged-character-spec.md は「矢は相手が 2.6 より遠いとき」と書くが、JS は高さの差も見る。JS に合わせる
                f.Yaw = toO;
                f.Combo = 0;
                f.ComboT = 0f;
                f.Swing = Rules.SWING_TIME;
                bool near = dO < Rules.BASH_RANGE && M.Abs(o.Pos.y - f.Pos.y) < Rules.MELEE_DY;
                if (near)
                {
                    f.Shot = false;
                    f.AtkCd = Rules.BASH_CD;
                    SimEvent e = SimEvent.Make(SimEventType.Swing, f.Id, f.Pos);
                    e.Kind = HitKind.Bash;
                    Emit(e);
                    Vec3 kb = new Vec3(M.Sin(f.Yaw) * Rules.BASH_KB, Rules.BASH_UP, M.Cos(f.Yaw) * Rules.BASH_KB);
                    Damage(o.Id, f.Id, Rules.BASH_DMG, true, kb, HitKind.Bash);
                }
                else
                {
                    f.Shot = true;
                    // CPU が弓使いのときの数値（いまは CPU はいつも剣士なので使われない）
                    f.AtkCd = IsCpu(f) ? Rules.CPU_YUMI_ATK_CD[Difficulty] : Rules.ARROW_CD;
                    f.Vel.x -= M.Sin(f.Yaw) * Rules.ARROW_RECOIL;
                    f.Vel.z -= M.Cos(f.Yaw) * Rules.ARROW_RECOIL;
                    // NOTE: 武器の段（JS にない）。1段目は倍率 1 なので JS と同じ数になる
                    WeaponLevel bow = WeaponTable.Get(f.Chara, f.WeaponLv);
                    SpawnBullet(f, o, Rules.ARROW_SPEED * bow.SpeedMul, Rules.ARROW_DMG * bow.DmgMul, Rules.ARROW_R, HitKind.Arrow, Rules.ARROW_LEAD);
                }
                return;
            }

            if (f.Chara == CharaId.Sumi)
            {
                SumiJabStart(f, toO, dO);
                return;
            }

            // 剣士：3連コンボ
            f.Shot = false;
            if (dO < Rules.AUTO_FACE_RANGE) f.Yaw = toO;
            f.Combo = f.ComboT > 0f ? (f.Combo + 1) % 3 : 0;
            f.ComboT = Rules.COMBO_WINDOW;
            f.AtkCd = f.Combo == 2 ? Rules.ATK_CD_FINISH : Rules.ATK_CD;
            f.Swing = Rules.SWING_TIME;
            SimEvent se = SimEvent.Make(SimEventType.Swing, f.Id, f.Pos);
            se.Kind = HitKind.Slash;
            se.Value = f.Combo;
            Emit(se);
            f.Vel.x += M.Sin(f.Yaw) * Rules.LUNGE;
            f.Vel.z += M.Cos(f.Yaw) * Rules.LUNGE;
            // NOTE: 武器の段（JS にない）。1段目は倍率 1・足す長さ 0 なので JS と同じ数になる
            WeaponLevel sword = WeaponTable.Get(f.Chara, f.WeaponLv);
            // 斬りは、届く中にいる相手チームの全員に当たる（1対1 では相手は1人）
            for (int k = 0; k < Fighters.Length; k++)
            {
                Fighter g = Fighters[k];
                if (TeamOf(g.Id) == TeamOf(f.Id)) continue;
                float toG = g == o ? toO : M.Atan2(g.Pos.x - f.Pos.x, g.Pos.z - f.Pos.z);
                float dG = g == o ? dO : Vec3.Distance(f.Pos, g.Pos);
                float da = M.Abs(toG - f.Yaw);
                if (da > M.PI) da = M.TAU - da;
                bool inReach = dG < Rules.SLASH_REACH + sword.ReachAdd && da < Rules.SLASH_ANGLE && M.Abs(g.Pos.y - f.Pos.y) < Rules.MELEE_DY;
                if (inReach)
                {
                    float dmg = (PadRules ? Rules.PAD_SLASH_DMG[f.Combo] : Rules.SLASH_DMG[f.Combo]) * sword.DmgMul; // 技パッドの決まりでは弱攻撃の見返りを下げる
                    float kbs = f.Combo == 2 ? Rules.SLASH_KB_FINISH : Rules.SLASH_KB;
                    Vec3 kb = new Vec3(M.Sin(f.Yaw) * kbs, f.Combo == 2 ? Rules.SLASH_UP_FINISH : 0f, M.Cos(f.Yaw) * kbs);
                    Damage(g.Id, f.Id, dmg, true, kb, HitKind.Slash);
                }
            }
        }

        // ================= 墨の弱（2 連。JS にない。docs/chara-moves-design.md の 3 章）=================

        /// <summary>墨の弱を出しはじめる（段を進め、次の弱までの間かくを決め、「出るまで」に入る）</summary>
        private void SumiJabStart(Fighter f, float toO, float dO)
        {
            f.Shot = false;
            if (dO < Rules.AUTO_FACE_RANGE) f.Yaw = toO; // 向くのは出しはじめた回だけ
            f.Combo = f.ComboT > 0f ? (f.Combo + 1) % Rules.SUMI_JAB_HITS : 0;
            f.ComboT = Rules.COMBO_WINDOW;
            f.AtkCd = Rules.SUMI_JAB_CD[f.Combo];
            BeginPending(f, GroundMove.Jab, 0, Rules.StartupFrames(Rules.SUMI_JAB_STARTUP), Rules.SUMI_JAB_STARTUP, f.Combo);
        }

        /// <summary>墨の弱の当たりを決める（「出るまで」が過ぎた回）。振りの線と音（Swing）もこの回</summary>
        private void SumiJabFire(Fighter f, Fighter o, float toO, float dO)
        {
            int c = f.Combo < 0 ? 0 : f.Combo >= Rules.SUMI_JAB_HITS ? Rules.SUMI_JAB_HITS - 1 : f.Combo;
            f.Swing = Rules.SWING_TIME;
            SimEvent se = SimEvent.Make(SimEventType.Swing, f.Id, f.Pos);
            se.Kind = HitKind.Slash;
            se.Value = c;
            Emit(se);
            f.Vel.x += M.Sin(f.Yaw) * Rules.LUNGE;
            f.Vel.z += M.Cos(f.Yaw) * Rules.LUNGE;
            float da = M.Abs(M.WrapAngle(toO - f.Yaw));
            bool inReach = dO < Rules.SUMI_JAB_REACH && da < Rules.SLASH_ANGLE && M.Abs(o.Pos.y - f.Pos.y) < Rules.MELEE_DY;
            if (!inReach) return;
            float kbs = Rules.SUMI_JAB_KB[c];
            Vec3 kb = new Vec3(M.Sin(f.Yaw) * kbs, Rules.SUMI_JAB_UP[c], M.Cos(f.Yaw) * kbs);
            Damage(o.Id, f.Id, Rules.SUMI_JAB_DMG[c], true, kb, HitKind.Slash);
        }

        /// <summary>弱のしめ（剣士は 3 段目、墨は 2 段目）か。アーマーではじけない・増える気が多い</summary>
        private static bool IsJabFinish(Fighter src)
        {
            return src != null && src.Combo == CharaTable.JabHits(src.Chara) - 1;
        }

        // ================= ダメージ・KO（JS: combat.js の damage・knockOut）=================

        /// <summary>
        /// ダメージを与える（JS: damage）。入らなかったら false。
        /// kb の y が 0 でなければ、上向きの速さを y にして浮かせる。
        /// </summary>
        public bool Damage(int targetId, int srcId, float dmg, bool hasKb, Vec3 kb, HitKind kind)
        {
            Fighter t = Fighters[targetId];
            Fighter src = srcId >= 0 ? Fighters[srcId] : null;
            // NOTE: MatchOver は JS にない（JS は試合が終わると update が止まるので、ここまで来ない）。外から呼ばれたとき用
            if (t.Ko || RoundOver || MatchOver) return false;
            // 練習の相手なし（JS にない）：いない相手には当たらないし、いない相手からも当たらない。何も知らせない
            if (IsAbsent(t) || (src != null && IsAbsent(src))) return false;
            // NOTE: ranged-character-spec.md は「起き上がりの無敵中の相手には（矢が）当たらない」と書くが、
            //       JS に起き上がりの無敵はない（無敵はラウンドはじめの inv 1.2 秒だけ）。JS に合わせる
            if (t.Inv > 0f || t.DashT > 0f)
            {
                SimEvent b = SimEvent.Make(SimEventType.Blocked, t.Id, t.Pos);
                b.Other = srcId;
                b.Value = dmg;
                b.Kind = kind;
                b.Reason = t.DashT > 0f ? BlockReason.Dash : BlockReason.Invincible;
                Emit(b);
                return false;
            }
            if (t.SmashMove != GroundMove.None && t.ArmorLeft > 0 && IsArmorHit(kind, src))
            {
                // スマッシュの振りかぶり・ための間のアーマー（JS にない。スマッシュは技パッドからしか出ないので、JS と同じ動きは変わらない）：
                // 弱い当たりをはじめの SMASH_ARMOR_HITS 回まで無いものにする。ダメージ 0、ひるみなし、ためは続く、当てた側の気も増えない
                t.ArmorLeft--;
                SimEvent b = SimEvent.Make(SimEventType.Blocked, t.Id, t.Pos);
                b.Other = srcId;
                b.Value = dmg;
                b.Kind = kind;
                b.Reason = BlockReason.Armor;
                b.Count = t.ArmorLeft;
                Emit(b);
                Popup(t, "こらえた", PopupColor.Chalk, 22f);
                return false;
            }
            if (t.Shield > 0f && !IsGrabKind(kind)) // つかみ攻撃・投げはシールドに止められない（JS にない）
            {
                SimEvent b = SimEvent.Make(SimEventType.Blocked, t.Id, t.Pos);
                b.Other = srcId;
                b.Value = dmg;
                b.Kind = kind;
                b.Reason = BlockReason.Shield;
                Emit(b);
                Popup(t, "ガード", PopupColor.Shield, 22f);
                return false;
            }
            bool intoCharge = t.SmashMove != GroundMove.None; // ログ用（ための間に当てられた）
            t.Hp -= dmg;
            t.Stun = Rules.HIT_STUN;
            t.Flash = Rules.HIT_FLASH;
            t.Charging = false;
            if (t.SmashMove != GroundMove.None) CancelSmash(t); // スマッシュのためは消える（JS にない）
            InterruptPending(t); // 「出るまで」の間の技は出ない（墨。JS にない）
            if (hasKb)
            {
                float km = CharaTable.KbTakenMul(t.Chara); // ふっとばされる強さ（墨 0.8。ほかは 1 で変わらない）
                if (km != 1f) kb = new Vec3(kb.x * km, kb.y * km, kb.z * km);
                t.Vel.x += kb.x;
                t.Vel.z += kb.z;
                if (kb.y != 0f)
                {
                    t.Vel.y = kb.y;
                    t.OnGround = false;
                }
            }
            HitStop = Rules.HIT_STOP;
            if (src != null)
            {
                // 技パッドの決まりでは、斬りで増える気を減らす（1・2 段目 +3、3 段目 +6。ほかは +10 のまま）
                // 墨の弱は 1 段目 +3、2 段目（しめ）+6（剣士の 3 段目と同じあつかい）
                int ki = IsJabFinish(src) ? 2 : src.Combo < 0 ? 0 : src.Combo > 2 ? 2 : src.Combo;
                float gain = PadRules && kind == HitKind.Slash ? Rules.PAD_SLASH_KI[ki] : Rules.KI_ON_HIT;
                src.Ki = M.Min(Rules.KI_MAX, src.Ki + gain);
            }
            SimEvent h = SimEvent.Make(SimEventType.Hit, t.Id, t.Pos);
            h.Other = srcId;
            h.Value = dmg;
            h.Kind = kind;
            h.IntoCharge = intoCharge;
            if (src != null && kind == HitKind.Smash) h.Count = src.LastMoveStage;
            Emit(h);
            GrabOnDamaged(t); // 持っている側が攻撃を受けたら、つかみは終わる（JS にない）
            if (Practice != null)
            {
                // 練習モード（JS にない）：体力は 0 にならず、KO しない
                PracticeHit(t);
                if (t.Hp < Rules.PRACTICE_MIN_HP) t.Hp = Rules.PRACTICE_MIN_HP;
            }
            else if (t.Hp <= 0f)
            {
                t.Hp = 0f;
                KnockOut(t, srcId);
            }
            return true;
        }

        /// <summary>
        /// スマッシュのアーマーではじける弱い当たりか：剣士の斬りの 1・2 段目、弓使いのはたき、空中のチョーク弾、矢。
        /// 斬りの 3 段目・強攻撃・スマッシュ・ダッシュ攻撃・描く技・いなずま・大ジャンプの着地・つかみ攻撃・投げは、はじけない
        /// </summary>
        private static bool IsArmorHit(HitKind kind, Fighter src)
        {
            if (kind == HitKind.Slash) return src == null || !IsJabFinish(src); // しめ（剣士 3 段目・墨 2 段目）ははじけない
            return kind == HitKind.Bash || kind == HitKind.Air || kind == HitKind.Arrow;
        }

        /// <summary>
        /// JS: knockOut（点を足し、ゆっくり再生にして、2.4 秒後に次へ）。
        /// チーム戦では、チームの全員が KO されたときにだけラウンドが終わる。まだ味方が立っていれば、倒れたままラウンドは続く。
        /// Ko のイベントの Other は KO した側（いなければ -1）。
        /// </summary>
        private void KnockOut(Fighter t, int srcId)
        {
            t.Ko = true;
            if (t.InGrab || t.GrabStance || t.Thrown) GrabOnKo(t); // つかみを片づける（JS にない）
            int team = TeamOf(t.Id);
            SimEvent ko = SimEvent.Make(SimEventType.Ko, t.Id, t.Pos);
            ko.Other = srcId;
            if (TeamAlive(team))
            {
                Emit(ko);
                Popup(t, "ダウン！", PopupColor.Dim, 24f);
                return;
            }
            RoundOver = true;
            TimeScale = Rules.KO_TIME_SCALE;
            int w = 1 - team;
            Score[w]++;
            RoundMsg = w == 0 ? "一本！" : "一本とられた…";
            RoundTimer = Rules.KO_WAIT;
            Emit(ko);
            Emit(SimEvent.Make(SimEventType.RoundEnd, w, t.Pos));
        }

        // ================= 描く技（JS: combat.js の cast、gesture.js の finishStroke）=================

        /// <summary>
        /// 描く技を出す（JS: cast）。気が足りるかは見ない（JS と同じ。呼ぶ側が見る）。
        /// circle = シールド、line = チョーク砲、zigzag = いなずま。
        /// </summary>
        public void Cast(int who, GestureType type)
        {
            if (type != GestureType.Line && type != GestureType.Circle && type != GestureType.Zigzag) return;
            Fighter f = Fighters[who];
            Fighter o = FoeOf(f);
            f.Ki -= Rules.SKILL_COST;
            SimEvent e = SimEvent.Make(SimEventType.Cast, f.Id, new Vec3(f.Pos.x, 1f, f.Pos.z));
            e.Skill = type;
            Emit(e);
            if (type == GestureType.Circle)
            {
                f.Shield = Rules.SHIELD_TIME;
                Popup(f, "シールド！", PopupColor.Shield);
            }
            else if (type == GestureType.Line)
            {
                SpawnBullet(f, o, Rules.CANNON_SPEED, Rules.CANNON_DMG, Rules.CANNON_R, HitKind.Line, 0f);
                Popup(f, "チョーク砲！", ColorOf(f));
            }
            else
            {
                // いなずま：落ちる場所は出した瞬間の相手の位置（先読みしない）
                Bolts.Add(new Bolt(nextShotId++, f.Id, o.Pos.x, o.Pos.z, Rules.BOLT_DELAY));
                Popup(f, "いなずま！", PopupColor.Bolt);
            }
        }

        /// <summary>
        /// 描き終えた線をわたす（JS: finishStroke の判断）。
        /// 止めるのは「自分が KO」か「ラウンドが終わったあと」だけ。ひるみ中・空中・ダッシュ中でも出せる。
        /// </summary>
        public StrokeOutcome TryStroke(int who, GestureType type, bool fromKey)
        {
            StrokeOutcome r = TryStrokeCore(who, type, fromKey);
            // 結果を外に知らせる（プレイログ用。ルールの動きには関係しない）
            SimEvent e = SimEvent.Make(SimEventType.Stroke, who, Fighters[who].Pos);
            e.Skill = type;
            e.Outcome = r;
            Emit(e);
            return r;
        }

        private StrokeOutcome TryStrokeCore(int who, GestureType type, bool fromKey)
        {
            Fighter me = Fighters[who];
            if (me.Ko || RoundOver || MatchOver) return StrokeOutcome.Ignored;
            // つかみの最中は描く技を出さない。タップだけ（つかみ攻撃・ふりほどき）（JS にない）
            if (me.InGrab && type != GestureType.Tap) return StrokeOutcome.Ignored;
            if (type == GestureType.Tap)
            {
                if (fromKey)
                {
                    Popup(me, "Qを押したままマウスで描いてな", PopupColor.Dim, 20f);
                    return StrokeOutcome.TapKeyHint;
                }
                me.PendingAttack = true;
                return StrokeOutcome.TapAttack;
            }
            if (type == GestureType.None)
            {
                Popup(me, "しっぱい…", PopupColor.Dim);
                Emit(SimEvent.Make(SimEventType.Fizzle, me.Id, me.Pos));
                return StrokeOutcome.Fail;
            }
            if (me.Ki < Rules.SKILL_COST)
            {
                Popup(me, "気が足りへん！", PopupColor.Dim);
                Emit(SimEvent.Make(SimEventType.Fizzle, me.Id, me.Pos));
                return StrokeOutcome.NoKi;
            }
            Cast(who, type);
            return StrokeOutcome.Cast;
        }

        // ================= 弾を出す（JS: effects.js の spawnBullet・addBullet）=================

        /// <summary>
        /// 自分の胸（足元 +1.3）から相手（足元 +1.0）へまっすぐ飛ぶ弾を出す。
        /// lead があれば相手の動きを少し先読みする（横と奥だけ）。CPU はねらいを少し外す。
        /// </summary>
        private void SpawnBullet(Fighter f, Fighter target, float speed, float dmg, float r, HitKind kind, float lead)
        {
            Vec3 from = f.Pos + new Vec3(0f, Rules.SHOT_FROM_Y, 0f);
            Vec3 to = target.Pos + new Vec3(0f, Rules.SHOT_TO_Y, 0f);
            if (lead != 0f)
            {
                float tt = Vec3.Distance(from, to) / speed * lead;
                to.x += target.Vel.x * tt;
                to.z += target.Vel.z * tt;
            }
            if (IsCpu(f))
            {
                float e = (kind == HitKind.Air ? Rules.CPU_AIM_ERR_AIR : Rules.CPU_AIM_ERR)[Difficulty];
                to.x += Rng.Range(-e, e);
                to.z += Rng.Range(-e, e);
            }
            Vec3 v = (to - from).Normalized() * speed;
            Bullets.Add(new Bullet(nextShotId++, f.Id, from, v, dmg, r, kind, Rules.BULLET_LIFE));
            SimEvent ev = SimEvent.Make(SimEventType.Shot, f.Id, from);
            ev.Kind = kind;
            Emit(ev);
        }
    }
}
