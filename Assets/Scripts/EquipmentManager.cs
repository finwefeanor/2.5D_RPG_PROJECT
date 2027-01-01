// ============================================================
//  EquipmentManager.cs  —  Assets/Scripts/
//  Attach to the Player GameObject.
//
//  Tracks what ItemData is equipped in each EquipSlot.
//  Other scripts (PlayerHealth, NPCInteraction) ask this
//  for equipped item info instead of checking booleans.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class EquipmentManager : MonoBehaviour
{
    // Slot → currently equipped item (null if nothing equipped)
    private Dictionary<EquipSlot, ItemData> _equipped
        = new Dictionary<EquipSlot, ItemData>();

    // Event fired whenever equipment changes
    // CharacterVisualController listens to this
    public event System.Action OnEquipmentChanged;

    [Header("Attack")]
    [Tooltip("Used when the RightHand slot is empty or its item grants no attack.")]
    [SerializeField] private AbilityDefinition unarmedAttack;

    private PlayerClass _playerClass;

    // The shield a two-handed weapon pushed out of the hand. Comes back with the next one-handed weapon.
    private ItemData putAside;

    void Awake()
    {
        _playerClass = GetComponent<PlayerClass>();
    }

    // The ONE place that answers "may this player use this item?" (shop + equip + inventory UI).
    // Class AND level. The one rule for "may this player equip it" (shop, inventory, Equip).
    public bool CanUse(ItemData item) => item != null && WhyCantUse(item) == null;

    // null = usable. Otherwise a short reason for the UI: "Mage only" / "Needs level 3".
    public string WhyCantUse(ItemData item)
    {
        if (item == null) return "Nothing";
        if (!item.CanBeUsedBy(_playerClass != null ? _playerClass.Definition : null))
            return item.AllowedClassNames() + " only";
        int level = _playerClass != null ? _playerClass.Level : 1;
        if (level < item.requiredLevel) return "Needs level " + item.requiredLevel;
        return null;
    }

    // After a class switch: unequip anything the new class can't use (it stays owned).
    public void UnequipUnusable()
    {
        bool changed = false;
        foreach (EquipSlot slot in new List<EquipSlot>(_equipped.Keys))
        {
            if (!CanUse(_equipped[slot]))
            {
                _equipped.Remove(slot);
                changed = true;
            }
        }
        if (changed) OnEquipmentChanged?.Invoke();
    }

    // Called by PlayerClass: each class brings its own unarmed attack.
    public void SetUnarmedAttack(AbilityDefinition attack) => unarmedAttack = attack;

    // The ONE place that decides weapon attack vs unarmed fallback.
    public AbilityDefinition CurrentAttack
    {
        get
        {
            ItemData weapon = GetEquipped(EquipSlot.RightHand);
            return (weapon != null && weapon.attack != null) ? weapon.attack : unarmedAttack;
        }
    }

    // ── Public API ────────────────────────────────────────────

    public void Equip(ItemData item)
    {
        if (item == null || item.slot == EquipSlot.None)
        {
            Debug.LogWarning("EquipmentManager: Tried to equip null or non-equippable item.");
            return;
        }

        if (!CanUse(item))
        {
            Debug.Log($"EquipmentManager: can't equip {item.itemName}: {WhyCantUse(item)}.");
            return;
        }

        // A two-handed weapon and a LeftHand item can't be worn together: the newer one wins
        // (the other stays owned).
        if (item.twoHanded)
        {
            if (IsSlotFilled(EquipSlot.LeftHand)) putAside = GetEquipped(EquipSlot.LeftHand);
            _equipped.Remove(EquipSlot.LeftHand);
        }
        else if (item.slot == EquipSlot.RightHand || item.slot == EquipSlot.LeftHand)
        {
            if (item.slot == EquipSlot.RightHand && !IsSlotFilled(EquipSlot.LeftHand) && CanUse(putAside))
                _equipped[EquipSlot.LeftHand] = putAside;
            putAside = null;
        }

        ItemData rightHand = GetEquipped(EquipSlot.RightHand);
        if (item.slot == EquipSlot.LeftHand && rightHand != null && rightHand.twoHanded)
            _equipped.Remove(EquipSlot.RightHand);

        _equipped[item.slot] = item;
        Debug.Log($"Equipped: {item.itemName} in slot {item.slot}");
        OnEquipmentChanged?.Invoke();
    }

    public void Unequip(EquipSlot slot)
    {
        if (_equipped.ContainsKey(slot))
        {
            Debug.Log($"Unequipped slot: {slot}");
            _equipped.Remove(slot);
            OnEquipmentChanged?.Invoke();
        }
    }

    // The player doesn't own it any more (sold): neither worn nor waiting to come back.
    public void Forget(ItemData item)
    {
        if (item == null) return;
        if (putAside == item) putAside = null;
        if (GetEquipped(item.slot) == item) Unequip(item.slot);
    }

    // Returns the item in a slot, or null if empty
    public ItemData GetEquipped(EquipSlot slot)
    {
        _equipped.TryGetValue(slot, out ItemData item);
        return item;
    }

    // True if any equippable item is currently equipped
    public bool HasAnythingEquipped()
    {
        return _equipped.Count > 0;
    }

    // True if a specific slot has something in it
    public bool IsSlotFilled(EquipSlot slot)
    {
        return _equipped.ContainsKey(slot) && _equipped[slot] != null;
    }

    // Armour points from all equipped items combined = the size of the armour bar (PlayerHealth)
    public int GetTotalDefense()
    {
        int total = 0;
        foreach (var item in _equipped.Values)
            total += item.defenseBonus;
        return total;
    }

    // Total damage bonus from all equipped items combined (for weapons later)
    public int GetTotalDamageBonus()
    {
        int total = 0;
        foreach (var item in _equipped.Values)
            total += item.damageBonus;
        return total;
    }
}
