using System;
using System.IO;
using UnityEngine;

namespace Cuidacoches.Gameplay.Save
{
    public sealed class SaveManager
    {
        public const int CurrentSaveVersion = 1;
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
                File.WriteAllText(tempPath, json);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tempPath, FilePath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to save '{FilePath}': {ex.Message}");
                return false;
            }
        }

        public bool TryLoad(out GameSaveData data)
        {
            data = null;
            if (!File.Exists(FilePath)) return false;

            try
            {
                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json)) return false;

                var parsed = JsonUtility.FromJson<GameSaveData>(json);
                if (parsed == null || parsed.saveVersion <= 0 || parsed.saveVersion > CurrentSaveVersion) return false;

                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to load '{FilePath}': {ex.Message}");
                data = null;
                return false;
            }
        }
    }
}
