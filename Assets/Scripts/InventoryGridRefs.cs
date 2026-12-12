using UnityEngine;
using UnityEngine.UI;

// The inventory panel's address book (on ShopCanvas/InventoryPanel).
// Written by RPG Scene Builder -> Build Inventory Grid; read by InventoryUIController.
public class InventoryGridRefs : MonoBehaviour
{
    [Header("Item grid")]
    public Transform gridContent;            // GridLayoutGroup inside the scroll view
    public InventoryCellView cellTemplate;   // inactive, outside the grid; copied per item

    [Header("Equipment slots")]
    public InventoryCellView headSlot;
    public InventoryCellView chestSlot;
    public InventoryCellView weaponSlot;     // EquipSlot.RightHand
    public InventoryCellView shieldSlot;     // EquipSlot.LeftHand

    [Header("Details + actions")]
    public Text detailsTitle;
    public Text detailsBody;
    public Button actionButton;              // Equip / Unequip
    public Text actionLabel;
    public Text statsText;                   // total defense / damage bonus
    public Button closeButton;
}
