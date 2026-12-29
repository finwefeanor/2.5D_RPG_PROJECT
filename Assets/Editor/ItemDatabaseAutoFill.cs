using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// RPG Scene Builder -> Refresh Item Database
// Puts every ItemData and every class of the project into the ItemDatabase on the Player PREFAB,
// so every scene has the full list (a save finds its items and class by name through it).
// A Player in the open scene that carries its own old copy of the lists goes back to the prefab's.
// The scene builders run this too. No scene needs to be open.
public static class ItemDatabaseAutoFill
{
    private const string PlayerPath = "Assets/Prefabs/Core/Player.prefab";

    [MenuItem("RPG Scene Builder/Refresh Item Database", false, 41)]
    public static void RefreshDatabase()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
        ItemDatabase database = prefab != null ? prefab.GetComponentInChildren<ItemDatabase>(true) : null;
        if (database == null)
        {
            Debug.LogError("Refresh Item Database: no ItemDatabase on " + PlayerPath);
            return;
        }

        List<ItemData> items = Complete(database.allItems);
        List<CharacterClassDefinition> classes = Complete(database.classes);
        if (!database.allItems.SequenceEqual(items) || !database.classes.SequenceEqual(classes))
        {
            database.allItems = items;
            database.classes = classes;
            EditorUtility.SetDirty(database);
            PrefabUtility.SavePrefabAsset(prefab);
        }

        foreach (ItemDatabase inScene in Object.FindObjectsByType<ItemDatabase>())
            UsePrefabLists(inScene);

        Debug.Log($"ItemDatabase refreshed: {items.Count} items, {classes.Count} classes on the Player prefab.");
    }

    // The old list without deleted assets, then what was missing. The order never changes: a scene
    // can override single entries by their number.
    private static List<T> Complete<T>(List<T> old) where T : ScriptableObject
    {
        IEnumerable<T> project = AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(asset => asset != null)
            .OrderBy(asset => asset.name, System.StringComparer.Ordinal);
        return old.Where(asset => asset != null).Concat(project).Distinct().ToList();
    }

    private static void UsePrefabLists(ItemDatabase inScene)
    {
        if (Application.isPlaying || !PrefabUtility.IsPartOfPrefabInstance(inScene)) return;

        SerializedObject so = new SerializedObject(inScene);
        bool changed = false;
        foreach (string list in new[] { "allItems", "classes" })
        {
            SerializedProperty property = so.FindProperty(list);
            if (!property.prefabOverride) continue;
            PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
            changed = true;
        }
        if (changed) EditorSceneManager.MarkSceneDirty(inScene.gameObject.scene);
    }
}
