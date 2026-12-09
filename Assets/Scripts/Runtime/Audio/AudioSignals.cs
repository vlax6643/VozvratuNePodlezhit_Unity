using System.Collections.Generic;
using UnityEngine;

namespace Polka.UI
{
    /// <summary>
    /// Четыре сигнала демо (ТЗ 9.5). Берёт Resources/Audio/&lt;name&gt;.wav, если файла нет —
    /// синтезирует короткий тон, чтобы игра работала без ассетов.
    /// </summary>
    public sealed class AudioSignals : MonoBehaviour
    {
        public enum Sound { Ok, Error, ClientEnter, PatienceLow }

        private AudioSource _source;
        private readonly Dictionary<Sound, AudioClip> _clips = new Dictionary<Sound, AudioClip>();
        private float _lastPlay;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.volume = 0.5f;
            _clips[Sound.Ok] = LoadOr("ok", () => Tone("ok", new[] { 1320f, 1760f }, 0.07f));
            _clips[Sound.Error] = LoadOr("error", () => Tone("error", new[] { 220f, 180f }, 0.14f, square: true));
            _clips[Sound.ClientEnter] = LoadOr("client_enter", () => Tone("client_enter", new[] { 880f, 660f }, 0.12f));
            _clips[Sound.PatienceLow] = LoadOr("patience_low", () => Tone("patience_low", new[] { 520f, 520f }, 0.09f));
        }

        public void Play(Sound s)
        {
            if (_source == null || !_clips.TryGetValue(s, out var clip)) return;
            if (Time.unscaledTime - _lastPlay < 0.05f) return;
            _lastPlay = Time.unscaledTime;
            _source.PlayOneShot(clip);
        }

        private static AudioClip LoadOr(string name, System.Func<AudioClip> fallback)
        {
            var c = Resources.Load<AudioClip>("Audio/" + name);
            return c != null ? c : fallback();
        }

        private static AudioClip Tone(string name, float[] freqs, float noteSec, bool square = false)
        {
            const int rate = 44100;
            int perNote = (int)(rate * noteSec);
            var data = new float[perNote * freqs.Length];
            for (int n = 0; n < freqs.Length; n++)
                for (int i = 0; i < perNote; i++)
                {
                    float t = i / (float)rate;
                    float env = Mathf.Min(1f, i / 200f) * Mathf.Clamp01((perNote - i) / (perNote * 0.4f));
                    float s = Mathf.Sin(2 * Mathf.PI * freqs[n] * t);
                    if (square) s = Mathf.Sign(s) * 0.6f;
                    data[n * perNote + i] = s * env * 0.35f;
                }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
