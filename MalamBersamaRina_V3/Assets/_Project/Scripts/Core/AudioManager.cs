using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MRezStudio
{
    /// <summary>
    /// Memutar audio ORIGINAL milik pengguna (Resources/Audio). Setiap ID logis dipetakan ke file asli.
    /// ID yang belum punya file khusus memakai file terdekat (lihat catatan "fallback" di tabel).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        struct Entry
        {
            public string file; public float vol; public float pitch;
            public Entry(string f, float v, float p) { file = f; vol = v; pitch = p; }
        }

        static readonly Dictionary<string, Entry> Map = new Dictionary<string, Entry>
        {
            { "music_game",    new Entry("backsound music game", 0.55f, 1f) },
            { "music_chase",   new Entry("backsound_chase", 0.75f, 1f) },
            { "rina_chase",    new Entry("rina mengejar", 1f, 1f) },
            { "rina_scream",   new Entry("Rina menjerit", 1f, 1f) },
            { "jumpscare",     new Entry("sfx_jumpscare", 1f, 1f) },
            { "heartbeat",     new Entry("sfx_heartbeat", 0.8f, 1f) },
            { "door",          new Entry("sfx_door", 1f, 1f) },
            { "pickup",        new Entry("sfx_pickup", 1f, 1f) },
            { "footstep",      new Entry("sfx_footstep", 0.7f, 1f) },
            { "walk_loop",     new Entry("walking sound efek", 0.55f, 1f) },
            { "run_loop",      new Entry("Lari", 0.65f, 1f) },
            // --- FALLBACK: belum ada file khusus dari pengguna untuk ID berikut ---
            { "drawer_open",   new Entry("sfx_door", 0.55f, 1.6f) },
            { "drawer_close",  new Entry("sfx_door", 0.45f, 1.9f) },
            { "padlock",       new Entry("sfx_beep", 0.9f, 0.8f) },
            { "padlock_fail",  new Entry("sfx_beep", 0.7f, 0.5f) },
            { "ui_click",      new Entry("sfx_beep", 0.4f, 1.5f) },
        };

        static AudioManager inst;
        public static AudioManager I
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("AudioManager");
                    inst = go.AddComponent<AudioManager>();
                    DontDestroyOnLoad(go);
                }
                return inst;
            }
        }

        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        AudioSource music, ui, walk, run;
        string currentMusic;
        Coroutine fadeCo;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            music = NewSource("Music", true);
            ui = NewSource("UI", false);
            walk = NewSource("WalkLoop", true);
            run = NewSource("RunLoop", true);
            ApplyVolume();
        }

        AudioSource NewSource(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            return s;
        }

        public static void ApplyVolume() { AudioListener.volume = PlayerPrefs.GetFloat("mrez_vol", 0.9f); }

        AudioClip Clip(string file)
        {
            AudioClip c;
            if (cache.TryGetValue(file, out c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + file);
            if (c == null) Debug.LogWarning("[Audio] clip tidak ditemukan: " + file);
            cache[file] = c;
            return c;
        }

        public void PlayUI(string id)
        {
            Entry e; if (!Map.TryGetValue(id, out e)) return;
            var c = Clip(e.file); if (c == null) return;
            ui.pitch = e.pitch;
            ui.PlayOneShot(c, e.vol);
        }

        public void Play3D(string id, Vector3 pos, float volScale = 1f)
        {
            Entry e; if (!Map.TryGetValue(id, out e)) return;
            var c = Clip(e.file); if (c == null) return;
            var go = new GameObject("SFX_" + id);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f; s.maxDistance = 22f;
            s.volume = e.vol * volScale; s.pitch = e.pitch;
            s.Play();
            Destroy(go, Mathf.Min(c.length / Mathf.Max(0.1f, e.pitch) + 0.2f, 30f));
        }

        public void PlayMusic(string id, float fade = 1.2f)
        {
            Entry e; if (!Map.TryGetValue(id, out e)) return;
            if (currentMusic == id && music.isPlaying) return;
            var c = Clip(e.file); if (c == null) return;
            currentMusic = id;
            if (fadeCo != null) StopCoroutine(fadeCo);
            fadeCo = StartCoroutine(SwapMusic(c, e.vol, fade));
        }

        IEnumerator SwapMusic(AudioClip c, float vol, float fade)
        {
            float t = 0f, start = music.volume;
            while (t < fade * 0.5f && music.isPlaying) { t += Time.unscaledDeltaTime; music.volume = Mathf.Lerp(start, 0f, t / (fade * 0.5f)); yield return null; }
            music.clip = c; music.loop = true; music.volume = 0f; music.Play();
            t = 0f;
            while (t < fade * 0.5f) { t += Time.unscaledDeltaTime; music.volume = Mathf.Lerp(0f, vol, t / (fade * 0.5f)); yield return null; }
            music.volume = vol;
        }

        public void StopMusic(float fade = 0.8f)
        {
            currentMusic = null;
            if (fadeCo != null) StopCoroutine(fadeCo);
            fadeCo = StartCoroutine(FadeOutMusic(fade));
        }

        IEnumerator FadeOutMusic(float fade)
        {
            float t = 0f, start = music.volume;
            while (t < fade) { t += Time.unscaledDeltaTime; music.volume = Mathf.Lerp(start, 0f, t / fade); yield return null; }
            music.Stop();
        }

        /// <summary>mode: 0 = diam, 1 = jalan, 2 = lari</summary>
        public void SetFootLoop(int mode)
        {
            SetLoop(walk, "walk_loop", mode == 1);
            SetLoop(run, "run_loop", mode == 2);
        }

        void SetLoop(AudioSource s, string id, bool on)
        {
            if (on)
            {
                if (s.isPlaying) return;
                Entry e; if (!Map.TryGetValue(id, out e)) return;
                var c = Clip(e.file); if (c == null) return;
                s.clip = c; s.volume = e.vol; s.Play();
            }
            else if (s.isPlaying) s.Stop();
        }
    }
}
