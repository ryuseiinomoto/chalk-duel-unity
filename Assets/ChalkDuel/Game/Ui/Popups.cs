using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.View;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>キャラの上に浮かぶ文字（JS: effects.js の popups）。本当の時間で上がって消える</summary>
    public sealed class Popups
    {
        public struct Item
        {
            public Vector3 P;
            public string Text;
            public Color Color;
            public float Life;
            public float Size;
        }

        public readonly List<Item> Items = new List<Item>();

        public void Add(Vector3 p, string text, Color color, float life, float size)
        {
            Item it = new Item();
            it.P = p;
            it.Text = text;
            it.Color = color;
            it.Life = life;
            it.Size = size;
            Items.Add(it);
        }

        /// <summary>JS: update のはじめ（p.p.y += 1.2 * rawDt; p.life -= rawDt）</summary>
        public void Update(float rawDt)
        {
            int n = 0;
            for (int i = 0; i < Items.Count; i++)
            {
                Item it = Items[i];
                it.P.y += ViewConfig.POPUP_RISE * rawDt;
                it.Life -= rawDt;
                if (it.Life <= 0f) continue;
                Items[n++] = it;
            }
            Items.RemoveRange(n, Items.Count - n);
        }

        /// <summary>
        /// 文字の濃さ（JS: drawUI の globalAlpha = Math.min(1, pp.life * 2)。最後の 0.5 秒で消える）。
        /// 文字の大きさは size * s、ふちどり・かげはない（JS の txt のまま）。描くのは GameGui
        /// </summary>
        public static float Alpha(float life)
        {
            return Mathf.Clamp01(life * 2f);
        }

        public void Clear()
        {
            Items.Clear();
        }

        /// <summary>文字の色（JS: CSS の色）</summary>
        public static Color ColorOf(PopupColor c)
        {
            switch (c)
            {
                case PopupColor.Dim: return Prim.Hex(ViewConfig.C_CHALK, ViewConfig.DIM_ALPHA);
                case PopupColor.P1: return Prim.Hex(ViewConfig.C_P1, 1f);
                case PopupColor.P2: return Prim.Hex(ViewConfig.C_P2, 1f);
                case PopupColor.Shield: return Prim.Hex(ViewConfig.C_SHIELD, 1f);
                case PopupColor.Bolt: return Prim.Hex(ViewConfig.C_BOLT, 1f);
                default: return Prim.Hex(ViewConfig.C_CHALK, 1f);
            }
        }
    }
}
