using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>
    /// 舞台で使う絵と材質（木・しっくい・チョーク・アルミなど）。はじめに1回だけ作り、ArenaView と Classroom で使う。
    /// 材質は URP/Lit（Prim.NewPbr）。なめらかさは色の絵の a から読む。
    /// </summary>
    public sealed class StageKit
    {
        public readonly Texture2D WoodA, WoodN, PlasterA, PlasterN, ChalkA, ChalkN, StrokeA;

        /// <summary>教室の床板（ニス塗り）</summary>
        public readonly Material Floor;
        /// <summary>黒板の木の枠（こい色）</summary>
        public readonly Material FrameWood;
        /// <summary>腰板・戸（中くらいの色）</summary>
        public readonly Material Panel;
        /// <summary>机の天板（明るい合板）</summary>
        public readonly Material Laminate;
        public readonly Material Plaster, Ceiling, Curtain;
        /// <summary>アルミ（窓わく・黒板のふち）</summary>
        public readonly Material Alu;
        /// <summary>机やいすの鉄のパイプ（ぬってある）</summary>
        public readonly Material Steel;
        /// <summary>黒板消しのフェルトと上の部分</summary>
        public readonly Material Felt, EraserTop;
        /// <summary>床に引いたチョークの線（半透明）</summary>
        public readonly Material ChalkLine;
        /// <summary>はば木（こい色）</summary>
        public readonly Material Dark;

        private readonly Dictionary<uint, Material> chalk = new Dictionary<uint, Material>();

        public StageKit()
        {
            StageTex.Wood(1024, ViewConfig.WOOD_TILE, ViewConfig.PLANK_W, 11,
                new Color(0.50f, 0.37f, 0.25f), new Color(0.66f, 0.52f, 0.38f), 0.62f, out WoodA, out WoodN);
            StageTex.Plaster(256, 5, out PlasterA, out PlasterN);
            StageTex.Chalk(128, 3, out ChalkA, out ChalkN);
            StrokeA = StageTex.Stroke(256, 64, 9);

            Floor = Lit(Color.white, 1f, WoodA, WoodN, 0.6f);
            FrameWood = Lit(new Color(0.55f, 0.40f, 0.30f), 0.9f, WoodA, WoodN, 0.5f);
            Panel = Lit(new Color(0.95f, 0.85f, 0.72f), 0.8f, WoodA, WoodN, 0.3f);
            Laminate = Lit(new Color(1.15f, 1.05f, 0.92f), 0.7f, WoodA, WoodN, 0.25f);
            Plaster = Lit(new Color(0.92f, 0.89f, 0.82f), 1f, PlasterA, PlasterN, 0.25f);
            Ceiling = Lit(new Color(0.95f, 0.94f, 0.92f), 1f, PlasterA, PlasterN, 0.3f);
            Curtain = Lit(new Color(0.93f, 0.86f, 0.70f), 0.6f, PlasterA, PlasterN, 1f);
            Alu = Prim.NewPbr(new Color(0.78f, 0.79f, 0.80f), 0.62f, 0.85f);
            Steel = Prim.NewPbr(new Color(0.55f, 0.60f, 0.58f), 0.55f, 0.3f);
            Felt = Lit(new Color(0.30f, 0.31f, 0.31f), 0.5f, ChalkA, ChalkN, 1f);
            EraserTop = Prim.NewPbr(new Color(0.12f, 0.22f, 0.42f), 0.55f, 0f);
            Dark = Lit(new Color(0.28f, 0.20f, 0.15f), 0.8f, WoodA, WoodN, 0.3f);

            ChalkLine = Prim.NewPbr(new Color(0.97f, 0.96f, 0.92f, 0.95f), 0.08f, 0f, StrokeA);
            ChalkLine.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20; // 色の跡（あとから塗るもの）より先に描く
        }

        /// <summary>
        /// 絵つきの URP/Lit。gloss はなめらかさの倍率（絵の a × gloss）、bump はでこぼこの強さ
        /// </summary>
        public static Material Lit(Color color, float gloss, Texture2D albedo, Texture2D normal, float bump)
        {
            Material m = Prim.NewPbr(color, gloss, 0f, albedo, normal);
            if (albedo != null)
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (normal != null) m.SetFloat("_BumpScale", bump);
            return m;
        }

        /// <summary>チョークの材質（色ごとに1つ）</summary>
        public Material Chalk(uint hex)
        {
            Material m;
            if (chalk.TryGetValue(hex, out m)) return m;
            m = Lit(Prim.Hex(hex), 1f, ChalkA, ChalkN, 0.8f);
            chalk[hex] = m;
            return m;
        }

        private readonly Dictionary<string, Mesh> chalkMeshes = new Dictionary<string, Mesh>();

        /// <summary>
        /// チョーク1本の形（下が太く少し細くなっていて、先が丸くすりへっている）。半径 r、長さ len。下の端は y = 0。
        /// 大きさをかえずに使う（のばすと丸いところの明るさがおかしくなる）
        /// </summary>
        public Mesh ChalkMesh(float r, float len)
        {
            string key = r.ToString("0.000") + ":" + len.ToString("0.000");
            Mesh m;
            if (chalkMeshes.TryGetValue(key, out m)) return m;
            float tip = Mathf.Min(0.11f, len * 0.2f);
            Vector2[] prof =
            {
                new Vector2(0f, 0f), new Vector2(r * 0.96f, 0f), new Vector2(r, 0.012f),
                new Vector2(r * 0.99f, len * 0.3f), new Vector2(r * 0.965f, len - tip),
                new Vector2(r * 0.93f, len - tip * 0.6f), new Vector2(r * 0.83f, len - tip * 0.32f),
                new Vector2(r * 0.62f, len - tip * 0.12f), new Vector2(r * 0.32f, len - tip * 0.02f), new Vector2(0f, len),
            };
            m = StageMesh.Lathe(prof, 18, 2f);
            chalkMeshes[key] = m;
            return m;
        }
    }
}
