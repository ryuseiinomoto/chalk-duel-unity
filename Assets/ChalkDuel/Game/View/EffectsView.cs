using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 弾・矢・いなずま・粒の見た目（JS: effects.js と update.js の見た目の部分）。
    /// Core の弾といなずまを番号（Id）で形と結びつけ、毎コマ位置を写す。
    /// 見た目の乱数は System.Random（Core の乱数とは別）。
    /// </summary>
    public sealed class EffectsView
    {
        private sealed class BulletVis
        {
            public GameObject Go;
            public int Owner;
        }

        private sealed class BoltVis
        {
            public Transform Ring;
            public Transform Line;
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
        private readonly Dictionary<int, BoltVis> bolts = new Dictionary<int, BoltVis>();
        private readonly HashSet<int> alive = new HashSet<int>();
        private readonly List<int> dead = new List<int>();
        private readonly List<Particle> particles = new List<Particle>();
        private readonly Stack<Transform> freeParts = new Stack<Transform>();
        private readonly System.Random rnd = new System.Random();

        public EffectsView(Transform parent)
        {
            root = new GameObject("Effects").transform;
            root.SetParent(parent, false);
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
                    v.Go = Prim.Make(arrow ? PrimitiveType.Cube : PrimitiveType.Sphere, root, Prim.Hex(OwnerColor(b.Owner)), arrow ? "Arrow" : "Bullet");
                    if (arrow) v.Go.transform.localScale = new Vector3(ViewConfig.ARROW_THICK, ViewConfig.ARROW_THICK, ViewConfig.ARROW_LEN);
                    else v.Go.transform.localScale = Vector3.one * (b.R * 2f);
                    v.Owner = b.Owner;
                    bullets[b.Id] = v;
                }
                if (v.Owner != b.Owner)
                {
                    // はね返して持ち主が変わった：色を変える
                    v.Owner = b.Owner;
                    v.Go.GetComponent<Renderer>().sharedMaterial = Prim.Mat(Prim.Hex(OwnerColor(b.Owner)));
                }
                Vector3 pos = new Vector3(b.Pos.x, b.Pos.y, b.Pos.z);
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
                Object.Destroy(bullets[dead[i]].Go);
                bullets.Remove(dead[i]);
            }

            // ---- いなずま ----
            alive.Clear();
            for (int i = 0; i < sim.Bolts.Count; i++)
            {
                Bolt b = sim.Bolts[i];
                alive.Add(b.Id);
                BoltVis v;
                if (!bolts.TryGetValue(b.Id, out v))
                {
                    v = new BoltVis();
                    v.Ring = Prim.Ring(root, "BoltRing", (ViewConfig.BOLT_RING_IN + ViewConfig.BOLT_RING_OUT) / 2f,
                        ViewConfig.BOLT_RING_OUT - ViewConfig.BOLT_RING_IN, 40, Prim.Hex(ViewConfig.C_BOLT), 0);
                    v.Ring.localPosition = new Vector3(b.X, ViewConfig.BOLT_RING_Y, b.Z);
                    v.Ring.localScale = new Vector3(1f, 0.1f, 1f); // 平たくする（見た目だけ）
                    bolts[b.Id] = v;
                }
                if (!b.Struck)
                {
                    // 予告の輪の点滅（JS は不透明度。ここでは出す・消す）
                    bool on = Mathf.Sin(timeMs / ViewConfig.BOLT_RING_BLINK_MS) > -0.5f; // しきい値は見た目だけ
                    if (v.Ring.gameObject.activeSelf != on) v.Ring.gameObject.SetActive(on);
                }
                else
                {
                    if (!v.Ring.gameObject.activeSelf) v.Ring.gameObject.SetActive(true);
                    if (v.Line == null) v.Line = MakeBoltLine(b.X, b.Z);
                }
            }
            dead.Clear();
            foreach (KeyValuePair<int, BoltVis> kv in bolts) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++)
            {
                BoltVis v = bolts[dead[i]];
                Object.Destroy(v.Ring.gameObject);
                if (v.Line != null) Object.Destroy(v.Line.gameObject);
                bolts.Remove(dead[i]);
            }
        }

        /// <summary>空から落ちるいなずまの線（JS: 高さ 16 から 2 ずつ下がり、横に ±0.8 ずれる）</summary>
        private Transform MakeBoltLine(float x, float z)
        {
            Transform g = new GameObject("BoltLine").transform;
            g.SetParent(root, false);
            List<Vector3> pts = new List<Vector3>();
            for (float y = ViewConfig.BOLT_TOP; y > 0f; y -= ViewConfig.BOLT_STEP)
                pts.Add(new Vector3(x + Rand(-ViewConfig.BOLT_JITTER, ViewConfig.BOLT_JITTER), y, z + Rand(-ViewConfig.BOLT_JITTER, ViewConfig.BOLT_JITTER)));
            pts.Add(new Vector3(x, 0f, z));
            Color c = Prim.Hex(ViewConfig.C_BOLT);
            for (int i = 1; i < pts.Count; i++)
            {
                GameObject s = Prim.Make(PrimitiveType.Cube, g, c, "Seg");
                Prim.PlaceBeam(s.transform, pts[i - 1], pts[i], ViewConfig.BOLT_TUBE * 2f);
            }
            return g;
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
            foreach (KeyValuePair<int, BulletVis> kv in bullets) Object.Destroy(kv.Value.Go);
            bullets.Clear();
            foreach (KeyValuePair<int, BoltVis> kv in bolts)
            {
                Object.Destroy(kv.Value.Ring.gameObject);
                if (kv.Value.Line != null) Object.Destroy(kv.Value.Line.gameObject);
            }
            bolts.Clear();
            for (int i = 0; i < particles.Count; i++)
            {
                particles[i].T.gameObject.SetActive(false);
                freeParts.Push(particles[i].T);
            }
            particles.Clear();
        }
    }
}
