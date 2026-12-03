// 見た目「マンガ」：画面全体を白黒のマンガの絵にする（MangaLook.cs が、画面の効果のあとに1回だけかける）。
// - 色の少ないところ：明るさで 白・網点・黒 に分ける（網点は 45 度にならべた丸）
// - チームの色（塗料・マフラー・武器）：色を残して 2 段の平たい色にする（墨で塗ったように）。ほかの色は白黒にする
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
            float4 _MangaTone;  // これより明るいと白, これより暗いと黒, （未使用）, 色を残す明るさ
            float4 _MangaPaper; // 紙の色（リニア）
            float4 _MangaInk;   // 墨の色（リニア）
            float4 _MangaColor; // 色の明るい段, 暗い段, 段の境め, 残す色合いのはば（0〜1 の色相で、片側）
            float4 _MangaHue;   // 残す色合い（0〜1 の色相）: 自分の色, 相手の色, 自分の色を残す鮮やかさ, 相手の色を残す鮮やかさ
            float4 _MangaTeam1; // 残すときに塗る色（sRGB）: 自分の色
            float4 _MangaTeam2; // 相手の色

            // 色相（0〜1）
            half Hue(half3 c, half mx, half mn)
            {
                half d = max(mx - mn, 1e-4);
                half h = mx == c.r ? (c.g - c.b) / d : (mx == c.g ? 2 + (c.b - c.r) / d : 4 + (c.r - c.g) / d);
                return frac(h / 6 + 1);
            }

            // 色相の近さ（1 = 同じ、0 = はばより遠い）。0 と 1 はつながっている
            half HueNear(half h, half target, half width)
            {
                half d = abs(h - target);
                d = min(d, 1 - d);
                return 1 - smoothstep(width * 0.6, width, d);
            }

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
                // チームの色（と、それに近い色合い）だけ残す。木やレンガのオレンジ・茶色は残さない
                // 鮮やかさの下限はチームごと（黄色は黒板の緑が日に照らされたカーキ色と近いので高め、ピンクはうすい塗料も拾う）。
                // 残すところは、うすくても元のチームの色（鮮やかなまま）で塗る
                half h = Hue(c, mx, mn);
                half k1 = HueNear(h, _MangaHue.x, _MangaColor.w) * smoothstep(_MangaHue.z, _MangaHue.z + 0.1, sat);
                half k2 = HueNear(h, _MangaHue.y, _MangaColor.w) * smoothstep(_MangaHue.w, _MangaHue.w + 0.1, sat);
                half keep = max(k1, k2) * smoothstep(_MangaTone.w, _MangaTone.w + 0.1, mx);
                half3 team = k1 >= k2 ? _MangaTeam1.rgb : _MangaTeam2.rgb;
                half3 flat = team * (mx > _MangaColor.z ? _MangaColor.x : _MangaColor.y);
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
