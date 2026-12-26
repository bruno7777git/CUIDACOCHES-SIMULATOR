using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Pure territory ownership rules: cash purchases (remembered so later invasion losses are
    /// reclaimed by fighting for free) and violent leader-KO conquest.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class ZoneAcquisitionService
    {
        private readonly HashSet<string> _purchasedZoneIds = new HashSet<string>();

        public static ZoneAcquisitionService Shared { get; } = new ZoneAcquisitionService();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Shared.ClearPurchasedZones();
        }

        public IReadOnlyCollection<string> PurchasedZoneIds => _purchasedZoneIds;

        public bool HasPurchasedBefore(string zoneId)
        {
            return !string.IsNullOrEmpty(zoneId) && _purchasedZoneIds.Contains(zoneId);
        }

        public void RegisterPurchasedZone(string zoneId)
        {
            if (!string.IsNullOrEmpty(zoneId)) _purchasedZoneIds.Add(zoneId);
        }

        public void ClearPurchasedZones()
        {
            _purchasedZoneIds.Clear();
        }

        public bool TryPurchaseZone(StreetZone zone, WalletSystem wallet)
        {
            if (zone == null || wallet == null || zone.Config == null) return false;
            if (zone.OwnerId == "Player") return false;
            if (zone.Config.AcquisitionMode != ZoneAcquisitionMode.CashPurchase) return false;

            int price = HasPurchasedBefore(zone.ZoneId) ? 0 : Mathf.Max(0, zone.Config.PurchasePrice);
            if (price > 0 && !wallet.TrySpend(price, TransactionSource.ZonePurchase)) return false;

            string previous = zone.OwnerId;
            zone.SetOwner("Player");
            _purchasedZoneIds.Add(zone.ZoneId);
            EventBus.Publish(new StreetZoneOwnerChangedEvent(zone.ZoneId, previous, "Player"));
            EventBus.Publish(new ZonePurchasedEvent(zone.ZoneId, price));
            return true;
        }

        /// <summary>Transfers zone ownership to the player after defeating its leader; never charges money.</summary>
        public bool ConquerZoneByLeaderKo(StreetZone zone)
        {
            if (zone == null || zone.OwnerId == "Player") return false;
            string previous = zone.OwnerId;
            zone.SetOwner("Player");
            EventBus.Publish(new StreetZoneOwnerChangedEvent(zone.ZoneId, previous, "Player"));
            return true;
        }
    }
}
