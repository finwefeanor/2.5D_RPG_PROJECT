using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// RPG Scene Builder -> Build Inventory + Shop Grid
// Rebuilds two panels of Prefabs/Core/ShopCanvas in the same wide Diablo-2 layout:
//   InventoryPanel: equipment slots | your items grid      | details + Equip / Unequip
//   ShopPanel:      equipment slots | merchant's items grid | details + Buy / Sell
// Unity writes the prefab. Safe to run again: each panel's children are deleted and rebuilt.
// Also sets the canvas scaler to Scale With Screen Size 1920x1080, match 0.5.
// This is the only shop / inventory UI builder: the old list-style ones are gone.
public static class InventoryGridBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Core/ShopCanvas.prefab";

    // Layout in reference pixels (1920x1080). ~1.12x on a 2400x1080 phone.
    private const float PanelW = 1800f, PanelH = 900f;
    private const float Cell = 160f, Gap = 12f;
    private const int Columns = 6;

    private static readonly Color PanelColor  = new Color(0.10f, 0.09f, 0.08f, 0.97f);
    private static readonly Color BoxColor    = new Color(0.16f, 0.15f, 0.13f, 1f);
    private static readonly Color CellColor   = new Color(0.22f, 0.20f, 0.18f, 1f);
    private static readonly Color SlotColor   = new Color(0.18f, 0.17f, 0.22f, 1f);
    private static readonly Color Gold        = new Color(1f, 0.85f, 0.35f, 1f);
    private static readonly Color ButtonColor = new Color(0.35f, 0.30f, 0.22f, 1f);

    private static Font font;

    [MenuItem("RPG Scene Builder/Build Inventory + Shop Grid", false, 23)]
    public static void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            Debug.LogError("[InventoryGridBuilder] No prefab at " + PrefabPath);
            return;
        }

        try
        {
            ShopUIRefs ui = root.GetComponent<ShopUIRefs>();
            Transform invT = root.transform.Find("InventoryPanel");
            Transform shopT = root.transform.Find("ShopPanel");
            if (ui == null || invT == null || shopT == null)
            {
                Debug.LogError("[InventoryGridBuilder] ShopCanvas needs a ShopUIRefs, an InventoryPanel and a ShopPanel.");
                return;
            }

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            InventoryGridRefs inv = BuildPanel(invT.gameObject, false);
            ui.inventoryPanel = invT.gameObject;
            ui.inventoryCloseButton = inv.closeButton;
            ui.inventoryRowContainer = inv.gridContent;   // legacy field, kept pointing somewhere sensible

            InventoryGridRefs shop = BuildPanel(shopT.gameObject, true);
            ui.shopPanel = shopT.gameObject;
            ui.shopCloseButton = shop.closeButton;        // ShopKeeperInteraction wires it to CloseShop
            ui.goldText = shop.statsText;
            ui.itemButtonContainer = shop.gridContent;    // legacy field

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[InventoryGridBuilder] Inventory + shop grids built in " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static InventoryGridRefs BuildPanel(GameObject panel, bool isShop)
    {
        Transform pt = panel.transform;
        for (int i = pt.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(pt.GetChild(i).gameObject);

        RectTransform prt = (RectTransform)pt;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        prt.sizeDelta = new Vector2(PanelW, PanelH);

        Image bg = panel.GetComponent<Image>();
        if (bg == null) bg = panel.AddComponent<Image>();
        bg.sprite = null;
        bg.color = PanelColor;
        bg.raycastTarget = true;

        InventoryGridRefs refs = panel.GetComponent<InventoryGridRefs>();
        if (refs == null) refs = panel.AddComponent<InventoryGridRefs>();
        refs.secondaryButton = null;
        refs.secondaryLabel = null;

        float top = PanelH / 2f;

        // -- Header ------------------------------------------------
        MakeText(pt, "TitleText", isShop ? "Merchant" : "Inventory", new Vector2(-560f, top - 50f),
                 new Vector2(520f, 64f), 44, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
        refs.statsText = MakeText(pt, "StatsText", isShop ? "Gold: 0" : "Defense +0    Damage +0",
                 new Vector2(-560f, top - 104f), new Vector2(520f, 40f), 28, FontStyle.Bold,
                 isShop ? Gold : Color.white, TextAnchor.MiddleLeft);
        refs.closeButton = MakeButton(pt, "CloseButton", "X", new Vector2(PanelW / 2f - 60f, top - 50f),
                 new Vector2(90f, 70f), 38, out _);

        // -- Equipment (left) ---------------------------------------
        const float eqX = -560f, eqY = 40f;
        MakeBox(pt, "EquipmentBox", new Vector2(eqX, eqY), new Vector2(560f, 560f));
        MakeText(pt, "EquipmentTitle", isShop ? "Your gear" : "Equipment", new Vector2(eqX, eqY + 245f),
                 new Vector2(520f, 46f), 32, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
        refs.headSlot   = MakeCell(pt, "Slot_Head",   new Vector2(eqX,          eqY + 110f), SlotColor);
        refs.weaponSlot = MakeCell(pt, "Slot_Weapon", new Vector2(eqX - 175f,   eqY - 80f),  SlotColor);
        refs.chestSlot  = MakeCell(pt, "Slot_Chest",  new Vector2(eqX,          eqY - 80f),  SlotColor);
        refs.shieldSlot = MakeCell(pt, "Slot_Shield", new Vector2(eqX + 175f,   eqY - 80f),  SlotColor);

        // -- Item grid (right) --------------------------------------
        float gridW = Columns * Cell + (Columns - 1) * Gap + 2f * Gap;   // 1044
        const float gridX = 300f, gridY = 40f, gridH = 560f;
        refs.stockTab = refs.ownTab = null;
        if (isShop)
        {
            const float tabW = 250f;
            float tabX = gridX - gridW / 2f + tabW / 2f;
            refs.stockTab = MakeButton(pt, "StockTab", "For sale", new Vector2(tabX, gridY + 314f),
                     new Vector2(tabW, 60f), 30, out _);
            refs.ownTab = MakeButton(pt, "OwnTab", "Your items", new Vector2(tabX + tabW + Gap, gridY + 314f),
                     new Vector2(tabW, 60f), 30, out _);
        }
        else
        {
            MakeText(pt, "ItemsTitle", "Items", new Vector2(gridX, gridY + 310f),
                     new Vector2(gridW, 46f), 32, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
        }

        GameObject scrollGO = new GameObject("ItemScrollView",
            typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        scrollGO.transform.SetParent(pt, false);
        RectTransform srt = (RectTransform)scrollGO.transform;
        srt.anchoredPosition = new Vector2(gridX, gridY);
        srt.sizeDelta = new Vector2(gridW, gridH);
        Image sbg = scrollGO.GetComponent<Image>();
        sbg.color = BoxColor;
        sbg.raycastTarget = true;   // drag in the gaps scrolls too

        GameObject content = new GameObject("GridContent",
            typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(scrollGO.transform, false);
        RectTransform crt = (RectTransform)content.transform;
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(0.5f, 1f);
        crt.anchoredPosition = Vector2.zero;
        crt.sizeDelta = Vector2.zero;

        GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(Cell, Cell);
        grid.spacing = new Vector2(Gap, Gap);
        grid.padding = new RectOffset((int)Gap, (int)Gap, (int)Gap, (int)Gap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = scrollGO.GetComponent<ScrollRect>();
        scroll.content = crt;
        scroll.viewport = srt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        refs.gridContent = content.transform;

        // The template lives OUTSIDE the grid (the layout would count it) and stays inactive.
        refs.cellTemplate = MakeCell(pt, "CellTemplate", new Vector2(gridX, gridY), CellColor);
        refs.cellTemplate.gameObject.SetActive(false);

        // -- Details bar (bottom) -----------------------------------
        float detY = -top + 110f;
        MakeBox(pt, "DetailsBox", new Vector2(0f, detY), new Vector2(PanelW - 60f, 180f));
        refs.detailsTitle = MakeText(pt, "DetailsTitle", "Select an item",
                 new Vector2(-190f, detY + 52f), new Vector2(1300f, 46f), 32, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
        refs.detailsBody = MakeText(pt, "DetailsBody", "",
                 new Vector2(-190f, detY - 22f), new Vector2(1300f, 100f), 26, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);

        float btnX = PanelW / 2f - 210f;
        if (isShop)
        {
            refs.actionButton = MakeButton(pt, "BuyButton", "Buy", new Vector2(btnX, detY + 40f),
                     new Vector2(320f, 78f), 34, out refs.actionLabel);
            refs.secondaryButton = MakeButton(pt, "SellButton", "Sell", new Vector2(btnX, detY - 46f),
                     new Vector2(320f, 66f), 28, out refs.secondaryLabel);
        }
        else
        {
            refs.actionButton = MakeButton(pt, "ActionButton", "Equip", new Vector2(btnX, detY),
                     new Vector2(320f, 100f), 34, out refs.actionLabel);
        }

        return refs;
    }

    // -- Pieces ------------------------------------------------------

    private static RectTransform MakeRect(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color, bool raycast = false)
    {
        RectTransform rt = MakeRect(parent, name, pos, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    private static void MakeBox(Transform parent, string name, Vector2 pos, Vector2 size) =>
        MakeImage(parent, name, pos, size, BoxColor);

    private static Text MakeText(Transform parent, string name, string text, Vector2 pos, Vector2 size,
                                 int fontSize, FontStyle style, Color color, TextAnchor anchor)
    {
        RectTransform rt = MakeRect(parent, name, pos, size);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.color = color;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        return t;
    }

    private static Button MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
                                     int fontSize, out Text labelText)
    {
        Image img = MakeImage(parent, name, pos, size, ButtonColor, true);
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        labelText = MakeText(img.transform, "Label", label, Vector2.zero, size, fontSize, FontStyle.Bold,
                             Color.white, TextAnchor.MiddleCenter);
        return b;
    }

    // One square: background (button), swatch / icon, name, price corner, E badge, blocked cover, gold frame.
    private static InventoryCellView MakeCell(Transform parent, string name, Vector2 pos, Color color)
    {
        Image bg = MakeImage(parent, name, pos, new Vector2(Cell, Cell), color, true);
        Button b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        InventoryCellView view = bg.gameObject.AddComponent<InventoryCellView>();
        view.button = b;

        view.swatch = MakeImage(bg.transform, "Swatch", new Vector2(0f, 16f), new Vector2(84f, 84f), Color.white);
        view.icon = MakeImage(bg.transform, "Icon", new Vector2(0f, 16f), new Vector2(108f, 108f), Color.white);
        view.icon.preserveAspect = true;
        view.label = MakeText(bg.transform, "Label", "", new Vector2(0f, -56f), new Vector2(Cell - 8f, 44f),
                              22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        view.label.resizeTextForBestFit = true;
        view.label.resizeTextMinSize = 12;
        view.label.resizeTextMaxSize = 22;

        view.priceLabel = MakeText(bg.transform, "Price", "", new Vector2(-Cell / 2f + 46f, Cell / 2f - 20f),
                                   new Vector2(84f, 32f), 22, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);

        Image badge = MakeImage(bg.transform, "EquippedBadge", new Vector2(Cell / 2f - 22f, Cell / 2f - 22f),
                                new Vector2(34f, 34f), Gold);
        MakeText(badge.transform, "E", "E", Vector2.zero, new Vector2(34f, 34f), 24, FontStyle.Bold,
                 Color.black, TextAnchor.MiddleCenter);
        view.equippedBadge = badge.gameObject;

        Image blocked = MakeImage(bg.transform, "BlockedOverlay", Vector2.zero, new Vector2(Cell, Cell),
                                  new Color(0f, 0f, 0f, 0.6f));
        view.blockedOverlay = blocked.gameObject;

        // Gold frame: four thin bars, so the cell itself stays visible inside it.
        RectTransform frame = MakeRect(bg.transform, "SelectedFrame", Vector2.zero, new Vector2(Cell, Cell));
        const float t = 6f;
        MakeImage(frame, "Top",    new Vector2(0f,  Cell / 2f - t / 2f), new Vector2(Cell, t), Gold);
        MakeImage(frame, "Bottom", new Vector2(0f, -Cell / 2f + t / 2f), new Vector2(Cell, t), Gold);
        MakeImage(frame, "Left",   new Vector2(-Cell / 2f + t / 2f, 0f), new Vector2(t, Cell), Gold);
        MakeImage(frame, "Right",  new Vector2( Cell / 2f - t / 2f, 0f), new Vector2(t, Cell), Gold);
        view.selectedFrame = frame.gameObject;

        view.swatch.gameObject.SetActive(false);
        view.icon.gameObject.SetActive(false);
        view.priceLabel.gameObject.SetActive(false);
        view.equippedBadge.SetActive(false);
        view.blockedOverlay.SetActive(false);
        view.selectedFrame.SetActive(false);
        return view;
    }
}
