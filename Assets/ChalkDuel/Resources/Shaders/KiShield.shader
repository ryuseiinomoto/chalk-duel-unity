// 気の技のシールド。URP 用。半透明のエネルギーの膜（premultiplied：Blend One OneMinusSrcAlpha）。光は当てない。
// - ふちほど明るい（フレネル）。ふちの色 _Rim はチームの色をまぜたもの
// - 六角形のうすい模様が、ゆっくり流れるノイズで明るさを変える
// - 当たったところから波紋が広がる（_Hit0〜3：xyz = 当たった向き（玉の中心から、長さ 1）、w = 当たってからの秒。0.8 秒で消える）
// - _Dissolve（0→1）でノイズにそってほどけて消える。_Alpha は全体の濃さ（消える前のちらつき）
// - 床の近くはうすくする（床にめりこむところが目立たないように）
// 重さ：値ノイズ 2 回だけ。テクスチャは読まない。
Shader "ChalkDuel/KiShield"
{
    Properties
    {
        _Color ("Color", Color) = (0.6,0.9,1,1)
        _Rim ("Rim", Color) = (0.6,0.9,1,1)
        _Alpha ("Alpha", Float) = 1
        _Boost ("Boost", Float) = 1.6
        _Dissolve ("Dissolve", Float) = 0
        _Hit0 ("Hit0", Vector) = (0,0,1,9)
        _Hit1 ("Hit1", Vector) = (0,0,1,9)
        _Hit2 ("Hit2", Vector) = (0,0,1,9)
        _Hit3 ("Hit3", Vector) = (0,0,1,9)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _Rim;
            float _Alpha;
            float _Boost;
            float _Dissolve;
            float4 _Hit0;
            float4 _Hit1;
            float4 _Hit2;
            float4 _Hit3;
            CBUFFER_END

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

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

            // 六角形のふちからの近さ（0 = ふちの上）
            float HexEdge(float2 p)
            {
                p.x *= 1.1547;
                p.y += fmod(floor(p.x), 2.0) * 0.5;
                p = abs(frac(p) - 0.5);
                return abs(max(p.x * 1.5 + p.y, p.y * 2.0) - 1.0);
            }

            // 1 つの当たりの波紋と、当たった点の光
            void Ripple(float4 h, float3 d, inout float ripple, inout float flash)
            {
                if (h.w >= 0.8) return;
                float ang = acos(clamp(dot(d, h.xyz), -1.0, 1.0));
                float front = h.w * 4.0;
                float k = 1.0 - h.w / 0.8;
                float x = (ang - front) / 0.2;
                ripple += exp(-x * x) * k;
                flash += exp(-ang * ang * 16.0) * saturate(1.0 - h.w / 0.2);
            }

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V
            {
                float4 pos : SV_POSITION;
                float3 nw : TEXCOORD0;
                float3 wp : TEXCOORD1;
                float3 po : TEXCOORD2;
            };

            V vert (A a)
            {
                V o;
                float3 w = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(w);
                o.nw = TransformObjectToWorldNormal(a.n);
                o.wp = w;
                o.po = a.pos.xyz;
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                float3 N = normalize(i.nw);
                float3 Vd = normalize(_WorldSpaceCameraPos - i.wp);
                float ndv = saturate(dot(N, Vd));
                float rim = pow(1.0 - ndv, 2.5);
                float3 d = normalize(i.po);

                // 六角形の模様（経度 18 列 × 緯度 9 段）
                float2 suv = float2(atan2(d.z, d.x) / (2.0 * PI) * 18.0, asin(clamp(d.y, -1.0, 1.0)) / PI * 10.0);
                float flow = Noise(d * 3.0 + float3(0, _Time.y * 0.9, _Time.y * 0.4));
                float hex = (1.0 - smoothstep(0.02, 0.1, HexEdge(suv))) * (0.2 + 0.8 * flow);

                float ripple = 0;
                float flash = 0;
                Ripple(_Hit0, d, ripple, flash);
                Ripple(_Hit1, d, ripple, flash);
                Ripple(_Hit2, d, ripple, flash);
                Ripple(_Hit3, d, ripple, flash);

                // ほどけて消える（ふちは明るく）
                float dn = Noise(d * 7.0);
                float keep = smoothstep(_Dissolve, _Dissolve + 0.08, dn);
                float burn = (1.0 - keep) * step(_Dissolve, dn + 0.15) * step(0.001, _Dissolve);

                float ground = smoothstep(-0.95, -0.6, d.y);

                float3 col = _Color.rgb * (0.10 + hex * (0.35 + rim))
                           + _Rim.rgb * rim * 1.5
                           + (_Rim.rgb + 0.5) * ripple * 1.6
                           + flash * 1.6
                           + _Rim.rgb * burn * 2.0;
                float a = saturate(0.08 + rim * 0.55 + hex * 0.12 + ripple * 0.45 + flash * 0.6);
                float m = _Alpha * max(keep, burn) * ground;
                return half4(col * _Boost * m, a * m);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
