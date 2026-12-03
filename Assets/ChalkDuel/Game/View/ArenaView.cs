using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.View.Stage;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 床（黒板）・闘技場の白線・柵・まわりの教室（JS: stage.js）。
    /// Unity 版は本物らしい見た目にした：教室の床に大きな黒板（石の板、木の枠）を置き、そのまわりにチョークを立てて柵にする。
    /// 黒板の絵（消し跡・うすい落書き・チョークの粉・置いたものの下のかげ）と、木・しっくい・チョークの絵は、はじめにその場で作る。
    /// 黒板の上の面は y = 0（平ら。色の跡はその上に別の板で描く）。
    /// NOTE: 床は JS と同じく一辺 FLOOR_SIZE の四角。遠くの壁は JS の円柱の黒板ではなく、ふつうの教室（前と後ろに黒板）にした。
    /// </summary>
    public sealed class ArenaView
    {
        public readonly Transform Root;
        private const float Half = ViewConfig.FLOOR_SIZE / 2f;

        public ArenaView(Transform parent)
        {
            float t0 = Time.realtimeSinceStartup;
            Root = new GameObject("Arena").transform;
            Root.SetParent(parent, false);
            StageKit kit = new StageKit();

            Transform board = new GameObject("Board").transform;
            board.SetParent(Root, false);
            uint[] colors = { ViewConfig.C_CHALK, ViewConfig.C_CHALK, ViewConfig.C_P1, ViewConfig.C_P2, ViewConfig.C_POST_BLUE };
            var dusts = new List<Dust>();
            var rnd = new System.Random(7);

            // チョークの柵（36本。色はチョーク・チョーク・p1・p2・水色のくり返し）。少しずつ長さがちがう（使いかけ）
            for (int i = 0; i < ViewConfig.POSTS; i++)
            {
                float a = i / (float)ViewConfig.POSTS * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * ViewConfig.POST_RING, z = Mathf.Sin(a) * ViewConfig.POST_RING;
                uint col = colors[i % colors.Length];
                float h = ViewConfig.POST_H * Mathf.Lerp(ViewConfig.POST_H_MIN, 1f, (float)rnd.NextDouble());
                h = Mathf.Round(h * 20f) / 20f; // 形を使い回すため 0.05 きざみ
                Quaternion q = Quaternion.Euler((float)rnd.NextDouble() * 3f - 1.5f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 3f - 1.5f);
                StageMesh.Add(board, "Post", kit.ChalkMesh(ViewConfig.POST_R, h), kit.Chalk(col), new Vector3(x, 0f, z), q);
                Color dc = Color.Lerp(Prim.Hex(col), Color.white, 0.35f);
                dusts.Add(new Dust { X = x + Half, Y = z + Half, R = 0.75f + (float)rnd.NextDouble() * 0.5f, Amount = 0.28f + (float)rnd.NextDouble() * 0.2f, Color = dc, AoR = 0.5f, Ao = 0.6f });
            }

            // 落ちているチョークのかけら（柵の外、黒板のふちとの間）
            for (int i = 0; i < 9; i++)
            {
                float a = (i + 0.37f + (float)rnd.NextDouble() * 0.3f) / 9f * Mathf.PI * 2f;
                float r = ViewConfig.POST_RING + 0.9f + (float)rnd.NextDouble() * 0.8f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float len = 0.35f + (float)rnd.NextDouble() * 0.5f;
                float yaw = (float)rnd.NextDouble() * 360f;
                uint col = colors[(i * 3 + 1) % colors.Length];
                float cr = ViewConfig.POST_R * 0.92f;
                // 横に寝かせる（長さの向き = yaw の向き）
                Quaternion q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -90f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                Vector3 p = new Vector3(x, cr, z) - dir * (len / 2f);
                StageMesh.Add(board, "ChalkPiece", kit.ChalkMesh(cr, len), kit.Chalk(col), p, q);
                // 寝かせたチョークの下のかげ（Unity の yaw は上から見て時計回り、絵の角度は左回り）
                dusts.Add(new Dust { X = x + Half, Y = z + Half, R = 0.9f, Amount = 0.25f, Color = Color.Lerp(Prim.Hex(col), Color.white, 0.4f), AoR = 0.32f, Ao = 0.55f, AoAngle = -yaw * Mathf.Deg2Rad, AoLen = len });
            }

            // 枠のきわのかげと、下のふち（チョーク置きの側）にたまった粉
            dusts.Add(new Dust { X = Half, Y = 0f, AoR = 0.7f, Ao = 0.35f, AoLen = ViewConfig.FLOOR_SIZE });
            dusts.Add(new Dust { X = Half, Y = ViewConfig.FLOOR_SIZE, AoR = 0.7f, Ao = 0.35f, AoLen = ViewConfig.FLOOR_SIZE });
            dusts.Add(new Dust { X = 0f, Y = Half, AoR = 0.7f, Ao = 0.35f, AoAngle = Mathf.PI / 2f, AoLen = ViewConfig.FLOOR_SIZE });
            dusts.Add(new Dust { X = ViewConfig.FLOOR_SIZE, Y = Half, AoR = 0.7f, Ao = 0.35f, AoAngle = Mathf.PI / 2f, AoLen = ViewConfig.FLOOR_SIZE });
            for (int i = 0; i < 22; i++)
                dusts.Add(new Dust { X = (float)rnd.NextDouble() * ViewConfig.FLOOR_SIZE, Y = (float)rnd.NextDouble() * 0.9f, R = 0.8f + (float)rnd.NextDouble() * 1.4f, Amount = 0.25f + (float)rnd.NextDouble() * 0.25f, Color = new Color(0.9f, 0.9f, 0.86f) });

            // 黒板の面（落書きは Web 版と同じ10個。闘技場の中にうすく）
            var sp = new SlateSpec { W = 1024, H = 1024, UnitsW = ViewConfig.FLOOR_SIZE, UnitsH = ViewConfig.FLOOR_SIZE, Seed = 2, Base = Prim.Hex(ViewConfig.C_BOARD), SwipeGroups = 16, Dusts = dusts };
            string[] notes = { "1 + 1 = 2", "x² + y² = r²", "今日の日直", "あいうえお", "E = mc²", "宿題 p.42", "3.14159…", "静かに！", "△ABC ≡ △DEF", "6 × 7 = 42" };
            float ppu = sp.W / ViewConfig.FLOOR_SIZE;
            Color chalkC = Prim.Hex(ViewConfig.C_CHALK);
            for (int i = 0; i < notes.Length; i++)
            {
                float a = i / (float)notes.Length * Mathf.PI * 2f;
                float r = 0.33f * ViewConfig.FLOOR_SIZE;
                float size = (0.85f + (float)rnd.NextDouble() * 0.35f) * ppu;
                sp.Notes.Add(new ChalkText(notes[i], (Half + Mathf.Cos(a) * r) * ppu, (Half + Mathf.Sin(a) * r) * ppu, size, a - Mathf.PI / 2f, 0.26f, chalkC));
            }
            StageTex.Slate(sp, out Texture2D slateA, out Texture2D slateN);
            Material slate = StageKit.Lit(Color.white, 1f, slateA, slateN, 0.35f);
            StageMesh.Add(board, "Slate", StageMesh.FlatQuad(ViewConfig.FLOOR_SIZE, ViewConfig.FLOOR_SIZE, 4), slate, Vector3.zero, Quaternion.identity, false, true);

            // 木の枠（上が黒板の面より FRAME_UP 高い。下は教室の床まで）
            float fw = ViewConfig.FRAME_W, fh = ViewConfig.FRAME_UP + ViewConfig.BOARD_THICK, fy = ViewConfig.FRAME_UP - fh / 2f;
            float flen = ViewConfig.FLOOR_SIZE + 2f * fw;
            for (int s = 0; s < 4; s++)
            {
                float yaw = s * 90f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 pos = q * new Vector3(0f, fy, Half + fw / 2f);
                StageMesh.Add(board, "Frame", StageMesh.Box(new Vector3(flen, fh, fw), ViewConfig.WOOD_TILE), kit.FrameWood, pos, q);
            }
            // チョーク置き（-Z の側、教室の床の上）と、のせたチョーク・黒板消し
            float trayZ = -(Half + fw + 0.75f), floorY = -ViewConfig.BOARD_THICK;
            StageMesh.Add(board, "Tray", StageMesh.Box(new Vector3(24f, 0.14f, 1.5f), ViewConfig.WOOD_TILE), kit.FrameWood, new Vector3(0f, floorY + 0.07f, trayZ), Quaternion.identity);
            StageMesh.Add(board, "TrayLip", StageMesh.Box(new Vector3(24f, 0.32f, 0.14f), ViewConfig.WOOD_TILE), kit.FrameWood, new Vector3(0f, floorY + 0.16f, trayZ - 0.68f), Quaternion.identity);
            for (int i = 0; i < 6; i++)
            {
                float len = 0.5f + (float)rnd.NextDouble() * 0.6f;
                float cr = ViewConfig.POST_R * 0.92f;
                float x = -9f + i * 2.3f + (float)rnd.NextDouble() * 0.8f;
                float yaw = (float)rnd.NextDouble() * 24f - 12f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -90f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                StageMesh.Add(board, "TrayChalk", kit.ChalkMesh(cr, len), kit.Chalk(colors[(i + 2) % colors.Length]), new Vector3(x, floorY + 0.14f + cr, trayZ + 0.1f) - dir * (len / 2f), q);
            }
            Classroom.Eraser(board, kit, new Vector3(7.5f, floorY + 0.14f, trayZ + 0.05f), 6f);
            Classroom.Eraser(board, kit, new Vector3(Half + fw + 3.2f, floorY, Half - 4f), 71f);

            // 闘技場の白線（半径 R）とまん中の小さい輪・横線。チョークで引いた帯（ふちがかすれる）。影を受ける
            float ly = 0.004f;
            AddLine(board, kit, StageMesh.RingStrip(Rules.R, ViewConfig.ARENA_LINE_W, 256, 2.4f, 0.05f, 3), ly);
            AddLine(board, kit, StageMesh.RingStrip(ViewConfig.CENTER_RING_R, ViewConfig.CENTER_LINE_W, 96, 2.0f, 0.03f, 8), ly);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 a = new Vector3(sx * ViewConfig.CENTER_LINE_FROM, 0f, 0f), b = new Vector3(sx * ViewConfig.CENTER_LINE_TO, 0f, 0.06f * sx);
                AddLine(board, kit, StageMesh.LineStrip(a, b, ViewConfig.CENTER_LINE_W, 2.0f), ly);
            }
            StageMesh.Combine(board, "Board");

            Classroom.Build(Root, kit);
            Probe();
            Debug.Log("[ChalkDuel] 舞台を作った（" + Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f) + " ms）");
        }

        private static void AddLine(Transform p, StageKit kit, Mesh m, float y)
        {
            StageMesh.Add(p, "ChalkLine", m, kit.ChalkLine, new Vector3(0f, y, 0f), Quaternion.identity, false, true);
        }

        /// <summary>
        /// 部屋の映りこみ（床板のつや・アルミ・チョークの線）。はじめに1回だけ部屋を写す（毎コマは写さない）。
        /// 箱の形に合わせて映す（URP の box projection）
        /// </summary>
        private void Probe()
        {
            GameObject go = new GameObject("RoomReflection");
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(0f, 9f, 0f);
            ReflectionProbe rp = go.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            rp.resolution = 128;
            rp.hdr = true;
            rp.boxProjection = true;
            float w = ViewConfig.ROOM_HALF * 2f, h = ViewConfig.ROOM_H + ViewConfig.BOARD_THICK;
            rp.size = new Vector3(w, h, w);
            rp.center = new Vector3(0f, h / 2f - ViewConfig.BOARD_THICK - 9f, 0f);
            rp.nearClipPlane = 0.3f;
            rp.farClipPlane = 200f;
            rp.clearFlags = ReflectionProbeClearFlags.SolidColor;
            rp.backgroundColor = Prim.Hex(ViewConfig.C_ROOM_FOG);
            rp.intensity = 1f;
            rp.RenderProbe();
        }
    }
}
