// ふち線（Web 版の withOutline：同じ形を少し大きくして裏側だけ描く）。光は当てない。URP 用。
Shader "ChalkDuel/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (0.043,0.086,0.063,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Front
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float fog : TEXCOORD0; };
            V vert (A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                return half4(MixFog(_Color.rgb, i.fog), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
