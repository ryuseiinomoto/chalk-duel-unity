// 当たったときの粒（光・火花・煙・しずく・輪）と、画面のフラッシュ。URP 用。光は当てない。
// _MainTex の R が形（不透明さ）、頂点の色が色と濃さ。出すのは不透明さをかけた色（premultiplied）。
// _DstBlend = 1（One）で足し算（光る）、10（OneMinusSrcAlpha）でふつうの半透明（煙・しずく）。
// _Boost は足し算のときの明るさ（HDR なので 1 より大きいと光のにじみ（Bloom）に乗る）。
Shader "ChalkDuel/PaintFx"
{
    Properties
    {
        _MainTex ("Sprites", 2D) = "white" {}
        _Boost ("Boost", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 10
        _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One [_DstBlend]
        ZWrite Off
        ZTest [_ZTest]
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float _Boost;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            V vert (A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.uv = a.uv;
                o.col = a.col;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r * i.col.a;
                return half4(i.col.rgb * m * _Boost, m);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
