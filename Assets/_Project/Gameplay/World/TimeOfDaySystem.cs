using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.World
{
    public class TimeOfDaySystem : MonoBehaviour
    {
        [SerializeField] private TimeConfigSO config;
        [SerializeField] private Light sunLight;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private Color morningColor = new Color(0.95f, 0.90f, 0.82f);
        [SerializeField] private Color afternoonColor = new Color(1f, 0.82f, 0.62f);
        [SerializeField] private Color nightColor = new Color(0.28f, 0.34f, 0.55f);

        public const float LampCullFadeDistance = 15f;
        private const float LampFocusMoveThresholdSqr = 9f; // 3 metros

        public TimeOfDayClock Clock { get; private set; }
        private bool _subscribed;
        private Light[] _streetLampLights;
        private StreetLampProfile[] _streetLampProfiles;
        private bool _streetLampsSearched;
        private Transform _lampFocusTransform;
        private Vector3 _lastLampFocusPos = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        private float _lastLampFactor = -1f;
        private Material _runtimeSkybox;
        private float _lastAppliedHour = -999f;

        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int AtmosphereThicknessId = Shader.PropertyToID("_AtmosphereThickness");

        private void Awake()
        {
            EnsureClock();
            SyncDay();
            ApplyLighting();
            UpdateShops(reopen: false);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void Update()
        {
            TickTime(Time.deltaTime);
        }

        public void Configure(TimeConfigSO cfg, Light sun, SurvivalRuntime survival = null)
        {
            config = cfg;
            sunLight = sun;
            if (survival != null) survivalRuntime = survival;
            Clock = new TimeOfDayClock(config);
            SubscribeEvents();
            SyncDay();
            ApplyLighting();
            UpdateShops(reopen: false);
        }

        private void EnsureClock()
        {
            if (Clock == null) Clock = new TimeOfDayClock(config);
        }

        public bool TickTime(float deltaTime)
        {
            EnsureClock();
            bool changed = Clock.Tick(deltaTime);
            if (Clock.DayEndedThisTick && Application.isPlaying)
            {
                WeatherSystem.Instance?.SelectWeatherForDay(Clock.DayNumber);
                var ko = survivalRuntime != null
                    ? survivalRuntime.GetComponent<Cuidacoches.Gameplay.Combat.PlayerKoHandler>()
                    : FindAnyObjectByType<Cuidacoches.Gameplay.Combat.PlayerKoHandler>();
                if (ko != null && !ko.IsInvulnerable)
                {
                    ko.TriggerEnvironmentalKo("LateNightExhaustion");
                }
            }
            SyncDay();
            ApplyLighting();
            if (changed) HandleBlockChanged();
            return changed;
        }

        /// <summary>Avanza el reloj una cantidad exacta de horas y refresca luz/tienda/dia.</summary>
        public void AdvanceHours(float hours)
        {
            if (hours <= 0f) return;
            EnsureClock();
            TimeBlock previous = Clock.CurrentBlock;
            Clock.AdvanceHours(hours);
            SyncDay();
            ApplyLighting();
            if (Clock.CurrentBlock != previous) HandleBlockChanged();
            UpdateShops(reopen: false);
        }

        public void SetBlock(TimeBlock block)
        {
            EnsureClock();
            float hour = config != null ? config.MorningStartHour : 7f;
            if (block == TimeBlock.Afternoon) hour = config != null ? config.AfternoonStartHour : 13f;
            else if (block == TimeBlock.Night) hour = config != null ? config.NightStartHour : 20f;
            Clock.SetTime(Clock.DayNumber, hour);
            SyncDay();
            ApplyLighting();
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        private void HandleBlockChanged()
        {
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        /// <summary>
        /// Restaura dia/hora exactos desde un save: sincroniza dia y luz, actualiza tiendas y publica
        /// TimeBlockChangedEvent una sola vez para que trabajos/eventos queden en el bloque correcto.
        /// </summary>
        public void RestoreClock(int day, float hour)
        {
            EnsureClock();
            if (hour <= 0f || float.IsNaN(hour) || float.IsInfinity(hour))
            {
                hour = config != null ? config.MorningStartHour : 7f;
            }
            Clock.SetTime(Mathf.Max(1, day), hour);
            SyncDay();
            ApplyLighting();
            UpdateShops(reopen: false);
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            EnsureClock();
            Clock.SyncToMorning(evt.DayNumber);
            SyncDay();
            ApplyLighting();
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        private void HandlePlayerKnockedOut(PlayerKnockedOutEvent evt)
        {
            AdvanceHours(1f);
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            if (evt.HoursLost > 0)
            {
                AdvanceHours(evt.HoursLost);
            }
        }

        private void UpdateShops(bool reopen)
        {
            var shops = FindObjectsByType<ShopInteractable>();
            for (int i = 0; i < shops.Length; i++)
            {
                if (shops[i] == null) continue;
                shops[i].SetTimeBlock(Clock.CurrentBlock);
                if (reopen) shops[i].ReopenShop();
            }
        }

        private void SyncDay()
        {
            if (survivalRuntime != null && Clock != null)
            {
                survivalRuntime.CurrentDay = Clock.DayNumber;
            }
        }

        public static void EvaluateLighting(
            float currentHour,
            out Color sunColor,
            out float sunIntensity,
            out float sunPitchDegrees,
            out Color ambientColor)
        {
            float h = currentHour;
            if (h < 7f) h += 24f; // Treat 00:00-04:00 as 24:00-28:00 continuous night

            Color dawnCol = new Color(0.98f, 0.84f, 0.68f);
            Color noonCol = new Color(1.00f, 0.97f, 0.91f);
            Color sunsetCol = new Color(1.00f, 0.62f, 0.34f);
            Color nightCol = new Color(0.24f, 0.32f, 0.56f);

            Color dawnAmb = new Color(0.36f, 0.34f, 0.36f);
            Color noonAmb = new Color(0.52f, 0.54f, 0.58f);
            Color sunsetAmb = new Color(0.42f, 0.30f, 0.26f);
            Color nightAmb = new Color(0.11f, 0.14f, 0.22f);

            if (h <= 12.5f)
            {
                float t = Mathf.InverseLerp(7f, 12.5f, h);
                sunColor = Color.Lerp(dawnCol, noonCol, t);
                sunIntensity = Mathf.Lerp(0.92f, 1.32f, t);
                sunPitchDegrees = Mathf.Lerp(20f, 64f, t);
                ambientColor = Color.Lerp(dawnAmb, noonAmb, t);
            }
            else if (h <= 18.0f)
            {
                float t = Mathf.InverseLerp(12.5f, 18.0f, h);
                sunColor = Color.Lerp(noonCol, sunsetCol, t);
                sunIntensity = Mathf.Lerp(1.32f, 1.05f, t);
                sunPitchDegrees = Mathf.Lerp(64f, 18f, t);
                ambientColor = Color.Lerp(noonAmb, sunsetAmb, t);
            }
            else if (h <= 20.5f)
            {
                float t = Mathf.InverseLerp(18.0f, 20.5f, h);
                sunColor = Color.Lerp(sunsetCol, nightCol, t);
                sunIntensity = Mathf.Lerp(1.05f, 0.30f, t);
                sunPitchDegrees = Mathf.Lerp(18f, 32f, t);
                ambientColor = Color.Lerp(sunsetAmb, nightAmb, t);
            }
            else
            {
                sunColor = nightCol;
                sunIntensity = 0.28f;
                sunPitchDegrees = 35f;
                ambientColor = nightAmb;
            }
        }

        public static void EvaluateAtmosphere(
            float currentHour,
            out Color skyAmbient,
            out Color equatorAmbient,
            out Color groundAmbient,
            out Color fogColor,
            out float fogDensity,
            out Color skyTint,
            out float skyExposure,
            out float atmosphereThickness,
            out float streetLampFactor)
        {
            float h = currentHour;
            if (h < 7f) h += 24f;

            // Paleta urbana argentina estilizada: mañana fresca cálida -> mediodía limpio -> atardecer dorado/naranja -> noche azulada con sodio
            Color dawnSky = new Color(0.56f, 0.58f, 0.68f);
            Color noonSky = new Color(0.58f, 0.68f, 0.82f);
            Color sunsetSky = new Color(0.68f, 0.44f, 0.36f);
            Color nightSky = new Color(0.10f, 0.14f, 0.25f);

            Color dawnEq = new Color(0.64f, 0.55f, 0.48f);
            Color noonEq = new Color(0.62f, 0.64f, 0.66f);
            Color sunsetEq = new Color(0.76f, 0.46f, 0.30f);
            Color nightEq = new Color(0.14f, 0.16f, 0.24f);

            Color dawnGnd = new Color(0.24f, 0.21f, 0.19f);
            Color noonGnd = new Color(0.26f, 0.26f, 0.25f);
            Color sunsetGnd = new Color(0.24f, 0.17f, 0.15f);
            Color nightGnd = new Color(0.07f, 0.08f, 0.11f);

            Color dawnFog = new Color(0.76f, 0.72f, 0.68f);
            Color noonFog = new Color(0.70f, 0.77f, 0.85f);
            Color sunsetFog = new Color(0.78f, 0.52f, 0.38f);
            Color nightFog = new Color(0.08f, 0.11f, 0.19f);

            Color dawnTint = new Color(0.54f, 0.52f, 0.58f);
            Color noonTint = new Color(0.46f, 0.54f, 0.64f);
            Color sunsetTint = new Color(0.66f, 0.40f, 0.30f);
            Color nightTint = new Color(0.07f, 0.10f, 0.20f);

            if (h <= 12.5f)
            {
                float t = Mathf.InverseLerp(7f, 12.5f, h);
                skyAmbient = Color.Lerp(dawnSky, noonSky, t);
                equatorAmbient = Color.Lerp(dawnEq, noonEq, t);
                groundAmbient = Color.Lerp(dawnGnd, noonGnd, t);
                fogColor = Color.Lerp(dawnFog, noonFog, t);
                fogDensity = Mathf.Lerp(0.0034f, 0.0022f, t);
                skyTint = Color.Lerp(dawnTint, noonTint, t);
                skyExposure = Mathf.Lerp(1.05f, 1.22f, t);
                atmosphereThickness = Mathf.Lerp(1.15f, 0.95f, t);
                streetLampFactor = Mathf.Clamp01(1f - Mathf.InverseLerp(7.0f, 8.2f, h));
            }
            else if (h <= 18.0f)
            {
                float t = Mathf.InverseLerp(12.5f, 18.0f, h);
                float warmT = t * t;
                skyAmbient = Color.Lerp(noonSky, sunsetSky, warmT);
                equatorAmbient = Color.Lerp(noonEq, sunsetEq, warmT);
                groundAmbient = Color.Lerp(noonGnd, sunsetGnd, warmT);
                fogColor = Color.Lerp(noonFog, sunsetFog, warmT);
                fogDensity = Mathf.Lerp(0.0022f, 0.0038f, warmT);
                skyTint = Color.Lerp(noonTint, sunsetTint, warmT);
                skyExposure = Mathf.Lerp(1.22f, 0.92f, warmT);
                atmosphereThickness = Mathf.Lerp(0.95f, 1.55f, warmT);
                streetLampFactor = Mathf.InverseLerp(17.2f, 18.5f, h);
            }
            else if (h <= 20.5f)
            {
                float t = Mathf.InverseLerp(18.0f, 20.5f, h);
                skyAmbient = Color.Lerp(sunsetSky, nightSky, t);
                equatorAmbient = Color.Lerp(sunsetEq, nightEq, t);
                groundAmbient = Color.Lerp(sunsetGnd, nightGnd, t);
                fogColor = Color.Lerp(sunsetFog, nightFog, t);
                fogDensity = Mathf.Lerp(0.0038f, 0.0052f, t);
                skyTint = Color.Lerp(sunsetTint, nightTint, t);
                skyExposure = Mathf.Lerp(0.92f, 0.24f, t);
                atmosphereThickness = Mathf.Lerp(1.55f, 0.65f, t);
                streetLampFactor = Mathf.Lerp(0.55f, 1.0f, t);
            }
            else
            {
                skyAmbient = nightSky;
                equatorAmbient = nightEq;
                groundAmbient = nightGnd;
                fogColor = nightFog;
                fogDensity = 0.0052f;
                skyTint = nightTint;
                skyExposure = 0.22f;
                atmosphereThickness = 0.60f;
                streetLampFactor = 1.0f;
            }
        }

        public void ApplyCurrentAtmosphere(Vector3? focusPosition = null)
        {
            _lastAppliedHour = -999f;
            _streetLampsSearched = false;
            ApplyLighting(focusPosition);
        }

        public void RefreshStreetLampCache()
        {
            _streetLampsSearched = false;
            EnsureStreetLampCache();
        }

        private void EnsureStreetLampCache()
        {
            if (_streetLampsSearched) return;
            _streetLampsSearched = true;
            var allLights = FindObjectsByType<Light>(FindObjectsInactive.Include);
            var list = new System.Collections.Generic.List<Light>();
            var profiles = new System.Collections.Generic.List<StreetLampProfile>();
            for (int i = 0; i < allLights.Length; i++)
            {
                if (allLights[i] != null && allLights[i].type == LightType.Point &&
                    allLights[i].name.IndexOf("StreetLampLight", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    list.Add(allLights[i]);
                    profiles.Add(allLights[i].GetComponent<StreetLampProfile>());
                }
            }
            _streetLampLights = list.ToArray();
            _streetLampProfiles = profiles.ToArray();
        }

        private Vector3? ResolveLampFocusPosition(Vector3? explicitFocus)
        {
            if (explicitFocus.HasValue) return explicitFocus.Value;
            if (!Application.isPlaying) return null;

            if (_lampFocusTransform == null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    _lampFocusTransform = cam.transform;
                }
                else
                {
                    var player = GameObject.FindWithTag("Player");
                    if (player != null) _lampFocusTransform = player.transform;
                }
            }
            return _lampFocusTransform != null ? (Vector3?)_lampFocusTransform.position : null;
        }

        private void UpdateStreetLamps(float lampFactor, Vector3? explicitFocus, bool forceUpdate)
        {
            EnsureStreetLampCache();
            if (_streetLampLights == null || _streetLampLights.Length == 0) return;

            bool lampsOn = lampFactor > 0.02f;
            Vector3? focusPos = lampsOn ? ResolveLampFocusPosition(explicitFocus) : null;

            if (!forceUpdate && Application.isPlaying)
            {
                bool factorChanged = Mathf.Abs(lampFactor - _lastLampFactor) >= 0.005f;
                bool focusMoved = focusPos.HasValue && (focusPos.Value - _lastLampFocusPos).sqrMagnitude >= LampFocusMoveThresholdSqr;
                if (!factorChanged && !focusMoved) return;
            }

            _lastLampFactor = lampFactor;
            if (focusPos.HasValue) _lastLampFocusPos = focusPos.Value;

            for (int i = 0; i < _streetLampLights.Length; i++)
            {
                var l = _streetLampLights[i];
                if (l == null) continue;

                var profile = (_streetLampProfiles != null && i < _streetLampProfiles.Length) ? _streetLampProfiles[i] : null;
                float maxIntensity = profile != null ? profile.MaxIntensity : StreetLampProfile.DefaultMaxIntensity;
                float cullDist = profile != null ? profile.CullDistance : StreetLampProfile.DefaultCullDistance;

                if (profile != null)
                {
                    l.color = profile.LampColor;
                }

                if (!lampsOn)
                {
                    l.enabled = false;
                    l.intensity = 0f;
                    continue;
                }

                float distAttenuation = 1f;
                if (focusPos.HasValue)
                {
                    float dist = Vector3.Distance(l.transform.position, focusPos.Value);
                    if (dist >= cullDist)
                    {
                        l.enabled = false;
                        l.intensity = 0f;
                        continue;
                    }

                    float fadeStart = Mathf.Max(0f, cullDist - LampCullFadeDistance);
                    if (dist > fadeStart && cullDist > fadeStart)
                    {
                        float t = Mathf.InverseLerp(cullDist, fadeStart, dist);
                        distAttenuation = Mathf.SmoothStep(0f, 1f, t);
                    }
                }

                float finalIntensity = Mathf.Lerp(0f, maxIntensity, lampFactor) * distAttenuation;
                bool shouldEnable = finalIntensity > 0.01f;
                l.enabled = shouldEnable;
                l.intensity = shouldEnable ? finalIntensity : 0f;
            }
        }

        private void ApplyLighting(Vector3? focusPosition = null)
        {
            if (sunLight == null || Clock == null)
            {
                if (Clock != null)
                {
                    EvaluateAtmosphere(Clock.CurrentHour, out _, out _, out _, out _, out _, out _, out _, out _, out float fallbackLampFactor);
                    UpdateStreetLamps(fallbackLampFactor, focusPosition, forceUpdate: focusPosition.HasValue);
                }
                return;
            }

            float hour = Clock.CurrentHour;
            bool hourUnchanged = Mathf.Abs(hour - _lastAppliedHour) < 0.002f && Application.isPlaying && !focusPosition.HasValue;
            if (hourUnchanged)
            {
                // Incluso si la hora casi no cambió en este frame, actualizar culling de faroles si el jugador/cámara se movió > 3m de noche
                if (_lastLampFactor > 0.02f)
                {
                    UpdateStreetLamps(_lastLampFactor, null, forceUpdate: false);
                }
                return;
            }
            _lastAppliedHour = hour;

            EvaluateLighting(hour, out Color sCol, out float sInt, out float pitch, out Color amb);
            EvaluateAtmosphere(
                hour,
                out Color skyAmb,
                out Color eqAmb,
                out Color gndAmb,
                out Color fogCol,
                out float fogDens,
                out Color skyTint,
                out float skyExp,
                out float atmThick,
                out float lampFactor);

            sunLight.color = sCol;
            sunLight.intensity = sInt;
            sunLight.transform.rotation = Quaternion.Euler(pitch, -32f, 0f);
            sunLight.shadowStrength = Mathf.Lerp(0.78f, 0.35f, lampFactor);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmb;
            RenderSettings.ambientEquatorColor = eqAmb;
            RenderSettings.ambientGroundColor = gndAmb;
            RenderSettings.ambientLight = amb;

            // Neblina atmosférica sutil en clima despejado (no pisa niebla densa de lluvia/nieve/frío/calor)
            bool weatherOverridesFog = WeatherSystem.Instance != null && WeatherSystem.Instance.CurrentWeather != WeatherType.Clear;
            if (!weatherOverridesFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogCol;
                RenderSettings.fogDensity = fogDens;
            }

            // Actualizar cielo procedural para que el atardecer y la noche se sientan reales
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty(ExposureId))
            {
                Material skyMat = RenderSettings.skybox;
                if (Application.isPlaying && _runtimeSkybox == null)
                {
                    _runtimeSkybox = new Material(skyMat);
                    RenderSettings.skybox = _runtimeSkybox;
                    skyMat = _runtimeSkybox;
                }
                if (skyMat.HasProperty(SkyTintId)) skyMat.SetColor(SkyTintId, skyTint);
                if (skyMat.HasProperty(GroundColorId)) skyMat.SetColor(GroundColorId, gndAmb * 1.4f);
                skyMat.SetFloat(ExposureId, skyExp);
                if (skyMat.HasProperty(AtmosphereThicknessId)) skyMat.SetFloat(AtmosphereThicknessId, atmThick);
            }

            // Faroles nocturnos con perfil por barrio y culling por distancia (0 costo GPU de día)
            UpdateStreetLamps(lampFactor, focusPosition, forceUpdate: true);
        }
    }
}
