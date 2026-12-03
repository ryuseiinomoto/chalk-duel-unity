// 見た目「マンガ」：色を残したまま、くっきりしたカラーマンガの絵にする（MangaLook.cs が、画面の効果のあとに1回だけかける）。
// - 色：明るさを 3 段の帯にそろえ（境めは少しなめらか）、鮮やかさを上げる。色合いは元のまま
// - 影（暗いところ）だけに墨の網点（45 度にならべた丸）。明るい床や壁には網点を置かない
// - 光るもの（技・属性・レア武器のように明るくて鮮やかなところ）は、元の色をそのまま残す
// - 奥行きが急に変わるところ（体のふち・壁のかど）に墨の線。近いもの（キャラ）ほど太い
// 計算は見た目の明るさ（sRGB）で行い、最後にリニアに戻す。数値は FxConfig の MANGA_*。
// 2026-12-03：はじめは白黒＋チームの色だけにしたが、「色がぼやけて見にくい・エフェクトが見づらい」でカラーに変えた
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
            float4 _MangaTone;  // 網点が出はじめる明るさ, これより暗いと網点がいちばん濃い, 網点の濃さ(0〜1), 帯の数
            float4 _MangaColor; // 鮮やかさの倍率, 明るさの帯のなめらかさ, 光るものとみなす明るさ, 光るものとみなす鮮やかさ
            float4 _MangaLine;  // 近いときの線の太さの倍率, その倍率が 1 に戻る距離(m), （未使用）, （未使用）
            float4 _MangaInk;   // 墨の色（リニア）

            float InvDepthAt(float2 uv)
            {
                return 1.0 / max(LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), 1e-3);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half3 lin = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                half3 c = LinearToSRGB(saturate(lin));

                half mx = max(c.r, max(c.g, c.b));
                half mn = min(c.r, min(c.g, c.b));
                half sat = mx > 1e-3 ? (mx - mn) / mx : 0;
                half L = dot(c, half3(0.299, 0.587, 0.114));

                // ---- 明るさを帯にそろえる（色合いはそのまま）----
                half n = _MangaTone.w;
                half f = L * n;
                half band = floor(f);
                half t = smoothstep(0.5 - _MangaColor.y, 0.5 + _MangaColor.y, frac(f));
                half Lq = saturate((band + t) / n + 0.5 / n * (1 - 1 / n)); // まん中の帯が元の明るさに近くなるよう少し持ち上げる
                half3 o = c * (Lq / max(L, 1e-3));
                half g = dot(o, half3(0.299, 0.587, 0.114));
                o = saturate(lerp(g.xxx, o, _MangaColor.x)); // 鮮やかに

                // ---- 影にだけ墨の網点 ----
                half shade = 1 - smoothstep(_MangaTone.y, _MangaTone.x, L);
                float2 p = uv * _MangaPx.zw / _MangaDot.x;
                float2 q = float2(p.x + p.y, p.x - p.y) * 0.70710678;
                float dist = length(frac(q) - 0.5) * 2.0;
                float r = sqrt(shade) * _MangaDot.w;
                float aa = max(fwidth(dist), 1e-3);
                half dotInk = (1 - smoothstep(r - aa, r + aa, dist)) * step(0.02, shade);
                half3 inkC = LinearToSRGB(_MangaInk.rgb);
                o = lerp(o, inkC, dotInk * _MangaTone.z);

                // ---- 光るもの（技・属性・レア武器）は元の色のまま ----
                half glow = smoothstep(_MangaColor.z, _MangaColor.z + 0.1, mx) * smoothstep(_MangaColor.w, _MangaColor.w + 0.15, sat);
                glow = max(glow, smoothstep(1.0, 1.6, max(lin.r, max(lin.g, lin.b)))); // 画面の効果のあとでも 1 をこえる光
                o = lerp(o, c, glow);

                // ---- 線（奥行きの逆数の 2 回の差）。近いほど太く ----
                float w0 = InvDepthAt(uv);
                float near = saturate((1.0 / w0) / _MangaLine.y);
                float2 px = _MangaPx.xy * _MangaDot.y * lerp(_MangaLine.x, 1.0, near);
                float lap = InvDepthAt(uv + float2(px.x, 0)) + InvDepthAt(uv - float2(px.x, 0))
                          + InvDepthAt(uv + float2(0, px.y)) + InvDepthAt(uv - float2(0, px.y)) - 4.0 * w0;
                float edge = smoothstep(_MangaDot.z, _MangaDot.z * 2.0, abs(lap) / max(w0, 1e-5));
                o = lerp(o, inkC, edge * (1 - glow * 0.7));

                return half4(SRGBToLinear(o), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
