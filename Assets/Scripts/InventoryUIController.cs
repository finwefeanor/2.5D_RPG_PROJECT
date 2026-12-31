// ============================================================
//  InventoryUIController.cs  -  Assets/Scripts/
//  Lives on the GameManager / UI side; finds the player through
//  GameManager.Instance.Player and the panel through ShopUIRefs.
//
//  Diablo-2 style inventory (layout built by
//  RPG Scene Builder -> Build Inventory Grid, refs in InventoryGridRefs):
//    - left: equipment slots (Head, Weapon, Chest, Shield)
//    - right: a grid with one cell per owned item
//    - bottom: details of the selected item + Equip / Unequip
//  Tap / click a cell = select it. Tap the selected cell again
//  (or press the button) = equip / unequip.
//  Drag a cell onto another one = they change places. The number in
//  the corner is the weapon key; it follows the order (WeaponSwitcher).
//  Drag a cell onto its equipment slot = equip.
//  Opens with Tab and the HUD BAG button (GameEvents.InventoryPressed).
// ============================================================
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class InventoryUIController : MonoBehaviour
{
    [Header("References (found at Start)")]
    public InventoryManager inventoryManager;
    public EquipmentManager equipmentManager;
    public GameObject panel;

    private InventoryGridRefs refs;
    private readonly List<InventoryCellView> spawnedCells = new List<InventoryCellView>();
    private readonly List<ItemData> cellItems = new List<ItemData>();   // same order as spawnedCells
    private WeaponSwitcher switcher;
    private ItemData selected;

    void Start()
    {
        var playerRefs = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (playerRefs == null)
        {
            Debug.LogError("InventoryUIController: no Player registered.", this);
            return;
        }
        inventoryManager = playerRefs.Inventory;
        equipmentManager = playerRefs.Equipment;
        switcher = playerRefs.GetComponent<WeaponSwitcher>();

        var ui = ShopUIRefs.Instance;
        if (ui == null)
        {
            Debug.LogError("InventoryUIController: no ShopCanvas in scene.", this);
            return;
        }
        panel = ui.inventoryPanel;
        refs = panel != null ? panel.GetComponent<InventoryGridRefs>() : null;
        if (refs == null)
        {
            Debug.LogError("InventoryUIController: InventoryPanel has no InventoryGridRefs - run " +
                           "RPG Scene Builder -> Build Inventory Grid.", this);
            return;
        }

        if (equipmentManager != null)
            equipmentManager.OnEquipmentChanged += RefreshInventoryUI;

        WireButtons();
        if (refs.cellTemplate != null) refs.cellTemplate.gameObject.SetActive(false);
        panel.SetActive(false);

        RefreshInventoryUI();
    }

    void OnEnable()
    {
        GameEvents.OnInventoryChanged   += RefreshInventoryUI;
        GameEvents.OnPlayerClassChanged += HandleClassChanged;
        GameEvents.OnWeaponsChanged     += HandleWeaponsChanged;
        GameEvents.OnInventoryPressed   += TogglePanel;   // BAG button on the HUD (phones have no Tab)
    }

    void OnDisable()
    {
        GameEvents.OnInventoryChanged   -= RefreshInventoryUI;
        GameEvents.OnPlayerClassChanged -= HandleClassChanged;
        GameEvents.OnWeaponsChanged     -= HandleWeaponsChanged;
        GameEvents.OnInventoryPressed   -= TogglePanel;
    }

    void OnDestroy()
    {
        if (equipmentManager != null)
            equipmentManager.OnEquipmentChanged -= RefreshInventoryUI;
    }

    // "Mage only" covers depend on the class - redraw after a switch.
    private void HandleClassChanged(CharacterClassDefinition _) => RefreshInventoryUI();

    // The switcher may hear about a change after this script: write the numbers again.
    private void HandleWeaponsChanged(WeaponSwitcher changed)
    {
        if (changed == switcher) ShowKeyNumbers();
    }

    private void ShowKeyNumbers()
    {
        if (switcher == null) return;
        for (int i = 0; i < spawnedCells.Count; i++)
            if (spawnedCells[i] != null) spawnedCells[i].SetKeyNumber(switcher.NumberOf(cellItems[i]));
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
            TogglePanel();
    }

    public void TogglePanel()
    {
        if (panel == null) return;
        bool nowOpen = !panel.activeSelf;
        panel.SetActive(nowOpen);
        if (nowOpen) RefreshInventoryUI();   // catch any changes made while closed
    }

    private void WireButtons()
    {
        if (refs.closeButton != null)
        {
            refs.closeButton.onClick.RemoveAllListeners();
            refs.closeButton.onClick.AddListener(TogglePanel);
        }
        if (refs.actionButton != null)
        {
            refs.actionButton.onClick.RemoveAllListeners();
            refs.actionButton.onClick.AddListener(OnActionPressed);
        }
        WireSlot(refs.headSlot,   EquipSlot.Head);
        WireSlot(refs.chestSlot,  EquipSlot.Chest);
        WireSlot(refs.weaponSlot, EquipSlot.RightHand);
        WireSlot(refs.shieldSlot, EquipSlot.LeftHand);
    }

    private void WireSlot(InventoryCellView view, EquipSlot slot)
    {
        if (view == null || view.button == null) return;
        view.button.onClick.RemoveAllListeners();
        view.button.onClick.AddListener(() => OnCellClicked(equipmentManager != null ? equipmentManager.GetEquipped(slot) : null));
    }

    // -- Drawing -----------------------------------------------

    public void RefreshInventoryUI()
    {
        if (refs == null || inventoryManager == null) return;

        // The selection may have been sold / removed meanwhile.
        if (selected != null && !Owns(selected)) selected = null;

        foreach (InventoryCellView cell in spawnedCells)
            if (cell != null) Destroy(cell.gameObject);
        spawnedCells.Clear();
        cellItems.Clear();

        if (refs.cellTemplate != null && refs.gridContent != null)
        {
            foreach (ItemData item in inventoryManager.OwnedItems)
            {
                InventoryCellView view = Instantiate(refs.cellTemplate, refs.gridContent);
                view.gameObject.SetActive(true);
                view.name = "Cell_" + item.itemName;
                view.Show(item, IsEquipped(item), CanUse(item), item == selected);

                ItemData captured = item;
                if (view.button != null)
                {
                    view.button.onClick.RemoveAllListeners();
                    view.button.onClick.AddListener(() => OnCellClicked(captured));
                }
                view.gameObject.AddComponent<InventoryDrag>().Set(item, other => inventoryManager.SwapItems(other, captured));
                spawnedCells.Add(view);
                cellItems.Add(item);
            }
        }
        ShowKeyNumbers();

        ShowSlot(refs.headSlot,   EquipSlot.Head,      "Head");
        ShowSlot(refs.chestSlot,  EquipSlot.Chest,     "Chest");
        ShowSlot(refs.weaponSlot, EquipSlot.RightHand, "Weapon");
        ShowSlot(refs.shieldSlot, EquipSlot.LeftHand,  "Shield");

        ShowDetails();
        ShowStats();
    }

    private void ShowSlot(InventoryCellView view, EquipSlot slot, string emptyText)
    {
        if (view == null) return;
        ItemData item = equipmentManager != null ? equipmentManager.GetEquipped(slot) : null;
        view.Show(item, false, true, item != null && item == selected, emptyText);

        InventoryDrag drag = view.GetComponent<InventoryDrag>();
        if (drag == null) drag = view.gameObject.AddComponent<InventoryDrag>();
        drag.Set(item, other =>
        {
            if (other.slot == slot && CanUse(other)) inventoryManager.EquipOwnedItem(other);
        });
    }

    private void ShowDetails()
    {
        if (refs.detailsTitle != null)
            refs.detailsTitle.text = selected != null ? selected.itemName : "Select an item";

        if (refs.detailsBody != null)
            refs.detailsBody.text = selected != null ? Describe(selected) : "Tap an item to see it. Tap it again to equip.\n" +
                "The number is the weapon's key. Drag one weapon onto another to change their numbers.";

        if (refs.actionButton == null) return;
        refs.actionButton.gameObject.SetActive(selected != null && selected.slot != EquipSlot.None);
        if (selected == null) return;

        bool equipped = IsEquipped(selected);
        bool canUse = CanUse(selected);
        refs.actionButton.interactable = equipped || canUse;
        if (refs.actionLabel != null)
            refs.actionLabel.text = equipped ? "Unequip" : (canUse ? "Equip" : equipmentManager.WhyCantUse(selected));
    }

    private void ShowStats()
    {
        if (refs.statsText == null || equipmentManager == null) return;
        refs.statsText.text = "Defense +" + equipmentManager.GetTotalDefense() +
                              "    Damage +" + equipmentManager.GetTotalDamageBonus();
    }

    private static string Describe(ItemData item)
    {
        var sb = new StringBuilder();
        sb.Append(SlotName(item.slot));
        if (item.defenseBonus != 0) sb.Append("   Defense +").Append(item.defenseBonus);
        if (item.damageBonus != 0)  sb.Append("   Damage +").Append(item.damageBonus);
        if (item.attack != null)
        {
            sb.Append("   Attack: ").Append(PrettyName(item.attack.name));
            if (item.attack.damageType != DamageType.Physical) sb.Append(" (").Append(item.attack.damageType).Append(")");
        }
        sb.Append("\nClasses: ").Append(item.AllowedClassNames());
        if (item.requiredLevel > 1) sb.Append("   Requires level ").Append(item.requiredLevel);
        if (!string.IsNullOrEmpty(item.description)) sb.Append("\n").Append(item.description);
        return sb.ToString();
    }

    private static string SlotName(EquipSlot slot)
    {
        switch (slot)
        {
            case EquipSlot.Head:      return "Head";
            case EquipSlot.Chest:     return "Chest";
            case EquipSlot.RightHand: return "Weapon";
            case EquipSlot.LeftHand:  return "Shield";
            default:                  return "Not equippable";
        }
    }

    // "Attack_Staff_Fireball" -> "Staff Fireball"
    private static string PrettyName(string assetName) =>
        assetName.Replace("Attack_", "").Replace("Ranged_", "").Replace("_", " ");

    // -- Input -------------------------------------------------

    private void OnCellClicked(ItemData item)
    {
        if (item == null) return;                 // empty slot
        if (item == selected) ToggleEquip(item);  // second tap = equip / unequip
        else selected = item;
        RefreshInventoryUI();
    }

    private void OnActionPressed()
    {
        if (selected != null) ToggleEquip(selected);
        RefreshInventoryUI();
    }

    private void ToggleEquip(ItemData item)
    {
        if (item.slot == EquipSlot.None || equipmentManager == null) return;
        if (IsEquipped(item)) equipmentManager.Unequip(item.slot);
        else if (CanUse(item)) inventoryManager.EquipOwnedItem(item);
    }

    // -- Helpers -----------------------------------------------

    private bool IsEquipped(ItemData item) =>
        equipmentManager != null && item != null && equipmentManager.GetEquipped(item.slot) == item;

    private bool CanUse(ItemData item) => equipmentManager == null || equipmentManager.CanUse(item);

    private bool Owns(ItemData item)
    {
        foreach (ItemData owned in inventoryManager.OwnedItems)
            if (owned == item) return true;
        return false;
    }
}
