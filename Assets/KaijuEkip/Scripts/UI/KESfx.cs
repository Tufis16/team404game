// Kaiju Ekibi — sesler.
// Öncelik: 1) Resources/KESounds/<anahtar>  2) katalogdaki Assets/Audio klipleri (FILES tablosu, _1/_2 varyantlarından rastgele)
//          3) kodla üretilen yedek ses.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    public class KESfx : MonoBehaviour
    {
        public static KESfx I;
        AudioSource src, loop, amb, scare;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, List<AudioClip>> files = new Dictionary<string, List<AudioClip>>();
        bool filesRead;
        const int SR = 44100;

        /// <summary>Oyun içi ses anahtarı → Assets/Audio dosya adı (uzantısız; "_2" gibi varyantlar da sayılır) ve ses düzeyi.</summary>
        static readonly Dictionary<string, (string file, float vol)> FILES = new Dictionary<string, (string, float)>
        {
            { "rocket", ("sfx_gun_rocketlauncher", 0.8f) },
            { "boom", ("sfx_explosion", 0.7f) },
            { "stomp", ("sfx_monster_part_collision", 1f) },     // kaiju vuruşu / yere çarpma
            { "impact", ("sfx_monster_part_collision", 0.8f) },  // fırlatılan şey çarptı
            { "collapse", ("sfx_building_collapse", 0.8f) },
            { "detach", ("sfx_monster_part_collision", 1f) },
            { "blood", ("sfx_blood", 0.9f) },
            { "split", ("sfx_blood", 0.8f) },
            { "roar", ("sfx_kaiju_roar", 1f) },
            { "kdeath", ("sfx_kaiju_death", 1f) },
            { "buy", ("sfx_levelup", 0.8f) },
            { "rebuilt", ("sfx_gun_hammer", 0.6f) },
            { "ui", ("sfx_buttonclick", 0.6f) },
            { "step", ("sfx_footstep", 1f) },
            { "jump", ("sfx_jump", 0.7f) },
            { "land", ("sfx_grounded", 0.7f) },
            // döngüler
            { "loop_lazer", ("sfx_gun_laser_loop", 0.6f) },
            { "loop_saw", ("sfx_gun_saw", 0.8f) },
            { "loop_drill", ("sfx_gun_drill", 0.7f) },
            { "loop_brush", ("sfx_gun_broom", 1f) },
            { "loop_fix", ("sfx_gun_hammer", 0.7f) },
            { "loop_grav", ("sfx_gun_gravitygun", 0.6f) },
            { "amb_city", ("sfx_ambience_backgroundcity", 1f) },
            { "amb_scare", ("sfx_ambient_peoplescare", 0.35f) },
            { "truck", ("sfx_truck_loop", 0.5f) },
            { "truck_beep", ("sfx_truck_reversebeep_loop", 0.7f) },
            { "rocket_loop", ("sfx_rocket_loop", 0.6f) },
            { "kstep", ("sfx_kaiju_footstep", 1f) },
        };

        void Awake()
        {
            I = this;
            src = GetComponent<AudioSource>(); if (!src) src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0;
            loop = NewLoop(0.35f);
            amb = NewLoop(0.5f);
            scare = NewLoop(0f);
        }
        AudioSource NewLoop(float vol)
        {
            var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = true; s.spatialBlend = 0; s.volume = vol; return s;
        }

        // ---------------- dosyalar ----------------
        void ReadFiles()
        {
            if (filesRead) return; filesRead = true;
            var cat = KEAssets.Catalog; if (!cat || cat.sounds == null) return;
            foreach (var kv in FILES)
            {
                var list = new List<AudioClip>();
                string b = kv.Value.file.ToLowerInvariant();
                foreach (var c in cat.sounds)
                {
                    if (!c) continue;
                    string n = c.name.ToLowerInvariant();
                    if (n == b || (n.StartsWith(b + "_") && int.TryParse(n.Substring(b.Length + 1), out _))) list.Add(c);
                }
                if (list.Count > 0) files[kv.Key] = list;
            }
        }
        /// <summary>Anahtarın dosyadan gelen klibi (varyantlardan rastgele) ve düzey çarpanı; yoksa null.</summary>
        AudioClip FromFile(string k, out float vol)
        {
            ReadFiles(); vol = 1;
            if (!files.TryGetValue(k, out var list) || list.Count == 0) return null;
            vol = FILES[k].vol;
            return list[Random.Range(0, list.Count)];
        }
        /// <summary>Çalınacak klip: Resources > dosya > kodla üretilen.</summary>
        AudioClip Pick(string k, out float vol)
        {
            vol = 1;
            if (!res.TryGetValue(k, out var r)) { r = Resources.Load<AudioClip>("KESounds/" + k); res[k] = r; }
            if (r) return r;
            var f = FromFile(k, out vol); if (f) return f;
            vol = 1; return Gen(k);
        }
        readonly Dictionary<string, AudioClip> res = new Dictionary<string, AudioClip>();
        public bool HasFile(string k) { ReadFiles(); return files.ContainsKey(k); }

        // ---------------- kodla üretilen yedekler ----------------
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
        AudioClip Gen(string k)
        {
            if (clips.TryGetValue(k, out var c) && c) return c;
            c = k switch
            {
                "rocket" => Noi(k, 0.35f, 0.5f, 0.12f),
                "boom" => Noi(k, 1.1f, 0.95f, 0.06f),
                "stomp" => Tone(k, "sin", 70, 30, 0.7f, 0.9f),
                "impact" => Tone(k, "sin", 90, 40, 0.4f, 0.7f),
                "collapse" => Noi(k, 1.4f, 0.7f, 0.04f),
                "detach" => Noi(k, 0.5f, 0.8f, 0.25f),
                "blood" => Noi(k, 0.3f, 0.5f, 0.3f),
                "split" => Tone(k, "saw", 400, 120, 0.25f, 0.35f),
                "sell" => Tone(k, "sq", 880, 1760, 0.18f, 0.25f),
                "buy" => Tone(k, "sq", 660, 1320, 0.25f, 0.25f),
                "rebuilt" => Tone(k, "sq", 660, 1320, 0.25f, 0.2f),
                "hurt" => Tone(k, "saw", 220, 90, 0.2f, 0.4f),
                "down" => Tone(k, "saw", 300, 60, 0.8f, 0.4f),
                "roar" => Make(k, 2.2f, t => (Mathf.Sin(t * 2 * Mathf.PI * (90 + 30 * Mathf.Sin(t * 9))) * 0.6f + Noise() * 0.3f) * Env(t, 0.3f, 2.2f)),
                "kdeath" => Make(k, 3f, t => (Mathf.Sin(t * 2 * Mathf.PI * (80 - 15 * t)) * 0.6f + Noise() * 0.3f) * Env(t, 0.2f, 3f)),
                "win" => Tone(k, "sq", 440, 880, 0.9f, 0.3f),
                "grab" => Tone(k, "sin", 300, 900, 0.15f, 0.3f),
                "drop" => Tone(k, "sin", 700, 250, 0.15f, 0.3f),
                "throw" => Noi(k, 0.25f, 0.4f, 0.3f),
                "clean" => Tone(k, "sin", 1200, 1600, 0.15f, 0.2f),
                "no" => Tone(k, "sq", 200, 150, 0.2f, 0.2f),
                "ui" => Tone(k, "sq", 800, 800, 0.03f, 0.1f),
                "step" => Noi(k, 0.06f, 0.15f, 0.2f),
                "jump" => Noi(k, 0.08f, 0.15f, 0.3f),
                "land" => Noi(k, 0.1f, 0.25f, 0.15f),
                "loop_lazer" => Tone(k, "saw", 1400, 1400, 0.5f, 0.12f, false),
                "loop_saw" => Make(k, 0.5f, t => ((t * 180 % 1) * 2 - 1) * 0.15f + Noise() * 0.08f),
                "loop_drill" => Make(k, 0.5f, t => Mathf.Sin(t * 2 * Mathf.PI * 260) * 0.15f * (0.6f + 0.4f * Mathf.Sin(t * 2 * Mathf.PI * 30)) + Noise() * 0.05f),
                "loop_brush" => Noi(k, 0.5f, 0.25f, 0.5f, false),
                "loop_fix" => Make(k, 0.5f, t => (Mathf.Sin(t * 2 * Mathf.PI * 8) > 0.6f ? Noise() * 0.3f : 0)),
                "loop_grav" => Tone(k, "sin", 110, 110, 0.5f, 0.2f, false),
                "amb_city" => Noi(k, 2f, 0.05f, 0.02f, false),
                "amb_scare" => null,
                "truck" => Make(k, 1f, t => Mathf.Sin(t * 2 * Mathf.PI * 45) * 0.2f + Noise() * 0.05f),
                "truck_beep" => Make(k, 1f, t => (t % 1f) < 0.5f ? Mathf.Sin(t * 2 * Mathf.PI * 1000) * 0.2f : 0),
                "rocket_loop" => Noi(k, 1f, 0.3f, 0.2f, false),
                "kstep" => null,
                _ => Tone(k, "sin", 440, 440, 0.05f, 0.1f),
            };
            clips[k] = c; return c;
        }

        // ---------------- çalma ----------------
        public void Play(string k, float vol = 1f)
        {
            var c = Pick(k, out float fv); if (!c) return;
            src.PlayOneShot(c, Mathf.Clamp01(vol * fv));
        }
        /// <summary>Elde tutulan aletin sürekli sesi (lazer, testere...): null verilirse durur.</summary>
        public void Loop(string k)
        {
            if (string.IsNullOrEmpty(k)) { if (loop.isPlaying) loop.Stop(); return; }
            SetLoop(loop, k, 0.35f, 1f);
        }
        void SetLoop(AudioSource s, string k, float baseVol, float vol)
        {
            if (string.IsNullOrEmpty(k)) { if (s.isPlaying) s.Stop(); s.clip = null; return; }
            if (!loopClip.TryGetValue(k, out var c)) { c = Pick(k, out float fv0); loopClip[k] = c; loopVol[k] = HasFile(k) ? fv0 : baseVol; }
            if (!c) { if (s.isPlaying) s.Stop(); return; }
            s.volume = loopVol[k] * vol;
            if (s.clip != c) { s.clip = c; s.time = c.length > 1 ? Random.Range(0, c.length * 0.5f) : 0; s.Play(); }
            else if (!s.isPlaying) s.Play();
        }
        readonly Dictionary<string, AudioClip> loopClip = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> loopVol = new Dictionary<string, float>();

        /// <summary>Arka plan: şehir uğultusu oyunda hep, kaçışan insanlar kaiju sahnedeyken.</summary>
        public void Ambience(bool inGame, bool kaiju, bool paused)
        {
            if (!inGame) { SetLoop(amb, null, 0, 0); SetLoop(scare, null, 0, 0); return; }
            SetLoop(amb, "amb_city", 0.5f, paused ? 0.4f : 1f);
            float target = kaiju && !paused ? 1f : 0f;
            curScare = Mathf.MoveTowards(curScare, target, Time.unscaledDeltaTime * 0.3f);
            if (curScare > 0.01f) SetLoop(scare, "amb_scare", 0.3f, curScare); else SetLoop(scare, null, 0, 0);
        }
        float curScare;

        /// <summary>Bir nesneye bağlı 3B döngü sesi (kamyon motoru, roket, kaiju adımları). Yoksa ekler.</summary>
        public AudioSource Attach(GameObject go, string k, float vol, float maxDist)
        {
            var c = Pick(k, out float fv); if (!c) return null;
            var s = go.GetComponent<AudioSource>(); if (!s) s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = true; s.clip = c; s.spatialBlend = 1; s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2; s.maxDistance = maxDist;
            s.volume = Mathf.Clamp01(vol * fv);
            if (c.length > 1) s.time = Random.Range(0, c.length * 0.5f);
            s.Play();
            return s;
        }
    }
}
