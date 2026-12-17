using System.Collections.Generic;
using UnityEngine;

namespace DeadTide.Unity
{
    public sealed class DeadTideAudio : MonoBehaviour
    {
        private readonly Dictionary<string, AudioClip[]> _banks = new Dictionary<string, AudioClip[]>();
        private readonly List<AudioSource> _pool = new List<AudioSource>(24);
        private AudioSource _ambienceSource;
        private int _nextVoice;
        private float _lastGunCue;
        private float _lastSplatCue;

        public bool Muted { get; set; }

        public void Initialize()
        {
            LoadBank("rifle", "rifle-1", "rifle-2", "rifle-3", "rifle-4");
            LoadBank("minigun", "minigun-1", "minigun-2", "minigun-3");
            LoadBank("shotgun", "shotgun-1", "shotgun-2");
            LoadBank("smg", "smg-1", "smg-2", "smg-3");
            LoadBank("explosion", "boom-1", "boom-2", "blast-1", "blast-2", "blast-3");
            LoadBank("roar", "moan-1", "moan-2", "moan-3", "moan-4", "moan-5");
            LoadBank("stomp", "groan-1", "groan-2", "blast-1");
            LoadBank("hurt", "groan-1", "groan-2");
            LoadBank("crate_break", "pump", "reload");
            LoadBank("boss_down", "boom-1", "blast-2");
            LoadBank("good", "reload");
            LoadBank("bad", "groan-2");
            LoadBank("defeat", "moan-5");

            for (int i = 0; i < 20; i++)
            {
                var go = new GameObject($"Voice_{i}");
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.spatialBlend = 0.65f;
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 4f;
                src.maxDistance = 65f;
                _pool.Add(src);
            }

            AudioClip amb = Resources.Load<AudioClip>("Audio/ambience");
            if (amb != null)
            {
                var ambGo = new GameObject("AmbienceLoop");
                ambGo.transform.SetParent(transform, false);
                _ambienceSource = ambGo.AddComponent<AudioSource>();
                _ambienceSource.clip = amb;
                _ambienceSource.loop = true;
                _ambienceSource.volume = 0.24f;
                _ambienceSource.Play();
            }
        }

        public void PlayCue(string cue, Vector3 worldPos)
        {
            if (Muted || string.IsNullOrEmpty(cue)) return;
            if ((cue == "rifle" || cue == "minigun" || cue == "shotgun") && Time.unscaledTime - _lastGunCue < 0.045f) return;
            if (cue == "hurt" && Time.unscaledTime - _lastSplatCue < 0.09f) return;

            if (!_banks.TryGetValue(cue, out AudioClip[] bank) || bank.Length == 0) return;
            AudioClip clip = bank[Random.Range(0, bank.Length)];
            if (clip == null) return;

            if (cue == "rifle" || cue == "minigun" || cue == "shotgun") _lastGunCue = Time.unscaledTime;
            if (cue == "hurt") _lastSplatCue = Time.unscaledTime;

            AudioSource src = _pool[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _pool.Count;
            src.transform.position = worldPos;
            src.clip = clip;
            src.pitch = Random.Range(0.92f, 1.08f);
            src.volume = cue == "explosion" || cue == "boss_down" ? 0.85f : cue == "rifle" || cue == "minigun" ? 0.36f : 0.6f;
            src.Play();
        }

        private void LoadBank(string bankName, params string[] names)
        {
            var list = new List<AudioClip>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                AudioClip clip = Resources.Load<AudioClip>($"Audio/{names[i]}");
                if (clip != null) list.Add(clip);
            }
            _banks[bankName] = list.ToArray();
        }
    }
}
