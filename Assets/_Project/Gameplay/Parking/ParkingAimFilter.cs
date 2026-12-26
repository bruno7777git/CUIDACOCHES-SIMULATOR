using UnityEngine;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Filtra la punteria del estacionamiento: solo cuenta como calle o vereda, nunca NPCs,
    /// edificios ni props que tambien tienen collider.
    /// </summary>
    public static class ParkingAimFilter
    {
        public static bool IsStreetSurface(Collider collider)
        {
            if (collider == null) return false;
            string name = collider.gameObject.name;
            return name.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
