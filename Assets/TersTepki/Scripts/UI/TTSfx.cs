// Ters Tepki — sesler: hepsi kodla üretilir (web sürümündeki WebAudio sesleri gibi). Ses dosyası gerekmez;
// istersen Resources/TTSounds/<ad>.wav koyarsan o kullanılır.
using System.Collections.Generic;
using UnityEngine;

namespace TersTepki
{
    public class TTSfx : MonoBehaviour
    {
        public static TTSfx I;
        AudioSource src;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        const int SR = 44100;

        void Awake()
        {
            I = this;
            src = GetComponent<AudioSource>(); if (!src) src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0;
        }

        // ses üretimi: dalga + frekans kayması + zarf
        static AudioClip Make(string name, float dur, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(dur * SR); var d = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = Mathf.Clamp(f(t), -1, 1); }
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); return c;
        }
        static float Env(float t, float a, float dur) => t < a ? t / a : Mathf.Max(0, 1 - (t - a) / Mathf.Max(0.001f, dur - a));
        static float Sq(float ph) => Mathf.Sin(ph) >= 0 ? 1 : -1;
        static float Tri(float ph) => Mathf.PingPong(ph / Mathf.PI, 2) - 1;
        static readonly System.Random R = new System.Random(3);
        static float Noise() => (float)(R.NextDouble() * 2 - 1);
        static AudioClip Tone(string name, string type, float f0, float f1, float dur, float peak)
        {
            float ph = 0;
            return Make(name, dur, t =>
            {
                float f = Mathf.Lerp(f0, f1, t / dur); ph += 2 * Mathf.PI * f / SR;
                float w = type == "sq" ? Sq(ph) * 0.5f : type == "tri" ? Tri(ph) : type == "saw" ? (ph / Mathf.PI % 2) - 1 : Mathf.Sin(ph);
                return w * peak * Env(t, 0.005f, dur);
            });
        }
        static AudioClip Noi(string name, float dur, float peak, float lp)
        {
            float y = 0;
            return Make(name, dur, t => { y += (Noise() - y) * lp; return y * peak * Env(t, 0.003f, dur); });
        }

        AudioClip Get(string k)
        {
            if (clips.TryGetValue(k, out var c)) return c;
            c = Resources.Load<AudioClip>("TTSounds/" + k);
            if (!c)
                c = k switch
                {
                    "shot_none" => Tone(k, "sq", 900, 300, 0.07f, 0.25f),
                    "shot_fire" => Noi(k, 0.12f, 0.5f, 0.35f),
                    "shot_water" => Tone(k, "sin", 700, 220, 0.1f, 0.45f),
                    "shot_earth" => Tone(k, "tri", 220, 90, 0.1f, 0.55f),
                    "shot_shock" => Tone(k, "saw", 1600, 500, 0.07f, 0.25f),
                    "hit" => Tone(k, "sq", 1500, 1200, 0.04f, 0.15f),
                    "crit" => Tone(k, "sq", 1800, 2400, 0.08f, 0.2f),
                    "hurt" => Tone(k, "saw", 220, 110, 0.18f, 0.35f),
                    "jump" => Tone(k, "sq", 300, 600, 0.1f, 0.15f),
                    "dash" => Noi(k, 0.18f, 0.4f, 0.15f),
                    "kill" => Tone(k, "tri", 500, 900, 0.12f, 0.3f),
                    "gold" => Tone(k, "sq", 1320, 1760, 0.1f, 0.12f),
                    "chest" => Tone(k, "tri", 520, 1040, 0.35f, 0.35f),
                    "react" => Noi(k, 0.35f, 0.7f, 0.5f),
                    "no" => Tone(k, "sq", 200, 150, 0.2f, 0.2f),
                    "tele" => Tone(k, "saw", 110, 440, 1.2f, 0.3f),
                    "clear" => Tone(k, "tri", 440, 880, 0.8f, 0.35f),
                    "down" => Tone(k, "tri", 400, 100, 0.7f, 0.4f),
                    "start" => Tone(k, "tri", 330, 660, 0.5f, 0.3f),
                    "ui" => Tone(k, "sq", 800, 800, 0.03f, 0.1f),
                    "alt_none" => Tone(k, "sq", 300, 80, 0.25f, 0.4f),
                    "alt_fire" => Noi(k, 0.5f, 0.6f, 0.2f),
                    "alt_water" => Noi(k, 0.6f, 0.5f, 0.06f),
                    "alt_earth" => Tone(k, "tri", 120, 40, 0.5f, 0.7f),
                    "alt_shock" => Tone(k, "saw", 2000, 300, 0.3f, 0.3f),
                    _ => Tone(k, "sin", 440, 440, 0.05f, 0.1f),
                };
            clips[k] = c; return c;
        }
        public void Play(string k, El el = El.None)
        {
            if (k == "shot" || k == "alt") k += "_" + Elements.Key(el);
            src.PlayOneShot(Get(k), k.StartsWith("shot") ? 0.6f : 1f);
        }
    }
}
