using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Audio
{
    public class AudioManager : MonoBehaviour
    {
        private const int SampleRate = 22050;

        [SerializeField] private AudioSource sfxSource;
        private AudioSource _sirenSource;
        private AudioSource _ambientSource;
        private AudioClip _dayAmbientClip;
        private AudioClip _nightAmbientClip;
        private readonly Dictionary<SfxCueId, AudioClip> _clips = new Dictionary<SfxCueId, AudioClip>();
        private bool _subscribed;
        private bool _sirenActive;
        private TimeBlock _ambientBlock = TimeBlock.Morning;

        public SfxCueId LastPlayedCue { get; private set; } = SfxCueId.None;
        public float LastVolume { get; private set; }
        public bool IsSirenPlaying => _sirenActive;
        public TimeBlock ActiveAmbientBlock => _ambientBlock;

        private void Awake()
        {
            EnsureSource();
            SubscribeEvents();
            if (Application.isPlaying) StartAmbience(TimeBlock.Morning);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void Configure(AudioSource source = null)
        {
            if (source != null) sfxSource = source;
            EnsureSource();
            SubscribeEvents();
        }

        private void EnsureSource()
        {
            if (sfxSource == null) sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Subscribe<ValetCompletedEvent>(HandleValet);
            EventBus.Subscribe<WindshieldCleanedEvent>(HandleWindshield);
            EventBus.Subscribe<CarScratchedEvent>(HandleScratch);
            EventBus.Subscribe<ExcretionPerformedEvent>(HandleExcretion);
            EventBus.Subscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandleKnockout);
            EventBus.Subscribe<PlayerArrestedEvent>(HandleArrested);
            EventBus.Subscribe<PhoneMessageReceivedEvent>(HandlePhoneMessage);
            EventBus.Subscribe<LevelUpEvent>(HandleLevelUp);
            EventBus.Subscribe<SkillUnlockedEvent>(HandleSkillUnlocked);
            EventBus.Subscribe<MilestoneCompletedEvent>(HandleMilestone);
            EventBus.Subscribe<PlaySfxEvent>(HandlePlaySfx);
            EventBus.Subscribe<MoneyChangedEvent>(HandleMoneyChanged);
            EventBus.Subscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Subscribe<DriverBarkEvent>(HandleDriverBark);
            EventBus.Subscribe<PoliceAlertChangedEvent>(HandlePoliceAlert);
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Unsubscribe<ValetCompletedEvent>(HandleValet);
            EventBus.Unsubscribe<WindshieldCleanedEvent>(HandleWindshield);
            EventBus.Unsubscribe<CarScratchedEvent>(HandleScratch);
            EventBus.Unsubscribe<ExcretionPerformedEvent>(HandleExcretion);
            EventBus.Unsubscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandleKnockout);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandleArrested);
            EventBus.Unsubscribe<PhoneMessageReceivedEvent>(HandlePhoneMessage);
            EventBus.Unsubscribe<LevelUpEvent>(HandleLevelUp);
            EventBus.Unsubscribe<SkillUnlockedEvent>(HandleSkillUnlocked);
            EventBus.Unsubscribe<MilestoneCompletedEvent>(HandleMilestone);
            EventBus.Unsubscribe<PlaySfxEvent>(HandlePlaySfx);
            EventBus.Unsubscribe<MoneyChangedEvent>(HandleMoneyChanged);
            EventBus.Unsubscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Unsubscribe<DriverBarkEvent>(HandleDriverBark);
            EventBus.Unsubscribe<PoliceAlertChangedEvent>(HandlePoliceAlert);
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
        }

        public void PlayCue(SfxCueId cueId, Vector3 position, float volume = 1f)
        {
            if (cueId == SfxCueId.None) return;
            LastPlayedCue = cueId;
            LastVolume = Mathf.Clamp01(volume);
            if (!Application.isPlaying) return;
            EnsureSource();
            var clip = GetOrCreateClip(cueId);
            if (sfxSource != null && clip != null)
            {
                if (sfxSource.gameObject != gameObject)
                {
                    sfxSource.transform.position = position;
                }
                sfxSource.PlayOneShot(clip, LastVolume);
            }
        }

        public AudioClip GetOrCreateClip(SfxCueId cueId)
        {
            if (_clips.TryGetValue(cueId, out var cached)) return cached;
            var def = AudioCueRouter.GetDefinition(cueId);
            if (def.DurationSeconds <= 0f) return null;

            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(def.DurationSeconds * SampleRate));
            var data = new float[sampleCount];
            uint seed = (uint)((int)cueId * 2654435761u + 17u);
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float envelope = 1f - (i / (float)sampleCount);
                float wave;
                if (cueId == SfxCueId.CarHorn)
                {
                    // Bocina de auto bitonal (420 Hz + 525 Hz con armónicos suaves)
                    float a = Mathf.Sin(2f * Mathf.PI * 420f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 840f * t);
                    float b = Mathf.Sin(2f * Mathf.PI * 525f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * 1050f * t);
                    wave = Mathf.Clamp((a + b) * 0.45f, -1f, 1f);
                    envelope = Mathf.Clamp01(t * 28f) * Mathf.Clamp01((def.DurationSeconds - t) * 20f);
                }
                else if (cueId == SfxCueId.PoliceSiren)
                {
                    // Sirena policial oscilando entre 680 Hz y 1040 Hz
                    float lfo = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (t / def.DurationSeconds));
                    float freq = Mathf.Lerp(680f, 1040f, lfo);
                    wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.25f;
                    envelope = 1f;
                }
                else if (cueId == SfxCueId.CashRegister)
                {
                    float freq = t < def.DurationSeconds * 0.42f ? 1320f : 1760f;
                    wave = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * t);
                }
                else if (cueId == SfxCueId.PhoneBuzz)
                {
                    float pulse = (t < 0.08f || (t > 0.11f && t < 0.19f)) ? 1f : 0f;
                    wave = (Mathf.Sin(2f * Mathf.PI * 190f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 380f * t)) * pulse;
                    envelope = 1f;
                }
                else if (def.Noise)
                {
                    seed = seed * 1664525u + 1013904223u;
                    float n = ((seed >> 8) & 0xFFFF) / 32767.5f - 1f;
                    wave = n;
                }
                else
                {
                    wave = Mathf.Sin(2f * Mathf.PI * def.FrequencyHz * t);
                }
                data[i] = wave * envelope * def.Volume * 0.5f;
            }
            var clip = AudioClip.Create("sfx_" + cueId, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            _clips[cueId] = clip;
            return clip;
        }

        public void SetPoliceSirenActive(bool active)
        {
            _sirenActive = active;
            if (!Application.isPlaying) return;
            if (_sirenSource == null)
            {
                _sirenSource = gameObject.AddComponent<AudioSource>();
                _sirenSource.loop = true;
                _sirenSource.playOnAwake = false;
                _sirenSource.spatialBlend = 0f;
                _sirenSource.volume = 0.22f;
            }
            if (active)
            {
                var clip = GetOrCreateClip(SfxCueId.PoliceSiren);
                if (_sirenSource.clip != clip) _sirenSource.clip = clip;
                if (!_sirenSource.isPlaying && clip != null) _sirenSource.Play();
            }
            else if (_sirenSource.isPlaying)
            {
                _sirenSource.Stop();
            }
        }

        public void StartAmbience(TimeBlock block)
        {
            _ambientBlock = block;
            if (!Application.isPlaying) return;
            if (_ambientSource == null)
            {
                _ambientSource = gameObject.AddComponent<AudioSource>();
                _ambientSource.loop = true;
                _ambientSource.playOnAwake = false;
                _ambientSource.spatialBlend = 0f;
                _ambientSource.volume = 0.10f;
            }
            AudioClip clip = block == TimeBlock.Night ? GetOrCreateAmbientClip(isNight: true) : GetOrCreateAmbientClip(isNight: false);
            if (_ambientSource.clip != clip)
            {
                _ambientSource.clip = clip;
                _ambientSource.Play();
            }
        }

        private AudioClip GetOrCreateAmbientClip(bool isNight)
        {
            if (isNight && _nightAmbientClip != null) return _nightAmbientClip;
            if (!isNight && _dayAmbientClip != null) return _dayAmbientClip;

            const float duration = 3.0f;
            int count = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[count];
            uint seed = isNight ? 987654321u : 123456789u;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float n = ((seed >> 8) & 0xFFFF) / 32767.5f - 1f;
                lp = Mathf.Lerp(lp, n, isNight ? 0.04f : 0.08f);
                float sample = lp * (isNight ? 0.14f : 0.20f);
                if (isNight)
                {
                    // Grillo nocturno sutil en pulsos cortos
                    float chirpGate = (t % 0.75f < 0.09f) ? Mathf.Sin(Mathf.PI * ((t % 0.75f) / 0.09f)) : 0f;
                    sample += Mathf.Sin(2f * Mathf.PI * 3900f * t) * chirpGate * 0.06f;
                }
                else
                {
                    // Murmullo de tráfico urbano lejano
                    sample += Mathf.Sin(2f * Mathf.PI * 72f * t) * 0.05f;
                }
                data[i] = sample;
            }
            var clip = AudioClip.Create(isNight ? "amb_night" : "amb_day", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            if (isNight) _nightAmbientClip = clip;
            else _dayAmbientClip = clip;
            return clip;
        }

        private void HandleParking(ParkingCompletedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleValet(ValetCompletedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleWindshield(WindshieldCleanedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleScratch(CarScratchedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), evt.Position);
        private void HandleExcretion(ExcretionPerformedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), evt.Position);
        private void HandleNpcDamaged(NpcDamagedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleKnockout(PlayerKnockedOutEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleArrested(PlayerArrestedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandlePhoneMessage(PhoneMessageReceivedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleLevelUp(LevelUpEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleSkillUnlocked(SkillUnlockedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandleMilestone(MilestoneCompletedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position);
        private void HandlePlaySfx(PlaySfxEvent evt) => PlayCue(evt.CueId, evt.Position, evt.Volume);
        private void HandleMoneyChanged(MoneyChangedEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position, 0.7f);
        private void HandleItemSold(ItemSoldEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), transform.position, 0.8f);
        private void HandleDriverBark(DriverBarkEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), evt.WorldPosition, 0.75f);
        private void HandlePoliceAlert(PoliceAlertChangedEvent evt) => SetPoliceSirenActive(evt.IsAlerted && evt.WantedLevel > 0);
        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt) => StartAmbience(evt.TimeBlock);
    }
}
