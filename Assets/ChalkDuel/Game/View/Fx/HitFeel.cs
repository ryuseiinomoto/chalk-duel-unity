using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 起きたこと1つから、塗料（床・体）・粒・カメラ・画面の効果をまとめて出す。
    /// どのイベントでどれを呼ぶかは GameRoot.HandleEvents が決める。強さは FxConfig。
    /// 色はいつも「当てた側」の色（床と体の塗料、光、火花、しずく）。
    /// </summary>
    public sealed class HitFeel
    {
        private readonly FloorPaint paint;
        private readonly ImpactFx fx;
        private readonly CameraJuice cam;
        private readonly PostKick post;
        private readonly FighterView[] views;
        private readonly System.Random rnd = new System.Random();

        public HitFeel(FloorPaint paint, ImpactFx fx, CameraJuice cam, PostKick post, FighterView[] views)
        {
            this.paint = paint;
            this.fx = fx;
            this.cam = cam;
            this.post = post;
            this.views = views;
        }

        public static Color PlayerColor(int id)
        {
            return Prim.Hex((id & 1) == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2); // 色はチームで決まる
        }

        private static Vector3 V(Vec3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        private static Vector3 Ground(Vector3 p)
        {
            return new Vector3(p.x, 0f, p.z);
        }

        /// <summary>a から b への横の向き（長さ 1。重なっていれば 0）</summary>
        private static Vector3 Flat(Vector3 a, Vector3 b)
        {
            Vector3 d = new Vector3(b.x - a.x, 0f, b.z - a.z);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }

        private Vector3 RandFlat()
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        /// <summary>ダメージが入った（e.Who = 受けた側、e.Other = 当てた側）。finisher = 剣士の3つ目</summary>
        public void Hit(Sim sim, SimEvent e, bool finisher)
        {
            Vector3 vp = V(e.Pos);
            int src = e.Other;
            Color col = src >= 0 ? PlayerColor(src) : Prim.Hex(ViewConfig.C_CHALK);
            Vector3 dir = src >= 0 ? Flat(V(sim.Fighters[src].Pos), vp) : Vector3.zero;
            if (e.Kind == HitKind.Zigzag || dir == Vector3.zero) dir = e.Kind == HitKind.Zigzag ? Vector3.zero : RandFlat();
            FxConfig.Tune t = FxConfig.For(e.Kind, finisher);
            Vector3 hit = vp + Vector3.up * FxConfig.HitY(e.Kind) - dir * ViewConfig.BODY_R * 0.7f;

            // 床：空中で当たったときは小さめ（高いほど散る）
            float low = Mathf.Clamp01(1f - vp.y / 6f);
            float size = t.Paint * (0.55f + 0.45f * low);
            if (e.Kind == HitKind.Zigzag)
            {
                paint.Burst(Ground(vp), col, size, 7);
                paint.Burst(Ground(vp), Prim.Hex(KiConfig.SCORCH_COLOR), KiConfig.SCORCH_SIZE * 0.35f, 4); // いなずまの焦げ（塗料の上に小さく）
            }
            else paint.Splat(Ground(vp) + dir * 0.25f, dir, col, size);

            // 体
            Vector3 bodyDir = e.Kind == HitKind.Zigzag ? Vector3.down : dir;
            views[e.Who].Splat(col, hit, bodyDir, t.Body);

            // 粒
            fx.Flash(hit, col, t.Flash, finisher ? 0.18f : 0.12f);
            fx.Sparks(hit, dir, col, t.Sparks, FxConfig.SPARK_SPEED * (finisher ? 1.3f : 1f), 0.75f);
            fx.PaintDrops(hit, dir, col, t.Drops, FxConfig.DROP_SPEED, FxConfig.DROP_UP, FxConfig.DROP_R);
            fx.Puffs(hit, col, finisher ? 4 : 2, 0.9f, 1.6f);
            if (e.Kind == HitKind.Line) BeamBurst(hit, dir, col);

            // カメラ・画面
            cam.Punch(dir == Vector3.zero ? Vector3.down : dir, t.Punch);
            cam.Zoom(t.Zoom);
            if (t.Post > 0f) post.Kick(t.Post);
            if (finisher) cam.Flash(col, 0.12f);
        }

        /// <summary>KO（e.Who = KO された側）。KO した側の色で大きくはじける</summary>
        public void Ko(Sim sim, SimEvent e)
        {
            // チーム戦では KO した側は e.Other（いなければ、相手チームの1人目）
            int killer = e.Other >= 0 ? e.Other : 1 - (e.Who & 1);
            Color col = PlayerColor(killer);
            Vector3 vp = V(e.Pos);
            Vector3 dir = Flat(V(sim.Fighters[killer].Pos), vp);
            paint.Burst(Ground(vp), col, FxConfig.KO_PAINT, FxConfig.KO_STREAKS);
            views[e.Who].Splat(col, vp + Vector3.up * 1.1f - dir * ViewConfig.BODY_R * 0.7f, dir, FxConfig.KO_BODY);
            Vector3 c = vp + Vector3.up;
            fx.Flash(c, col, FxConfig.KO_FLASH, 0.35f);
            fx.Sparks(c, Vector3.zero, col, FxConfig.KO_SPARKS, FxConfig.SPARK_SPEED * 1.5f, 1f);
            fx.PaintDrops(c, Vector3.zero, col, FxConfig.KO_DROPS, FxConfig.DROP_SPEED * 1.3f, FxConfig.DROP_UP * 2f, FxConfig.DROP_R * 1.4f);
            fx.Puffs(c, col, 10, 2.2f, 3f);
            fx.Shockwave(vp, col, FxConfig.KO_RING, 0.7f);
            cam.Punch(dir == Vector3.zero ? Vector3.down : dir, FxConfig.KO_PUNCH);
            cam.Zoom(FxConfig.KO_ZOOM);
            cam.Flash(Color.white, FxConfig.KO_SCREEN_FLASH);
            if (sim.RoundOver) cam.Ko(vp); // チーム戦で味方が残っている KO では、カメラを寄せない（ラウンドが続くため）
            post.Kick(1f);
        }

        /// <summary>シールドで止めた（e.Who = 止めた側、e.Other = 当てた側）。当てた側の塗料がシールドの前に飛び散る</summary>
        public void ShieldBlock(Sim sim, SimEvent e)
        {
            Vector3 vp = V(e.Pos);
            int src = e.Other;
            Color col = src >= 0 ? PlayerColor(src) : Prim.Hex(ViewConfig.C_CHALK);
            Vector3 dir = src >= 0 ? Flat(V(sim.Fighters[src].Pos), vp) : RandFlat();
            if (dir == Vector3.zero) dir = RandFlat();
            Vector3 p = vp + Vector3.up * 1.2f - dir * ViewConfig.SHIELD_R;
            Vector3 side = Vector3.Cross(Vector3.up, dir) * ((float)rnd.NextDouble() < 0.5 ? -1f : 1f);
            paint.Splat(Ground(p), (side - dir * 0.5f).normalized, col, 0.7f);
            views[e.Who].Shield.Hit(p);
            Color sc = Prim.Hex(KiConfig.SHIELD_COLOR);
            fx.Flash(p, sc, 1.5f, 0.12f);
            fx.Sparks(p, -dir, sc, 14, FxConfig.SPARK_SPEED, 0.9f);
            fx.PaintDrops(p, side - dir, col, 5, FxConfig.DROP_SPEED * 0.7f, FxConfig.DROP_UP, FxConfig.DROP_R * 0.8f);
            cam.Punch(dir, 0.8f);
        }

        /// <summary>シールドで弾をはね返した（e.Who = はね返した側、e.Pos = 弾）。もとの持ち主の色が散る</summary>
        public void Reflect(SimEvent e)
        {
            Vector3 p = V(e.Pos);
            Color col = PlayerColor((e.Who & 1) ^ 1);
            Color sc = Prim.Hex(KiConfig.SHIELD_COLOR);
            views[e.Who].Shield.Hit(p);
            fx.Flash(p, sc, 1.8f, 0.14f);
            fx.Sparks(p, Vector3.zero, sc, 16, FxConfig.SPARK_SPEED, 1f);
            fx.PaintDrops(p, Vector3.zero, col, 5, FxConfig.DROP_SPEED * 0.6f, FxConfig.DROP_UP, FxConfig.DROP_R);
            paint.Splat(Ground(p), RandFlat(), col, 0.6f);
            cam.Punch(RandFlat(), 0.9f);
        }

        /// <summary>弾が床に落ちた（e.Who = 持ち主、e.Value = 弾の半径）</summary>
        public void BulletGround(SimEvent e)
        {
            Vector3 p = V(e.Pos);
            Color col = PlayerColor(e.Who);
            Vector3 d = RandFlat();
            paint.Splat(Ground(p), d, col, Mathf.Max(0.5f, e.Value * 2.4f));
            fx.Puffs(new Vector3(p.x, 0.15f, p.z), col, 2, 0.7f, 1f);
            fx.PaintDrops(new Vector3(p.x, 0.1f, p.z), d, col, 4, FxConfig.DROP_SPEED * 0.5f, FxConfig.DROP_UP * 0.8f, FxConfig.DROP_R * 0.7f);
            if (e.Kind == HitKind.Line)
            {
                // チョーク砲が床に当たった：焦げと火花
                paint.Burst(Ground(p), Prim.Hex(KiConfig.SCORCH_COLOR), KiConfig.SCORCH_SIZE * 0.4f, 6);
                BeamBurst(new Vector3(p.x, 0.2f, p.z), Vector3.up, col);
            }
        }

        /// <summary>チョーク砲が当たったところの、はじける光と火花（白く熱い芯＋チームの色）</summary>
        private void BeamBurst(Vector3 p, Vector3 dir, Color col)
        {
            fx.Flash(p, Color.white, 2.6f, 0.16f);
            fx.Sparks(p, Vector3.zero, ImpactFx.Hot(col, 0.4f), 18, FxConfig.SPARK_SPEED * 1.4f, 1f);
            fx.Sparks(p, -dir, Color.white, 10, FxConfig.SPARK_SPEED * 1.1f, 0.6f);
            fx.Shockwave(p, col, 3f, 0.35f);
        }

        /// <summary>いなずまが落ちた（e.Who = 出した側、e.Pos = 落ちた床の点）。当たらなくても床に跡が残る</summary>
        public void BoltStrike(SimEvent e)
        {
            Vector3 p = V(e.Pos);
            Color col = PlayerColor(e.Who);
            Color bc = Prim.Hex(KiConfig.BOLT_COLOR);
            paint.Burst(Ground(p), col, 1.8f, 8);
            // 落ちたまん中は焦げる（チームの色のしぶきの上に、黒い焦げと放射状のすじ）
            paint.Burst(Ground(p), Prim.Hex(KiConfig.SCORCH_COLOR), KiConfig.SCORCH_SIZE, 12);
            fx.Puffs(p + Vector3.up * 0.3f, Prim.Hex(0x2a2622), 5, 1.4f, 2.2f);
            fx.Flash(p + Vector3.up * 0.6f, Color.white, 6f, 0.18f);
            fx.Flash(p + Vector3.up * 0.6f, bc, 4f, 0.25f);
            fx.Sparks(p + Vector3.up * 0.1f, Vector3.up, bc, 26, FxConfig.SPARK_SPEED * 1.3f, 0.8f);
            fx.PaintDrops(p + Vector3.up * 0.2f, Vector3.zero, col, 10, FxConfig.DROP_SPEED * 0.8f, FxConfig.DROP_UP * 1.5f, FxConfig.DROP_R);
            fx.Shockwave(p, bc, 4.5f, 0.45f);
            cam.Flash(bc, 0.3f);
            cam.Zoom(3f);
            cam.Punch(Vector3.down, 2f);
            post.Kick(0.6f);
        }

        /// <summary>大ジャンプで着地した（e.Who = 着地した側）。自分の色が輪になって飛び散る</summary>
        public void BigLand(SimEvent e)
        {
            Vector3 p = V(e.Pos);
            Color col = PlayerColor(e.Who);
            paint.Burst(Ground(p), col, 2.2f, 10);
            fx.Shockwave(p, col, 5f, 0.5f);
            fx.Puffs(p + Vector3.up * 0.2f, col, 8, 1.6f, 4f);
            fx.PaintDrops(p + Vector3.up * 0.2f, Vector3.zero, col, 12, FxConfig.DROP_SPEED, FxConfig.DROP_UP, FxConfig.DROP_R);
            cam.Punch(Vector3.down, 2.5f);
            cam.Zoom(2.5f);
            post.Kick(0.35f);
        }

        /// <summary>描く技を出した（e.Pos = 胸の高さ）</summary>
        public void Cast(SimEvent e)
        {
            Vector3 p = V(e.Pos);
            Color col = PlayerColor(e.Who);
            fx.Flash(p, col, 2.4f, 0.22f);
            fx.Sparks(p, Vector3.zero, col, 12, FxConfig.SPARK_SPEED * 0.6f, 1f);
        }

        /// <summary>弾を撃った（e.Pos = 出たところ）</summary>
        public void Shot(SimEvent e)
        {
            fx.Flash(V(e.Pos), PlayerColor(e.Who), e.Kind == HitKind.Line ? 1.8f : 0.8f, 0.08f);
            if (e.Kind == HitKind.Line)
            {
                // チョーク砲を撃った手元：白い閃光と火花
                fx.Flash(V(e.Pos), Color.white, 2.2f, 0.1f);
                fx.Sparks(V(e.Pos), Vector3.zero, ImpactFx.Hot(PlayerColor(e.Who), 0.4f), 10, FxConfig.SPARK_SPEED * 0.8f, 1f);
            }
        }
    }
}
