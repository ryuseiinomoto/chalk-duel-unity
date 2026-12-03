using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// 描き方を URP にする設定を作る（1回だけ。やり直しても同じものになる）。
    /// - Assets/ChalkDuel/Settings/ChalkDuel-URP.asset（と Renderer）を作り、Graphics と Quality のすべての段に入れる
    /// - Resources/Materials/BaseLit.mat（URP/Lit）を作る。Prim がこれを写して色や質感を変える（ビルドに Lit を入れるため）
    /// - リニア色空間、HDR のままの色の調整、映りこみの箱あわせ、画面の効果のデータ、軽い SSAO（舞台の見た目のため）
    /// バッチ: Unity -batchmode -projectPath . -executeMethod ChalkDuel.EditorTools.PipelineSetup.Run -quit
    /// </summary>
    public static class PipelineSetup
    {
        private const string Dir = "Assets/ChalkDuel/Settings";
        private const string AssetPath = Dir + "/ChalkDuel-URP.asset";
        private const string RendererPath = Dir + "/ChalkDuel-URP_Renderer.asset";
        // スマホ用（iPhone の既定の段 Medium をふくむ、Quality の 0〜2 段に入れる）
        private const string MobilePath = Dir + "/ChalkDuel-URP-Mobile.asset";
        private const string MobileRendererPath = Dir + "/ChalkDuel-URP-Mobile_Renderer.asset";
        private const int MobileMaxLevel = 2;
        private const string MatDir = "Assets/ChalkDuel/Resources/Materials";

        [MenuItem("ChalkDuel/開発/URP の設定を作る")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(MatDir);

            UniversalRendererData rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, RendererPath);
            }
            rd.renderingMode = RenderingMode.Forward;
            rd.depthPrimingMode = DepthPrimingMode.Disabled;
            // あとから画面にかける効果（色・にじみ・ぼかし）に要る。ないとカメラの効果が出ない
            rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AddSsao(rd);
            EditorUtility.SetDirty(rd);

            UniversalRenderPipelineAsset urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(urp, AssetPath);
            }
            // 見た目の決まり：HDR（光るもののにじみ用）・MSAA 4x・影はやわらかく 2 段
            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            urp.renderScale = 1f;
            urp.shadowDistance = 45f;
            urp.shadowCascadeCount = 2;
            urp.mainLightShadowmapResolution = 2048;
            urp.supportsCameraDepthTexture = true;
            urp.supportsCameraOpaqueTexture = false;
            // やわらかい影（読むだけのプロパティなので、保存されている値を直接変える）
            SerializedObject so = new SerializedObject(urp);
            SerializedProperty soft = so.FindProperty("m_SoftShadowsSupported");
            if (soft != null) soft.boolValue = true;
            // 映りこみを部屋の箱の形に合わせる（床のつやに窓が正しい場所で映る。ほぼただ）
            SerializedProperty box = so.FindProperty("m_ReflectionProbeBoxProjection");
            if (box != null) box.boolValue = true;
            // 色の調整を HDR のまま行う（ACES のトーンマップがきれいに効く）
            SerializedProperty grading = so.FindProperty("m_ColorGradingMode");
            if (grading != null) grading.intValue = (int)ColorGradingMode.HighDynamicRange;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            // 光の計算を本物どおりにする（リニア色空間）。ガンマのままだと光の足し算と ACES がおかしくなる
            PlayerSettings.colorSpace = ColorSpace.Linear;

            UniversalRenderPipelineAsset mobile = MakeMobile();

            GraphicsSettings.defaultRenderPipeline = urp;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = i <= MobileMaxLevel ? mobile : urp;
                // 部屋の映りこみ（はじめに1回写す）を、どの段でも使う。Medium だと切れていて iPhone で映りこみが消えていた
                QualitySettings.realtimeReflectionProbes = true;
            }
            QualitySettings.SetQualityLevel(cur, false);

            KeepLinearFog();

            MakeMat("BaseLit", "Universal Render Pipeline/Lit");
            MakeMat("BaseUnlit", "Universal Render Pipeline/Unlit");
            MakeMat("BaseParticle", "Universal Render Pipeline/Particles/Unlit");
            // 舞台の材質が、その場で入れる組み合わせ（キーワード）。ビルドで消されないように材質を1つずつ置いておく
            MakeVariant("Lit-NormalGloss", false, "_NORMALMAP", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            MakeVariant("Lit-Gloss", false, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            MakeVariant("Lit-Transparent", true);
            MakeVariant("Lit-Emission", false, "_EMISSION");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChalkDuel] URP の設定を作った: " + AssetPath);
        }

        /// <summary>
        /// 画面の深さから求める物かげ（SSAO）。iPhone 向けに軽くする：深さだけを使う（法線を描きなおさない）、
        /// 半分の大きさ、4 点、ぼかしは軽いもの。すでにあれば設定だけ合わせる
        /// </summary>
        private static void AddSsao(UniversalRendererData rd)
        {
            ScreenSpaceAmbientOcclusion ssao = null;
            foreach (ScriptableRendererFeature f in rd.rendererFeatures)
                if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
            if (ssao == null)
            {
                ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, rd);
                rd.rendererFeatures.Add(ssao);
                SerializedObject rso = new SerializedObject(rd);
                SerializedProperty map = rso.FindProperty("m_RendererFeatureMap");
                if (map != null)
                {
                    map.arraySize = rd.rendererFeatures.Count;
                    for (int i = 0; i < rd.rendererFeatures.Count; i++)
                    {
                        string guid;
                        long id;
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(rd.rendererFeatures[i], out guid, out id);
                        map.GetArrayElementAtIndex(i).longValue = id;
                    }
                }
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
            ssao.SetActive(true);
            SerializedObject so = new SerializedObject(ssao);
            SetInt(so, "m_Settings.AOMethod", 1);        // InterleavedGradient（青いノイズの絵を読まない）
            SetBool(so, "m_Settings.Downsample", true);
            SetBool(so, "m_Settings.AfterOpaque", true);  // 深さを先に描く手間（depth prepass）を足さない
            SetInt(so, "m_Settings.Source", 0);           // Depth
            SetInt(so, "m_Settings.NormalSamples", 0);    // Low
            SetFloat(so, "m_Settings.Intensity", 1.1f);
            SetFloat(so, "m_Settings.DirectLightingStrength", 0.15f);
            SetFloat(so, "m_Settings.Radius", 0.45f);
            SetInt(so, "m_Settings.Samples", 2);          // Low（4 点）
            SetInt(so, "m_Settings.BlurQuality", 1);      // Medium（Gaussian）
            SetFloat(so, "m_Settings.Falloff", 60f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ssao);
        }

        private static void SetInt(SerializedObject so, string path, int v)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null) p.intValue = v; else Debug.LogWarning("[ChalkDuel] SSAO の設定がない: " + path);
        }

        private static void SetBool(SerializedObject so, string path, bool v)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null) p.boolValue = v; else Debug.LogWarning("[ChalkDuel] SSAO の設定がない: " + path);
        }

        private static void SetFloat(SerializedObject so, string path, float v)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null) p.floatValue = v; else Debug.LogWarning("[ChalkDuel] SSAO の設定がない: " + path);
        }

        /// <summary>
        /// スマホ用の URP（iPhone の重さに合わせる）：描く大きさ 0.8、MSAA 2x、影は 1 段・1024・30 m、SSAO なし。
        /// 見た目の決まり（HDR・やわらかい影・映りこみの箱あわせ・HDR のままの色の調整）はパソコン用と同じ
        /// </summary>
        private static UniversalRenderPipelineAsset MakeMobile()
        {
            UniversalRendererData rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MobileRendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, MobileRendererPath);
            }
            rd.renderingMode = RenderingMode.Forward;
            rd.depthPrimingMode = DepthPrimingMode.Disabled;
            rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rd);

            UniversalRenderPipelineAsset a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePath);
            if (a == null)
            {
                a = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(a, MobilePath);
            }
            a.supportsHDR = true;
            a.msaaSampleCount = 2;
            a.renderScale = 0.8f;
            a.shadowDistance = 30f;
            a.shadowCascadeCount = 1;
            a.mainLightShadowmapResolution = 1024;
            a.supportsCameraDepthTexture = true;
            a.supportsCameraOpaqueTexture = false;
            SerializedObject so = new SerializedObject(a);
            SerializedProperty soft = so.FindProperty("m_SoftShadowsSupported");
            if (soft != null) soft.boolValue = true;
            SerializedProperty box = so.FindProperty("m_ReflectionProbeBoxProjection");
            if (box != null) box.boolValue = true;
            SerializedProperty grading = so.FindProperty("m_ColorGradingMode");
            if (grading != null) grading.intValue = (int)ColorGradingMode.HighDynamicRange;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
            return a;
        }

        /// <summary>
        /// 霧（Linear）のシェーダーの組み合わせを、ビルドで消さない。シーンに霧がないので「自動」だと消され、
        /// あとから霧をつけても効かなかった（Mac のアプリで確かめた。2026-12-03）
        /// </summary>
        private static void KeepLinearFog()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject so = new SerializedObject(gs);
            SerializedProperty strip = so.FindProperty("m_FogStripping");
            SerializedProperty lin = so.FindProperty("m_FogKeepLinear");
            if (strip != null) strip.intValue = 1; // Custom
            if (lin != null) lin.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string VariantDir = "Assets/ChalkDuel/Art/Stage/Resources/StageVariants";

        /// <summary>URP/Lit の材質を、キーワードつきで置く（Resources にあるのでビルドに入る。ゲームからは読まない）</summary>
        private static void MakeVariant(string name, bool transparent, params string[] keywords)
        {
            Directory.CreateDirectory(VariantDir);
            string path = VariantDir + "/" + name + ".mat";
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) return;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            m.shaderKeywords = keywords;
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            if (System.Array.IndexOf(keywords, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") >= 0) m.SetFloat("_SmoothnessTextureChannel", 1f);
            EditorUtility.SetDirty(m);
        }

        private static void MakeMat(string name, string shader)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader s = Shader.Find(shader);
            if (s == null)
            {
                Debug.LogError("[ChalkDuel] シェーダーがない: " + shader);
                return;
            }
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = s;
            }
            EditorUtility.SetDirty(m);
        }
    }
}
