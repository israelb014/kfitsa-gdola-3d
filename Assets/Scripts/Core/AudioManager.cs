using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D
{
    /// Music (cross-fading between two sources) and pooled sound effects. Clips load from Resources/Audio/{Sfx,Music}.
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, int> variants = new Dictionary<string, int>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource musicA, musicB, jingle;
        string currentMusic;
        float duck = 1f, duckTarget = 1f;
        bool fading;
        int next;

        public static void Create()
        {
            if (I) return;
            var go = new GameObject("Audio"); DontDestroyOnLoad(go); go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            I = this;
            musicA = NewSource("MusicA", false); musicB = NewSource("MusicB", false); jingle = NewSource("Jingle", false);
            musicA.loop = musicB.loop = true;
            for (int i = 0; i < 24; i++) pool.Add(NewSource("Sfx" + i, false));
        }

        AudioSource NewSource(string n, bool spatial)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = spatial ? 1 : 0;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4; s.maxDistance = 45; s.dopplerLevel = 0;
            return s;
        }

        static float MusicVol => Game.Save != null ? Game.Save.settings.music : .7f;
        static float SfxVol => Game.Save != null ? Game.Save.settings.sfx : .85f;

        AudioClip Clip(string folder, string name)
        {
            string key = folder + "/" + name;
            if (cache.TryGetValue(key, out var c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + key);
            cache[key] = c;
            return c;
        }

        /// Picks name, or one of name_1..name_n at random when variants exist.
        AudioClip Sfx(string name)
        {
            if (!variants.TryGetValue(name, out int n))
            {
                n = 0; while (Clip("Sfx", name + "_" + (n + 1))) n++;
                variants[name] = n;
            }
            return n > 0 ? Clip("Sfx", name + "_" + Random.Range(1, n + 1)) : Clip("Sfx", name);
        }

        public static void Play(string name, float volume = 1f, float pitch = 1f) => I?.PlayAt(name, null, volume, pitch);
        public static void PlayAt(string name, Vector3 pos, float volume = 1f, float pitch = 1f) => I?.PlayAt(name, pos, volume, pitch);

        AudioSource PlayAt(string name, Vector3? pos, float volume, float pitch)
        {
            var clip = Sfx(name);
            if (!clip) return null;
            AudioSource s = null;
            for (int i = 0; i < pool.Count; i++)
            {
                var c = pool[(next + i) % pool.Count];
                if (!c.isPlaying) { s = c; next = (next + i + 1) % pool.Count; break; }
            }
            if (!s) { s = pool[next]; next = (next + 1) % pool.Count; }
            s.clip = clip; s.volume = volume * SfxVol; s.pitch = pitch * Random.Range(.97f, 1.03f); s.loop = false;
            if (pos.HasValue && Camera.main)
            {
                s.spatialBlend = .75f; s.transform.position = pos.Value;
            }
            else { s.spatialBlend = 0; s.transform.localPosition = Vector3.zero; }
            s.Play();
            return s;
        }

        /// A looping effect owned by the caller (wall slide scrape, bat wings). Stop it by Stop(source).
        public static AudioSource Loop(string name, Transform follow, float volume)
        {
            if (!I) return null;
            var clip = I.Sfx(name); if (!clip) return null;
            var go = new GameObject("Loop_" + name); go.transform.SetParent(follow, false);
            var s = go.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = volume * SfxVol;
            s.spatialBlend = .8f; s.minDistance = 3; s.maxDistance = 30; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0;
            s.Play();
            return s;
        }

        public static void Music(string name, float fade = 1f)
        {
            if (!I || I.currentMusic == name) return;
            I.currentMusic = name;
            I.StopAllCoroutines(); I.fading = false;
            if (I.musicA.isPlaying && I.musicB.isPlaying) { if (I.musicA.volume < I.musicB.volume) I.musicA.Stop(); else I.musicB.Stop(); }
            I.StartCoroutine(I.CrossFade(name == null ? null : I.Clip("Music", name), fade));
        }

        IEnumerator CrossFade(AudioClip clip, float fade)
        {
            fading = true;
            var from = musicA.isPlaying ? musicA : musicB;
            var to = from == musicA ? musicB : musicA;
            if (clip) { to.clip = clip; to.volume = 0; to.Play(); }
            float t = 0, v0 = from.volume;
            while (t < fade)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / Mathf.Max(.01f, fade));
                from.volume = v0 * (1 - k);
                if (clip) to.volume = k * MusicVol * duck;
                yield return null;
            }
            from.Stop();
            if (clip) to.volume = MusicVol * duck;
            fading = false;
        }

        /// Plays a short jingle while ducking the music (big star, death, boss defeated).
        public static void Jingle(string name, float duckFor = -1)
        {
            if (!I) return;
            var c = I.Clip("Music", name); if (!c) return;
            I.jingle.clip = c; I.jingle.volume = MusicVol; I.jingle.Play();
            I.duckTarget = .0f;
            I.CancelInvoke(nameof(Unduck));
            I.Invoke(nameof(Unduck), duckFor > 0 ? duckFor : c.length);
        }
        void Unduck() => duckTarget = 1f;

        void Update()
        {
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * (duckTarget > duck ? .7f : 4f));
            var playing = musicA.isPlaying ? musicA : musicB.isPlaying ? musicB : null;
            if (playing && !fading) playing.volume = MusicVol * duck;
            jingle.volume = MusicVol;
        }

        public static void ApplyVolumes() { /* volumes are applied every frame; kept for menu callers */ }
    }
}
