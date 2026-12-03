using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>
    /// まわりの教室（床板・壁・腰板・窓・カーテン・前と後ろの黒板・時計・戸・掲示板・後ろに寄せた机といす・窓の外）。
    /// 掃除の時間のように机を後ろに寄せ、床に大きな黒板を置いた、という場面。
    /// 向き：+X が窓（午後の日ざしが入る）、+Z が前の黒板、-Z が後ろ（机）、-X が廊下（戸）。
    /// 動かないので、できたあとで材質ごとに1つにまとめる（StageMesh.Combine）。
    /// </summary>
    public static class Classroom
    {
        private const float W = ViewConfig.ROOM_HALF;
        private const float H = ViewConfig.ROOM_H;
        private const float FY = -ViewConfig.BOARD_THICK; // 教室の床の上の面

        public static Transform Build(Transform parent, StageKit kit)
        {
            Transform root = new GameObject("Classroom").transform;
            root.SetParent(parent, false);
            float tile = ViewConfig.WOOD_TILE;

            // 床と天井
            Box(root, "Floor", new Vector3(2f * W + 2f, 0.4f, 2f * W + 2f), new Vector3(0f, FY - 0.2f, 0f), 0f, kit.Floor, tile, false);
            Box(root, "Ceiling", new Vector3(2f * W + 2f, 1f, 2f * W + 2f), new Vector3(0f, H + 0.5f, 0f), 0f, kit.Ceiling, 24f, false);

            // 壁（窓の壁は影を落とす。ほかは日の光の後ろなので影なし）
            float wh = H - FY;
            Box(root, "WallFront", new Vector3(2f * W + 2f, wh, 1f), new Vector3(0f, FY + wh / 2f, W + 0.5f), 0f, kit.Plaster, 12f, false);
            Box(root, "WallBack", new Vector3(2f * W + 2f, wh, 1f), new Vector3(0f, FY + wh / 2f, -W - 0.5f), 0f, kit.Plaster, 12f, false);
            Box(root, "WallHall", new Vector3(1f, wh, 2f * W + 2f), new Vector3(-W - 0.5f, FY + wh / 2f, 0f), 0f, kit.Plaster, 12f, false);
            WindowWall(root, kit);

            // 腰板（下の木の板）・上の横木・はば木
            float pz = ViewConfig.WOOD_TILE;
            Wainscot(root, kit, new Vector3(0f, 0f, W), 0f, 2f * W, 10f, pz);
            Wainscot(root, kit, new Vector3(0f, 0f, -W), 180f, 2f * W, 10f, pz);
            Wainscot(root, kit, new Vector3(-W, 0f, 0f), -90f, 2f * W, 10f, pz);
            Wainscot(root, kit, new Vector3(W, 0f, 0f), 90f, 2f * W, ViewConfig.WINDOW_SILL - FY - 0.6f, pz);

            FrontBoard(root, kit);
            BackBoard(root, kit);
            HallSide(root, kit);
            Clock(root, kit, new Vector3(0f, ViewConfig.FRONT_BOARD_Y + ViewConfig.FRONT_BOARD_H + 6f, W - 0.35f));
            Desks(root, kit);
            // 教卓（前の黒板の前）
            Box(root, "TeacherDesk", new Vector3(13f, 9.5f, 6f), new Vector3(0f, FY + 4.75f, W - 7f), 0f, kit.Panel, tile, true);
            Box(root, "TeacherDeskTop", new Vector3(13.6f, 0.45f, 6.6f), new Vector3(0f, FY + 9.7f, W - 7f), 0f, kit.Laminate, tile, true);

            StageMesh.Combine(root, "Room");
            Sky(root);
            Shafts(root);
            return root;
        }

        private static GameObject Box(Transform p, string name, Vector3 size, Vector3 pos, float yaw, Material m, float tile, bool shadow)
        {
            return StageMesh.Add(p, name, StageMesh.Box(size, tile), m, pos, Quaternion.Euler(0f, yaw, 0f), shadow, true);
        }

        /// <summary>腰板。pos は壁の内側の線の中心、yaw は部屋の中から壁を見る向き（0 = +Z の壁）</summary>
        private static void Wainscot(Transform root, StageKit kit, Vector3 pos, float yaw, float len, float height, float tile)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 inward = q * Vector3.back; // 部屋の中へ
            Vector3 b = pos + Vector3.up * FY;
            StageMesh.Add(root, "Wainscot", StageMesh.Box(new Vector3(len, height, 0.35f), tile), kit.Panel, b + Vector3.up * (height / 2f) + inward * 0.17f, q, false, true);
            StageMesh.Add(root, "Rail", StageMesh.Box(new Vector3(len, 0.35f, 0.8f), tile), kit.FrameWood, b + Vector3.up * (height + 0.17f) + inward * 0.4f, q, false, true);
            StageMesh.Add(root, "Skirting", StageMesh.Box(new Vector3(len, 0.9f, 0.6f), tile), kit.Dark, b + Vector3.up * 0.45f + inward * 0.3f, q, false, true);
        }

        /// <summary>窓の壁（+X）。窓わくの柱と横木が床に影を落とす（午後の日ざしの窓の形）</summary>
        private static void WindowWall(Transform root, StageKit kit)
        {
            float sill = ViewConfig.WINDOW_SILL, top = ViewConfig.WINDOW_TOP, wz = ViewConfig.WINDOW_Z;
            float x = W + 0.5f;
            float d = 2f * W + 2f;
            Box(root, "WinLow", new Vector3(1f, sill - FY, d), new Vector3(x, FY + (sill - FY) / 2f, 0f), 0f, kit.Plaster, 12f, true);
            // 窓より上の壁と横木は影を落とさない（闘技場に太い横の影がかからないように）
            Box(root, "WinHigh", new Vector3(1f, H - top, d), new Vector3(x, top + (H - top) / 2f, 0f), 0f, kit.Plaster, 12f, false);
            float endW = W + 1f - wz;
            Box(root, "WinEndA", new Vector3(1f, top - sill, endW), new Vector3(x, (top + sill) / 2f, wz + endW / 2f), 0f, kit.Plaster, 12f, true);
            Box(root, "WinEndB", new Vector3(1f, top - sill, endW), new Vector3(x, (top + sill) / 2f, -wz - endW / 2f), 0f, kit.Plaster, 12f, true);
            // 窓台
            Box(root, "Sill", new Vector3(2.2f, 0.45f, 2f * wz + 1f), new Vector3(W - 0.6f, sill + 0.2f, 0f), 0f, kit.Panel, ViewConfig.WOOD_TILE, true);
            // わく：太い柱・細い（引き違いの合わせ目）・横木
            float step = ViewConfig.WINDOW_STEP;
            int bays = Mathf.RoundToInt(2f * wz / step);
            for (int i = 0; i <= bays; i++)
            {
                float z = -wz + i * step;
                AluBar(root, kit, new Vector3(0.9f, top - sill, 0.7f), new Vector3(W + 0.25f, (top + sill) / 2f, z));
                if (i < bays) // 引き違いの合わせ目（細いので影は落とさない。床の影の筋を減らす）
                    AluBar(root, kit, new Vector3(0.7f, top - sill - 9f, 0.28f), new Vector3(W + 0.35f, sill + (top - sill - 9f) / 2f, z + step / 2f), false);
            }
            float midY = top - 9f; // 上の小窓（欄間）との境
            AluBar(root, kit, new Vector3(0.9f, 0.6f, 2f * wz), new Vector3(W + 0.25f, sill + 0.3f, 0f));
            AluBar(root, kit, new Vector3(0.9f, 0.7f, 2f * wz), new Vector3(W + 0.25f, midY, 0f), false);
            AluBar(root, kit, new Vector3(0.9f, 0.6f, 2f * wz), new Vector3(W + 0.25f, top - 0.3f, 0f), false);
            // カーテン（両はしにまとめてある）
            Curtain(root, kit, new Vector3(W - 1.2f, sill + 0.6f, wz - 2.2f), 4.2f, top - sill + 1.5f);
            Curtain(root, kit, new Vector3(W - 1.2f, sill + 0.6f, -wz + 2.2f), 4.2f, top - sill + 1.5f);
            Curtain(root, kit, new Vector3(W - 1.2f, sill + 0.6f, 0f), 2.6f, top - sill + 1.5f);
        }

        private static void AluBar(Transform root, StageKit kit, Vector3 size, Vector3 pos, bool shadow = true)
        {
            StageMesh.Add(root, "WinFrame", StageMesh.Box(size, 4f), kit.Alu, pos, Quaternion.identity, shadow, true);
        }

        /// <summary>まとめたカーテン（ひだのある板。z にそってひだ、部屋の中（-X）に向く）</summary>
        private static void Curtain(Transform root, StageKit kit, Vector3 basePos, float width, float height)
        {
            int folds = Mathf.Max(2, Mathf.RoundToInt(width * 0.9f));
            int seg = folds * 6;
            var v = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float f = i / (float)seg;
                float a = f * folds * Mathf.PI * 2f;
                float z = (f - 0.5f) * width;
                float dx = -Mathf.Sin(a) * 0.45f;
                Vector3 nrm = new Vector3(-1f, 0f, -Mathf.Cos(a) * 0.45f * folds * Mathf.PI * 2f / width).normalized;
                for (int k = 0; k <= 1; k++)
                {
                    float y = k * height;
                    v.Add(new Vector3(dx, y, z)); n.Add(nrm); uv.Add(new Vector2(f * width / 6f, y / 6f));
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, e = a + 3;
                // -X 向きが表（部屋の中から見て z が右）
                t.Add(a); t.Add(b); t.Add(c);
                t.Add(b); t.Add(e); t.Add(c);
            }
            Mesh m = new Mesh { name = "Curtain" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            GameObject go = StageMesh.Add(root, "Curtain", m, kit.Curtain, basePos, Quaternion.identity, true, true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
        }

        /// <summary>前の黒板（+Z の壁）。字は Web 版の遠くの壁の字（こくばん・起立・礼・がんばろう など）</summary>
        private static void FrontBoard(Transform root, StageKit kit)
        {
            float bw = ViewConfig.FRONT_BOARD_W, bh = ViewConfig.FRONT_BOARD_H, by = ViewConfig.FRONT_BOARD_Y;
            var sp = new SlateSpec { W = 2048, H = 576, UnitsW = bw, UnitsH = bh, Seed = 21, Base = Prim.Hex(ViewConfig.C_BOARD), SwipeGroups = 10, SwipeStrength = 1.1f, MakeNormal = false };
            float sx = sp.W / bw; // 1 あたりのピクセル
            Color chalk = Prim.Hex(ViewConfig.C_CHALK), yel = Prim.Hex(ViewConfig.C_P1), pink = Prim.Hex(ViewConfig.C_P2);
            void Note(string s, float x, float y, float size, float rot, float a, Color c)
            {
                sp.Notes.Add(new ChalkText(s, x * sx, y * sx, size * sx, rot, a, c));
            }
            Note("こくばん", 9f, 12.6f, 2.8f, 0.02f, 0.62f, chalk);
            Note("起立・礼", 25f, 13.2f, 2.4f, -0.015f, 0.55f, chalk);
            Note("がんばろう", 42f, 12.4f, 2.6f, 0.03f, 0.6f, yel);
            Note("けんか禁止", 12f, 6.0f, 2.0f, -0.03f, 0.5f, pink);
            Note("1-2", 3.2f, 3.0f, 1.7f, 0f, 0.5f, chalk);
            Note("Σ", 29f, 7.0f, 3.0f, 0.05f, 0.45f, chalk);
            Note("π", 34f, 4.4f, 2.4f, -0.08f, 0.45f, chalk);
            Note("x² + y² = r²", 44f, 6.4f, 1.8f, 0.02f, 0.5f, chalk);
            Note("下校は5時", 22f, 2.8f, 1.5f, 0.0f, 0.45f, chalk);
            Note("12月3日（木）", 55.2f, 14.2f, 1.2f, 0f, 0.55f, chalk);
            Note("日直", 56.5f, 11.8f, 1.2f, 0f, 0.55f, chalk);
            StageTex.Slate(sp, out Texture2D tex, out _);
            Material m = Prim.NewPbr(Color.white, 1f, 0f, tex);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            Vector3 c = new Vector3(0f, by + bh / 2f, W - 0.3f);
            StageMesh.Add(root, "FrontBoard", StageMesh.WallQuad(bw, bh), m, c, Quaternion.identity, false, true);
            BoardFrame(root, kit, c, bw, bh, 0f);
            // チョーク置き（アルミの受け）とチョーク・黒板消し
            StageMesh.Add(root, "Tray", StageMesh.Box(new Vector3(bw, 0.25f, 1.7f), 4f), kit.Alu, new Vector3(0f, by - 0.35f, W - 1.1f), Quaternion.identity, true, true);
            StageMesh.Add(root, "TrayLip", StageMesh.Box(new Vector3(bw, 0.5f, 0.15f), 4f), kit.Alu, new Vector3(0f, by - 0.15f, W - 1.95f), Quaternion.identity, true, true);
            uint[] cols = { ViewConfig.C_CHALK, ViewConfig.C_CHALK, ViewConfig.C_P1, ViewConfig.C_P2, ViewConfig.C_POST_BLUE };
            var rnd = new System.Random(5);
            for (int i = 0; i < 7; i++)
            {
                float x = -bw / 2f + 6f + i * 3.1f + (float)rnd.NextDouble();
                float len = 0.6f + (float)rnd.NextDouble() * 0.6f;
                Mesh cm = kit.ChalkMesh(0.2f, len);
                Quaternion q = Quaternion.Euler(0f, 90f + (float)rnd.NextDouble() * 30f - 15f, 90f);
                StageMesh.Add(root, "TrayChalk", cm, kit.Chalk(cols[i % cols.Length]), new Vector3(x, by - 0.03f, W - 1.0f), q, true, true);
            }
            Eraser(root, kit, new Vector3(bw / 2f - 8f, by - 0.22f, W - 1.05f), 4f);
            Eraser(root, kit, new Vector3(-bw / 2f + 2.5f, by - 0.22f, W - 1.05f), -7f);
        }

        /// <summary>黒板消し（フェルトが下、上は紺）。pos はフェルトの下の面</summary>
        public static void Eraser(Transform root, StageKit kit, Vector3 pos, float yaw)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            StageMesh.Add(root, "EraserFelt", StageMesh.Box(new Vector3(1.55f, 0.22f, 0.62f), 1f), kit.Felt, pos + Vector3.up * 0.11f, q, true, true);
            StageMesh.Add(root, "EraserTop", StageMesh.Box(new Vector3(1.5f, 0.26f, 0.56f), 1f), kit.EraserTop, pos + Vector3.up * 0.35f, q, true, true);
        }

        private static void BoardFrame(Transform root, StageKit kit, Vector3 c, float bw, float bh, float yaw)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = q * Vector3.right, inward = q * Vector3.back;
            float t = 0.6f, dep = 0.5f;
            StageMesh.Add(root, "BoardFrame", StageMesh.Box(new Vector3(bw + 2f * t, t, dep), 4f), kit.Alu, c + Vector3.up * (bh / 2f + t / 2f) + inward * 0.1f, q, false, true);
            StageMesh.Add(root, "BoardFrame", StageMesh.Box(new Vector3(bw + 2f * t, t, dep), 4f), kit.Alu, c - Vector3.up * (bh / 2f + t / 2f) + inward * 0.1f, q, false, true);
            StageMesh.Add(root, "BoardFrame", StageMesh.Box(new Vector3(t, bh, dep), 4f), kit.Alu, c + right * (bw / 2f + t / 2f) + inward * 0.1f, q, false, true);
            StageMesh.Add(root, "BoardFrame", StageMesh.Box(new Vector3(t, bh, dep), 4f), kit.Alu, c - right * (bw / 2f + t / 2f) + inward * 0.1f, q, false, true);
        }

        /// <summary>後ろの黒板（-Z の壁）</summary>
        private static void BackBoard(Transform root, StageKit kit)
        {
            float bw = ViewConfig.BACK_BOARD_W, bh = ViewConfig.BACK_BOARD_H, by = ViewConfig.BACK_BOARD_Y;
            var sp = new SlateSpec { W = 1024, H = 320, UnitsW = bw, UnitsH = bh, Seed = 33, Base = Prim.Hex(ViewConfig.C_WALL), SwipeGroups = 6, MakeNormal = false };
            float sx = sp.W / bw;
            Color chalk = Prim.Hex(ViewConfig.C_CHALK), yel = Prim.Hex(ViewConfig.C_P1), blue = Prim.Hex(ViewConfig.C_POST_BLUE);
            sp.Notes.Add(new ChalkText("がんばろう", 12f * sx, 7.5f * sx, 3.2f * sx, 0.03f, 0.6f, yel));
            sp.Notes.Add(new ChalkText("下校は5時", 29f * sx, 8.2f * sx, 2.2f * sx, -0.02f, 0.5f, chalk));
            sp.Notes.Add(new ChalkText("けんか禁止", 28f * sx, 3.6f * sx, 2.0f * sx, 0.02f, 0.45f, blue));
            sp.Notes.Add(new ChalkText("6 × 7 = 42", 9f * sx, 2.6f * sx, 1.6f * sx, -0.04f, 0.4f, chalk));
            StageTex.Slate(sp, out Texture2D tex, out _);
            Material m = Prim.NewPbr(Color.white, 1f, 0f, tex);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            Vector3 c = new Vector3(0f, by + bh / 2f, -W + 0.3f);
            StageMesh.Add(root, "BackBoard", StageMesh.WallQuad(bw, bh), m, c, Quaternion.Euler(0f, 180f, 0f), false, true);
            BoardFrame(root, kit, c, bw, bh, 180f);
        }

        /// <summary>廊下の壁（-X）：引き戸2枚と掲示板</summary>
        private static void HallSide(Transform root, StageKit kit)
        {
            Material glass = Prim.NewPbr(new Color(0.55f, 0.6f, 0.62f), 0.92f, 0f, null, null, new Color(0.35f, 0.36f, 0.36f));
            foreach (float z in new[] { 30f, -30f })
            {
                Box(root, "DoorFrame", new Vector3(0.7f, 25f, 13f), new Vector3(-W + 0.2f, FY + 12.5f, z), 0f, kit.Dark, ViewConfig.WOOD_TILE, false);
                Box(root, "Door", new Vector3(0.6f, 24f, 11.8f), new Vector3(-W + 0.45f, FY + 12f, z), 0f, kit.Panel, ViewConfig.WOOD_TILE, false);
                Box(root, "DoorGlass", new Vector3(0.62f, 7f, 8f), new Vector3(-W + 0.46f, FY + 17.5f, z), 0f, glass, 4f, false);
            }
            // 掲示板（コルク）と貼り紙
            Material cork = StageKit.Lit(new Color(0.66f, 0.50f, 0.34f), 0.4f, kit.PlasterA, kit.PlasterN, 2f);
            Box(root, "Cork", new Vector3(0.3f, 11f, 30f), new Vector3(-W + 0.2f, 19f, 0f), 0f, cork, 6f, false);
            uint[] papers = { 0xfbf8ef, 0xfff3b0, 0xffd6e5, 0xd6ecff, 0xfbf8ef, 0xe2f5d8 };
            var rnd = new System.Random(8);
            for (int i = 0; i < 9; i++)
            {
                float z = -12f + (i % 5) * 6f + (float)rnd.NextDouble() * 1.2f;
                float y = 15.5f + (i / 5) * 5.6f + (float)rnd.NextDouble() * 0.8f;
                GameObject p = Box(root, "Paper", new Vector3(0.05f, 3.6f, 2.6f), new Vector3(-W + 0.4f, y, z), 0f, Prim.Pbr(Prim.Hex(papers[i % papers.Length]), 0.12f), 4f, false);
                p.transform.localRotation = Quaternion.Euler((float)rnd.NextDouble() * 6f - 3f, 0f, 0f);
            }
        }

        /// <summary>壁の時計（3時40分、放課後）。pos は文字盤の中心</summary>
        private static void Clock(Transform root, StageKit kit, Vector3 pos)
        {
            Quaternion face = Quaternion.Euler(-90f, 0f, 0f); // 円柱の軸を -Z（部屋の中）へ
            GameObject rim = Prim.Make(PrimitiveType.Cylinder, root, Prim.Pbr(new Color(0.18f, 0.18f, 0.2f), 0.5f, 0.2f), "ClockRim");
            rim.transform.localPosition = pos;
            rim.transform.localRotation = face;
            rim.transform.localScale = new Vector3(6.4f, 0.3f, 6.4f);
            GameObject dial = Prim.Make(PrimitiveType.Cylinder, root, Prim.Pbr(new Color(0.96f, 0.95f, 0.92f), 0.75f), "ClockFace");
            dial.transform.localPosition = pos + Vector3.back * 0.05f;
            dial.transform.localRotation = face;
            dial.transform.localScale = new Vector3(5.8f, 0.3f, 5.8f);
            Material ink = Prim.Pbr(new Color(0.08f, 0.08f, 0.09f), 0.4f);
            Vector3 front = pos + Vector3.back * 0.38f;
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                GameObject tick = Prim.Make(PrimitiveType.Cube, root, ink, "Tick");
                tick.transform.localPosition = front + d * 2.45f;
                tick.transform.localRotation = Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
                tick.transform.localScale = new Vector3(i % 3 == 0 ? 0.22f : 0.1f, 0.5f, 0.05f);
            }
            Hand(root, ink, front, (3f + 40f / 60f) / 12f * 360f, 1.5f, 0.22f);
            Hand(root, ink, front + Vector3.back * 0.03f, 40f / 60f * 360f, 2.25f, 0.14f);
        }

        private static void Hand(Transform root, Material m, Vector3 c, float deg, float len, float thick)
        {
            float a = deg * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            GameObject h = Prim.Make(PrimitiveType.Cube, root, m, "Hand");
            h.transform.localPosition = c + d * (len * 0.4f);
            h.transform.localRotation = Quaternion.Euler(0f, 0f, -deg);
            h.transform.localScale = new Vector3(thick, len * 1.1f, 0.05f);
        }

        /// <summary>後ろに寄せた机（2列）と、さかさまにのせたいす</summary>
        private static void Desks(Transform root, StageKit kit)
        {
            var rnd = new System.Random(12);
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = -21.5f + i * 8.6f + (float)rnd.NextDouble() * 0.6f - 0.3f;
                    float z = -W + 4.2f + row * 6.4f + (float)rnd.NextDouble() * 0.5f;
                    float yaw = (float)rnd.NextDouble() * 4f - 2f;
                    Desk(root, kit, new Vector3(x, FY, z), yaw);
                }
            }
        }

        private static void Desk(Transform root, StageKit kit, Vector3 basePos, float yaw)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float topY = 8.6f;
            Vector3 P(float x, float y, float z) => basePos + q * new Vector3(x, y, z);
            StageMesh.Add(root, "DeskTop", StageMesh.Box(new Vector3(8f, 0.32f, 5.4f), ViewConfig.WOOD_TILE), kit.Laminate, P(0f, topY, 0f), q, true, true);
            StageMesh.Add(root, "DeskTray", StageMesh.Box(new Vector3(7.2f, 1.3f, 4.6f), 4f), kit.Steel, P(0f, topY - 0.85f, 0.1f), q, true, true);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                    StageMesh.Add(root, "DeskLeg", StageMesh.Box(new Vector3(0.32f, topY, 0.32f), 4f), kit.Steel, P(sx * 3.6f, topY / 2f, sz * 2.3f), q, true, true);
                StageMesh.Add(root, "DeskBar", StageMesh.Box(new Vector3(0.22f, 0.22f, 4.6f), 4f), kit.Steel, P(sx * 3.6f, 1.4f, 0f), q, true, true);
            }
            // いす（さかさま。座面が机の上、脚が上）
            float sy = topY + 0.16f;
            StageMesh.Add(root, "ChairSeat", StageMesh.Box(new Vector3(4.6f, 0.3f, 4.3f), ViewConfig.WOOD_TILE), kit.Laminate, P(0f, sy + 0.15f, -0.2f), q, true, true);
            float legH = 5.4f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    StageMesh.Add(root, "ChairLeg", StageMesh.Box(new Vector3(0.28f, legH, 0.28f), 4f), kit.Steel, P(sx * 2.0f, sy + 0.3f + legH / 2f, -0.2f + sz * 1.85f), q, true, true);
            // 背もたれ（机のふちから下へたれる）
            StageMesh.Add(root, "ChairBack", StageMesh.Box(new Vector3(4.3f, 2.4f, 0.28f), ViewConfig.WOOD_TILE), kit.Laminate, P(0f, sy - 1.6f, -2.95f), q, true, true);
            StageMesh.Add(root, "ChairBackPipe", StageMesh.Box(new Vector3(0.24f, 4.2f, 0.24f), 4f), kit.Steel, P(-1.9f, sy - 1.6f, -2.85f), q, true, true);
            StageMesh.Add(root, "ChairBackPipe", StageMesh.Box(new Vector3(0.24f, 4.2f, 0.24f), 4f), kit.Steel, P(1.9f, sy - 1.6f, -2.85f), q, true, true);
        }

        /// <summary>窓の外（明るい空と遠くの木）。光るので霧も影もなし</summary>
        private static void Sky(Transform root)
        {
            Texture2D tex = StageTex.Sky(512, 256, 4);
            float g = ViewConfig.SKY_GLOW;
            Material m = Prim.NewUnlit(new Color(g, g, g * 0.98f, 1f), tex, false);
            StageMesh.Add(root, "Sky", StageMesh.WallQuad(320f, 120f), m, new Vector3(W + 40f, 22f, 0f), Quaternion.Euler(0f, 90f, 0f), false, false);
        }

        /// <summary>窓から差しこむ光の筋（うすい半透明の板を、日の光の向きに十字に並べる）</summary>
        private static void Shafts(Transform root)
        {
            if (ViewConfig.SHAFT_ALPHA <= 0f) return;
            Texture2D tex = StageTex.Shaft(64, 128);
            Color c = Prim.Hex(ViewConfig.C_SUN_REAL);
            c.a = ViewConfig.SHAFT_ALPHA;
            Material m = Prim.NewUnlit(c, tex, false, true);
            Transform group = new GameObject("Shafts").transform;
            group.SetParent(root, false);
            Vector3 toLight = StageRig.SunToLight();
            float len = 70f;
            float wz = ViewConfig.WINDOW_Z, step = ViewConfig.WINDOW_STEP;
            var rnd = new System.Random(3);
            for (int i = 0; i < 7; i++)
            {
                float z = -wz + step * (i + 0.5f);
                float y = ViewConfig.WINDOW_SILL + 6f + (float)rnd.NextDouble() * 20f;
                Vector3 start = new Vector3(W, y, z);
                Vector3 mid = start - toLight * (len * 0.5f);
                Quaternion along = Quaternion.FromToRotation(Vector3.up, toLight);
                for (int k = 0; k < 2; k++)
                {
                    Quaternion q = along * Quaternion.Euler(0f, 45f + k * 90f, 0f);
                    StageMesh.Add(group, "Shaft", StageMesh.WallQuad(5.5f, len), m, mid, q, false, false);
                }
            }
            StageMesh.Combine(group, "Shafts"); // 1回で描く
        }
    }
}
