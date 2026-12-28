using System;
using System.Collections.Generic;
using Cuidacoches.Data.Survival;

namespace Cuidacoches.Gameplay.Survival
{
    /// <summary>Instantanea serializable de un efecto activo (id + segundos restantes).</summary>
    public struct StatusEffectSnapshot
    {
        public string EffectId;
        public float RemainingSeconds;
    }

    public sealed class StatusEffectRunner
    {
        private sealed class ActiveEffect
        {
            public StatusEffectSO Definition;
            public float RemainingSeconds;
        }

        private static readonly Dictionary<string, StatusEffectSO> KnownEffects = new Dictionary<string, StatusEffectSO>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            KnownEffects.Clear();
        }

        /// <summary>Busca un efecto ya registrado por id (fallback para restaurar saves).</summary>
        public static StatusEffectSO FindKnownEffect(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return null;
            return KnownEffects.TryGetValue(effectId, out var effect) ? effect : null;
        }

        private readonly List<ActiveEffect> _active = new List<ActiveEffect>();

        public int ActiveCount => _active.Count;
        public bool HasHangover { get; private set; }
        public bool HasSmellDebuff { get; private set; }
        public float MoveSpeedMultiplier { get; private set; } = 1f;
        public float MeleeDamageMultiplier { get; private set; } = 1f;
        public float ThirstDrainMultiplier { get; private set; } = 1f;
        public float ParkingShakeAmount { get; private set; } = 0f;
        public float ColdResist { get; private set; } = 0f;

        public void Apply(StatusEffectSO effect)
        {
            if (effect == null) return;
            RegisterKnown(effect);
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Definition == effect || (!string.IsNullOrEmpty(effect.Id) && _active[i].Definition.Id == effect.Id))
                {
                    _active[i].RemainingSeconds = Math.Max(_active[i].RemainingSeconds, effect.DurationSeconds);
                    Recalculate();
                    return;
                }
            }

            _active.Add(new ActiveEffect { Definition = effect, RemainingSeconds = effect.DurationSeconds });
            Recalculate();
        }

        /// <summary>Vuelca los efectos activos (incluye el aftermath enlazado en la definicion) para guardar.</summary>
        public void ExportActive(List<StatusEffectSnapshot> target)
        {
            if (target == null) return;
            for (int i = 0; i < _active.Count; i++)
            {
                var def = _active[i].Definition;
                if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                target.Add(new StatusEffectSnapshot
                {
                    EffectId = def.Id,
                    RemainingSeconds = Math.Max(0f, _active[i].RemainingSeconds)
                });
            }
        }

        /// <summary>Reemplaza los efectos activos por los guardados, resolviendo cada id contra el catalogo runtime.</summary>
        public int RestoreActive(IReadOnlyList<StatusEffectSnapshot> saved, Func<string, StatusEffectSO> resolver)
        {
            _active.Clear();
            int restored = 0;
            if (saved != null && resolver != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    var snapshot = saved[i];
                    if (string.IsNullOrEmpty(snapshot.EffectId)) continue;
                    var effect = resolver(snapshot.EffectId);
                    if (effect == null) continue;
                    RegisterKnown(effect);
                    float remaining = snapshot.RemainingSeconds;
                    if (float.IsNaN(remaining) || float.IsInfinity(remaining) || remaining <= 0f)
                    {
                        remaining = effect.DurationSeconds;
                    }
                    remaining = Math.Max(0.1f, remaining);
                    bool merged = false;
                    for (int a = 0; a < _active.Count; a++)
                    {
                        if (_active[a].Definition == effect || _active[a].Definition.Id == effect.Id)
                        {
                            _active[a].RemainingSeconds = Math.Max(_active[a].RemainingSeconds, remaining);
                            merged = true;
                            break;
                        }
                    }
                    if (!merged)
                    {
                        _active.Add(new ActiveEffect { Definition = effect, RemainingSeconds = remaining });
                    }
                    restored++;
                }
            }
            Recalculate();
            return restored;
        }

        private static void RegisterKnown(StatusEffectSO effect)
        {
            if (effect != null && !string.IsNullOrEmpty(effect.Id))
            {
                KnownEffects[effect.Id] = effect;
            }
        }

        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f || _active.Count == 0) return false;
            bool changed = false;
            var toApply = new List<StatusEffectSO>();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].RemainingSeconds -= deltaTime;
                if (_active[i].RemainingSeconds <= 0f)
                {
                    var aftermath = _active[i].Definition.AftermathEffect;
                    _active.RemoveAt(i);
                    changed = true;
                    if (aftermath != null) toApply.Add(aftermath);
                }
            }

            for (int i = 0; i < toApply.Count; i++)
            {
                Apply(toApply[i]);
                changed = true;
            }

            if (changed) Recalculate();
            return changed;
        }

        public void ClearAll()
        {
            _active.Clear();
            HasHangover = false;
            HasSmellDebuff = false;
            Recalculate();
        }

        public void FlushAftermathsOnSleep()
        {
            var toApply = new List<StatusEffectSO>();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var def = _active[i].Definition;
                if (def.IsPositive && def.AftermathEffect != null)
                {
                    toApply.Add(def.AftermathEffect);
                    _active.RemoveAt(i);
                }
                else if (def.IsSmellDebuff || def.IsHangover)
                {
                    _active.RemoveAt(i);
                }
            }
            for (int i = 0; i < toApply.Count; i++) Apply(toApply[i]);
            Recalculate();
        }

        private void Recalculate()
        {
            float move = 1f;
            float dmg = 1f;
            float thirst = 1f;
            float shake = 0f;
            float coldResist = 0f;
            bool hangover = false;
            bool smell = false;

            for (int i = 0; i < _active.Count; i++)
            {
                var d = _active[i].Definition;
                move *= d.MoveSpeedMult;
                dmg *= d.MeleeDamageMult;
                thirst *= d.ThirstDrainMult;
                shake = Math.Max(shake, d.ParkingShakeAmount);
                coldResist = Math.Min(1f, coldResist + Math.Max(0f, d.ColdResist));
                if (d.IsHangover) hangover = true;
                if (d.IsSmellDebuff) smell = true;
            }

            MoveSpeedMultiplier = move;
            MeleeDamageMultiplier = dmg;
            ThirstDrainMultiplier = thirst;
            ParkingShakeAmount = shake;
            ColdResist = coldResist;
            HasHangover = hangover;
            HasSmellDebuff = smell;
        }
    }
}
