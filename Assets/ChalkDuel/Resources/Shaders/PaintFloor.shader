// 床の塗料を見せる（FloorPaint の平たい四角に使う）。URP 用。
// _PaintTex：RGB = 不透明さをかけた色、A = 塗料の厚さ（0〜1）。
// 厚さの変化からでこぼこ（法線）を作り、URP のふつうの光の計算（UniversalFragmentPBR）で、
// 太陽の光・影・まわりの光・映りこみを付ける。厚いところほどつやつや（ぬれた塗料）。ふちはなめらかに透ける。
Shader "ChalkDuel/PaintFloor"
{
    Properties
    {
        _PaintTex ("Paint", 2D) = "black" {}
        _WorldSize ("World Size (m)", Float) = 36
        _Height ("Height (m per thickness, exaggerated)", Float) = 0.06
        _Gloss ("Smoothness (thick)", Range(0, 1)) = 0.7
        _GlossThin ("Smoothness (thin)", Range(0, 1)) = 0.4
        _Grain ("Grain", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Offset -1, -1
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _PaintTex_TexelSize;
            float _WorldSize;
            float _Height;
            float _Gloss;
            float _GlossThin;
            float _Grain;
            CBUFFER_END
            TEXTURE2D(_PaintTex); SAMPLER(sampler_PaintTex);

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 ws : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            V vert (A a)
            {
                V o;
                o.ws = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.uv = a.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            // 小さなざらつき（塗料の粒）。0〜1
            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 frag (V i) : SV_Target
            {
                // 坂（ddx・ddy）は分かれ道の前に取る（分かれ道の中では使えない API があるため）
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float4 p = SAMPLE_TEXTURE2D_GRAD(_PaintTex, sampler_PaintTex, i.uv, dx, dy);
                float th = p.a;
                // 塗っていないところは早めに終わる（ほとんどの床はここで終わる）
                if (th < 0.004) return half4(0, 0, 0, 0);
                float3 col = p.rgb / max(th, 1e-3);

                // 厚さの坂から法線を作る（1ピクセルとなり）
                float e = _PaintTex_TexelSize.x;
                float hL = SAMPLE_TEXTURE2D_GRAD(_PaintTex, sampler_PaintTex, i.uv - float2(e, 0), dx, dy).a;
                float hR = SAMPLE_TEXTURE2D_GRAD(_PaintTex, sampler_PaintTex, i.uv + float2(e, 0), dx, dy).a;
                float hD = SAMPLE_TEXTURE2D_GRAD(_PaintTex, sampler_PaintTex, i.uv - float2(0, e), dx, dy).a;
                float hU = SAMPLE_TEXTURE2D_GRAD(_PaintTex, sampler_PaintTex, i.uv + float2(0, e), dx, dy).a;
                float perM = 1.0 / (2.0 * e * _WorldSize);
                float2 g = float2(hR - hL, hU - hD) * perM * _Height;
                // ふち（厚さが急に変わるところ）は塗料がたまって少し濃い
                float rim = saturate(length(float2(hR - hL, hU - hD)) * 2.5);
                // 粒（世界の座標で 1 m に 60 くらい）
                float2 q = i.ws.xz * 60.0;
                float n0 = Noise(q), nx = Noise(q + float2(0.35, 0)), nz = Noise(q + float2(0, 0.35));
                g += float2(nx - n0, nz - n0) * _Grain * saturate(th * 1.5);
                float3 nrm = normalize(float3(-g.x, 1.0, -g.y));

                float alpha = smoothstep(0.03, 0.35, th);
                // 塗れる範囲のふちで消す
                float2 edge = min(i.uv, 1.0 - i.uv) * _WorldSize;
                alpha *= saturate(min(edge.x, edge.y) / 0.6);

                SurfaceData s = (SurfaceData)0;
                // 厚いところは少しあざやかで濃い。大きなむら（1 m に 3 くらい）と、ふちの濃さ
                float lum = dot(col, float3(0.3, 0.59, 0.11));
                col = max(0, lerp(lum.xxx, col, 1.0 + 0.25 * saturate(th)));
                float big = Noise(i.ws.xz * 3.0 + 17.0);
                s.albedo = col * lerp(0.92, 1.0, n0) * lerp(0.9, 1.04, big) * (1.0 - 0.22 * rim) * lerp(1.0, 0.9, saturate(th - 0.6) * 2.5);
                s.alpha = alpha;
                s.metallic = 0;
                s.specular = half3(0, 0, 0);
                s.smoothness = lerp(_GlossThin, _Gloss, saturate(th * 1.2)) * lerp(0.9, 1.0, n0);
                s.occlusion = 1;
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = i.ws;
                d.positionCS = i.pos;
                d.normalWS = nrm;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nrm);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.fog);
                c.a = alpha;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
