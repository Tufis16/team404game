// İskeletli modeller için küçük animasyon oynatıcı (Playables). AnimatorController gerekmez:
// klip adına göre seçer ("walk", "idle", "attack"...), iki klip arasında yumuşak geçiş yapar.
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KaijuEkip
{
    public class KEAnim
    {
        readonly AnimationClip[] clips;
        PlayableGraph g;
        AnimationMixerPlayable mix;
        AnimationClipPlayable cur, prev;
        AnimationClip curClip;
        bool curLoop; float fade = 1, fadeDur = 0.25f, speed = 1;
        public bool Valid => g.IsValid();
        public AnimationClip Current => curClip;
        public float Time01 => curClip && cur.IsValid() ? (float)(cur.GetTime() / Mathf.Max(0.01f, curClip.length)) : 0;

        public KEAnim(Animator an, AnimationClip[] clips)
        {
            this.clips = clips ?? new AnimationClip[0];
            if (!an || this.clips.Length == 0) return;
            an.enabled = true; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            g = PlayableGraph.Create("KEAnim");
            g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(g, "anim", an);
            mix = AnimationMixerPlayable.Create(g, 2);
            output.SetSourcePlayable(mix);
            g.Play();
        }

        /// <summary>Adında anahtar kelimelerden biri geçen ilk klip (öncelik sırasıyla).</summary>
        public AnimationClip Find(params string[] keys)
        {
            foreach (var k in keys)
                foreach (var c in clips)
                    if (c && c.name.ToLowerInvariant().Contains(k)) return c;
            return null;
        }

        /// <summary>Klibi oynat. Zaten oynuyorsa (restart=false) dokunmaz.</summary>
        public void Play(AnimationClip c, bool loop = true, float spd = 1, bool restart = false, float fadeTime = 0.25f)
        {
            if (!Valid || !c) return;
            speed = spd;
            if (c == curClip && !restart) return;
            if (prev.IsValid()) { g.Disconnect(mix, 1); prev.Destroy(); }
            if (cur.IsValid()) { g.Disconnect(mix, 0); prev = cur; g.Connect(prev, 0, mix, 1); }
            cur = AnimationClipPlayable.Create(g, c);
            cur.SetApplyFootIK(false);
            g.Connect(cur, 0, mix, 0);
            curClip = c; curLoop = loop; fade = prev.IsValid() ? 0 : 1; fadeDur = Mathf.Max(0.01f, fadeTime);
            Weights();
        }
        public bool Play(bool loop, float spd, params string[] keys)
        {
            var c = Find(keys); if (!c) return false;
            Play(c, loop, spd); return true;
        }

        void Weights()
        {
            mix.SetInputWeight(0, fade);
            mix.SetInputWeight(1, prev.IsValid() ? 1 - fade : 0);
        }

        public void Update(float dt)
        {
            if (!Valid || !cur.IsValid()) return;
            double len = Mathf.Max(0.01f, curClip.length);
            double t = cur.GetTime() + dt * speed;
            if (curLoop) t %= len; else if (t > len) t = len;
            cur.SetTime(t);
            if (prev.IsValid())
            {
                fade = Mathf.Min(1, fade + dt / fadeDur);
                if (fade >= 1) { g.Disconnect(mix, 1); prev.Destroy(); }
            }
            Weights();
            g.Evaluate(0);
        }

        public void Destroy() { if (g.IsValid()) g.Destroy(); }
    }
}
