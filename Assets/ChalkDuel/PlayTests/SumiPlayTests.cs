using System.Collections;
using ChalkDuel.Core;
using ChalkDuel.Game;
using ChalkDuel.Game.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// キャラ「墨」をゲームの中で選んで、試合が始まり、強攻撃・スマッシュが出ること（docs/chara-moves-design.md の 6 章）。
    /// 技は Core の先入れ（Fighter.BufMove）に直接入れる（指のできごとは PadPlayTests が見る）。ゲームの 1 コマごとの流れは本物
    /// </summary>
    public class SumiPlayTests
    {
        private GameRoot root;
        private CharaId oldChara;

        private Sim Sim { get { return root.Match; } }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private IEnumerator WaitRound()
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (Sim.RoundTimer > 0f && Time.realtimeSinceStartup < until) yield return null;
            Assert.LessOrEqual(Sim.RoundTimer, 0f, "「ラウンド 1」が終わらない");
        }

        [UnityTest]
        public IEnumerator Sumi_MatchStarts_TiltAndSmashComeOut()
        {
            yield return Frames(2);
            root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない");
            oldChara = root.MyChara;
            try
            {
                // CPU との試合
                root.SetChara(CharaId.Sumi);
                root.StartMatch(1);
                yield return Frames(2);
                Assert.AreEqual(AppState.Play, root.State);
                Assert.AreEqual(CharaId.Sumi, Sim.P1.Chara);
                Assert.AreEqual(210f, Sim.P1.MaxHp);
                Assert.AreEqual(CharaId.Ken, Sim.P2.Chara, "CPU は剣士のまま");
                Assert.AreEqual(Skins.Sumi, Skins.ForChara(Sim.P1.Chara), "墨は墨の見た目");
                root.QuitMatch();
                yield return Frames(1);

                // 練習（立っているだけの相手）で、強攻撃とスマッシュを出す
                root.StartPractice();
                root.PracticeCfg.Dummy = DummyMode.Stand;
                yield return Frames(2);
                yield return WaitRound();
                foreach (GroundMove m in new[] { GroundMove.TiltSide, GroundMove.SmashSide })
                {
                    Fighter p = Sim.P1, o = Sim.P2;
                    while (p.Lag > 0f || p.AtkCd > 0f || p.PendMove != GroundMove.None || p.SmashMove != GroundMove.None) yield return null;
                    o.Pos = new Vec3(p.Pos.x + M.Sin(p.Yaw) * 2f, 0f, p.Pos.z + M.Cos(p.Yaw) * 2f);
                    o.Vel = Vec3.Zero;
                    o.Stun = 0f;
                    float hp0 = o.Hp;
                    p.BufMove = m;
                    p.BufT = Rules.MOVE_BUFFER;
                    float until = Time.realtimeSinceStartup + 3f;
                    while (p.LastMove != m && Time.realtimeSinceStartup < until) yield return null;
                    Assert.AreEqual(m, p.LastMove, m + " が出た");
                    Assert.Less(o.Hp, hp0, m + " が当たった");
                    yield return Frames(10);
                }
            }
            finally
            {
                if (root != null && root.Match != null) root.QuitMatch();
                if (root != null) root.SetChara(oldChara);
            }
        }
    }
}
