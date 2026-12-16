// ============================================================
//  ShopManager.cs  -  Assets/Scripts/
//  Attach to the Merchant GameObject.
//
//  Diablo-2 style shop, same layout as the inventory (built by
//  RPG Scene Builder -> Build Inventory + Shop Grid, refs in
//  InventoryGridRefs on ShopCanvas/ShopPanel):
//    - left: your equipment (to compare)
//    - right: the merchant's items, price in the corner of each cell
//    - bottom: details of the selected item + Buy / Sell
//  Tap a cell = select. Tap the selected cell again (or Buy) = buy.
//  Sell is shown but disabled for now.
//  Gold is owned by InventoryManager.
// ============================================================
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class ShopManager : MonoBehaviour
{
    [Header("Items for sale - drag ItemData assets here")]
    public List<ItemData> itemsForSale = new List<ItemData>();

    private static readonly Color PriceOk = new Color(1f, 0.85f, 0.35f, 1f);
    private static readonly Color PriceTooHigh = new Color(1f, 0.35f, 0.3f, 1f);
    private static readonly Color PriceOwned = new Color(1f, 1f, 1f, 0.5f);

    private InventoryManager inventoryManager;
    private EquipmentManager equipmentManager;
    private InventoryGridRefs refs;
    private readonly List<GameObject> spawnedCells = new List<GameObject>();
    private ItemData selected;

    private bool isOpen;   // only the merchant whose shop is open draws the shared panel

    void Start()
    {
        var playerRefs = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (playerRefs == null) { Debug.LogError("ShopManager: no Player registered.", this); return; }
        inventoryManager = playerRefs.Inventory;
        equipmentManager = playerRefs.Equipment;

        var ui = ShopUIRefs.Instance;
        if (ui == null) { Debug.LogError("ShopManager: no ShopCanvas in scene.", this); return; }
        refs = ui.shopPanel != null ? ui.shopPanel.GetComponent<InventoryGridRefs>() : null;
        if (refs == null)
        {
            Debug.LogError("ShopManager: ShopPanel has no InventoryGridRefs - run " +
                           "RPG Scene Builder -> Build Inventory + Shop Grid.", this);
            return;
        }

        if (refs.cellTemplate != null) refs.cellTemplate.gameObject.SetActive(false);
        if (equipmentManager != null) equipmentManager.OnEquipmentChanged += Refresh;
        // No drawing here: the panel is shared by every merchant. Show() draws it.
    }

    // Called by ShopKeeperInteraction when THIS merchant's shop opens: take over the shared
    // panel (buttons, grid) and draw this merchant's stock.
    public void Show()
    {
        if (refs == null) return;
        isOpen = true;

        if (refs.actionButton != null)
        {
            refs.actionButton.onClick.RemoveAllListeners();
            refs.actionButton.onClick.AddListener(() => { if (selected != null) TryBuyItem(selected); });
        }
        if (refs.secondaryButton != null)
        {
            refs.secondaryButton.onClick.RemoveAllListeners();
            refs.secondaryButton.interactable = false;   // selling comes later
        }
        WireSlot(refs.headSlot,   EquipSlot.Head);
        WireSlot(refs.chestSlot,  EquipSlot.Chest);
        WireSlot(refs.weaponSlot, EquipSlot.RightHand);
        WireSlot(refs.shieldSlot, EquipSlot.LeftHand);

        // Cells another merchant left in the shared grid.
        if (refs.gridContent != null)
            for (int i = refs.gridContent.childCount - 1; i >= 0; i--)
                Destroy(refs.gridContent.GetChild(i).gameObject);
        spawnedCells.Clear();

        Refresh();
    }

    public void Hide()
    {
        isOpen = false;
    }

    void OnEnable()
    {
        GameEvents.OnGoldChanged        += HandleGoldChanged;
        GameEvents.OnPlayerClassChanged += HandleClassChanged;
        GameEvents.OnInventoryChanged   += Refresh;
    }

    void OnDisable()
    {
        GameEvents.OnGoldChanged        -= HandleGoldChanged;
        GameEvents.OnPlayerClassChanged -= HandleClassChanged;
        GameEvents.OnInventoryChanged   -= Refresh;
    }

    void OnDestroy()
    {
        if (equipmentManager != null) equipmentManager.OnEquipmentChanged -= Refresh;
    }

    // "Mage only" covers depend on the class.
    private void HandleClassChanged(CharacterClassDefinition _) => Refresh();

    // Prices turn red / gold with the purse.
    private void HandleGoldChanged(int _) => Refresh();

    private void WireSlot(InventoryCellView view, EquipSlot slot)
    {
        if (view == null || view.button == null) return;
        view.button.onClick.RemoveAllListeners();
        view.button.onClick.AddListener(() =>
        {
            ItemData item = equipmentManager != null ? equipmentManager.GetEquipped(slot) : null;
            if (item == null) return;
            selected = item;
            Refresh();
        });
    }

    // -- Drawing -----------------------------------------------

    private void Refresh()
    {
        if (!isOpen || refs == null || inventoryManager == null) return;

        foreach (GameObject cell in spawnedCells)
            if (cell != null) Destroy(cell);
        spawnedCells.Clear();

        if (refs.cellTemplate != null && refs.gridContent != null)
        {
            foreach (ItemData item in itemsForSale)
            {
                if (item == null) continue;
                InventoryCellView view = Instantiate(refs.cellTemplate, refs.gridContent);
                view.gameObject.SetActive(true);
                view.name = "Cell_" + item.itemName;
                view.Show(item, IsEquipped(item), CanUse(item), item == selected);

                bool owned = inventoryManager.OwnsItem(item);
                if (owned) view.SetPrice("Owned", PriceOwned);
                else view.SetPrice(item.price + " g", inventoryManager.gold >= item.price ? PriceOk : PriceTooHigh);

                ItemData captured = item;
                if (view.button != null)
                {
                    view.button.onClick.RemoveAllListeners();
                    view.button.onClick.AddListener(() => OnCellClicked(captured));
                }
                spawnedCells.Add(view.gameObject);
            }
        }

        ShowSlot(refs.headSlot,   EquipSlot.Head,      "Head");
        ShowSlot(refs.chestSlot,  EquipSlot.Chest,     "Chest");
        ShowSlot(refs.weaponSlot, EquipSlot.RightHand, "Weapon");
        ShowSlot(refs.shieldSlot, EquipSlot.LeftHand,  "Shield");

        if (refs.statsText != null) refs.statsText.text = "Gold: " + inventoryManager.gold;
        ShowDetails();
    }

    private void ShowSlot(InventoryCellView view, EquipSlot slot, string emptyText)
    {
        if (view == null) return;
        ItemData item = equipmentManager != null ? equipmentManager.GetEquipped(slot) : null;
        view.Show(item, false, true, item != null && item == selected, emptyText);
    }

    private void ShowDetails()
    {
        if (refs.detailsTitle != null)
            refs.detailsTitle.text = selected != null ? selected.itemName : "Select an item";
        if (refs.detailsBody != null)
            refs.detailsBody.text = selected != null ? Describe(selected) : "Tap an item to see it. Tap it again to buy.";

        if (refs.actionButton == null) return;
        refs.actionButton.gameObject.SetActive(selected != null);
        if (selected == null) return;

        string reason = WhyCantBuy(selected);
        refs.actionButton.interactable = reason == null;
        if (refs.actionLabel != null)
            refs.actionLabel.text = reason ?? ("Buy  (" + selected.price + " g)");
    }

    private string Describe(ItemData item)
    {
        var sb = new StringBuilder();
        sb.Append(SlotName(item.slot)).Append("   Price ").Append(item.price).Append(" g");
        if (item.defenseBonus != 0) sb.Append("   Defense +").Append(item.defenseBonus);
        if (item.damageBonus != 0)  sb.Append("   Damage +").Append(item.damageBonus);
        if (item.attack != null)
        {
            sb.Append("   Attack: ").Append(item.attack.name.Replace("Attack_", "").Replace("Ranged_", "").Replace("_", " "));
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
            default:                  return "Item";
        }
    }

    // -- Input / buying ----------------------------------------

    private void OnCellClicked(ItemData item)
    {
        if (item == selected) TryBuyItem(item);   // second tap = buy
        else selected = item;
        Refresh();
    }

    // null = can buy; otherwise the reason, shown on the Buy button.
    private string WhyCantBuy(ItemData item)
    {
        if (inventoryManager.OwnsItem(item)) return "Owned";
        if (!CanUse(item)) return equipmentManager.WhyCantUse(item);
        if (inventoryManager.gold < item.price) return "Need " + item.price + " g";
        return null;
    }

    public void TryBuyItem(ItemData item)
    {
        if (item == null || inventoryManager == null) return;
        string reason = WhyCantBuy(item);
        if (reason != null)
        {
            Debug.Log("Can't buy " + item.itemName + ": " + reason);
            return;
        }
        if (!inventoryManager.SpendGold(item.price)) return;

        inventoryManager.AddItem(item);
        Debug.Log("Bought " + item.itemName + " for " + item.price + " gold.");
        Refresh();
    }

    // -- Helpers / old API ---------------------------------------

    public void UpdateGoldDisplay() => Refresh();

    // Called when the stock changes (later: restocking).
    public void RefreshShopItems() => Refresh();

    private bool IsEquipped(ItemData item) =>
        equipmentManager != null && item != null && equipmentManager.GetEquipped(item.slot) == item;

    private bool CanUse(ItemData item) => equipmentManager == null || equipmentManager.CanUse(item);
}
