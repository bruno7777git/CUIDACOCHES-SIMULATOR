using System.IO;
using Cuidacoches.Gameplay.AI;
using UnityEditor;
using UnityEngine;

namespace Cuidacoches.Editor
{
    public static class NpcCanvasPrefabBuilder
    {
        public const string CanvasPrefabFolder = "Assets/_Project/Prefabs/NPCs";
        public const string CanvasPrefabPath = "Assets/_Project/Prefabs/NPCs/NPC_Canvas_Empty.prefab";

        [MenuItem("Cuidacoches/Debug y Capturas/Crear Prefab NPC Lienzo Vacio", priority = 120)]
        public static void CreateOrUpdateCanvasPrefabMenu()
        {
            GameObject prefab = CreateOrUpdateCanvasPrefab();
            if (prefab != null)
            {
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
        }

        public static GameObject CreateOrUpdateCanvasPrefab()
        {
            if (!Directory.Exists(CanvasPrefabFolder))
            {
                Directory.CreateDirectory(CanvasPrefabFolder);
            }

            var root = new GameObject("NPC_Canvas_Empty");
            try
            {
                var visualRootGo = new GameObject("VisualRoot");
                visualRootGo.transform.SetParent(root.transform, false);
                visualRootGo.transform.localPosition = Vector3.zero;
                visualRootGo.transform.localRotation = Quaternion.identity;
                visualRootGo.transform.localScale = Vector3.one;

                var applier = root.AddComponent<NpcOutfitApplier>();
                applier.SetVisualRoot(visualRootGo.transform);

                PrefabUtility.SaveAsPrefabAsset(root, CanvasPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPrefabPath);
        }
    }
}
