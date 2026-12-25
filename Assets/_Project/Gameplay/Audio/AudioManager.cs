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
        private readonly Dictionary<SfxCueId, AudioClip> _clips = new Dictionary<SfxCueId, AudioClip>();
        private bool _subscribed;

        public SfxCueId LastPlayedCue { get; private set; } = SfxCueId.None;
        public float LastVolume { get; private set; }

        private void Awake()
        {
            EnsureSource();
            SubscribeEvents();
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
                if (def.Noise)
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
    }
}
