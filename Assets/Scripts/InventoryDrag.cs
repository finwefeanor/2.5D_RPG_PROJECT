// ============================================================
//  InventoryDrag.cs  -  Assets/Scripts/
//  Drag and drop for one square of the inventory (mouse and finger).
//  InventoryUIController adds it to every cell and equipment slot and
//  says what a drop does; this only carries the picture around.
// ============================================================
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventoryDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    private static ItemData carried;   // one pointer drags one item

    private ItemData item;             // null = an empty equipment slot
    private Action<ItemData> dropped;  // another item was let go on this square
    private GameObject picture;

    public void Set(ItemData shownItem, Action<ItemData> onDropped)
    {
        item = shownItem;
        dropped = onDropped;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (item == null || carried != null) return;
        carried = item;

        picture = new GameObject("Dragged item", typeof(RectTransform), typeof(Image));
        picture.transform.SetParent(GetComponentInParent<Canvas>().rootCanvas.transform, false);   // over the whole panel
        ((RectTransform)picture.transform).sizeDelta = new Vector2(120f, 120f);
        Image image = picture.GetComponent<Image>();
        image.sprite = item.icon;
        image.preserveAspect = true;
        image.color = item.icon != null ? new Color(1f, 1f, 1f, 0.85f) : item.outfitColor;
        image.raycastTarget = false;   // the square under it has to feel the drop
        OnDrag(e);
    }

    // The canvas is an overlay: its positions are screen pixels.
    public void OnDrag(PointerEventData e)
    {
        if (picture != null) picture.transform.position = new Vector3(e.position.x, e.position.y, 0f);
    }

    // Comes before OnEndDrag of the square it started on.
    public void OnDrop(PointerEventData e)
    {
        if (carried != null && carried != item) dropped?.Invoke(carried);
    }

    public void OnEndDrag(PointerEventData e) => LetGo();

    // The panel was closed or drawn again in the middle of it.
    void OnDisable() => LetGo();

    private void LetGo()
    {
        if (picture == null) return;
        Destroy(picture);
        picture = null;
        carried = null;
    }
}
