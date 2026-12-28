using UnityEngine;

namespace Cuidacoches.Gameplay.Audio
{
    public class DiegeticRadio : MonoBehaviour
    {
        private const int SampleRate = 22050;

        [SerializeField] private AudioSource source;
        [SerializeField] private float frequencyHz = 220f;
        [SerializeField] private float minDistance = 2f;
        [SerializeField] private float maxDistance = 18f;
        [SerializeField] private float volume = 0.22f;
        [SerializeField] private bool muteOnStart = false;

        private float _clipFrequencyHz = -1f;

        public AudioSource Source => source;
        public float FrequencyHz => frequencyHz;

        private void Awake()
        {
            EnsureSource();
        }

        private void Start()
        {
            if (!muteOnStart && Application.isPlaying)
                PlayRadio();
        }

        public void Configure(float frequency, float minDist = 2f, float maxDist = 18f, float radioVolume = 0.22f)
        {
            // Cambiar el clip corta la reproducción; recordamos si estaba sonando para retomarla.
            bool wasPlaying = source != null && source.isPlaying;
            frequencyHz = Mathf.Max(40f, frequency);
            minDistance = Mathf.Max(0.5f, minDist);
            maxDistance = Mathf.Max(minDistance + 0.5f, maxDist);
            volume = Mathf.Clamp01(radioVolume);
            EnsureSource();
            if (wasPlaying && Application.isPlaying && source != null && !source.isPlaying)
            {
                source.Play();
            }
        }

        public void EnsureSource()
        {
            if (source == null) source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.loop = true;
            source.playOnAwake = false;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = volume;
            if (source.clip == null || !Mathf.Approximately(_clipFrequencyHz, frequencyHz))
            {
                _clipFrequencyHz = frequencyHz;
                source.clip = GenerateLoopClip();
            }
        }

        public void PlayRadio()
        {
            EnsureSource();
            if (Application.isPlaying) source.Play();
        }

        public void StopRadio()
        {
            if (source != null) source.Stop();
        }

        private AudioClip GenerateLoopClip()
        {
            // Groove cálido lo-fi de radio de almacén de barrio (bajo cumbiero suave + acorde a contratiempo, loop de 2 s)
            const float duration = 2.0f;
            int sampleCount = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[sampleCount];
            float root = Mathf.Clamp(frequencyHz * 0.5f, 75f, 165f);
            float fifth = root * 1.498f;
            float third = root * 1.189f; // menor cálida
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float beat = (t * 2f) % 1f; // 120 BPM suave
                bool secondHalf = t >= 1.0f;
                float bassFreq = secondHalf ? fifth : root;
                float bassEnv = Mathf.Exp(-beat * 6.5f);
                float bass = Mathf.Sin(2f * Mathf.PI * bassFreq * t) * bassEnv * 0.42f;

                // Acorde suave en el contratiempo (típico pulso de radio callejera)
                float offbeat = ((t * 2f) + 0.5f) % 1f;
                float chordEnv = Mathf.Exp(-offbeat * 11f);
                float chord = (Mathf.Sin(2f * Mathf.PI * (root * 2f) * t) * 0.5f
                             + Mathf.Sin(2f * Mathf.PI * (third * 2f) * t) * 0.35f
                             + Mathf.Sin(2f * Mathf.PI * (fifth * 2f) * t) * 0.25f) * chordEnv * 0.24f;

                // Suave fade en extremos para loop sin clicks
                float edge = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((duration - t) * 40f);
                data[i] = Mathf.Clamp((bass + chord) * edge * 0.45f, -0.75f, 0.75f);
            }
            var clip = AudioClip.Create("radio_" + Mathf.RoundToInt(frequencyHz), sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
