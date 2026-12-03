using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 見た目「マンガ」：画面全体を白黒のマンガの絵（網点・墨の線・色は塗料と技だけ）にする。
    /// 画面の効果（Bloom・色の調整など）のあとに、画面いっぱいの絵を1回だけ描く（Resources/Shaders/MangaLook）。
    /// URP の設定ファイルは変えず、カメラが描きはじめるたびに自分の描く手順（pass）を足す（RenderPipelineManager.beginCameraRendering）。
    /// 文字やボタン（OnGUI）はこのあとに描かれるので、マンガにはならない。
    /// ON／OFF はタイトルの「見た目」ボタン（PlayerPrefs の chalkduel-look、はじめは ON）。数値は FxConfig の MANGA_*。
    /// </summary>
    public sealed class MangaLook : System.IDisposable
    {
        public const string PrefKey = "chalkduel-look";
        public const string Manga = "manga";
        public const string Plain = "plain";

        // PlayerPrefs を読むのは1回だけ（OnGUI とカメラから毎コマ読む）
        private static int cached = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cached = -1;
        }

        /// <summary>マンガの見た目にするか</summary>
        public static bool On
        {
            get
            {
                if (cached < 0) cached = PlayerPrefs.GetString(PrefKey, Manga) == Plain ? 0 : 1;
                return cached == 1;
            }
            set
            {
                cached = value ? 1 : 0;
                PlayerPrefs.SetString(PrefKey, value ? Manga : Plain);
                PlayerPrefs.Save();
            }
        }

        /// <summary>シェーダーが読めて、この機械で動く（テスト用）</summary>
        public bool Ready { get { return pass != null; } }

        private readonly Material mat;
        private readonly MangaPass pass;

        public MangaLook()
        {
            Shader sh = Resources.Load<Shader>("Shaders/MangaLook");
            if (sh == null)
            {
                Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/MangaLook");
                return;
            }
            if (!sh.isSupported)
            {
                Debug.LogWarning("[ChalkDuel] この機械では MangaLook のシェーダーが動かない。ふつうの見た目にする");
                return;
            }
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            pass = new MangaPass(mat);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (!On || cam.cameraType != CameraType.Game) return;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            data.scriptableRenderer.EnqueuePass(pass);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (mat != null) Object.Destroy(mat);
        }

        private sealed class MangaPass : ScriptableRenderPass
        {
            private static readonly int PxId = Shader.PropertyToID("_MangaPx");
            private static readonly int DotId = Shader.PropertyToID("_MangaDot");
            private static readonly int ToneId = Shader.PropertyToID("_MangaTone");
            private static readonly int PaperId = Shader.PropertyToID("_MangaPaper");
            private static readonly int InkId = Shader.PropertyToID("_MangaInk");
            private static readonly int ColorId = Shader.PropertyToID("_MangaColor");
            private static readonly int HueId = Shader.PropertyToID("_MangaHue");
            private static readonly int Team1Id = Shader.PropertyToID("_MangaTeam1");
            private static readonly int Team2Id = Shader.PropertyToID("_MangaTeam2");

            private readonly Material mat;

            private sealed class PassData
            {
                public TextureHandle Src;
                public Material Mat;
            }

            public MangaPass(Material m)
            {
                mat = m;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                // 画面の効果が画面へ直接書くと、あとから読めない。途中の絵を必ず作らせる
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                profilingSampler = new ProfilingSampler("ChalkDuel.Manga");
            }

            private static float HueOf(uint hex)
            {
                Color.RGBToHSV(Prim.Hex(hex), out float h, out float _, out float _);
                return h;
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
            {
                UniversalResourceData res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                TextureHandle src = res.activeColorTexture;
                if (!src.IsValid()) return;

                TextureDesc desc = rg.GetTextureDesc(src);
                desc.name = "_ChalkDuelManga";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                TextureHandle dst = rg.CreateTexture(desc);

                // 網点と線の太さは画面の高さに合わせる（どの大きさの画面でも同じに見える）
                float w = Mathf.Max(1f, desc.width), h = Mathf.Max(1f, desc.height);
                float cell = Mathf.Max(FxConfig.MANGA_DOT_MIN_PX, h / FxConfig.MANGA_DOT_ROWS);
                float line = Mathf.Max(1f, h * FxConfig.MANGA_LINE_PER_PX);
                mat.SetVector(PxId, new Vector4(1f / w, 1f / h, w, h));
                mat.SetVector(DotId, new Vector4(cell, line, FxConfig.MANGA_EDGE, FxConfig.MANGA_DOT_SIZE));
                mat.SetVector(ToneId, new Vector4(FxConfig.MANGA_WHITE, FxConfig.MANGA_BLACK, 0f, FxConfig.MANGA_KEEP_VAL));
                mat.SetVector(ColorId, new Vector4(FxConfig.MANGA_COLOR_HI, FxConfig.MANGA_COLOR_LO, FxConfig.MANGA_COLOR_SPLIT, FxConfig.MANGA_HUE_WIDTH));
                mat.SetVector(HueId, new Vector4(HueOf(ViewConfig.C_P1), HueOf(ViewConfig.C_P2), FxConfig.MANGA_KEEP_SAT_P1, FxConfig.MANGA_KEEP_SAT_P2));
                mat.SetVector(Team1Id, (Vector4)Prim.Hex(ViewConfig.C_P1)); // sRGB のまま（シェーダーが sRGB で計算する）
                mat.SetVector(Team2Id, (Vector4)Prim.Hex(ViewConfig.C_P2));
                mat.SetVector(PaperId, (Vector4)Prim.Hex(FxConfig.MANGA_PAPER).linear); // SetColor は色を勝手にリニアへ直すので、SetVector で渡す
                mat.SetVector(InkId, (Vector4)Prim.Hex(FxConfig.MANGA_INK).linear);

                using (IRasterRenderGraphBuilder b = rg.AddRasterRenderPass<PassData>("ChalkDuel.Manga", out PassData pd, profilingSampler))
                {
                    pd.Src = src;
                    pd.Mat = mat;
                    b.UseTexture(src, AccessFlags.Read);
                    if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture, AccessFlags.Read);
                    b.UseAllGlobalTextures(true);
                    b.SetRenderAttachment(dst, 0, AccessFlags.Write);
                    b.SetRenderFunc((PassData d, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, d.Src, new Vector4(1f, 1f, 0f, 0f), d.Mat, 0));
                }
                res.cameraColor = dst;
            }
        }
    }
}
