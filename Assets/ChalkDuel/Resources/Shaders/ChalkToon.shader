// トゥーン調（Web 版の MeshToonMaterial と gradientMap [90,170,255] の写し）。URP 用。
// 明るさ = まわりの光（空と地面の2色） + 太陽 × 3段階（0.353 / 0.667 / 1.0）。_Steps = 0 でなめらか（Lambert）。
Shader "ChalkDuel/Toon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Steps ("Toon (1) / Lambert (0)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _MainTex_ST;
            float _Steps;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 wp : TEXCOORD2; float fog : TEXCOORD3; };

            V vert (A a)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(a.pos.xyz);
                o.pos = p.positionCS;
                o.wp = p.positionWS;
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = TRANSFORM_TEX(a.uv, _MainTex);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                float3 n = normalize(i.n);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float ndl = dot(n, l.direction) * l.shadowAttenuation;
                float t = ndl * 0.5 + 0.5;
                float ramp = t < 0.33333 ? 0.353 : (t < 0.66667 ? 0.667 : 1.0);
                float sun = lerp(saturate(ndl), ramp, _Steps);
                float3 hemi = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, n.y * 0.5 + 0.5);
                half4 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color;
                half3 c = albedo.rgb * (hemi + l.color * sun);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
