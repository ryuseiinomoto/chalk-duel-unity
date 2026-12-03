// 気の技（チョーク砲・いなずま）の光。URP 用。足し算で光る（Blend One One）。光は当てない。
// _Mode で形を切りかえる（材質ごとに決まるので、分かれ道は 1 回だけ）:
//   0 = 帯（いなずま・砲の尾）。uv.y が帯の横はば（まん中が白く熱い芯、外へ色のついた光）。_Fade > 0 なら uv.x の向きに消えていく
//   1 = 殻（砲の弾）。正面ほど明るく、ふちへやわらかく消える。_Wobble で表面をゆらす（熱のゆらぎ）
//   2 = 床の輪（いなずまの予告）。外の輪＋ちぢんでいく内の輪（_Fill = のこり 1→0）＋回る点線
//   3 = 床のやわらかい光（いなずまが床を照らす）
// 出す色は HDR（_Boost が 1 より大きいと光のにじみ（Bloom）に乗り、見た目「マンガ」でも元の色のまま残る）。
// 重さ：ノイズは値ノイズ 1〜2 回だけ。テクスチャは読まない。
Shader "ChalkDuel/KiEnergy"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Core ("Core white", Float) = 1
        _Boost ("Boost", Float) = 2
        _Mode ("Mode", Float) = 0
        _Fade ("Fade along", Float) = 0
        _Fill ("Fill", Float) = 1
        _Wobble ("Wobble", Float) = 0
        _Pow ("Edge power", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Core;
            float _Boost;
            float _Mode;
            float _Fade;
            float _Fill;
            float _Wobble;
            float _Pow;
            CBUFFER_END

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // 値ノイズ（0〜1）
            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i + float3(0, 0, 0)), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 col : COLOR;
                float3 nw : TEXCOORD1;
                float3 wp : TEXCOORD2;
                float3 po : TEXCOORD3;
            };

            V vert (A a)
            {
                V o;
                float3 p = a.pos.xyz;
                if (_Wobble > 0)
                {
                    float n = Noise(p * 3.0 + float3(0, 0, _Time.y * 9.0));
                    p += a.n * (n - 0.5) * 2.0 * _Wobble;
                }
                float3 w = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(w);
                o.uv = a.uv;
                o.col = a.col;
                o.nw = TransformObjectToWorldNormal(a.n);
                o.wp = w;
                o.po = a.pos.xyz;
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                float t = _Time.y;
                float a = 0;
                float core = 0;
                if (_Mode < 0.5)
                {
                    // 帯
                    float v = abs(i.uv.y * 2.0 - 1.0);
                    a = exp(-v * v * 5.0) * saturate(1.0 - v);
                    core = exp(-v * v * 60.0);
                    a *= 0.7 + 0.6 * Noise(float3(i.uv.x * 14.0 - t * 30.0, i.uv.y * 3.0, t * 8.0));
                    if (_Fade > 0)
                    {
                        float k = saturate(1.0 - i.uv.x);
                        a *= pow(k, _Fade);
                        core *= pow(k, _Fade * 2.0);
                    }
                }
                else if (_Mode < 1.5)
                {
                    // 殻
                    float ndv = saturate(abs(dot(normalize(i.nw), normalize(_WorldSpaceCameraPos - i.wp))));
                    a = pow(ndv, _Pow);
                    core = pow(ndv, _Pow * 4.0);
                    a *= 0.75 + 0.5 * Noise(i.po * 4.0 + float3(0, 0, -t * 14.0));
                }
                else if (_Mode < 2.5)
                {
                    // 床の輪（予告）
                    float2 q = i.uv * 2.0 - 1.0;
                    float r = length(q);
                    float d0 = (r - 0.93) / 0.035;
                    float ring = exp(-d0 * d0);
                    float d1 = (r - _Fill * 0.93) / 0.05;
                    float inner = exp(-d1 * d1) * 0.8;
                    float ang = atan2(q.y, q.x);
                    float dash = smoothstep(0.25, 0.5, frac(ang * 3.8197 + t * 0.7));
                    float disc = step(r, 0.93) * 0.12 * (1.0 - _Fill);
                    a = (ring * (0.55 + 0.45 * dash) + inner + disc) * step(r, 1.0);
                    core = ring * 0.4;
                }
                else
                {
                    // 床のやわらかい光
                    float2 q = i.uv * 2.0 - 1.0;
                    float r2 = dot(q, q);
                    a = exp(-r2 * 4.0) * saturate(1.0 - r2);
                    core = exp(-r2 * 25.0) * 0.5;
                }
                float3 c = lerp(_Color.rgb, float3(1, 1, 1), saturate(core * _Core));
                float m = saturate(a) * i.col.a;
                return half4(c * i.col.rgb * m * _Boost, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
