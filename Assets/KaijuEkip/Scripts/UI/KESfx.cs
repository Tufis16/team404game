// Kaiju Ekibi — sesler kodla üretilir. Resources/KESounds/<ad>.wav koyarsan o dosya kullanılır.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    public class KESfx : MonoBehaviour
    {
        public static KESfx I;
        AudioSource src, loop;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        const int SR = 44100;

        void Awake()
        {
            I = this;
            src = GetComponent<AudioSource>(); if (!src) src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0;
            loop = gameObject.AddComponent<AudioSource>(); loop.playOnAwake = false; loop.loop = true; loop.spatialBlend = 0; loop.volume = 0.35f;
        }

        static AudioClip Make(string name, float dur, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(dur * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Clamp(f(t), -1, 1); }
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); return c;
        }
        static float Env(float t, float a, float dur) => t < a ? t / a : Mathf.Max(0, 1 - (t - a) / Mathf.Max(0.001f, dur - a));
        static readonly System.Random R = new System.Random(7);
        static float Noise() => (float)(R.NextDouble() * 2 - 1);
        static AudioClip Tone(string name, string type, float f0, float f1, float dur, float peak, bool env = true)
        {
            float ph = 0;
            return Make(name, dur, t =>
            {
                float f = Mathf.Lerp(f0, f1, t / dur); ph += 2 * Mathf.PI * f / SR;
                float w = type == "sq" ? (Mathf.Sin(ph) >= 0 ? 0.5f : -0.5f) : type == "saw" ? (ph / Mathf.PI % 2) - 1 : Mathf.Sin(ph);
                return w * peak * (env ? Env(t, 0.005f, dur) : 1);
            });
        }
        static AudioClip Noi(string name, float dur, float peak, float lp, bool env = true)
        {
            float y = 0;
            return Make(name, dur, t => { y += (Noise() - y) * lp; return y * peak * (env ? Env(t, 0.003f, dur) : 1); });
        }

        AudioClip Get(string k)
        {
            if (clips.TryGetValue(k, out var c)) return c;
            c = Resources.Load<AudioClip>("KESounds/" + k);
            if (!c)
                c = k switch
                {
                    "rocket" => Noi(k, 0.35f, 0.5f, 0.12f),
                    "boom" => Noi(k, 1.1f, 0.95f, 0.06f),
                    "stomp" => Tone(k, "sin", 70, 30, 0.7f, 0.9f),
                    "collapse" => Noi(k, 1.4f, 0.7f, 0.04f),
                    "detach" => Noi(k, 0.5f, 0.8f, 0.25f),
                    "split" => Tone(k, "saw", 400, 120, 0.25f, 0.35f),
                    "sell" => Tone(k, "sq", 880, 1760, 0.18f, 0.25f),
                    "buy" => Tone(k, "sq", 660, 1320, 0.25f, 0.25f),
                    "hurt" => Tone(k, "saw", 220, 90, 0.2f, 0.4f),
                    "down" => Tone(k, "saw", 300, 60, 0.8f, 0.4f),
                    "roar" => Make(k, 2.2f, t => (Mathf.Sin(t * 2 * Mathf.PI * (90 + 30 * Mathf.Sin(t * 9))) * 0.6f + Noise() * 0.3f) * Env(t, 0.3f, 2.2f)),
                    "win" => Tone(k, "sq", 440, 880, 0.9f, 0.3f),
                    "grab" => Tone(k, "sin", 300, 900, 0.15f, 0.3f),
                    "drop" => Tone(k, "sin", 700, 250, 0.15f, 0.3f),
                    "throw" => Noi(k, 0.25f, 0.4f, 0.3f),
                    "clean" => Tone(k, "sin", 1200, 1600, 0.15f, 0.2f),
                    "no" => Tone(k, "sq", 200, 150, 0.2f, 0.2f),
                    "ui" => Tone(k, "sq", 800, 800, 0.03f, 0.1f),
                    "step" => Noi(k, 0.06f, 0.15f, 0.2f),
                    // döngüler (silah ateşlenirken)
                    "loop_lazer" => Tone(k, "saw", 1400, 1400, 0.5f, 0.12f, false),
                    "loop_saw" => Make(k, 0.5f, t => ((t * 180 % 1) * 2 - 1) * 0.15f + Noise() * 0.08f),
                    "loop_drill" => Make(k, 0.5f, t => Mathf.Sin(t * 2 * Mathf.PI * 260) * 0.15f * (0.6f + 0.4f * Mathf.Sin(t * 2 * Mathf.PI * 30)) + Noise() * 0.05f),
                    "loop_brush" => Noi(k, 0.5f, 0.25f, 0.5f, false),
                    "loop_fix" => Make(k, 0.5f, t => (Mathf.Sin(t * 2 * Mathf.PI * 8) > 0.6f ? Noise() * 0.3f : 0)),
                    "loop_grav" => Tone(k, "sin", 110, 110, 0.5f, 0.2f, false),
                    _ => Tone(k, "sin", 440, 440, 0.05f, 0.1f),
                };
            clips[k] = c; return c;
        }
        public void Play(string k, float vol = 1f) { src.PlayOneShot(Get(k), vol); }
        /// <summary>Sürekli ses (lazer, testere...): null verilirse durur.</summary>
        public void Loop(string k)
        {
            if (string.IsNullOrEmpty(k)) { if (loop.isPlaying) loop.Stop(); return; }
            var c = Get(k);
            if (loop.clip != c) { loop.clip = c; loop.Play(); }
            else if (!loop.isPlaying) loop.Play();
        }
    }
}
