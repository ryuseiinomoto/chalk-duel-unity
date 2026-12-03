// 床の塗料の絵（FloorPaint の RenderTexture）に、しぶきの形を押す。
// 頂点の xy は絵の uv（0〜1）。行列は使わない。頂点の色の rgb が色、a が濃さ。
// 書きこむのは「不透明さをかけた色」と厚さ（premultiplied）。重ねると上の色がおおい、厚さは足されて 1 に近づく。
Shader "Hidden/ChalkDuel/PaintStamp"
{
    Properties
    {
        _BrushTex ("Brush", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BrushTex); SAMPLER(sampler_BrushTex);
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            V vert (A a)
            {
                V o;
                o.pos = float4(a.pos.xy * 2.0 - 1.0, 0.5, 1.0);
                // 絵の uv の v = 0 が、絵の1行目（D3D・Metal では上）に来るようにする
                #if UNITY_UV_STARTS_AT_TOP
                o.pos.y = -o.pos.y;
                #endif
                o.uv = a.uv;
                o.col = a.col;
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                float b = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, i.uv).r * i.col.a;
                return float4(i.col.rgb * b, b);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
