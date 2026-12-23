using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Data.Economy;

namespace Cuidacoches.Tests.EditMode.Combat
{
    public class MeleeCombatAndDamageableTests
    {
        [Test]
        public void Blocking_ReducesIncomingDamageBy70Percent()
        {
            var state = new DamageableState(100f);
            bool ko = state.ApplyDamage(20f, isBlocking: true, out float applied);
            Assert.IsFalse(ko);
            Assert.AreEqual(6f, applied, 0.001f);
            Assert.AreEqual(94f, state.Health, 0.001f);
        }

        [Test]
        public void HeavyAttack_DealsMoreDamageAndBreaksGuardHigher()
        {
            var stick = ScriptableObject.CreateInstance<WeaponSO>();
            stick.DamageLight = 10f;
            stick.DamageHeavy = 24f;
            stick.KnockbackForce = 4f;
            stick.MaxDurability = 12;

            var light = MeleeCombatLogic.ComputeHit(stick, isHeavy: false, targetBlocking: true, 12);
            var heavy = MeleeCombatLogic.ComputeHit(stick, isHeavy: true, targetBlocking: true, 12);

            Assert.Greater(heavy.Damage, light.Damage);
            Assert.Greater(heavy.Knockback, light.Knockback);
            Object.DestroyImmediate(stick);
        }

        [Test]
        public void Bottle_BreaksAfterConfiguredDurability()
        {
            var bottle = ScriptableObject.CreateInstance<WeaponSO>();
            bottle.DamageLight = 16f;
            bottle.DamageHeavy = 28f;
            bottle.MaxDurability = 2;

            var hit1 = MeleeCombatLogic.ComputeHit(bottle, false, false, 2);
            Assert.IsFalse(hit1.WeaponBroken);
            Assert.AreEqual(1, hit1.NextDurability);

            var hit2 = MeleeCombatLogic.ComputeHit(bottle, false, false, hit1.NextDurability);
            Assert.IsTrue(hit2.WeaponBroken);
            Assert.AreEqual(0, hit2.NextDurability);
            Object.DestroyImmediate(bottle);
        }

        [Test]
        public void PepperSpray_Applies5SecondStunWithZeroDamage()
        {
            var spray = ScriptableObject.CreateInstance<WeaponSO>();
            spray.StunsTargets = true;
            spray.StunDurationSeconds = 5f;
            spray.MaxDurability = 4;

            var result = MeleeCombatLogic.ComputeHit(spray, false, false, 4);
            Assert.AreEqual(0f, result.Damage, 0.001f);
            Assert.AreEqual(5f, result.StunSeconds, 0.001f);
            Assert.AreEqual(3, result.NextDurability);
            Object.DestroyImmediate(spray);
        }

        [Test]
        public void ShopkeeperAttack_ClosesShopTemporarilyAndReopensNextBlock()
        {
            var go = new GameObject("Shop_Test");
            var shop = go.AddComponent<ShopInteractable>();
            var inv = ScriptableObject.CreateInstance<ShopInventorySO>();
            shop.Configure(inv);

            var dmg = go.AddComponent<Damageable>();
            dmg.Configure("shopkeeper_1", NpcRole.Shopkeeper, 80f, shop);

            Assert.IsTrue(shop.CanInteract);
            dmg.TakeDamage(10f, "Player", Vector3.forward, 2f);
            Assert.IsTrue(shop.IsTemporarilyClosed);
            Assert.IsFalse(shop.CanInteract);

            shop.ReopenShop();
            Assert.IsFalse(shop.IsTemporarilyClosed);
            Assert.IsTrue(shop.CanInteract);

            Object.DestroyImmediate(inv);
            Object.DestroyImmediate(go);
        }
    }
}
