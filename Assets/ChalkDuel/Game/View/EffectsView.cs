using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 弾・矢・いなずま・粒の見た目（JS: effects.js と update.js の見た目の部分）。チョーク砲といなずまは Fx/KiFx（光の見た目）。
    /// Core の弾といなずまを番号（Id）で形と結びつけ、毎コマ位置を写す。
    /// 見た目の乱数は System.Random（Core の乱数とは別）。
    /// </summary>
    public sealed class EffectsView
    {
        private sealed class BulletVis
        {
            public GameObject Go;
            public int Owner;
            /// <summary>チョーク砲のときだけ（Fx/KiBeam）</summary>
            public KiBeam Beam;
        }

        private struct Particle
        {
            public Vector3 P;
            public Vector3 V;
            public float Life;
            public Transform T;
        }

        private readonly Transform root;
        private readonly Dictionary<int, BulletVis> bullets = new Dictionary<int, BulletVis>();
        private readonly Dictionary<int, KiBolt> bolts = new Dictionary<int, KiBolt>();
        private readonly HashSet<int> alive = new HashSet<int>();
        private readonly List<int> dead = new List<int>();
        private readonly List<Particle> particles = new List<Particle>();
        private readonly Stack<Transform> freeParts = new Stack<Transform>();
        private readonly System.Random rnd = new System.Random();
        /// <summary>気の技の火の粉（砲の尾・いなずま）</summary>
        private readonly KiSparks kiSparks;

        public EffectsView(Transform parent)
        {
            root = new GameObject("Effects").transform;
            root.SetParent(parent, false);
            kiSparks = new KiSparks(root);
        }

        private float Rand(float a, float b)
        {
            return a + (float)rnd.NextDouble() * (b - a);
        }

        private static uint OwnerColor(int owner)
        {
            return (owner & 1) == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2; // 色はチームで決まる
        }

        /// <summary>弾といなずまを Core に合わせる。running = Core が進んでいる（止めていない）</summary>
        public void SyncShots(Sim sim, float timeMs, bool running)
        {
            // ---- 弾 ----
            alive.Clear();
            for (int i = 0; i < sim.Bullets.Count; i++)
            {
                Bullet b = sim.Bullets[i];
                alive.Add(b.Id);
                BulletVis v;
                if (!bullets.TryGetValue(b.Id, out v))
                {
                    v = new BulletVis();
                    bool arrow = b.Kind == HitKind.Arrow;
                    if (b.Kind == HitKind.Line)
                    {
                        // チョーク砲：光の弾（芯・光・尾）。当たりの大きさ b.R はそのまま
                        v.Beam = new KiBeam(root, new Vector3(b.Pos.x, b.Pos.y, b.Pos.z), b.R, Prim.Hex(OwnerColor(b.Owner)));
                        v.Go = v.Beam.Go;
                    }
                    else
                    {
                        v.Go = Prim.Make(arrow ? PrimitiveType.Cube : PrimitiveType.Sphere, root, Prim.Hex(OwnerColor(b.Owner)), arrow ? "Arrow" : "Bullet");
                        if (arrow) v.Go.transform.localScale = new Vector3(ViewConfig.ARROW_THICK, ViewConfig.ARROW_THICK, ViewConfig.ARROW_LEN);
                        else v.Go.transform.localScale = Vector3.one * (b.R * 2f);
                    }
                    v.Owner = b.Owner;
                    bullets[b.Id] = v;
                }
                if (v.Owner != b.Owner)
                {
                    // はね返して持ち主が変わった：色を変える
                    v.Owner = b.Owner;
                    if (v.Beam != null) v.Beam.SetTeam(Prim.Hex(OwnerColor(b.Owner)), new Vector3(b.Pos.x, b.Pos.y, b.Pos.z));
                    else v.Go.GetComponent<Renderer>().sharedMaterial = Prim.Mat(Prim.Hex(OwnerColor(b.Owner)));
                }
                Vector3 pos = new Vector3(b.Pos.x, b.Pos.y, b.Pos.z);
                if (v.Beam != null)
                {
                    v.Beam.Sync(pos, new Vector3(b.V.x, b.V.y, b.V.z), running ? Time.deltaTime : 0f, timeMs / 1000f, kiSparks, rnd);
                    continue; // チョークの粉の代わりに火の粉（KiBeam が出す）
                }
                v.Go.transform.localPosition = pos;
                if (b.Kind == HitKind.Arrow)
                {
                    Vector3 dir = new Vector3(b.V.x, b.V.y, b.V.z);
                    if (dir.sqrMagnitude > 1e-6f) v.Go.transform.localRotation = Quaternion.LookRotation(dir);
                }
                if (running && rnd.NextDouble() < ViewConfig.BULLET_DUST_CHANCE) Dust(pos, OwnerColor(b.Owner), 1, 0.5f, 0.5f);
            }
            dead.Clear();
            foreach (KeyValuePair<int, BulletVis> kv in bullets) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++)
            {
                DestroyBullet(bullets[dead[i]]);
                bullets.Remove(dead[i]);
            }

            // ---- いなずま（Fx/KiBolt：予告の輪 → 枝分かれする稲妻・床の光）----
            alive.Clear();
            float dt = running ? Time.deltaTime : 0f;
            for (int i = 0; i < sim.Bolts.Count; i++)
            {
                Bolt b = sim.Bolts[i];
                alive.Add(b.Id);
                KiBolt v;
                if (!bolts.TryGetValue(b.Id, out v))
                {
                    v = new KiBolt(root, b.X, b.Z, Prim.Hex(OwnerColor(b.Owner)));
                    bolts[b.Id] = v;
                }
                if (!b.Struck) v.SyncWarn(b.T / Rules.BOLT_DELAY, timeMs / 1000f, dt, kiSparks, rnd);
                else v.SyncStrike(b.Flash / Rules.BOLT_FLASH, kiSparks, rnd);
            }
            dead.Clear();
            foreach (KeyValuePair<int, KiBolt> kv in bolts) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++)
            {
                bolts[dead[i]].Destroy();
                bolts.Remove(dead[i]);
            }
        }

        private static void DestroyBullet(BulletVis v)
        {
            if (v.Beam != null) v.Beam.Destroy();
            else Object.Destroy(v.Go);
        }

        /// <summary>粒を出す（JS: dust(p, color, n, spd, up)）</summary>
        public void Dust(Vector3 p, uint color, int n = ViewConfig.DUST_N, float spd = ViewConfig.DUST_SPD, float up = ViewConfig.DUST_UP)
        {
            Material mat = Prim.Mat(Prim.Hex(color));
            for (int i = 0; i < n; i++)
            {
                if (particles.Count >= ViewConfig.PART_MAX) break;
                float a = Rand(0f, Mathf.PI * 2f), s = Rand(spd * ViewConfig.PART_SPEED_MIN, spd);
                Particle q = new Particle();
                q.P = p;
                q.V = new Vector3(Mathf.Cos(a) * s, Rand(0f, up), Mathf.Sin(a) * s);
                q.Life = Rand(ViewConfig.PART_LIFE_MIN, ViewConfig.PART_LIFE_MAX);
                q.T = freeParts.Count > 0 ? freeParts.Pop() : Prim.Make(PrimitiveType.Cube, root, Color.white, "Dust").transform;
                q.T.gameObject.SetActive(true);
                q.T.GetComponent<Renderer>().sharedMaterial = mat;
                particles.Add(q);
            }
        }

        /// <summary>粒を動かす（JS: updateParticles。本当の時間で進む）</summary>
        public void UpdateDust(float rawDt)
        {
            kiSparks.Update(rawDt);
            int n = 0;
            for (int i = 0; i < particles.Count; i++)
            {
                Particle q = particles[i];
                q.Life -= rawDt;
                if (q.Life <= 0f)
                {
                    q.T.gameObject.SetActive(false);
                    freeParts.Push(q.T);
                    continue;
                }
                q.V.y -= ViewConfig.PART_GRAV * rawDt;
                q.P += q.V * rawDt;
                if (q.P.y < ViewConfig.PART_FLOOR)
                {
                    q.P.y = ViewConfig.PART_FLOOR;
                    q.V *= ViewConfig.PART_BOUNCE;
                }
                float sc = Mathf.Max(ViewConfig.PART_SCALE_MIN, q.Life * ViewConfig.PART_SCALE_PER_LIFE) * ViewConfig.PART_SIZE;
                q.T.localPosition = q.P;
                q.T.localScale = new Vector3(sc, sc, sc);
                particles[n++] = q;
            }
            particles.RemoveRange(n, particles.Count - n);
        }

        /// <summary>試合が変わったときに全部消す</summary>
        public void Clear()
        {
            foreach (KeyValuePair<int, BulletVis> kv in bullets) DestroyBullet(kv.Value);
            bullets.Clear();
            foreach (KeyValuePair<int, KiBolt> kv in bolts) kv.Value.Destroy();
            bolts.Clear();
            kiSparks.Clear();
            for (int i = 0; i < particles.Count; i++)
            {
                particles[i].T.gameObject.SetActive(false);
                freeParts.Push(particles[i].T);
            }
            particles.Clear();
        }
    }
}
