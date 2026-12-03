using ChalkDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// カメラ・光・空気（霧・まわりの光・あとから画面にかける効果）を用意する。GameRoot の Awake から1回呼ぶ。
    /// 床・壁・柵などの形は ArenaView（と Stage/Classroom）。
    /// 光は「窓から入る午後の日ざし」1つだけ（影はやわらかく）。まわりの光は窓の側を明るくした球面調和（SH）で、
    /// 光をこれ以上増やさない（iPhone 向け）。
    /// NOTE: Web 版の光（空の光 0.75 ＋日の光 0.7、トゥーン調）とはちがい、本物らしい明るさと色にした。
    /// </summary>
    public static class StageRig
    {
        /// <summary>画面にかける効果（ほかの見た目から強さを変えるとき用）。Setup のあとに入る</summary>
        public static VolumeProfile Profile { get; private set; }
        /// <summary>日の光（Setup のあとに入る）</summary>
        public static Light Sun { get; private set; }
        /// <summary>画面にかける効果の優先度。ほかの Volume（当たったときの効果など）はこれより上にする</summary>
        public const float VolumePriority = 0f;

        /// <summary>日の光が来る向き（場面から光へ向かう単位ベクトル）。窓（+X）から、少しななめ</summary>
        public static Vector3 SunToLight()
        {
            float e = ViewConfig.SUN_ELEV * Mathf.Deg2Rad, a = ViewConfig.SUN_AZIM * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)).normalized;
        }

        /// <summary>カメラと光（JS: stage.js）。シーンにあればそれを使う</summary>
        public static Camera Setup(Transform root)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                if (Object.FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Prim.Hex(ViewConfig.C_ROOM_FOG);
            cam.nearClipPlane = CamConfig.NEAR;
            cam.farClipPlane = CamConfig.FAR;
            cam.fieldOfView = CamConfig.FOV;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            UniversalAdditionalCameraData cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.None; // MSAA 4x（URP の設定）で足りる
            cd.renderShadows = true;
            cd.stopNaN = false;
            cd.dithering = true; // 暗いところのしまを消す（ほぼただ）

            Light sun = Object.FindAnyObjectByType<Light>();
            if (sun == null || sun.type != LightType.Directional)
            {
                GameObject lg = new GameObject("Sun");
                lg.transform.SetParent(root, false);
                sun = lg.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.color = Prim.Hex(ViewConfig.C_SUN_REAL);
            sun.intensity = ViewConfig.SUN_LUX;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = ViewConfig.SUN_SHADOW;
            sun.transform.rotation = Quaternion.LookRotation(-SunToLight());
            UniversalAdditionalLightData ld = sun.GetUniversalAdditionalLightData();
            ld.usePipelineSettings = true;
            RenderSettings.sun = sun;
            Sun = sun;

            Ambient();

            // 部屋の空気（遠くの壁だけ少しかすむ）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Prim.Hex(ViewConfig.C_ROOM_FOG);
            RenderSettings.fogStartDistance = ViewConfig.ROOM_FOG_NEAR;
            RenderSettings.fogEndDistance = ViewConfig.ROOM_FOG_FAR;

            Post(root);
            return cam;
        }

        /// <summary>
        /// まわりの光（球面調和 SH）：窓の側（+X）と上は明るく、床からは木の照り返しの色。
        /// 日の光の当たらない影の中でもキャラの形が読めるくらいにする
        /// </summary>
        private static void Ambient()
        {
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Lin(ViewConfig.C_AMB_BASE) * ViewConfig.AMB_BASE);
            sh.AddDirectionalLight(new Vector3(1f, 0.35f, 0.1f).normalized, Lin(ViewConfig.C_AMB_WINDOW), ViewConfig.AMB_WINDOW);
            sh.AddDirectionalLight(Vector3.up, Lin(ViewConfig.C_AMB_CEIL), ViewConfig.AMB_CEIL);
            sh.AddDirectionalLight(Vector3.down, Lin(ViewConfig.C_AMB_FLOOR), ViewConfig.AMB_FLOOR);
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
        }

        private static Color Lin(uint hex)
        {
            return Prim.Hex(hex).linear;
        }

        /// <summary>
        /// 画面にかける効果（全体の Volume）。フィルムのような色の出方（ACES）、明るいところのにじみ、
        /// 少しあたたかい色、すみを暗く、遠くの壁だけぼかす。
        /// iPhone での重さ：Bloom（半分の大きさ）と Gaussian のぼかし（半分）が主。色の調整は1枚の表（LUT）にまとまる
        /// </summary>
        private static void Post(Transform root)
        {
            GameObject go = new GameObject("PostVolume");
            go.transform.SetParent(root, false);
            Volume vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = VolumePriority;
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = "ChalkDuelPost";

            Tonemapping tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            ColorAdjustments ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(ViewConfig.POST_EXPOSURE);
            ca.contrast.Override(ViewConfig.POST_CONTRAST);
            ca.saturation.Override(ViewConfig.POST_SATURATION);

            WhiteBalance wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(ViewConfig.POST_TEMPERATURE);

            Bloom bl = p.Add<Bloom>(true);
            bl.threshold.Override(ViewConfig.BLOOM_THRESHOLD);
            bl.intensity.Override(ViewConfig.BLOOM_INTENSITY);
            bl.scatter.Override(ViewConfig.BLOOM_SCATTER);
            bl.highQualityFiltering.Override(false);
            bl.downscale.Override(Application.isMobilePlatform ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half); // スマホは 1/4 の大きさで軽く
            bl.tint.Override(new Color(1f, 0.93f, 0.82f));

            Vignette vg = p.Add<Vignette>(true);
            vg.intensity.Override(ViewConfig.VIGNETTE);
            vg.smoothness.Override(0.45f);
            vg.color.Override(new Color(0.12f, 0.08f, 0.05f));

            // 遠くのぼかしは、スマホでは使わない（34 m より先の壁がぼけるだけで、重さのわりに目立たない）
            if (!Application.isMobilePlatform && ViewConfig.DOF_END > ViewConfig.DOF_START && ViewConfig.DOF_START > 0f)
            {
                DepthOfField dof = p.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(ViewConfig.DOF_START);
                dof.gaussianEnd.Override(ViewConfig.DOF_END);
                dof.gaussianMaxRadius.Override(1.0f);
                dof.highQualitySampling.Override(false);
            }

            vol.sharedProfile = p;
            Profile = p;
        }
    }
}
