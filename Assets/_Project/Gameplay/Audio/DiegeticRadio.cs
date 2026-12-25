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

        private float _clipFrequencyHz = -1f;

        public AudioSource Source => source;
        public float FrequencyHz => frequencyHz;

        private void Awake()
        {
            EnsureSource();
        }

        public void Configure(float frequency, float minDist = 2f, float maxDist = 18f, float radioVolume = 0.22f)
        {
            frequencyHz = Mathf.Max(40f, frequency);
            minDistance = Mathf.Max(0.5f, minDist);
            maxDistance = Mathf.Max(minDistance + 0.5f, maxDist);
            volume = Mathf.Clamp01(radioVolume);
            EnsureSource();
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
            int sampleCount = SampleRate;
            var data = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * frequencyHz * t) * 0.6f
                    + Mathf.Sin(2f * Mathf.PI * frequencyHz * 1.5f * t) * 0.25f
                    + Mathf.Sin(2f * Mathf.PI * frequencyHz * 2f * t) * 0.15f;
                data[i] = tone * 0.35f;
            }
            var clip = AudioClip.Create("radio_" + Mathf.RoundToInt(frequencyHz), sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
