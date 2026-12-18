using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.Sounds
{
    /// <summary>
    /// 効果音（JS: index.html の sfx）。音のファイルはなく、はじめに全部の AudioClip を計算して作っておき、鳴らすときは PlayOneShot だけ
    /// （鳴らすたびにメモリを取らない）。
    ///
    /// どの音も、いちばん下の層は JS の音をそのまま写したもの：
    ///  - 発振器（JS: P の表）＝はじめの高さから終わりの高さへ指数で変わる、音量は指数で 0.001 まで下がる、長さで止める。
    ///    矩形波・のこぎり波は PolyBLEP で折り返しのにごりをおさえる（Web Audio の発振器も帯域を制限している）。位相の始まりも Web Audio と同じ 0。
    ///  - swing＝0.08 秒のノイズ（直線で小さくなる）→ 帯域フィルター 2500 Hz（Q 1、Web Audio の BiquadFilter と同じ式）→ 音量 0.22。
    /// その上に、手ごたえ（爽快感）を出す層を重ねる（JS にはない。利用者の指示 2026-12-03）：
    ///  - hit：低い「ドン」（高さが急に下がるサイン波）＋高い「パキッ」（帯域ノイズ）＋チョークの「ザリッ」（まばらなはじけ）＋短いノイズ
    ///  - hit2・hit3：コンボの2発目・3発目。少しずつ高く、3発目はいちばん重い
    ///  - ko：長い低音の「ドーン」と、くずれる音
    ///  - zap（いなずま）：大きな「バリッ」と、あとに残るゴロゴロ
    ///  - cast・dash・jump・land・shot・swing・block：風を切る音や小さな打撃を足す
    /// どれも最後にやわらかく頭をおさえる（tanh）。
    /// NOTE: 耳での確かめはまだ（音を出せる環境で確かめていない）。音量のつり合いは数値の上だけで決めた。
    /// </summary>
    public sealed class SfxPlayer
    {
        /// <summary>鳴らせる名前（GameRoot から Play に渡す）</summary>
        public static readonly string[] Names =
        {
            "hit", "hit2", "hit3", "block", "cast", "zap", "ko", "point", "fizzle", "dash", "jump", "land", "shot", "swing",
            "slash", "logo", "tap", // 起動画面（タイトルの一閃・ロゴ・ボタン。docs/home-screen.md）
        };

        private const int PoolSize = 6;

        private readonly AudioSource source;
        private readonly AudioSource[] pool = new AudioSource[PoolSize];
        private int poolNext;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly List<KeyValuePair<float, string>> delayed = new List<KeyValuePair<float, string>>();

        public SfxPlayer(GameObject host)
        {
            source = NewSource(host);
            for (int i = 0; i < PoolSize; i++) pool[i] = NewSource(host);
            int rate = AudioSettings.outputSampleRate;
            if (rate < 8000) rate = 44100;
            Synth sy = new Synth(rate, 20261203);
            for (int i = 0; i < Names.Length; i++)
            {
                float[] data = Make(sy, Names[i]);
                AudioClip c = AudioClip.Create(Names[i], data.Length, 1, rate, false);
                c.SetData(data, 0);
                clips[Names[i]] = c;
            }
        }

        private static AudioSource NewSource(GameObject host)
        {
            AudioSource s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        public void Play(string name)
        {
            AudioClip c;
            if (clips.TryGetValue(name, out c)) source.PlayOneShot(c);
        }

        /// <summary>高さと音量を変えて鳴らす（pitch 1 ＝そのまま。連打で同じ音が続かないように少しずらす、など）</summary>
        public void Play(string name, float pitch, float volume)
        {
            AudioClip c;
            if (!clips.TryGetValue(name, out c)) return;
            if (Mathf.Approximately(pitch, 1f))
            {
                source.PlayOneShot(c, volume);
                return;
            }
            AudioSource s = pool[poolNext];
            poolNext = (poolNext + 1) % PoolSize;
            s.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            s.PlayOneShot(c, volume);
        }

        /// <summary>少しあとで鳴らす（JS: setTimeout(() => sfx('point'), 300)）</summary>
        public void PlayLater(string name, float delaySec)
        {
            delayed.Add(new KeyValuePair<float, string>(Time.unscaledTime + delaySec, name));
        }

        public void Update()
        {
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < delayed[i].Key) continue;
                Play(delayed[i].Value);
                delayed.RemoveAt(i);
            }
        }

        // ================= 音の中身 =================

        private static float[] Make(Synth s, string name)
        {
            switch (name)
            {
                case "hit": return Hit(s, 1f, 0f);
                case "hit2": return Hit(s, 1.07f, 0.4f);
                case "hit3": return Hit(s, 1.14f, 1f);
                case "block":
                {
                    float[] b = s.Buf(0.22f);
                    s.Web(b, 700f, 500f, 0.1f, Wave.Triangle, 0.2f);
                    // かたい物に当たった「キン」（倍音がずれたサイン波）
                    s.Osc(b, 0f, 0.18f, 1850f, 1800f, Wave.Sine, 0.09f, 0.001f);
                    s.Osc(b, 0f, 0.12f, 2930f, 2900f, Wave.Sine, 0.05f, 0.001f);
                    s.Noise(b, 0f, 0.025f, 0.35f, 0.0005f, Filter.BandPass, 4000f, 4000f, 1.2f, false);
                    return s.Finish(b, 1f);
                }
                case "cast":
                {
                    float[] b = s.Buf(0.34f);
                    s.Web(b, 400f, 900f, 0.2f, Wave.Sawtooth, 0.12f);
                    // 上がっていく「シュワッ」
                    s.Noise(b, 0f, 0.3f, 0.5f, 0.06f, Filter.BandPass, 600f, 3500f, 2f, false);
                    s.Osc(b, 0.04f, 0.22f, 1200f, 2400f, Wave.Sine, 0.05f, 0.001f);
                    return s.Finish(b, 1f);
                }
                case "zap":
                {
                    float[] b = s.Buf(1.25f);
                    s.Web(b, 1200f, 80f, 0.3f, Wave.Sawtooth, 0.18f);
                    // 落ちた瞬間の「バリッ」（広い帯域のノイズ）とはじけ
                    s.Noise(b, 0f, 0.07f, 0.9f, 0.0005f, Filter.HighPass, 700f, 700f, 0.7f, false);
                    s.Crackle(b, 0f, 0.35f, 26, 0.55f, 1500f);
                    // あとに残るゴロゴロ（低い帯域のノイズと、ゆっくり下がる低いサイン波）
                    s.Noise(b, 0.02f, 1.2f, 3f, 0.04f, Filter.LowPass, 220f, 90f, 0.9f, false);
                    s.Osc(b, 0f, 0.9f, 62f, 34f, Wave.Sine, 0.35f, 0.001f);
                    return s.Finish(b, 1.2f);
                }
                case "ko":
                {
                    float[] b = s.Buf(1.05f);
                    s.Web(b, 300f, 40f, 0.6f, Wave.Square, 0.25f);
                    // 重い「ドーン」
                    s.Osc(b, 0f, 0.9f, 110f, 28f, Wave.Sine, 0.7f, 0.001f);
                    s.Noise(b, 0f, 0.05f, 0.9f, 0.0005f, Filter.BandPass, 2600f, 2600f, 0.8f, false);
                    s.Noise(b, 0f, 0.7f, 1.8f, 0.003f, Filter.LowPass, 600f, 120f, 0.8f, false);
                    // くずれるチョーク
                    s.Crackle(b, 0.03f, 0.5f, 30, 0.35f, 1800f);
                    return s.Finish(b, 1.3f);
                }
                case "stage":
                {
                    // ための段が上がった（JS にない）。短い「ピッ」。高さは Play の pitch で段ごとに変える
                    float[] b = s.Buf(0.1f);
                    s.Osc(b, 0f, 0.09f, 1320f, 1320f, Wave.Triangle, 0.22f, 0.002f);
                    return s.Finish(b, 1f);
                }
                case "point":
                {
                    float[] b = s.Buf(0.42f);
                    s.Web(b, 523f, 1046f, 0.3f, Wave.Triangle, 0.2f);
                    s.Osc(b, 0.06f, 0.34f, 1568f, 2093f, Wave.Sine, 0.04f, 0.001f); // うすいきらめき
                    return s.Finish(b, 1f);
                }
                case "fizzle":
                {
                    float[] b = s.Buf(0.22f);
                    s.Web(b, 200f, 120f, 0.15f, Wave.Sine, 0.15f);
                    s.Noise(b, 0f, 0.2f, 0.12f, 0.01f, Filter.HighPass, 3000f, 3000f, 0.7f, true); // 「プシュ」
                    return s.Finish(b, 1f);
                }
                case "dash":
                {
                    float[] b = s.Buf(0.2f);
                    s.Web(b, 300f, 600f, 0.08f, Wave.Sine, 0.12f);
                    s.Noise(b, 0f, 0.16f, 0.7f, 0.02f, Filter.BandPass, 700f, 2800f, 1.5f, false); // 風を切る
                    return s.Finish(b, 1f);
                }
                case "jump":
                {
                    float[] b = s.Buf(0.2f);
                    s.Web(b, 250f, 500f, 0.12f, Wave.Sine, 0.12f);
                    s.Noise(b, 0f, 0.14f, 0.45f, 0.015f, Filter.BandPass, 500f, 1600f, 1.2f, false);
                    s.Osc(b, 0f, 0.06f, 120f, 70f, Wave.Sine, 0.15f, 0.001f); // ける音
                    return s.Finish(b, 1f);
                }
                case "land":
                {
                    float[] b = s.Buf(0.32f);
                    s.Web(b, 120f, 50f, 0.2f, Wave.Square, 0.2f);
                    s.Osc(b, 0f, 0.25f, 105f, 38f, Wave.Sine, 0.6f, 0.001f);
                    s.Noise(b, 0f, 0.22f, 0.9f, 0.002f, Filter.LowPass, 900f, 250f, 0.8f, false); // 土ぼこり
                    s.Crackle(b, 0f, 0.15f, 8, 0.2f, 1500f);
                    return s.Finish(b, 1.2f);
                }
                case "shot":
                {
                    float[] b = s.Buf(0.14f);
                    s.Web(b, 600f, 300f, 0.08f, Wave.Triangle, 0.12f);
                    s.Noise(b, 0f, 0.1f, 0.5f, 0.004f, Filter.BandPass, 2600f, 1200f, 1.4f, false); // 「シュッ」
                    return s.Finish(b, 1f);
                }
                case "grab":
                {
                    // つかんだ（JS にない）。短く固い「ガッ」：低い音を短く切って、高いところに小さな「カチッ」
                    float[] b = s.Buf(0.16f);
                    s.Osc(b, 0f, 0.1f, 140f, 70f, Wave.Square, 0.35f, 0.001f);
                    s.Noise(b, 0f, 0.02f, 0.9f, 0.0003f, Filter.BandPass, 2200f, 2200f, 1f, false);
                    s.Noise(b, 0.005f, 0.07f, 0.6f, 0.001f, Filter.LowPass, 900f, 300f, 0.8f, false);
                    return s.Finish(b, 1.1f);
                }
                case "throw":
                {
                    // 投げた（JS にない）。重い物を振る「ブン」
                    float[] b = s.Buf(0.26f);
                    s.Noise(b, 0f, 0.22f, 0.7f, 0.04f, Filter.BandPass, 400f, 1400f, 1.6f, false);
                    s.Osc(b, 0f, 0.18f, 90f, 160f, Wave.Sine, 0.25f, 0.002f);
                    return s.Finish(b, 1f);
                }
                case "slash":
                {
                    // タイトルの一閃（JS にない）。刃が走る「シャキン」：風を切る音のすぐあとに、高い金物の音が長めに残る
                    float[] b = s.Buf(0.6f);
                    s.Noise(b, 0f, 0.1f, 0.6f, 0.01f, Filter.BandPass, 1500f, 5200f, 2f, false);
                    s.Noise(b, 0.05f, 0.03f, 0.5f, 0.0005f, Filter.HighPass, 5000f, 5000f, 0.8f, false);
                    s.Osc(b, 0.06f, 0.5f, 2640f, 2600f, Wave.Sine, 0.1f, 0.001f);
                    s.Osc(b, 0.06f, 0.42f, 3960f, 3900f, Wave.Sine, 0.06f, 0.001f);
                    s.Osc(b, 0.06f, 0.3f, 5730f, 5650f, Wave.Sine, 0.035f, 0.001f);
                    return s.Finish(b, 1.1f);
                }
                case "logo":
                {
                    // タイトルのロゴが出る（JS にない）。重い「ドン」：低い音が下がりながら残り、頭に短い打つ音
                    float[] b = s.Buf(0.7f);
                    s.Osc(b, 0f, 0.6f, 95f, 34f, Wave.Sine, 0.85f, 0.001f);
                    s.Osc(b, 0f, 0.22f, 190f, 70f, Wave.Triangle, 0.3f, 0.001f);
                    s.Noise(b, 0f, 0.3f, 0.8f, 0.002f, Filter.LowPass, 1400f, 180f, 0.8f, false);
                    s.Noise(b, 0f, 0.03f, 0.5f, 0.0005f, Filter.BandPass, 2600f, 2600f, 1f, false);
                    return s.Finish(b, 1.3f);
                }
                case "tap":
                {
                    // ボタンを押した（JS にない）。チョークで軽くたたく「コッ」
                    float[] b = s.Buf(0.09f);
                    s.Osc(b, 0f, 0.06f, 760f, 520f, Wave.Triangle, 0.22f, 0.001f);
                    s.Noise(b, 0f, 0.02f, 0.35f, 0.0005f, Filter.BandPass, 3200f, 3200f, 1.2f, false);
                    return s.Finish(b, 1f);
                }
                case "swing":
                {
                    float[] b = s.Buf(0.18f);
                    s.Noise(b, 0f, 0.08f, 0.22f, 0f, Filter.BandPass, 2500f, 2500f, 1f, true); // JS の swing そのまま
                    s.Noise(b, 0f, 0.15f, 0.55f, 0.03f, Filter.BandPass, 900f, 3200f, 2.2f, false); // 「ヒュッ」と高くなる
                    return s.Finish(b, 1f);
                }
            }
            return new float[1];
        }

        /// <summary>当たった音。pitch でコンボごとに少し高く、heavy（0〜1）で低音と長さを足す</summary>
        private static float[] Hit(Synth s, float pitch, float heavy)
        {
            float[] b = s.Buf(0.3f + 0.08f * heavy);
            s.Web(b, 180f * pitch, 60f * pitch, 0.12f, Wave.Square, 0.2f);
            // 低い「ドン」
            s.Osc(b, 0f, 0.16f + 0.08f * heavy, 165f * pitch, 46f, Wave.Sine, 0.5f + 0.2f * heavy, 0.001f);
            // 高い「パキッ」
            s.Noise(b, 0f, 0.035f, 1.3f, 0.0003f, Filter.BandPass, 3300f * pitch, 2600f * pitch, 0.9f, false);
            // チョークの「ザリッ」
            s.Crackle(b, 0.004f, 0.11f + 0.05f * heavy, 12 + (int)(8 * heavy), 0.32f, 1800f);
            // 短いノイズ（ぶつかった空気）
            s.Noise(b, 0f, 0.06f, 0.5f + 0.3f * heavy, 0.0005f, Filter.LowPass, 1400f, 500f, 0.7f, false);
            return s.Finish(b, 1.1f + 0.2f * heavy);
        }

        // ================= 音を作る道具（はじめに1回だけ使う）=================

        private enum Wave { Sine, Square, Triangle, Sawtooth }

        private enum Filter { None, LowPass, HighPass, BandPass }

        private sealed class Synth
        {
            private readonly int rate;
            private readonly System.Random rnd;

            public Synth(int rate, int seed)
            {
                this.rate = rate;
                rnd = new System.Random(seed);
            }

            public float[] Buf(float sec)
            {
                return new float[Mathf.Max(1, (int)(sec * rate))];
            }

            private float Rand()
            {
                return (float)rnd.NextDouble() * 2f - 1f;
            }

            /// <summary>JS の P の表の1行（JS: createOscillator と exponentialRampToValueAtTime 2つ、stop(t + dur)）</summary>
            public void Web(float[] b, float f0, float f1, float dur, Wave w, float vol)
            {
                Osc(b, 0f, dur, f0, f1, w, vol, 0f);
            }

            /// <summary>
            /// 発振器。高さは f0 → f1、音量は vol → 0.001 をどちらも指数で変える（Web Audio の exponentialRamp と同じ式）。
            /// attack 秒かけて立ち上げる（0 ならいきなり）。長さで止める
            /// </summary>
            public void Osc(float[] b, float t0, float dur, float f0, float f1, Wave w, float vol, float attack)
            {
                int s0 = (int)(t0 * rate), n = (int)(dur * rate);
                double phase = 0;
                for (int i = 0; i < n && s0 + i < b.Length; i++)
                {
                    float u = (float)i / n;
                    float f = f0 * Mathf.Pow(f1 / f0, u);
                    float g = vol * Mathf.Pow(0.001f / vol, u);
                    if (attack > 0f) g *= Mathf.Min(1f, i / (attack * rate));
                    double dt = f / rate;
                    float ph = (float)phase;
                    float v;
                    switch (w)
                    {
                        case Wave.Square:
                            v = (ph < 0.5f ? 1f : -1f) + PolyBlep(ph, (float)dt) - PolyBlep(Frac(ph + 0.5f), (float)dt);
                            break;
                        case Wave.Sawtooth:
                        {
                            float q = Frac(ph + 0.5f); // Web Audio ののこぎり波は 0 から上がりはじめる
                            v = 2f * q - 1f - PolyBlep(q, (float)dt);
                            break;
                        }
                        case Wave.Triangle:
                            v = ph < 0.25f ? 4f * ph : ph < 0.75f ? 2f - 4f * ph : 4f * ph - 4f;
                            break;
                        default:
                            v = Mathf.Sin(ph * Mathf.PI * 2f);
                            break;
                    }
                    b[s0 + i] += v * g;
                    phase += dt;
                    if (phase >= 1.0) phase -= 1.0;
                }
            }

            /// <summary>
            /// ノイズ。音量は attack 秒で立ち上げて、linear なら直線で 0 へ、そうでなければ指数で 0.001 倍へ下げる。
            /// フィルターの高さは fA → fB へ指数で動かす（Q はそのまま）。フィルターの余韻のぶん、長さより少し先まで書く
            /// </summary>
            public void Noise(float[] b, float t0, float dur, float vol, float attack, Filter type, float fA, float fB, float q, bool linear)
            {
                int s0 = (int)(t0 * rate), n = (int)(dur * rate), tail = rate / 50;
                Biquad bq = new Biquad();
                for (int i = 0; i < n + tail && s0 + i < b.Length; i++)
                {
                    float u = Mathf.Min(1f, (float)i / n);
                    float env = i >= n ? 0f : linear ? 1f - u : Mathf.Pow(0.001f, u);
                    if (attack > 0f) env *= Mathf.Min(1f, i / (attack * rate));
                    float x = i < n ? Rand() * env : 0f;
                    if (type != Filter.None)
                    {
                        if ((i & 15) == 0 || i == 0) bq.Set(type, fA * Mathf.Pow(fB / fA, u), q, rate);
                        x = bq.Process(x);
                    }
                    b[s0 + i] += x * vol;
                }
            }

            /// <summary>まばらなはじけ（チョークがくだける「ザリザリ」）。count 個の短いノイズを、はじめに多めにちらす</summary>
            public void Crackle(float[] b, float t0, float dur, int count, float vol, float hp)
            {
                int s0 = (int)(t0 * rate), n = (int)(dur * rate), tail = rate / 100;
                float[] tmp = new float[n + tail];
                for (int c = 0; c < count; c++)
                {
                    float u = (float)rnd.NextDouble();
                    u *= u; // はじめのほうに多く
                    int at = (int)(u * n);
                    int len = (int)((0.002f + 0.006f * (float)rnd.NextDouble()) * rate);
                    float amp = (0.4f + 0.6f * (float)rnd.NextDouble()) * (1f - 0.7f * u);
                    for (int i = 0; i < len && at + i < tmp.Length; i++) tmp[at + i] += Rand() * amp * Mathf.Pow(0.01f, (float)i / len);
                }
                Biquad bq = new Biquad();
                bq.Set(Filter.HighPass, hp, 0.7f, rate);
                for (int i = 0; i < tmp.Length && s0 + i < b.Length; i++) b[s0 + i] += bq.Process(tmp[i]) * vol;
            }

            /// <summary>
            /// やわらかく頭をおさえて（tanh(x × drive) ÷ drive。小さい音は元の大きさのまま、大きいところだけ詰まる）、
            /// 終わりを 3 ミリ秒でしぼる。drive が大きいほど詰まった音になる
            /// </summary>
            public float[] Finish(float[] b, float drive)
            {
                int fade = Mathf.Min(b.Length, rate * 3 / 1000);
                for (int i = 0; i < b.Length; i++)
                {
                    float v = Tanh(b[i] * drive) / drive;
                    int left = b.Length - 1 - i;
                    if (left < fade) v *= (float)left / fade;
                    b[i] = v;
                }
                return b;
            }

            private static float Tanh(float x)
            {
                return (float)System.Math.Tanh(x);
            }

            private static float Frac(float x)
            {
                return x - Mathf.Floor(x);
            }

            /// <summary>折り返しのにごりをおさえる補正（PolyBLEP）</summary>
            private static float PolyBlep(float t, float dt)
            {
                if (dt <= 0f) return 0f;
                if (t < dt)
                {
                    t /= dt;
                    return t + t - t * t - 1f;
                }
                if (t > 1f - dt)
                {
                    t = (t - 1f) / dt;
                    return t * t + t + t + 1f;
                }
                return 0f;
            }
        }

        /// <summary>2次のフィルター（Web Audio の BiquadFilterNode と同じ RBJ の式。bandpass はいちばん上が 0 dB）</summary>
        private sealed class Biquad
        {
            private double b0, b1, b2, a1, a2, x1, x2, y1, y2;

            public void Set(Filter type, float f, float q, int rate)
            {
                f = Mathf.Clamp(f, 10f, rate * 0.45f);
                double w0 = 2.0 * System.Math.PI * f / rate;
                double cs = System.Math.Cos(w0), sn = System.Math.Sin(w0);
                double alpha = sn / (2.0 * q);
                double a0 = 1.0 + alpha;
                switch (type)
                {
                    case Filter.LowPass:
                        b0 = (1.0 - cs) / 2.0;
                        b1 = 1.0 - cs;
                        b2 = (1.0 - cs) / 2.0;
                        break;
                    case Filter.HighPass:
                        b0 = (1.0 + cs) / 2.0;
                        b1 = -(1.0 + cs);
                        b2 = (1.0 + cs) / 2.0;
                        break;
                    default:
                        b0 = alpha;
                        b1 = 0.0;
                        b2 = -alpha;
                        break;
                }
                a1 = -2.0 * cs;
                a2 = 1.0 - alpha;
                b0 /= a0;
                b1 /= a0;
                b2 /= a0;
                a1 /= a0;
                a2 /= a0;
            }

            public float Process(float x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                return (float)y;
            }
        }
    }
}
