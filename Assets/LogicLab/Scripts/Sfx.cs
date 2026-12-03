using System.Collections.Generic;
using UnityEngine;

namespace LogicLab
{
    /// <summary>Tiny procedural sound effects, so the game needs no audio files.</summary>
    public static class Sfx
    {
        static AudioSource _src;
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        const int Rate = 44100;

        public static void Init(GameObject host)
        {
            _src = host.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;

            Clips["click"] = Notes("click", new[] { 1200f }, 0.035f, 0.25f, true);
            Clips["place"] = Notes("place", new[] { 520f, 780f }, 0.045f, 0.35f, false);
            Clips["wire"] = Notes("wire", new[] { 660f, 990f }, 0.04f, 0.3f, false);
            Clips["delete"] = Notes("delete", new[] { 440f, 260f }, 0.06f, 0.35f, true);
            Clips["toggleOn"] = Notes("toggleOn", new[] { 700f }, 0.05f, 0.3f, false);
            Clips["toggleOff"] = Notes("toggleOff", new[] { 420f }, 0.05f, 0.3f, false);
            Clips["error"] = Notes("error", new[] { 180f, 140f }, 0.09f, 0.35f, true);
            Clips["success"] = Notes("success", new[] { 523f, 659f, 784f, 1047f }, 0.09f, 0.4f, false);
            Clips["fail"] = Notes("fail", new[] { 392f, 330f, 262f }, 0.11f, 0.35f, true);
            Clips["achievement"] = Notes("achievement", new[] { 784f, 988f, 1175f, 1568f, 1175f, 1568f }, 0.07f, 0.35f, false);
            Clips["save"] = Notes("save", new[] { 660f, 880f, 1320f }, 0.05f, 0.3f, false);
            Clips["load"] = Notes("load", new[] { 1320f, 880f, 990f }, 0.05f, 0.3f, false);
            Clips["undo"] = Notes("undo", new[] { 600f, 450f }, 0.035f, 0.25f, false);
        }

        static readonly Dictionary<int, AudioClip> NoteClips = new Dictionary<int, AudioClip>();
        static float _lastNoteTime;
        static int _notesThisFrame;

        /// <summary>A buzzer beep. <paramref name="semitones"/> counts up from C4.</summary>
        public static void PlayNote(int semitones)
        {
            if (_src == null) return;
            // Don't let a huge wall of buzzers at 8x speed turn into noise.
            if (Time.unscaledTime != _lastNoteTime) { _lastNoteTime = Time.unscaledTime; _notesThisFrame = 0; }
            if (++_notesThisFrame > 4) return;
            if (!NoteClips.TryGetValue(semitones, out var clip))
            {
                float freq = 261.63f * Mathf.Pow(2f, semitones / 12f);
                clip = Notes("note" + semitones, new[] { freq }, 0.16f, 0.22f, true);
                NoteClips[semitones] = clip;
            }
            _src.pitch = 1f;
            _src.PlayOneShot(clip, 0.5f);
        }

        public static void Play(string name, float volume = 0.6f)
        {
            if (_src != null && Clips.TryGetValue(name, out var clip))
            {
                _src.pitch = Random.Range(0.97f, 1.03f);
                _src.PlayOneShot(clip, volume);
            }
        }

        static AudioClip Notes(string name, float[] freqs, float noteDur, float vol, bool square)
        {
            int perNote = Mathf.CeilToInt(noteDur * Rate);
            var data = new float[perNote * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
            {
                float phase = 0f;
                for (int i = 0; i < perNote; i++)
                {
                    float t = i / (float)perNote;
                    float env = Mathf.Min(1f, t * 20f) * Mathf.Pow(1f - t, 2f); // fast attack, smooth decay
                    phase += freqs[n] / Rate;
                    float s = Mathf.Sin(phase * Mathf.PI * 2f);
                    if (square) s = Mathf.Sign(s) * 0.5f;
                    data[n * perNote + i] = s * env * vol;
                }
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
