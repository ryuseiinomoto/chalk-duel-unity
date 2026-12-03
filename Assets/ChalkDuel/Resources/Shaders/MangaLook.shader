// 見た目「マンガ」：画面全体を白黒のマンガの絵にする（MangaLook.cs が、画面の効果のあとに1回だけかける）。
// - 色の少ないところ：明るさで 白・網点・黒 に分ける（網点は 45 度にならべた丸）
// - 色の強いところ（塗料・技・チーム色）：色を残して 2 段の平たい色にする（墨で塗ったように）
// - 奥行きが急に変わるところ（体のふち・壁のかど）：黒い線
// 計算は見た目の明るさ（sRGB）で行い、最後にリニアに戻す。数値は FxConfig の MANGA_*。
Shader "ChalkDuel/MangaLook"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "Manga"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _MangaPx;    // 1/幅, 1/高さ, 幅, 高さ（ピクセル）
            float4 _MangaDot;   // 網点の間かく(px), 線の太さ(px), 線になる奥行きの差, 網点の丸の大きさの倍率
            float4 _MangaTone;  // これより明るいと白, これより暗いと黒, 色を残す鮮やかさ, 色を残す明るさ
            float4 _MangaPaper; // 紙の色（リニア）
            float4 _MangaInk;   // 墨の色（リニア）
            float4 _MangaColor; // 色の明るい段, 暗い段, 段の境め, （未使用）

            // 奥行きの逆数（平らな面の上では画面の中でまっすぐ変わるので、2 回の差が 0 になる）
            float InvDepth(float2 uv)
            {
                return 1.0 / max(LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), 1e-3);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half3 lin = saturate(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb);
                half3 c = LinearToSRGB(lin);

                // ---- 色の強さ ----
                half mx = max(c.r, max(c.g, c.b));
                half mn = min(c.r, min(c.g, c.b));
                half sat = mx > 1e-3 ? (mx - mn) / mx : 0;
                half L = dot(c, half3(0.299, 0.587, 0.114));

                // ---- 網点（白から黒への間）----
                half shade = 1 - smoothstep(_MangaTone.y, _MangaTone.x, L); // 0 = 白、1 = 黒
                float2 p = uv * _MangaPx.zw / _MangaDot.x;
                float2 q = float2(p.x + p.y, p.x - p.y) * 0.70710678;
                float dist = length(frac(q) - 0.5) * 2.0;
                float r = sqrt(shade) * _MangaDot.w;
                float aa = max(fwidth(dist), 1e-3);
                half ink = 1 - smoothstep(r - aa, r + aa, dist);
                ink = shade < 0.02 ? 0 : (shade > 0.98 ? 1 : ink);
                half3 paper = LinearToSRGB(_MangaPaper.rgb);
                half3 inkC = LinearToSRGB(_MangaInk.rgb);
                half3 o = lerp(paper, inkC, ink);

                // ---- 色を残す（2 段の平たい色）----
                half keep = smoothstep(_MangaTone.z, _MangaTone.z + 0.12, sat) * smoothstep(_MangaTone.w, _MangaTone.w + 0.1, mx);
                half3 hue = c / max(mx, 1e-3);
                half3 flat = hue * (mx > _MangaColor.z ? _MangaColor.x : _MangaColor.y);
                o = lerp(o, flat, keep);

                // ---- 線（奥行きの 2 回の差）----
                float2 px = _MangaPx.xy * _MangaDot.y;
                float w0 = InvDepth(uv);
                float lap = InvDepth(uv + float2(px.x, 0)) + InvDepth(uv - float2(px.x, 0))
                          + InvDepth(uv + float2(0, px.y)) + InvDepth(uv - float2(0, px.y)) - 4.0 * w0;
                float edge = smoothstep(_MangaDot.z, _MangaDot.z * 2.0, abs(lap) / max(w0, 1e-5));
                o = lerp(o, inkC, edge);

                return half4(SRGBToLinear(o), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
