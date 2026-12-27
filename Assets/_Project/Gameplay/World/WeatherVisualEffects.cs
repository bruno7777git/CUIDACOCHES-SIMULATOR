using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Efectos visuales livianos y estilizados de clima (lluvia, tormenta, ola de frío y ola de calor)
    /// generados proceduralmente sin depender de prefabs externos. Sigue a la cámara/jugador en Play Mode.
    /// </summary>
    public class WeatherVisualEffects : MonoBehaviour
    {
        private ParticleSystem _rainSystem;
        private ParticleSystem _coldSystem;
        private Transform _followTarget;
        private WeatherType _activeWeather = WeatherType.Clear;

        public WeatherType ActiveWeather => _activeWeather;
        public bool IsRainPlaying => _rainSystem != null && _rainSystem.isPlaying;
        public bool IsColdPlaying => _coldSystem != null && _coldSystem.isPlaying;

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (_followTarget == null)
            {
                var cam = Camera.main;
                if (cam != null) _followTarget = cam.transform;
            }
            if (_followTarget != null)
            {
                Vector3 p = _followTarget.position;
                Vector3 anchor = new Vector3(p.x, p.y + 13f, p.z);
                if (_rainSystem != null) _rainSystem.transform.position = anchor;
                if (_coldSystem != null) _coldSystem.transform.position = anchor;
            }
        }

        public void ApplyWeather(WeatherType weather)
        {
            _activeWeather = weather;
            if (!Application.isPlaying) return;

            EnsureSystems();

            switch (weather)
            {
                case WeatherType.Rain:
                    ConfigureRain(emissionRate: 300f, speed: 19f, windX: -2.4f);
                    PlayOnly(_rainSystem);
                    ApplyFog(true, new Color(0.18f, 0.23f, 0.30f), 0.011f);
                    break;
                case WeatherType.Snow:
                    ConfigureCold(emissionRate: 180f, speed: 2.4f);
                    PlayOnly(_coldSystem);
                    ApplyFog(true, new Color(0.36f, 0.42f, 0.50f), 0.012f);
                    break;
                case WeatherType.Cold:
                    ConfigureCold(emissionRate: 45f, speed: 1.8f);
                    PlayOnly(_coldSystem);
                    ApplyFog(true, new Color(0.26f, 0.34f, 0.44f), 0.008f);
                    break;
                case WeatherType.Heatwave:
                    PlayOnly(null);
                    ApplyFog(true, new Color(0.45f, 0.34f, 0.20f), 0.005f);
                    break;
                default:
                    PlayOnly(null);
                    var tod = FindAnyObjectByType<TimeOfDaySystem>();
                    if (tod != null)
                    {
                        tod.ApplyCurrentAtmosphere();
                    }
                    else
                    {
                        ApplyFog(true, new Color(0.72f, 0.77f, 0.84f), 0.0024f);
                    }
                    break;
            }
        }

        private void EnsureSystems()
        {
            if (_rainSystem == null)
            {
                _rainSystem = CreateParticleSystem("Weather_RainParticles", new Color(0.76f, 0.86f, 0.96f, 0.55f), 0.06f, 1.1f, 18f);
            }
            if (_coldSystem == null)
            {
                _coldSystem = CreateParticleSystem("Weather_ColdParticles", new Color(0.92f, 0.96f, 1f, 0.65f), 0.12f, 4.5f, 2.2f);
                var em = _coldSystem.emission;
                em.rateOverTime = 120f;
            }
        }

        private void ConfigureRain(float emissionRate, float speed, float windX)
        {
            if (_rainSystem == null) return;
            var main = _rainSystem.main;
            main.startSpeed = speed;
            var em = _rainSystem.emission;
            em.rateOverTime = emissionRate;
            var vel = _rainSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.x = windX;
        }

        private void ConfigureCold(float emissionRate, float speed)
        {
            if (_coldSystem == null) return;
            var main = _coldSystem.main;
            main.startSpeed = speed;
            var em = _coldSystem.emission;
            em.rateOverTime = emissionRate;
        }

        private void PlayOnly(ParticleSystem active)
        {
            if (_rainSystem != null)
            {
                if (active == _rainSystem) { if (!_rainSystem.isPlaying) _rainSystem.Play(); }
                else _rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (_coldSystem != null)
            {
                if (active == _coldSystem) { if (!_coldSystem.isPlaying) _coldSystem.Play(); }
                else _coldSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static void ApplyFog(bool enabled, Color color, float density)
        {
            RenderSettings.fog = enabled;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = color;
            RenderSettings.fogDensity = density;
        }

        private ParticleSystem CreateParticleSystem(string name, Color color, float startSize, float lifetime, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 13f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = startSize;
            main.startColor = color;
            main.maxParticles = 600;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 28f, 1f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = color;
                    renderer.sharedMaterial = mat;
                }
            }
            return ps;
        }
    }
}
