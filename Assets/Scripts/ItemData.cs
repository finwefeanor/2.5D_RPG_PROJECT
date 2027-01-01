// ============================================================
//  ItemData.cs  —  Assets/Scripts/
//
//  ScriptableObject that defines a single item.
//  Create item assets via:
//  Right-click in Project window → Create → RPG → Item
//
//  One asset per item:
//    Hat.asset
//    Shirt.asset
//    (future) IronSword.asset, LeatherArmor.asset etc.
// ============================================================
using UnityEngine;
// Defines which slot an item occupies
// Add more slots here as your game grows (Weapon, Shield, Boots etc.)
public enum EquipSlot
{
    None,
    Head,
    Chest,
    RightHand,
    LeftHand
}

[CreateAssetMenu(fileName = "NewItem", menuName = "RPG/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    public string itemName      = "New Item";
    public Sprite icon;                          // used in shop UI button
    [TextArea(2, 4)]
    public string description   = "";

    [Header("Economy")]
    public int price            = 10;

    [Header("Equipment")]
    public EquipSlot slot       = EquipSlot.None; // None = not equippable
    [Tooltip("Armour points while worn: a second bar that is lost before health and fills up again (PlayerHealth).")]
    public int defenseBonus     = 0;
    public int damageBonus      = 0;              // reserved for weapons later

    [Tooltip("Attack this item grants when in the RightHand slot. Null = falls back to unarmed.")]
    public AbilityDefinition attack;

    [Tooltip("Needs both hands: equipping it takes off the LeftHand item (shield), and the other way round. " +
             "RightHand items only.")]
    public bool twoHanded       = false;

    [Tooltip("Classes that may use this item. EMPTY = every class (weapons, shields, generic armour).")]
    public CharacterClassDefinition[] allowedClasses;

    [Tooltip("Player level needed to equip (and buy) it. 1 = no requirement.")]
    [Min(1)] public int requiredLevel = 1;

    // True if the given class may use this item. A player with no class assigned is never blocked.
    public bool CanBeUsedBy(CharacterClassDefinition playerClass)
    {
        if (allowedClasses == null || allowedClasses.Length == 0) return true;
        if (playerClass == null) return true;
        return System.Array.IndexOf(allowedClasses, playerClass) >= 0;
    }

    // "Barbarian" / "Mage, Rogue" - for shop labels.
    public string AllowedClassNames()
    {
        if (allowedClasses == null || allowedClasses.Length == 0) return "Any";
        var names = new System.Collections.Generic.List<string>();
        foreach (var c in allowedClasses)
            if (c != null) names.Add(c.className);
        return string.Join(", ", names);
    }

    [Header("Hand-slot visuals (Weapon/Shield only)")]
    [Tooltip("KayKit weapon/shield prefab to spawn at the hand socket. Leave null for Head/Chest items.")]
    public GameObject equipPrefab;
    public Vector3 equipPositionOffset;
    public Vector3 equipRotationOffset;
    [Tooltip("Second model in the LEFT hand (a pair of daggers). Tick Two Handed as well.")]
    public GameObject offHandPrefab;
    public Vector3 offHandRotationOffset;
    [Tooltip("Bow: the weapon is held in the LEFT hand (the right one draws the string). Tick Two Handed as well.")]
    public bool heldInLeftHand = false;
    [Tooltip("Crossbow: while attacking, the model points straight where the player faces (its +Z = the " +
             "barrel), whatever the hand does in the clip. Off for blades and staffs.")]
    public bool aimWhileAttacking = false;

    [Header("3D Visual")]
    [Tooltip("Chest items: real armour that replaces parts of the body (plate). Empty = the class's own " +
             "chest piece (cloak, cape) is shown.")]
    public BodyPartSet bodyParts;
    public Color outfitColor    = Color.white;    // color applied to outfit object
}
