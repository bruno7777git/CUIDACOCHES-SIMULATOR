using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Cuidacoches.Gameplay.Save
{
    public sealed class SaveManager
    {
        public const int CurrentSaveVersion = 2;
        public string FilePath { get; }

        public SaveManager(string filePath = null)
        {
            FilePath = string.IsNullOrEmpty(filePath)
                ? Path.Combine(Application.persistentDataPath, "saves", "slot_0.json")
                : filePath;
        }

        public bool Save(GameSaveData data)
        {
            if (data == null) return false;
            try
            {
                data.saveVersion = CurrentSaveVersion;
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(data, true);
                string tempPath = FilePath + ".tmp";
                string backupPath = FilePath + ".bak";
                File.WriteAllText(tempPath, json);
                if (File.Exists(FilePath))
                {
                    try
                    {
                        File.Replace(tempPath, FilePath, backupPath, ignoreMetadataErrors: true);
                    }
                    catch
                    {
                        // Fallback sin File.Copy sobre el principal: se preserva el anterior como .bak
                        // y se mueve el .tmp completo. Si el move fallara, TryLoad cae a .tmp/.bak.
                        try
                        {
                            File.Copy(FilePath, backupPath, overwrite: true);
                        }
                        catch (Exception backupEx)
                        {
                            Debug.LogWarning($"[SaveManager] Could not back up '{FilePath}': {backupEx.Message}");
                        }
                        File.Delete(FilePath);
                        File.Move(tempPath, FilePath);
                    }
                }
                else
                {
                    File.Move(tempPath, FilePath);
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to save '{FilePath}': {ex.Message}");
                return false;
            }
        }

        public bool HasSave()
        {
            return File.Exists(FilePath) || File.Exists(FilePath + ".tmp") || File.Exists(FilePath + ".bak");
        }

        public bool DeleteSave()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                if (File.Exists(FilePath + ".tmp")) File.Delete(FilePath + ".tmp");
                if (File.Exists(FilePath + ".bak")) File.Delete(FilePath + ".bak");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to delete save '{FilePath}': {ex.Message}");
                return false;
            }
        }

        public bool TryLoad(out GameSaveData data)
        {
            data = null;
            // Si el principal falta, esta corrupto/vacio o tiene version invalida, se intenta .tmp y luego .bak.
            string[] candidates = { FilePath, FilePath + ".tmp", FilePath + ".bak" };
            for (int i = 0; i < candidates.Length; i++)
            {
                string pathToRead = candidates[i];
                if (!File.Exists(pathToRead)) continue;
                try
                {
                    string json = File.ReadAllText(pathToRead);
                    if (string.IsNullOrWhiteSpace(json)) continue;

                    var parsed = JsonUtility.FromJson<GameSaveData>(json);
                    if (parsed == null || parsed.saveVersion <= 0 || parsed.saveVersion > CurrentSaveVersion) continue;

                    data = MigrateIfNeeded(parsed);
                    return true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveManager] Failed to load candidate '{pathToRead}': {ex.Message}");
                }
            }
            data = null;
            return false;
        }

        /// <summary>
        /// Upgrades legacy saves to the current schema. v1 saves gain safe v2 defaults and keep
        /// inventory/tent data untouched so GameBootstrap can restore them after load.
        /// </summary>
        public static GameSaveData MigrateIfNeeded(GameSaveData data)
        {
            if (data == null) return null;

            if (data.inventoryItems == null) data.inventoryItems = new List<SavedItemStack>();
            if (data.tentStashItems == null) data.tentStashItems = new List<SavedItemStack>();
            if (data.npcRelationships == null) data.npcRelationships = new List<SavedNpcRelationship>();
            if (data.zoneOwners == null) data.zoneOwners = new List<SavedZoneOwner>();
            if (data.ownedVehicles == null) data.ownedVehicles = new List<SavedPoorVehicle>();
            if (data.equippedGearIds == null) data.equippedGearIds = new List<string>();
            if (data.hiredWorkers == null) data.hiredWorkers = new List<SavedHiredWorker>();
            if (data.purchasedZoneIds == null) data.purchasedZoneIds = new List<string>();
            if (data.activeStatusEffects == null) data.activeStatusEffects = new List<SavedActiveStatusEffect>();
            if (data.activeCityEvents == null) data.activeCityEvents = new List<SavedActiveCityEvent>();
            if (data.activeStreetJobs == null) data.activeStreetJobs = new List<SavedActiveStreetJob>();

            if (data.saveVersion < 2)
            {
                data.wantedStars = 0;
                data.equippedMaskItemId = string.Empty;
                data.activeWeaponHotbarIndex = -1;
                data.equippedGearIds.Clear();
                data.hiredWorkers.Clear();
                data.saveVersion = 2;
            }

            if (data.equippedMaskItemId == null) data.equippedMaskItemId = string.Empty;
            if (data.activeWeaponHotbarIndex < -1) data.activeWeaponHotbarIndex = -1;
            return data;
        }
    }
}
