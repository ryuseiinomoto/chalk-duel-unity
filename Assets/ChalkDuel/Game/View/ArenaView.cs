using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 床（黒板）・闘技場の白線・柵・まわりの床・遠くの壁（JS: stage.js）。
    /// NOTE: 床は JS の四角い板ではなく同じ大きさの円にした。床の落書きの文字・壁の文字・チョークの跡（splat）は作っていない（見た目だけなので後回し）。
    /// </summary>
    public sealed class ArenaView
    {
        public readonly Transform Root;

        public ArenaView(Transform parent)
        {
            Root = new GameObject("Arena").transform;
            Root.SetParent(parent, false);

            // 黒板の床（JS は一辺 FLOOR_SIZE の四角。ここでは同じ大きさの円にする）
            float half = ViewConfig.FLOOR_SIZE / 2f;
            GameObject board = Prim.Make(PrimitiveType.Cylinder, Root, Prim.Hex(ViewConfig.C_BOARD), "Board");
            board.transform.localScale = new Vector3(half * 2f, 0.01f, half * 2f); // 高さは見た目だけ
            board.transform.localPosition = new Vector3(0f, -0.01f, 0f);           // 上の面が y = 0 になる

            // まわりの床（教室の床）。JS は外の半径 80 の輪
            GameObject outer = Prim.Make(PrimitiveType.Cylinder, Root, Prim.Hex(ViewConfig.C_OUTER), "OuterFloor");
            outer.transform.localScale = new Vector3(ViewConfig.WALL_R * 2f, 0.01f, ViewConfig.WALL_R * 2f);
            outer.transform.localPosition = new Vector3(0f, -0.03f, 0f);

            // 闘技場の白線（半径 R）とまん中の小さい輪。半透明のかわりに黒板の色とまぜる
            Color line = Prim.Mix(ViewConfig.C_BOARD, ViewConfig.C_CHALK, ViewConfig.ARENA_LINE_ALPHA);
            Transform ring = Prim.Ring(Root, "ArenaLine", Rules.R, 0.12f, 96, line, 0);           // 太さと数は見た目だけ
            ring.localPosition = new Vector3(0f, 0.005f, 0f);
            Transform center = Prim.Ring(Root, "CenterRing", ViewConfig.CENTER_RING_R, 0.08f, 32, line, 0); // 太さと数は見た目だけ
            center.localPosition = new Vector3(0f, 0.005f, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                GameObject l = Prim.Make(PrimitiveType.Cube, Root, line, "CenterLine");
                Prim.PlaceBeam(l.transform,
                    new Vector3(sx * ViewConfig.CENTER_LINE_FROM, 0.005f, 0f),
                    new Vector3(sx * ViewConfig.CENTER_LINE_TO, 0.005f, 0f), 0.08f); // 太さは見た目だけ
                l.transform.localScale = new Vector3(0.08f, 0.01f, l.transform.localScale.z);
            }

            // チョーク置きの柵（36本、色はチョーク・チョーク・p1・p2・水色のくり返し）
            uint[] colors = { ViewConfig.C_CHALK, ViewConfig.C_CHALK, ViewConfig.C_P1, ViewConfig.C_P2, ViewConfig.C_POST_BLUE };
            for (int i = 0; i < ViewConfig.POSTS; i++)
            {
                float a = i / (float)ViewConfig.POSTS * Mathf.PI * 2f;
                GameObject p = Prim.Make(PrimitiveType.Cylinder, Root, Prim.Hex(colors[i % colors.Length]), "Post");
                p.transform.localScale = new Vector3(ViewConfig.POST_R * 2f, ViewConfig.POST_H / 2f, ViewConfig.POST_R * 2f);
                p.transform.localPosition = new Vector3(Mathf.Cos(a) * ViewConfig.POST_RING, ViewConfig.POST_H / 2f, Mathf.Sin(a) * ViewConfig.POST_RING);
            }

            // 遠くの大きな黒板の壁（JS は内側から見る円柱。ここでは板を円に並べる）
            const int panels = 48; // JS の CylinderGeometry の分け方と同じ数
            float w = 2f * Mathf.PI * ViewConfig.WALL_R / panels * 1.02f;
            Color wallColor = Prim.Hex(ViewConfig.C_WALL);
            for (int i = 0; i < panels; i++)
            {
                float a = (i + 0.5f) / panels * Mathf.PI * 2f;
                GameObject p = Prim.Make(PrimitiveType.Cube, Root, wallColor, "Wall");
                p.transform.localPosition = new Vector3(Mathf.Cos(a) * ViewConfig.WALL_R, ViewConfig.WALL_Y, Mathf.Sin(a) * ViewConfig.WALL_R);
                p.transform.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a)));
                p.transform.localScale = new Vector3(w, ViewConfig.WALL_H, 0.3f); // 厚さは見た目だけ
            }
        }
    }
}
