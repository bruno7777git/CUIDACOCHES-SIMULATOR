using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Crime
{
    public readonly struct InteriorLootResult
    {
        public readonly bool Success;
        public readonly int CashFound;
        public readonly string ItemId;
        public readonly bool LootedGlovebox;
        public readonly bool LootedRadio;

        public InteriorLootResult(bool success, int cashFound, string itemId, bool lootedGlovebox, bool lootedRadio)
        {
            Success = success;
            CashFound = cashFound;
            ItemId = itemId;
            LootedGlovebox = lootedGlovebox;
            LootedRadio = lootedRadio;
        }
    }

    /// <summary>
    /// Contenido interior de un auto estacionado (guantera + radio) generado una sola vez.
    /// Soporta las 4 combinaciones y bloquea el doble saqueo de cada compartimiento.
    /// </summary>
    public sealed class CarInteriorLootState
    {
        public string CarId { get; set; } = string.Empty;
        public string NeighborhoodId { get; private set; } = "urbano";
        public bool HasGloveboxLoot { get; private set; }
        public bool HasRadio { get; private set; }
        public bool GloveboxLooted { get; private set; }
        public bool RadioLooted { get; private set; }
        public int GloveboxCash { get; private set; }
        public string GloveboxItemId { get; private set; } = string.Empty;
        public string RadioItemId { get; private set; } = string.Empty;

        public bool CanLootGlovebox => HasGloveboxLoot && !GloveboxLooted;
        public bool CanLootRadio => HasRadio && !RadioLooted;

        public static CarInteriorLootState Generate(string neighborhoodId, float gloveboxRoll, float radioRoll)
        {
            bool rich = string.Equals(neighborhoodId, "ricos", StringComparison.OrdinalIgnoreCase);
            float gloveChance = rich ? 0.85f : 0.70f;
            float radioChance = rich ? 0.80f : 0.65f;
            float g = Mathf.Clamp01(gloveboxRoll);
            float r = Mathf.Clamp01(radioRoll);

            var state = new CarInteriorLootState
            {
                NeighborhoodId = string.IsNullOrEmpty(neighborhoodId) ? "urbano" : neighborhoodId
            };

            if (g < gloveChance)
            {
                state.HasGloveboxLoot = true;
                int minCash = rich ? 40 : 15;
                int maxCash = rich ? 120 : 80;
                float t = Mathf.Clamp01(g / gloveChance);
                state.GloveboxCash = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(minCash, maxCash, t)), 15, 120);
                state.GloveboxItemId = rich
                    ? (g < gloveChance * 0.5f ? "item_loot_watch" : "item_loot_phone")
                    : (g < gloveChance * 0.5f ? "item_loot_wallet" : "item_loot_phone");
            }

            if (r < radioChance)
            {
                state.HasRadio = true;
                state.RadioItemId = rich ? "item_loot_stereo_premium" : "item_loot_radio";
            }

            return state;
        }

        public InteriorLootResult TryLootGlovebox(InventoryBag bag, WalletSystem wallet, ItemSO item = null)
        {
            if (!CanLootGlovebox)
            {
                return new InteriorLootResult(false, 0, string.Empty, GloveboxLooted, RadioLooted);
            }
            if (item != null && bag != null && !bag.CanAdd(item, 1))
            {
                return new InteriorLootResult(false, 0, GloveboxItemId, GloveboxLooted, RadioLooted);
            }

            if (item != null && bag != null && !bag.TryAdd(item, 1))
            {
                return new InteriorLootResult(false, 0, GloveboxItemId, GloveboxLooted, RadioLooted);
            }
            GloveboxLooted = true;
            int cash = Mathf.Max(0, GloveboxCash);
            if (cash > 0 && wallet != null) wallet.AddMoney(cash, TransactionSource.Scavenge);
            EventBus.Publish(new CarLootedEvent(CarId ?? string.Empty, true, false, cash));
            return new InteriorLootResult(true, cash, item != null ? item.Id : GloveboxItemId, GloveboxLooted, RadioLooted);
        }

        public InteriorLootResult TryLootRadio(InventoryBag bag, ItemSO item = null)
        {
            if (!CanLootRadio)
            {
                return new InteriorLootResult(false, 0, string.Empty, GloveboxLooted, RadioLooted);
            }
            if (item != null && bag != null && !bag.CanAdd(item, 1))
            {
                return new InteriorLootResult(false, 0, RadioItemId, GloveboxLooted, RadioLooted);
            }

            if (item != null && bag != null && !bag.TryAdd(item, 1))
            {
                return new InteriorLootResult(false, 0, RadioItemId, GloveboxLooted, RadioLooted);
            }
            RadioLooted = true;
            EventBus.Publish(new CarLootedEvent(CarId ?? string.Empty, false, true, 0));
            return new InteriorLootResult(true, 0, item != null ? item.Id : RadioItemId, GloveboxLooted, RadioLooted);
        }
    }
}
