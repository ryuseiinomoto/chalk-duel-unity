using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.Sounds
{
    /// <summary>
    /// 効果音（JS: sound.js の sfx）。音のファイルはなく、JS の表（はじめの高さ・終わりの高さ・長さ・波の形・音量）から
    /// はじめに AudioClip を作っておいて鳴らす。かんたんな写しで、JS とまったく同じ音ではない。
    /// TODO: swing の帯域フィルター（JS: bandpass 2500 Hz）は入れていない。音の作りは音の設計書で決め直す。
    /// </summary>
    public sealed class SfxPlayer
    {
        private enum Wave { Sine, Square, Triangle, Sawtooth }

        private struct Tone
        {
            public float F0, F1, Dur, Vol;
            public Wave W;

            public Tone(float f0, float f1, float dur, Wave w, float vol)
            {
                F0 = f0;
                F1 = f1;
                Dur = dur;
                W = w;
                Vol = vol;
            }
        }

        // JS: sound.js の P の表
        private static readonly Dictionary<string, Tone> Table = new Dictionary<string, Tone>
        {
            { "hit", new Tone(180f, 60f, 0.12f, Wave.Square, 0.2f) },
            { "block", new Tone(700f, 500f, 0.1f, Wave.Triangle, 0.2f) },
            { "cast", new Tone(400f, 900f, 0.2f, Wave.Sawtooth, 0.12f) },
            { "zap", new Tone(1200f, 80f, 0.3f, Wave.Sawtooth, 0.18f) },
            { "ko", new Tone(300f, 40f, 0.6f, Wave.Square, 0.25f) },
            { "point", new Tone(523f, 1046f, 0.3f, Wave.Triangle, 0.2f) },
            { "fizzle", new Tone(200f, 120f, 0.15f, Wave.Sine, 0.15f) },
            { "dash", new Tone(300f, 600f, 0.08f, Wave.Sine, 0.12f) },
            { "jump", new Tone(250f, 500f, 0.12f, Wave.Sine, 0.12f) },
            { "land", new Tone(120f, 50f, 0.2f, Wave.Square, 0.2f) },
            { "shot", new Tone(600f, 300f, 0.08f, Wave.Triangle, 0.12f) },
        };

        /// <summary>swing（ノイズ）の長さと音量（JS: sampleRate * 0.08、gain 0.22）</summary>
        private const float SwingDur = 0.08f, SwingVol = 0.22f;
        private const int Rate = 44100; // 見た目だけ（音の細かさ）

        private readonly AudioSource source;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly List<KeyValuePair<float, string>> delayed = new List<KeyValuePair<float, string>>();

        public SfxPlayer(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            foreach (KeyValuePair<string, Tone> kv in Table) clips[kv.Key] = MakeTone(kv.Key, kv.Value);
            clips["swing"] = MakeNoise();
        }

        public void Play(string name)
        {
            AudioClip c;
            if (clips.TryGetValue(name, out c)) source.PlayOneShot(c);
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

        private static AudioClip MakeTone(string name, Tone t)
        {
            int n = Mathf.Max(1, (int)(t.Dur * Rate));
            float[] data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                // 高さと音量は指数で変える（JS: exponentialRampToValueAtTime）
                float f = t.F0 * Mathf.Pow(t.F1 / t.F0, u);
                float g = t.Vol * Mathf.Pow(0.001f / t.Vol, u);
                phase += f / Rate;
                float ph = (float)(phase - System.Math.Floor(phase));
                float s;
                switch (t.W)
                {
                    case Wave.Square: s = ph < 0.5f ? 1f : -1f; break;
                    case Wave.Triangle: s = 1f - 4f * Mathf.Abs(ph - 0.5f); break;
                    case Wave.Sawtooth: s = 2f * ph - 1f; break;
                    default: s = Mathf.Sin(ph * Mathf.PI * 2f); break;
                }
                data[i] = s * g;
            }
            AudioClip c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeNoise()
        {
            int n = (int)(SwingDur * Rate);
            float[] data = new float[n];
            System.Random r = new System.Random(1);
            for (int i = 0; i < n; i++) data[i] = ((float)r.NextDouble() * 2f - 1f) * (1f - (float)i / n) * SwingVol;
            AudioClip c = AudioClip.Create("swing", n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
