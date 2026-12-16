using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
    public List<ItemData> allItems = new List<ItemData>(); // drag all 4 ItemData assets here in Inspector

    [Tooltip("Every playable class, so a save can find its class again by asset name. " +
             "Filled by RPG Scene Builder -> Refresh Item Database.")]
    public List<CharacterClassDefinition> classes = new List<CharacterClassDefinition>();

    public CharacterClassDefinition GetClassByName(string assetName)
    {
        foreach (var c in classes)
            if (c != null && c.name == assetName)
                return c;

        Debug.LogWarning($"ItemDatabase: no class asset named '{assetName}' (Refresh Item Database?)");
        return null;
    }

    public ItemData GetByName(string itemName)
    {
        foreach (var item in allItems)
            if (item.itemName == itemName)
                return item;

        Debug.LogWarning($"ItemDatabase: no item found named '{itemName}'");
        return null;
    }
}
