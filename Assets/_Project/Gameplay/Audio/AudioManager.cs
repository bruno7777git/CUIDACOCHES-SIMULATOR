using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Audio
{
    public class AudioManager : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const int VoicePoolSize = 12;
        private const float MinRepeatIntervalSeconds = 0.08f;
        private const float OneShotGain = 0.75f;
        private const float WorldMinDistance = 1.5f;
        private const float WorldMaxDistance = 25f;
        private const float AmbientVolume = 0.16f;
        private const float AmbientFadeSeconds = 1.2f;

        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private bool enableProceduralAudio = true;
        private AudioSource _sirenSource;
        private readonly AudioSource[] _ambientVoices = new AudioSource[2];
        private int _activeAmbientVoice = -1;
        private AudioSource _footstepSource;
        private AudioClip _dayAmbientClip;
        private AudioClip _nightAmbientClip;
        private AudioClip _footstepClip;
        private readonly Dictionary<SfxCueId, AudioClip> _clips = new Dictionary<SfxCueId, AudioClip>();
        private readonly AudioSource[] _voicePool = new AudioSource[VoicePoolSize];
        private readonly float[] _voiceBusyUntil = new float[VoicePoolSize];
        private readonly Dictionary<SfxCueId, float> _lastCuePlayTime = new Dictionary<SfxCueId, float>();
        private int _nextVoiceIndex;
        private int _lastMoneyCueFrame = -1;
        private bool _subscribed;
        private bool _sirenActive;
        private TimeBlock _ambientBlock = TimeBlock.Morning;

        public SfxCueId LastPlayedCue { get; private set; } = SfxCueId.None;
        public float LastVolume { get; private set; }
        public int PlayedCueCount { get; private set; }
        public bool IsSirenPlaying => _sirenActive;
        public TimeBlock ActiveAmbientBlock => _ambientBlock;

        private void Awake()
        {
            EnsureSource();
            SubscribeEvents();
            if (Application.isPlaying && enableProceduralAudio) StartAmbience(TimeBlock.Morning);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (!Application.isPlaying || !enableProceduralAudio) return;
            UpdateAmbience(Time.unscaledDeltaTime);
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

        private void EnsureVoicePool()
        {
            if (_voicePool[0] != null) return;
            for (int i = 0; i < VoicePoolSize; i++)
            {
                var voiceGo = new GameObject("SfxVoice_" + i);
                voiceGo.transform.SetParent(transform, false);
                var voice = voiceGo.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = WorldMinDistance;
                voice.maxDistance = WorldMaxDistance;
                voice.dopplerLevel = 0f;
                voice.volume = 1f;
                _voicePool[i] = voice;
                _voiceBusyUntil[i] = 0f;
            }
        }

        private AudioSource AcquireVoice(float now, out int acquiredIndex)
        {
            EnsureVoicePool();
            for (int i = 0; i < _voicePool.Length; i++)
            {
                int index = (_nextVoiceIndex + i) % _voicePool.Length;
                var voice = _voicePool[index];
                if (voice == null) continue;
                if (!voice.isPlaying && now >= _voiceBusyUntil[index])
                {
                    _nextVoiceIndex = (index + 1) % _voicePool.Length;
                    acquiredIndex = index;
                    return voice;
                }
            }
            // Tope de voces: si todas están ocupadas se descarta el one-shot nuevo.
            acquiredIndex = -1;
            return null;
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Subscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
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
            EventBus.Subscribe<CarTheftAttemptStartedEvent>(HandleCarTheftStarted);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Unsubscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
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
            EventBus.Unsubscribe<CarTheftAttemptStartedEvent>(HandleCarTheftStarted);
        }

        public void PlayCue(SfxCueId cueId, Vector3 position, float volume = 1f)
        {
            if (cueId == SfxCueId.None) return;
            float now = Time.unscaledTime;
            if (_lastCuePlayTime.TryGetValue(cueId, out float lastPlayed) && now - lastPlayed < MinRepeatIntervalSeconds)
            {
                return;
            }
            _lastCuePlayTime[cueId] = now;

            LastPlayedCue = cueId;
            LastVolume = Mathf.Clamp01(volume);
            PlayedCueCount++;
            if (!Application.isPlaying || !enableProceduralAudio) return;
            EnsureSource();
            var clip = GetOrCreateClip(cueId);
            if (clip == null) return;
            var voice = AcquireVoice(now, out int voiceIndex);
            if (voice == null) return;

            bool isWorldCue = AudioCueRouter.IsWorldCue(cueId);
            voice.transform.position = isWorldCue ? position : transform.position;
            voice.spatialBlend = isWorldCue ? 1f : 0f;
            voice.pitch = (cueId == SfxCueId.PoliceSiren || cueId == SfxCueId.PhoneBuzz)
                ? 1f
                : Random.Range(0.95f, 1.05f);
            _voiceBusyUntil[voiceIndex] = now + clip.length + 0.05f;
            voice.PlayOneShot(clip, Mathf.Clamp01(LastVolume * OneShotGain));
        }

        // Un solo dueño del sonido de cobro: MoneyChangedEvent y el evento de negocio de una misma
        // transacción (ParkingCompleted/ValetCompleted/ItemSold) se publican en el mismo frame; se
        // deduplica por frame, no por ventana de tiempo, para no comerse cobros distintos seguidos.
        private void PlayMoneyCue(SfxCueId cueId, Vector3 position, float volume)
        {
            if (cueId == SfxCueId.Coin || cueId == SfxCueId.CashRegister)
            {
                int frame = Time.frameCount;
                if (_lastMoneyCueFrame == frame) return;
                _lastMoneyCueFrame = frame;
            }
            PlayCue(cueId, position, volume);
        }

        public void PlayFootstep(bool sprinting)
        {
            if (!Application.isPlaying || !enableProceduralAudio) return;
            if (_footstepSource == null)
            {
                _footstepSource = gameObject.AddComponent<AudioSource>();
                _footstepSource.playOnAwake = false;
                _footstepSource.spatialBlend = 0f;
            }
            if (_footstepClip == null)
            {
                _footstepClip = GenerateFootstepClip();
            }
            _footstepSource.pitch = sprinting ? Random.Range(1.02f, 1.14f) : Random.Range(0.90f, 1.04f);
            _footstepSource.PlayOneShot(_footstepClip, sprinting ? 0.22f : 0.14f);
        }

        private static AudioClip GenerateFootstepClip()
        {
            const float duration = 0.085f;
            int count = Mathf.Max(1, Mathf.CeilToInt(duration * SampleRate));
            var data = new float[count];
            uint seed = 918273u;
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float norm = i / (float)count;
                float env = Mathf.Clamp01(t * 140f) * Mathf.Pow(1f - norm, 2.2f);
                seed = seed * 1664525u + 1013904223u;
                float n = ((seed >> 8) & 0xFFFF) / 32767.5f - 1f;
                lp1 = Mathf.Lerp(lp1, n, 0.14f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.14f);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 52f, norm) * t) * 0.55f;
                data[i] = Mathf.Clamp((lp2 * 1.4f + thud) * env * 0.5f, -0.8f, 0.8f);
            }
            var clip = AudioClip.Create("sfx_footstep", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public AudioClip GetOrCreateClip(SfxCueId cueId)
        {
            if (_clips.TryGetValue(cueId, out var cached)) return cached;
            var def = AudioCueRouter.GetDefinition(cueId);
            if (def.DurationSeconds <= 0f) return null;

            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(def.DurationSeconds * SampleRate));
            var data = new float[sampleCount];
            uint seed = (uint)((int)cueId * 2654435761u + 17u);
            float phase = 0f;
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)SampleRate;
                float norm = i / (float)sampleCount;
                float attack = Mathf.Clamp01(t * 70f);
                float envelope = attack * (1f - norm);
                float wave;
                if (cueId == SfxCueId.CarHorn)
                {
                    // Bocina de auto bitonal limpia (420 Hz + 525 Hz con armónicos suaves)
                    float a = Mathf.Sin(2f * Mathf.PI * 420f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 840f * t);
                    float b = Mathf.Sin(2f * Mathf.PI * 525f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 1050f * t);
                    wave = Mathf.Clamp((a + b) * 0.42f, -1f, 1f);
                    envelope = Mathf.Clamp01(t * 28f) * Mathf.Clamp01((def.DurationSeconds - t) * 20f);
                }
                else if (cueId == SfxCueId.PoliceSiren)
                {
                    // Sirena policial limpia usando integración de fase (sin aliasing ni estática)
                    float lfo = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * norm);
                    float freq = Mathf.Lerp(640f, 960f, lfo);
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    wave = Mathf.Sin(phase) * 0.78f + Mathf.Sin(phase * 2f) * 0.14f;
                    envelope = Mathf.Clamp01(t * 16f) * Mathf.Clamp01((def.DurationSeconds - t) * 16f);
                }
                else if (cueId == SfxCueId.CashRegister)
                {
                    float freq = t < def.DurationSeconds * 0.42f ? 1320f : 1760f;
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    wave = Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.15f;
                }
                else if (cueId == SfxCueId.PhoneBuzz)
                {
                    float p1 = t < 0.08f ? Mathf.Sin(Mathf.PI * (t / 0.08f)) : 0f;
                    float p2 = (t > 0.11f && t < 0.19f) ? Mathf.Sin(Mathf.PI * ((t - 0.11f) / 0.08f)) : 0f;
                    float pulse = p1 + p2;
                    wave = (Mathf.Sin(2f * Mathf.PI * 170f * t) * 0.75f + Mathf.Sin(2f * Mathf.PI * 340f * t) * 0.25f) * pulse;
                    envelope = 1f;
                }
                else if (def.Noise)
                {
                    // Ruido filtrado pasa-bajos de 2 etapas para evitar estática áspera
                    seed = seed * 1664525u + 1013904223u;
                    float n = ((seed >> 8) & 0xFFFF) / 32767.5f - 1f;
                    float alpha = cueId == SfxCueId.CarCrash ? 0.06f : 0.14f;
                    lp1 = Mathf.Lerp(lp1, n, alpha);
                    lp2 = Mathf.Lerp(lp2, lp1, alpha);
                    wave = lp2 * 2.2f;
                    if (cueId == SfxCueId.CarCrash)
                    {
                        wave += Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.6f;
                    }
                }
                else
                {
                    wave = Mathf.Sin(2f * Mathf.PI * def.FrequencyHz * t);
                }
                data[i] = Mathf.Clamp(wave * envelope * def.Volume * 0.45f, -0.9f, 0.9f);
            }
            var clip = AudioClip.Create("sfx_" + cueId, sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            _clips[cueId] = clip;
            return clip;
        }

        public void SetPoliceSirenActive(bool active)
        {
            _sirenActive = active;
            if (!Application.isPlaying || !enableProceduralAudio)
            {
                if (_sirenSource != null && _sirenSource.isPlaying) _sirenSource.Stop();
                return;
            }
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
            if (!Application.isPlaying || !enableProceduralAudio)
            {
                StopAmbienceVoices();
                return;
            }
            AudioClip clip = block == TimeBlock.Night ? GetOrCreateAmbientClip(isNight: true) : GetOrCreateAmbientClip(isNight: false);
            if (_activeAmbientVoice >= 0)
            {
                var current = _ambientVoices[_activeAmbientVoice];
                if (current != null && current.clip == clip && current.isPlaying) return;
                if (current != null && current.clip == clip && !current.isPlaying)
                {
                    current.volume = 0f;
                    current.Play();
                    return;
                }
            }
            int nextIndex = _activeAmbientVoice < 0 ? 0 : 1 - _activeAmbientVoice;
            var next = EnsureAmbientVoice(nextIndex);
            next.Stop();
            next.clip = clip;
            next.volume = 0f;
            next.Play();
            _activeAmbientVoice = nextIndex;
        }

        private void StopAmbienceVoices()
        {
            for (int i = 0; i < _ambientVoices.Length; i++)
            {
                if (_ambientVoices[i] != null && _ambientVoices[i].isPlaying) _ambientVoices[i].Stop();
            }
            _activeAmbientVoice = -1;
        }

        private AudioSource EnsureAmbientVoice(int index)
        {
            var voice = _ambientVoices[index];
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.loop = true;
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.volume = 0f;
                _ambientVoices[index] = voice;
            }
            return voice;
        }

        private void UpdateAmbience(float deltaTime)
        {
            float step = AmbientVolume * deltaTime / Mathf.Max(0.05f, AmbientFadeSeconds);
            for (int i = 0; i < _ambientVoices.Length; i++)
            {
                var voice = _ambientVoices[i];
                if (voice == null) continue;
                float target = i == _activeAmbientVoice ? AmbientVolume : 0f;
                voice.volume = Mathf.MoveTowards(voice.volume, target, step);
                if (i != _activeAmbientVoice && voice.volume <= 0.0005f && voice.isPlaying)
                {
                    voice.Stop();
                }
            }
        }

        private AudioClip GetOrCreateAmbientClip(bool isNight)
        {
            if (isNight && _nightAmbientClip != null) return _nightAmbientClip;
            if (!isNight && _dayAmbientClip != null) return _dayAmbientClip;

            // Ambiente urbano cálido y natural sin estática áspera (loop de 12 s con ciclos
            // enteros para que el empalme no haga click y trinos repartidos para no fatigar).
            const float duration = 12.0f;
            int count = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[count];
            float[] birdStarts = { 1.7f, 4.9f, 8.3f, 10.1f };
            float[] birdFreqs = { 2250f, 2680f, 2080f, 2480f };
            float[] birdLengths = { 0.18f, 0.24f, 0.15f, 0.21f };
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float breath = 0.70f + 0.30f * Mathf.Sin(2f * Mathf.PI * (1f / 12f) * t);
                float trafficSwell = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (1f / 4f) * t + 0.8f);
                float sample;
                if (isNight)
                {
                    // Brisa nocturna suave + grillos en ráfagas con variación por ciclo
                    sample = (Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.07f
                            + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.035f) * breath;
                    int cycleIndex = (int)(t / 2.0f);
                    float cycle = t - cycleIndex * 2.0f;
                    float burstStart = 0.35f + 0.07f * (cycleIndex % 3);
                    float burstLength = 0.16f + 0.02f * ((cycleIndex + 1) % 2);
                    if (cycle >= burstStart && cycle < burstStart + burstLength)
                    {
                        float local = (cycle - burstStart) / burstLength;
                        float env = Mathf.Sin(Mathf.PI * local);
                        float trill = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 36f * cycle);
                        float cricketFreq = 3050f + 150f * (cycleIndex % 3);
                        sample += Mathf.Sin(2f * Mathf.PI * cricketFreq * t) * env * trill * 0.036f;
                    }
                }
                else
                {
                    // Murmullo lejano de avenida + trinos breves de pájaros urbanos repartidos
                    sample = (Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.10f
                            + Mathf.Sin(2f * Mathf.PI * 93f * t) * 0.055f
                            + Mathf.Sin(2f * Mathf.PI * 124f * t) * 0.030f * trafficSwell) * breath;
                    for (int c = 0; c < birdStarts.Length; c++)
                    {
                        float length = birdLengths[c];
                        if (t < birdStarts[c] || t >= birdStarts[c] + length) continue;
                        float local = (t - birdStarts[c]) / length;
                        float env = Mathf.Sin(Mathf.PI * local);
                        float birdFreq = Mathf.Lerp(birdFreqs[c], birdFreqs[c] * 1.18f, Mathf.Sin(Mathf.PI * local));
                        sample += Mathf.Sin(2f * Mathf.PI * birdFreq * (t - birdStarts[c])) * env * 0.02f;
                    }
                }
                data[i] = sample;
            }
            var clip = AudioClip.Create(isNight ? "amb_night" : "amb_day", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            if (isNight) _nightAmbientClip = clip;
            else _dayAmbientClip = clip;
            return clip;
        }

        private void HandleParking(ParkingCompletedEvent evt) => PlayMoneyCue(AudioCueRouter.Resolve(evt), transform.position, 1f);
        private void HandleParkingTipCollected(ParkingTipCollectedEvent evt) => PlayMoneyCue(AudioCueRouter.Resolve(evt), transform.position, 1f);
        private void HandleValet(ValetCompletedEvent evt) => PlayMoneyCue(AudioCueRouter.Resolve(evt), transform.position, 1f);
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
        private void HandleMoneyChanged(MoneyChangedEvent evt) => PlayMoneyCue(AudioCueRouter.Resolve(evt), transform.position, 0.7f);
        private void HandleItemSold(ItemSoldEvent evt) => PlayMoneyCue(AudioCueRouter.Resolve(evt), transform.position, 0.8f);
        private void HandleDriverBark(DriverBarkEvent evt) => PlayCue(AudioCueRouter.Resolve(evt), evt.WorldPosition, 0.75f);
        private void HandlePoliceAlert(PoliceAlertChangedEvent evt) => SetPoliceSirenActive(evt.IsAlerted && evt.WantedLevel > 0);
        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt) => StartAmbience(evt.TimeBlock);
        private void HandleCarTheftStarted(CarTheftAttemptStartedEvent evt) => PlayCue(SfxCueId.Scrape, evt.Position, 0.6f);
    }
}
