using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// 布のはし（マフラーのはし・帯のはし）。点を鎖のようにつないで、重さ・風・体の動きでゆらす。
    /// 計算はアリーナ（キャラの親）の座標で行い、形（厚みのある細い帯）を毎コマ作り直す（配列は使い回し）。
    /// - anchor：付けねの点（キャラの体の中の Transform）
    /// - rest：付けねから見た、静かなときの向き（anchor のローカル）。形をおぼえていて、そこへ少しもどる
    /// </summary>
    public sealed class ClothTail
    {
        private readonly int n;
        private readonly Vector3[] p, prev;
        private readonly float seg, width, thick, stiff;
        private readonly Transform space, anchor;
        private readonly Vector3 rest;
        private readonly Mesh mesh;
        private readonly Vector3[] verts, norms;
        private readonly Vector4[] tans;
        private readonly GameObject go;
        private bool init;
        private float acc;
        private const float H = 1f / 120f;
        private const float MaxSpeed = 9f; // 布の点の速さの上限（単位／秒）

        /// <summary>ゆれの外からの力（ため中は上へ浮く）</summary>
        public float Lift;

        public GameObject Go { get { return go; } }

        public ClothTail(Transform space, Transform anchor, Vector3 restDir, float length, float width, float thick, float stiff, int count, Material mat, string name)
        {
            this.space = space;
            this.anchor = anchor;
            rest = restDir.normalized;
            n = count;
            seg = length / (count - 1);
            this.width = width;
            this.thick = thick;
            this.stiff = stiff;
            p = new Vector3[n];
            prev = new Vector3[n];
            verts = new Vector3[n * 8];
            norms = new Vector3[n * 8];
            tans = new Vector4[n * 8];
            var uv = new Vector2[n * 8];
            var tri = new int[(n - 1) * 4 * 6];
            int ti = 0;
            for (int i = 0; i < n; i++)
            {
                float v = i / (float)(n - 1);
                uv[i * 8 + 0] = new Vector2(0f, v); uv[i * 8 + 1] = new Vector2(1f, v);
                uv[i * 8 + 2] = new Vector2(0f, v); uv[i * 8 + 3] = new Vector2(1f, v);
                uv[i * 8 + 4] = new Vector2(1f, v); uv[i * 8 + 5] = new Vector2(1f, v);
                uv[i * 8 + 6] = new Vector2(0f, v); uv[i * 8 + 7] = new Vector2(0f, v);
            }
            // 面ごとに L・R の頂点（三角形 (L_i, R_i, L_i+1)・(R_i, R_i+1, L_i+1) の表は Cross(R - L, 長さの向き)）
            // 表（+法線）：L = 右前(1)、R = 左前(0)。裏（-法線）：L = 左後(2)、R = 右後(3)
            // 右の側面（+横）：L = 右後(4)、R = 右前(5)。左の側面（-横）：L = 左前(6)、R = 左後(7)
            int[] lIdx = { 1, 2, 4, 6 }, rIdx = { 0, 3, 5, 7 };
            for (int i = 0; i < n - 1; i++)
            {
                for (int f = 0; f < 4; f++)
                {
                    int l0 = i * 8 + lIdx[f], r0 = i * 8 + rIdx[f], l1 = l0 + 8, r1 = r0 + 8;
                    tri[ti++] = l0; tri[ti++] = r0; tri[ti++] = l1;
                    tri[ti++] = r0; tri[ti++] = r1; tri[ti++] = l1;
                }
            }
            mesh = new Mesh();
            mesh.name = name;
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tans;
            mesh.uv = uv;
            mesh.triangles = tri;
            go = new GameObject(name);
            go.transform.SetParent(space, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        /// <summary>次のコマで、いまの体の形に置き直す（ラウンドのはじめ・見えるようにしたとき）</summary>
        public void Reset()
        {
            init = false;
        }

        public void SetVisible(bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>
        /// dt 秒すすめて形を作る。body = 体の軸（ローカルの Y が上）。bodyR = 体の半径（布が体に入らないように押し出す）。
        /// bodyY0, bodyY1 = 体の高さの範囲（body のローカル）
        /// </summary>
        public void Step(float dt, float time, Transform body, float bodyR, float bodyY0, float bodyY1)
        {
            Vector3 a = space.InverseTransformPoint(anchor.position);
            Vector3 rd = space.InverseTransformDirection(anchor.TransformDirection(rest));
            Vector3 side = space.InverseTransformDirection(anchor.right);
            if (!init)
            {
                init = true;
                acc = 0f;
                for (int i = 0; i < n; i++)
                {
                    p[i] = a + rd * seg * i;
                    prev[i] = p[i];
                }
            }
            acc += Mathf.Min(dt, 0.1f);
            int guard = 0;
            while (acc >= H && guard++ < 12)
            {
                acc -= H;
                p[0] = a;
                prev[0] = a;
                for (int i = 1; i < n; i++)
                {
                    float fi = i / (float)(n - 1);
                    Vector3 vel = (p[i] - prev[i]) * 0.955f;
                    // 急に押されたとき（当たった・ダッシュ）に、板のようにはね上がらないよう速さをおさえる
                    float vm = vel.magnitude;
                    if (vm > MaxSpeed * H) vel *= MaxSpeed * H / vm;
                    Vector3 target = a + rd * seg * i;
                    Vector3 f = new Vector3(0f, -9.8f * 0.55f + Lift, 0f);
                    f += (target - p[i]) * (stiff * (1f - 0.55f * fi));
                    // ゆらぎ（はためき）
                    float sp = vel.magnitude / H;
                    float fl = Mathf.Sin(time * 11f + i * 0.9f) * (0.6f + Mathf.Min(sp, 12f) * 0.35f + Lift * 0.08f);
                    f += side * (fl * fi);
                    prev[i] = p[i];
                    p[i] += vel + f * (H * H);
                    // 付けねより高く上がりすぎない（ためで浮くときはゆるめる）・床より下へ行かない
                    float top = a.y + 0.12f + Lift * 0.03f;
                    if (p[i].y > top) p[i].y += (top - p[i].y) * 0.35f;
                    if (p[i].y < 0.03f) p[i].y = 0.03f;
                }
                // 長さをそろえる（先へ順に）。体に入ったら外へ出す
                for (int i = 1; i < n; i++)
                {
                    Vector3 d = p[i] - p[i - 1];
                    float l = d.magnitude;
                    if (l > 1e-6f) p[i] = p[i - 1] + d * (seg / l);
                    if (body != null)
                    {
                        Vector3 bl = body.InverseTransformPoint(space.TransformPoint(p[i]));
                        if (bl.y > bodyY0 && bl.y < bodyY1)
                        {
                            float rr = Mathf.Sqrt(bl.x * bl.x + bl.z * bl.z);
                            if (rr < bodyR && rr > 1e-4f)
                            {
                                bl.x *= bodyR / rr;
                                bl.z *= bodyR / rr;
                                p[i] = space.InverseTransformPoint(body.TransformPoint(bl));
                            }
                        }
                    }
                }
            }
            BuildMesh(side);
        }

        private void BuildMesh(Vector3 sideRef)
        {
            float hw = width * 0.5f, ht = thick * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = (p[Mathf.Min(n - 1, i + 1)] - p[Mathf.Max(0, i - 1)]);
                if (dir.sqrMagnitude < 1e-10f) dir = Vector3.down;
                dir.Normalize();
                Vector3 s = sideRef - dir * Vector3.Dot(sideRef, dir);
                if (s.sqrMagnitude < 1e-8f) s = Vector3.Cross(dir, Vector3.forward);
                s.Normalize();
                Vector3 nn = Vector3.Cross(dir, s);
                // 先ほど少し細く
                float w = hw * (1f - 0.15f * i / (n - 1));
                Vector3 fl = p[i] - s * w + nn * ht, fr = p[i] + s * w + nn * ht;
                Vector3 bl = p[i] - s * w - nn * ht, br = p[i] + s * w - nn * ht;
                int k = i * 8;
                verts[k + 0] = fl; verts[k + 1] = fr; verts[k + 2] = bl; verts[k + 3] = br;
                verts[k + 4] = br; verts[k + 5] = fr; verts[k + 6] = fl; verts[k + 7] = bl;
                norms[k + 0] = nn; norms[k + 1] = nn; norms[k + 2] = -nn; norms[k + 3] = -nn;
                norms[k + 4] = s; norms[k + 5] = s; norms[k + 6] = -s; norms[k + 7] = -s;
                Vector4 tf = new Vector4(s.x, s.y, s.z, -1f), tb = new Vector4(s.x, s.y, s.z, 1f);
                tans[k + 0] = tf; tans[k + 1] = tf; tans[k + 2] = tb; tans[k + 3] = tb;
                Vector4 te = new Vector4(nn.x, nn.y, nn.z, 1f);
                tans[k + 4] = te; tans[k + 5] = te; tans[k + 6] = te; tans[k + 7] = te;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tans;
            mesh.RecalculateBounds();
        }
    }
}
