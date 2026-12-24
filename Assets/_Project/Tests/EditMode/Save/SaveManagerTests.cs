using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Gameplay.Save;

namespace Cuidacoches.Tests.EditMode.Save
{
    public class SaveManagerTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "cuidacoches_save_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        [Test]
        public void SaveAndLoad_RoundTripsAllHito3StateWithVersion1()
        {
            string filePath = Path.Combine(_tempDir, "slot_0.json");
            var mgr = new SaveManager(filePath);
            var data = new GameSaveData
            {
                dayNumber = 5,
                walletCash = 240,
                tentStoredCash = 600,
                hunger = 65f,
                thirst = 52f,
                energy = 88f,
                bladder = 34f,
                bowel = 18f,
                nicotineAddiction = 1.48f,
                alcoholAddiction = 1.30f,
                substancesAddiction = 0.45f,
                nicotineCraving = 40f,
                alcoholCraving = 22f,
                substancesCraving = 10f
            };
            data.inventoryItems.Add(new SavedItemStack { itemId = "water", count = 2 });

            Assert.IsTrue(mgr.Save(data));
            Assert.IsTrue(mgr.TryLoad(out var loaded));
            Assert.AreEqual(SaveManager.CurrentSaveVersion, loaded.saveVersion);
            Assert.AreEqual(5, loaded.dayNumber);
            Assert.AreEqual(240, loaded.walletCash);
            Assert.AreEqual(600, loaded.tentStoredCash);
            Assert.AreEqual(1.48f, loaded.nicotineAddiction, 0.001f);
            Assert.AreEqual(1, loaded.inventoryItems.Count);
            Assert.AreEqual("water", loaded.inventoryItems[0].itemId);
            Assert.AreEqual(2, loaded.inventoryItems[0].count);
        }

        [Test]
        public void TryLoad_MissingOrCorruptedFile_ReturnsFalseWithoutThrowing()
        {
            string missingPath = Path.Combine(_tempDir, "does_not_exist.json");
            var mgrMissing = new SaveManager(missingPath);
            Assert.IsFalse(mgrMissing.TryLoad(out var empty));
            Assert.IsNull(empty);

            string badPath = Path.Combine(_tempDir, "corrupt.json");
            File.WriteAllText(badPath, "{ this is NOT valid json !!!");
            var mgrBad = new SaveManager(badPath);
            Assert.DoesNotThrow(() => Assert.IsFalse(mgrBad.TryLoad(out _)));
        }
    }
}
