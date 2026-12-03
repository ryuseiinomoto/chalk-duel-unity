// 集中線（マンガのスピード線）：画面のふちから、決めの場面に向かって墨の線を出す（SpeedLines.cs が、出すときだけ画面の効果のあとに1回かける）。
// - 中心（_SLCenter.xy、画面の 0〜1）のまわりを角度で N 本のすじに分け、すじごとに乱数で「線があるか・太さ・どこから始まるか」を決める
// - 線は外ほど太いくさび形。内がわの丸（強さが下がるほど大きくなる）の中には出さない → 消えるときは線がふちへ引いていく
// - 乱数の種（_SLCenter.w）は C# が 1 秒に数回だけ変える（マンガのコマのように、ちらちら描き変わる）
// - 色は墨（_SLInk、リニア）。マンガの見た目（MangaLook）のあとにかけるので、線は網点や帯の影響を受けない
// 考え方は MirzaBeig/Anime-Speed-Lines（Unlicense）を参考にした。描く手順とシェーダーは Unity 6 の render graph 用に書き直した
// 数値は SpeedLines.cs の定数。
Shader "ChalkDuel/SpeedLines"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "SpeedLines"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _SLCenter; // 中心 x, y（画面の 0〜1）, 横/たて, 乱数の種
            float4 _SLShape;  // 強さ(0〜1), 内がわの丸の半径（画面の高さ=1）, すじの数, 線のある割合(0〜1)
            float4 _SLWidth;  // いちばん細い線, いちばん太い線（すじの幅=1）, 線の始まりのばらつき, 画面の高さ(px)
            float4 _SLInk;    // 墨の色（リニア）, a = 濃さ

            float Hash(float n)
            {
                return frac(sin(n * 12.9898 + 78.233) * 43758.5453);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half3 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float2 p = (uv - _SLCenter.xy) * float2(_SLCenter.z, 1.0);
                float r = length(p);
                float n = _SLShape.z;
                float a = (atan2(p.y, p.x) / 6.28318531 + 0.5) * n; // 0〜n。n は整数なので、ぐるっと一周したところでもすじがそろう
                float cell = floor(a);
                float f = frac(a);

                float seed = _SLCenter.w;
                float h1 = Hash(cell + seed * 17.0);
                float h2 = Hash(cell * 1.618 + seed * 31.0 + 5.0);
                float h3 = Hash(cell * 2.718 + seed * 13.0 + 11.0);
                float h4 = Hash(cell * 0.577 + seed * 7.0 + 23.0);

                // 線の始まり：内がわの丸 + すじごとのばらつき
                float start = _SLShape.y + h3 * _SLWidth.z;
                float grow = saturate((r - start) / 0.35);          // 始まりから外へ行くほど太く
                float w = lerp(_SLWidth.x, _SLWidth.y, h2) * grow;   // すじの中での半分の幅（0〜0.5）
                float mid = 0.5 + (h4 - 0.5) * (1.0 - 2.0 * w) * 0.8;
                // 1 px ぶんのすじの幅（角度の向き）。ふちをなめらかにする
                float aa = n / (6.28318531 * max(r, 1e-3) * _SLWidth.w);
                float line_ = 1.0 - smoothstep(w - aa, w + aa, abs(f - mid));
                line_ *= step(h1, _SLShape.w) * step(start, r);
                line_ *= smoothstep(start, start + 0.06, r);         // 始まりはとがらせる

                half3 o = lerp(src, _SLInk.rgb, saturate(line_ * _SLInk.a));
                return half4(o, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
