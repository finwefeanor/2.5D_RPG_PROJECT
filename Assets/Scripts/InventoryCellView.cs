using UnityEngine;
using UnityEngine.UI;

// One square in the inventory: an item cell in the grid, or an equipment slot.
// Built by RPG Scene Builder -> Build Inventory Grid; InventoryUIController fills it.
public class InventoryCellView : MonoBehaviour
{
    public Button button;
    public Image icon;                 // item.icon (hidden when the item has none)
    public Image swatch;               // item.outfitColor, shown when there is no icon
    public Text label;                 // item name, or the slot name when empty
    public GameObject equippedBadge;   // small "E" corner badge
    public GameObject blockedOverlay;  // dark cover: the current class can't use the item
    public GameObject selectedFrame;   // gold border around the selected cell
    public Text priceLabel;            // corner. Shop: "10 g" / "Owned", inventory: the weapon key

    // item == null = an empty equipment slot showing emptyText.
    public void Show(ItemData item, bool equipped, bool canUse, bool selected, string emptyText = "")
    {
        bool hasItem = item != null;
        bool hasIcon = hasItem && item.icon != null;

        if (icon != null)
        {
            icon.gameObject.SetActive(hasIcon);
            if (hasIcon) icon.sprite = item.icon;
        }
        if (swatch != null)
        {
            swatch.gameObject.SetActive(hasItem && !hasIcon);
            if (hasItem) swatch.color = item.outfitColor;
        }
        if (label != null)
        {
            label.text = hasItem ? item.itemName : emptyText;
            label.color = hasItem ? Color.white : new Color(1f, 1f, 1f, 0.35f);
        }
        if (equippedBadge != null) equippedBadge.SetActive(hasItem && equipped);
        if (blockedOverlay != null) blockedOverlay.SetActive(hasItem && !canUse);
        if (selectedFrame != null) selectedFrame.SetActive(hasItem && selected);
    }

    // Inventory cells: the key that takes this weapon. 0 = none.
    public void SetKeyNumber(int number) => SetPrice(number > 0 ? number.ToString() : "", KeyColor);

    private static readonly Color KeyColor = new Color(1f, 0.85f, 0.35f, 1f);

    // Shop cells: the price corner.
    public void SetPrice(string text, Color color)
    {
        if (priceLabel == null) return;
        priceLabel.gameObject.SetActive(!string.IsNullOrEmpty(text));
        priceLabel.text = text;
        priceLabel.color = color;
    }
}
