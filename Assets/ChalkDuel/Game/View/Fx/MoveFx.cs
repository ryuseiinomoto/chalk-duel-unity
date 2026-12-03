using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 技パッドの技の見た目（JS にない。docs/thumb-pad-design.md）。
    ///  - ため中（スマッシュのため・長押しの気ため）：足元の輪が、ための段（0〜3）ごとに一段ずつ大きく・明るくなる。
    ///    段が上がった瞬間は少しのあいだ大きく光る（StageUp）。満タンで点滅
    ///  - 技を出したとき：振りの線（弧）を出す。スマッシュは段に合わせて太く・大きくなる
    /// Core のキャラの状態とできごとから描くので、自分も相手も同じに見える。
    /// </summary>
    public sealed class MoveFx
    {
        private const float ArcLife = 0.26f;
        private const float RingY = 0.04f;

        private readonly GameObject[] ring = new GameObject[2];
        private readonly Material[] ringMat = new Material[2];
        private readonly GameObject[] arc = new GameObject[2];
        private readonly MeshFilter[] arcMesh = new MeshFilter[2];
        private readonly Material[] arcMat = new Material[2];
        private readonly float[] arcT = { -1f, -1f };
        private readonly float[] arcScale = new float[2];
        private readonly Color[] col = new Color[2];
        private readonly float[] flashT = { -1f, -1f };
        private const float FlashLife = 0.18f;
        private float time;

        /// <summary>いま見えている輪の大きさ（テスト用。見えていなければ 0）</summary>
        public float RingScale(int i) { return ring[i].activeSelf ? ring[i].transform.localScale.x : 0f; }
        /// <summary>段が上がった光がいま出ているか（テスト用）</summary>
        public bool Flashing(int i) { return flashT[i] >= 0f; }
        /// <summary>いま見えている振りの線の大きさ（テスト用。見えていなければ 0）</summary>
        public float ArcScale(int i) { return arc[i].activeSelf ? arcScale[i] : 0f; }

        public MoveFx(Transform parent)
        {
            for (int i = 0; i < 2; i++)
            {
                col[i] = Prim.Hex(i == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2);
                ringMat[i] = Prim.NewUnlit(new Color(col[i].r, col[i].g, col[i].b, 0.5f), null, false, true, true);
                ring[i] = Prim.FromMesh(MeshGen.FlatRing(0.82f, 1f, 48), parent, ringMat[i], "SmashRing" + i);
                ring[i].SetActive(false);
                arcMat[i] = Prim.NewUnlit(new Color(col[i].r, col[i].g, col[i].b, 0.8f), null, false, true, false);
                arc[i] = Prim.FromMesh(MeshGen.Torus(1f, 0.05f, 4, 24, Mathf.PI * 0.8f), parent, arcMat[i], "MoveArc" + i);
                arcMesh[i] = arc[i].GetComponent<MeshFilter>();
                arc[i].SetActive(false);
                foreach (Renderer r in new Renderer[] { ring[i].GetComponent<Renderer>(), arc[i].GetComponent<Renderer>() })
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < 2; i++)
            {
                ring[i].SetActive(false);
                arc[i].SetActive(false);
                arcT[i] = -1f;
                flashT[i] = -1f;
            }
        }

        /// <summary>ための段が上がった（SmashCharge / ChargeStage のできごと）。輪を少しのあいだ大きく光らせる</summary>
        public void StageUp(int who, int stage)
        {
            if (who < 0 || who > 1 || stage <= 0) return;
            flashT[who] = 0f;
        }

        /// <summary>輪に使う段。スマッシュのため中はスマッシュの段、長押しの気ため中は気ための段。どちらでもなければ -1（輪を出さない）</summary>
        public static int RingStage(Fighter f)
        {
            if (f.Ko) return -1;
            if (f.SmashMove != GroundMove.None) return f.SmashStage;
            if (f.Charging && f.ChargeStage >= 1) return f.ChargeStage;
            return -1;
        }

        /// <summary>技を出した（SimEventType.GroundMove）。f は出した側</summary>
        public void Fire(SimEvent e, Fighter f)
        {
            int i = e.Who;
            if (i < 0 || i > 1) return;
            MoveSpec s = Rules.Move(f.Chara, e.Move);
            float c = Rules.IsSmash(e.Move) ? Mathf.Clamp01(e.Value / Rules.CHARGE_STAGES) : 0f;
            float yawDeg = f.Yaw * Mathf.Rad2Deg;
            Vector3 pos = new Vector3(f.Pos.x, f.Pos.y, f.Pos.z);
            Quaternion yaw = Quaternion.Euler(0f, yawDeg, 0f);
            float big = 1f + 0.6f * c;
            float tube = 0.05f * (1f + 1.5f * c);
            if (f.Chara == CharaId.Sumi) tube *= 1.6f; // 墨の振りの線は太く（docs/chara-moves-design.md の 3 章）
            Mesh mesh;
            Quaternion rot;
            float r;
            switch (e.Move)
            {
                case GroundMove.TiltUp:
                case GroundMove.SmashUp:
                {
                    // 前の下から、上を通って頭の後ろへ（たての弧）
                    float a = Mathf.PI * 0.85f;
                    mesh = MeshGen.Torus(1f, tube, 4, 24, a);
                    rot = yaw * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, -30f);
                    r = 1.3f;
                    pos.y += 1.0f;
                    break;
                }
                case GroundMove.SmashDown:
                    // まわり全部（足元の低い輪）
                    mesh = MeshGen.Torus(1f, tube, 4, 48, Mathf.PI * 2f);
                    rot = Quaternion.Euler(90f, 0f, 0f);
                    r = s.Reach * 0.8f;
                    pos.y += 0.35f;
                    break;
                case GroundMove.TiltDown:
                {
                    float a = Mathf.PI * 0.6f;
                    mesh = MeshGen.Torus(1f, tube, 4, 24, a);
                    rot = yaw * Quaternion.Euler(0f, a * Mathf.Rad2Deg / 2f - 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
                    r = s.Reach * 0.75f;
                    pos.y += 0.3f;
                    break;
                }
                default:
                {
                    // 横の弧（前を中心に）
                    float a = e.Move == GroundMove.DashAttack ? Mathf.PI * 0.5f : Mathf.PI * 0.8f;
                    mesh = MeshGen.Torus(1f, tube, 4, 24, a);
                    rot = yaw * Quaternion.Euler(0f, a * Mathf.Rad2Deg / 2f - 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
                    r = s.Reach * 0.75f;
                    pos.y += 1.0f;
                    break;
                }
            }
            arcMesh[i].sharedMesh = mesh;
            arc[i].transform.SetPositionAndRotation(pos, rot);
            arcScale[i] = r * big;
            arc[i].transform.localScale = Vector3.one * arcScale[i];
            arc[i].SetActive(true);
            arcT[i] = 0f;
        }

        /// <summary>毎コマ。dt は見た目の秒（止めている間は 0 をわたす）</summary>
        public void Update(Sim sim, float dt)
        {
            time += dt;
            for (int i = 0; i < 2; i++)
            {
                Fighter f = sim.Fighters[i];
                // ため中の輪（段ごとに一段ずつ大きく・明るく）
                int st = RingStage(f);
                bool on = st >= 0;
                if (on != ring[i].activeSelf) ring[i].SetActive(on);
                float flash = 0f;
                if (flashT[i] >= 0f)
                {
                    flashT[i] += dt;
                    if (flashT[i] >= FlashLife) flashT[i] = -1f;
                    else flash = 1f - flashT[i] / FlashLife;
                }
                if (on)
                {
                    float lv = st / (float)Rules.CHARGE_STAGES; // 0, 1/3, 2/3, 1
                    float pulse = 1f + 0.04f * Mathf.Sin(time * (10f + 14f * lv));
                    float sc = (0.8f + 0.4f * st) * pulse * (1f + 0.25f * flash);
                    ring[i].transform.position = new Vector3(f.Pos.x, f.Pos.y + RingY, f.Pos.z);
                    ring[i].transform.localScale = new Vector3(sc, 1f, sc);
                    float a = Mathf.Max(0.3f + 0.6f * lv, flash);
                    if (st >= Rules.CHARGE_STAGES && Mathf.Repeat(time * 8f, 1f) < 0.5f) a = 1f; // 満タンで点滅
                    Color c = Color.Lerp(col[i], Color.white, Mathf.Max(0.5f * lv, 0.8f * flash));
                    ringMat[i].color = new Color(c.r, c.g, c.b, a);
                }
                // 振りの線
                if (arcT[i] >= 0f)
                {
                    arcT[i] += dt;
                    float k = arcT[i] / ArcLife;
                    if (k >= 1f)
                    {
                        arcT[i] = -1f;
                        arc[i].SetActive(false);
                    }
                    else
                    {
                        arc[i].transform.localScale = Vector3.one * arcScale[i] * (1f + 0.15f * k);
                        arcMat[i].color = new Color(col[i].r, col[i].g, col[i].b, 0.85f * (1f - k));
                    }
                }
            }
        }
    }
}
