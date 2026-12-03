using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>黒板に書く1つの文字列。位置と大きさは絵のピクセル（左下が 0）</summary>
    public struct ChalkText
    {
        public string Text;
        /// <summary>文字列のまん中</summary>
        public float X, Y;
        /// <summary>文字の高さ（ピクセル）</summary>
        public float Size;
        /// <summary>回す角度（ラジアン、左回り）</summary>
        public float Rot;
        /// <summary>濃さ（0〜1）</summary>
        public float Alpha;
        public Color Color;

        public ChalkText(string text, float x, float y, float size, float rot, float alpha, Color color)
        {
            Text = text; X = x; Y = y; Size = size; Rot = rot; Alpha = alpha; Color = color;
        }
    }

    /// <summary>
    /// 文字を絵にする（はじめに1回だけ）。プロジェクトのフォント（M PLUS Rounded 1c）で、
    /// 文字の形を RenderTexture に描き、CPU に読み戻す。返すのは「色 × 濃さ」（黒の上に描いたもの）
    /// </summary>
    public static class ChalkWriter
    {
        private const string FontPath = "Fonts/MPLUSRounded1c-Medium";
        /// <summary>フォントの絵に文字を作るときの大きさ（大きいほどくっきり）</summary>
        private const int FontPx = 96;

        public static Color32[] Render(int w, int h, IList<ChalkText> items)
        {
            if (items == null || items.Count == 0) return null;
            Font font = Resources.Load<Font>(FontPath);
            if (font == null) return null;
            var sb = new StringBuilder();
            foreach (ChalkText it in items) sb.Append(it.Text);
            font.RequestCharactersInTexture(sb.ToString(), FontPx, FontStyle.Normal);
            Material mat = new Material(font.material);
            mat.mainTexture = font.material.mainTexture;

            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, w, 0, h);
            mat.SetPass(0);
            GL.Begin(GL.QUADS);
            foreach (ChalkText it in items)
            {
                float width = 0f;
                CharacterInfo ci;
                foreach (char ch in it.Text)
                    if (font.GetCharacterInfo(ch, out ci, FontPx, FontStyle.Normal)) width += ci.advance;
                float s = it.Size / FontPx;
                float cr = Mathf.Cos(it.Rot), sr = Mathf.Sin(it.Rot);
                float pen = -width / 2f, baseY = -FontPx * 0.36f;
                GL.Color(new Color(it.Color.r, it.Color.g, it.Color.b, it.Alpha));
                foreach (char ch in it.Text)
                {
                    if (!font.GetCharacterInfo(ch, out ci, FontPx, FontStyle.Normal)) continue;
                    float x0 = pen + ci.minX, x1 = pen + ci.maxX, y0 = baseY + ci.minY, y1 = baseY + ci.maxY;
                    Vert(ci.uvBottomLeft, x0, y0, s, cr, sr, it);
                    Vert(ci.uvBottomRight, x1, y0, s, cr, sr, it);
                    Vert(ci.uvTopRight, x1, y1, s, cr, sr, it);
                    Vert(ci.uvTopLeft, x0, y1, s, cr, sr, it);
                    pen += ci.advance;
                }
            }
            GL.End();
            GL.PopMatrix();

            Texture2D tmp = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            Color32[] px = tmp.GetPixels32();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tmp);
            Object.Destroy(mat);
            return px;
        }

        private static void Vert(Vector2 uv, float x, float y, float s, float cr, float sr, ChalkText it)
        {
            x *= s; y *= s;
            GL.TexCoord2(uv.x, uv.y);
            GL.Vertex3(it.X + x * cr - y * sr, it.Y + x * sr + y * cr, 0f);
        }
    }
}
