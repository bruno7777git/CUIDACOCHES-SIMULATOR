using UnityEngine;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Perfil liviano opcional para faroles nocturnos controlados por TimeOfDaySystem.
    /// Permite diferenciar intensidad, color por barrio y distancia de culling.
    /// Los faroles sin este componente (ej. cuadra_1) mantienen el fallback por defecto.
    /// </summary>
    [DisallowMultipleComponent]
    public class StreetLampProfile : MonoBehaviour
    {
        public const float DefaultMaxIntensity = 9.5f;
        public const float DefaultCullDistance = 88f;
        public static readonly Color DefaultSodiumColor = new Color(1.0f, 0.72156864f, 0.36078432f, 1f); // #FFB85C

        [SerializeField] private float maxIntensity = DefaultMaxIntensity;
        [SerializeField] private Color lampColor = new Color(1.0f, 0.72156864f, 0.36078432f, 1f);
        [SerializeField] private float cullDistance = DefaultCullDistance;

        public float MaxIntensity => Mathf.Max(0f, maxIntensity);
        public Color LampColor => lampColor;
        public float CullDistance => Mathf.Max(1f, cullDistance);

        public void Configure(float maxIntensityValue, Color colorValue, float cullDistanceValue = DefaultCullDistance)
        {
            maxIntensity = Mathf.Max(0f, maxIntensityValue);
            lampColor = colorValue;
            cullDistance = Mathf.Max(1f, cullDistanceValue);
        }
    }
}
