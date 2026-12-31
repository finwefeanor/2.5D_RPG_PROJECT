using UnityEngine;
using UnityEngine.UI;

// Address book of a grid panel on ShopCanvas: the inventory (InventoryUIController) and the
// merchant shop (ShopManager) use the same layout. Written by
// RPG Scene Builder -> Build Inventory + Shop Grid.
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

    [Header("Shop only: what the grid shows")]
    public Button stockTab;                  // the merchant's items
    public Button ownTab;                    // the player's items, to sell them

    [Header("Details + actions")]
    public Text detailsTitle;
    public Text detailsBody;
    public Button actionButton;              // inventory: Equip / Unequip, shop: Buy
    public Text actionLabel;
    public Button secondaryButton;           // shop only: Sell (null in the inventory)
    public Text secondaryLabel;
    public Text statsText;                   // inventory: defense / damage bonus, shop: gold
    public Button closeButton;
}
