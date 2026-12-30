// ============================================================
//  SaveSystem.cs  -  Assets/Scripts/
//  Static, PlayerPrefs. Stores and restores; decides nothing.
//
//  Saved: scene, class (asset name), chosen skill, level, XP, gold, owned
//  items, equipped item per slot.
//  Load order matters: class -> level/XP -> gold/items, because
//  equipping checks the class and the item's required level.
//
//  Later: player position / checkpoints (when there are levels),
//  one key prefix per player for co-op, a save version number.
// ============================================================
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SaveSystem
{
    private const string SceneKey = "SaveScene";
    private const string ClassKey = "SaveClass";
    private const string SkillKey = "SaveSkill";
    private const string LevelKey = "SaveLevel";
    private const string XpKey = "SaveXp";
    private const string GoldKey = "SaveGold";
    private const string OwnedItemsKey = "SaveOwnedItems";
    private const string EquippedPrefix = "SaveEquipped_"; // + slot name

    // A save made since Phase B (it knows the class). Used to skip the class picker.
    public static bool HasProgress() => PlayerPrefs.HasKey(ClassKey);

    // One line for the main menu, e.g. "Barbarian, level 3".
    public static string Summary() =>
        PlayerPrefs.GetString(ClassKey, "").Replace("Class_", "") + ", level " + PlayerPrefs.GetInt(LevelKey, 1);

    // Where Continue goes. Empty for saves made before the scene was stored.
    public static string SavedScene => PlayerPrefs.GetString(SceneKey, "");

    // scene = where the game goes on (a portal: the scene behind it). Left out = the open scene.
    public static void Save(PlayerRefs player, string scene = null)
    {
        if (player == null || player.Inventory == null || player.Equipment == null)
        {
            Debug.LogWarning("SaveSystem: no player to save.");
            return;
        }

        PlayerPrefs.SetString(SceneKey, string.IsNullOrEmpty(scene) ? SceneManager.GetActiveScene().name : scene);
        if (player.Class != null && player.Class.Definition != null)
        {
            PlayerPrefs.SetString(ClassKey, player.Class.Definition.name);
            PlayerPrefs.SetString(SkillKey, player.Class.ChosenSkillName);
        }
        if (player.Progression != null)
        {
            PlayerPrefs.SetInt(LevelKey, player.Progression.Level);
            PlayerPrefs.SetInt(XpKey, player.Progression.Xp);
        }

        InventoryManager inventory = player.Inventory;
        EquipmentManager equipment = player.Equipment;
        PlayerPrefs.SetInt(GoldKey, inventory.gold);

        // Owned items - comma-separated names
        string ownedNames = string.Join(",", inventory.GetAllItems().Select(i => i.itemName));
        PlayerPrefs.SetString(OwnedItemsKey, ownedNames);

        // Equipped items - one key per slot
        foreach (EquipSlot slot in System.Enum.GetValues(typeof(EquipSlot)))
        {
            if (slot == EquipSlot.None) continue;
            ItemData equipped = equipment.GetEquipped(slot);
            PlayerPrefs.SetString(EquippedPrefix + slot, equipped != null ? equipped.itemName : "");
        }

        PlayerPrefs.Save();
        Debug.Log($"SAVE: class={PlayerPrefs.GetString(ClassKey, "-")}, level={PlayerPrefs.GetInt(LevelKey, 1)}, " +
                  $"xp={PlayerPrefs.GetInt(XpKey, 0)}, gold={inventory.gold}, items=[{ownedNames}]");
    }

    public static void Load(PlayerRefs player, ItemDatabase database)
    {
        if (player == null || database == null) return;

        // 1. Class and level first: item checks (class, required level) depend on them.
        if (PlayerPrefs.HasKey(ClassKey) && player.Class != null)
        {
            CharacterClassDefinition saved = database.GetClassByName(PlayerPrefs.GetString(ClassKey));
            if (saved != null) player.Class.SetClass(saved);   // no-op if it is already that class
        }
        if (PlayerPrefs.HasKey(LevelKey) && player.Progression != null)
            player.Progression.SetProgress(PlayerPrefs.GetInt(LevelKey, 1), PlayerPrefs.GetInt(XpKey, 0));

        // The chosen skill needs the class and the level.
        if (PlayerPrefs.HasKey(SkillKey) && player.Class != null)
            player.Class.ChooseSkill(PlayerPrefs.GetString(SkillKey));

        // 2. Gold and items.
        LoadItems(player.Inventory, player.Equipment, database);
    }

    private static void LoadItems(InventoryManager inventory, EquipmentManager equipment, ItemDatabase database)
    {
        if (inventory == null || equipment == null) return;
        if (!PlayerPrefs.HasKey(GoldKey))
        {
            Debug.Log("No save data found - using defaults.");
            return;
        }

        inventory.gold = PlayerPrefs.GetInt(GoldKey);
        string ownedNames = PlayerPrefs.GetString(OwnedItemsKey, "");

        if (!string.IsNullOrEmpty(ownedNames))
        {
            foreach (string name in ownedNames.Split(','))
            {
                ItemData item = database.GetByName(name);
                if (item != null)
                    inventory.AddItem(item);
            }
        }

        // Re-apply correct equips (AddItem's auto-equip may not match saved state exactly)
        foreach (EquipSlot slot in System.Enum.GetValues(typeof(EquipSlot)))
        {
            if (slot == EquipSlot.None) continue;
            string savedName = PlayerPrefs.GetString(EquippedPrefix + slot, "");
            if (!string.IsNullOrEmpty(savedName))
            {
                ItemData item = database.GetByName(savedName);
                if (item != null) equipment.Equip(item);
            }
            else
            {
                equipment.Unequip(slot);
            }
        }

        Debug.Log($"LOAD: gold={inventory.gold}, items=[{ownedNames}]");
    }

    public static void ClearSave()
    {
        PlayerPrefs.DeleteKey(SceneKey);
        PlayerPrefs.DeleteKey(ClassKey);
        PlayerPrefs.DeleteKey(SkillKey);
        PlayerPrefs.DeleteKey(LevelKey);
        PlayerPrefs.DeleteKey(XpKey);
        PlayerPrefs.DeleteKey(GoldKey);
        PlayerPrefs.DeleteKey(OwnedItemsKey);
        foreach (EquipSlot slot in System.Enum.GetValues(typeof(EquipSlot)))
            PlayerPrefs.DeleteKey(EquippedPrefix + slot);
        PlayerPrefs.Save();
    }
}
