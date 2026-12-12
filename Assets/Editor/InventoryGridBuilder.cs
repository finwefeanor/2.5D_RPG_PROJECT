using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// RPG Scene Builder -> Build Inventory Grid
// Rebuilds ShopCanvas/InventoryPanel as a wide Diablo-2 style inventory:
//   equipment slots on the left, a scrolling grid of item cells on the right,
//   a details line + Equip / Unequip button at the bottom.
// Edits Prefabs/Core/ShopCanvas directly (Unity writes the prefab). Safe to run again:
// the panel's children are deleted and rebuilt each time. Also sets the canvas scaler
// to Scale With Screen Size 1920x1080, match 0.5 (the shop panel was laid out for 1920x1080).
// Run it again after RPG Scene Builder -> Build Shop UI (that one recreates the old panel).
public static class InventoryGridBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Core/ShopCanvas.prefab";

    // Layout in reference pixels (1920x1080).
    private const float PanelW = 1500f, PanelH = 800f;
    private const float Cell = 140f, Gap = 12f;
    private const int Columns = 6;

    private static readonly Color PanelColor  = new Color(0.10f, 0.09f, 0.08f, 0.97f);
    private static readonly Color BoxColor    = new Color(0.16f, 0.15f, 0.13f, 1f);
    private static readonly Color CellColor   = new Color(0.22f, 0.20f, 0.18f, 1f);
    private static readonly Color SlotColor   = new Color(0.18f, 0.17f, 0.22f, 1f);
    private static readonly Color Gold        = new Color(1f, 0.85f, 0.35f, 1f);
    private static readonly Color ButtonColor = new Color(0.35f, 0.30f, 0.22f, 1f);

    private static Font font;

    [MenuItem("RPG Scene Builder/Build Inventory Grid", false, 23)]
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
            Transform panelT = root.transform.Find("InventoryPanel");
            if (ui == null || panelT == null)
            {
                Debug.LogError("[InventoryGridBuilder] ShopCanvas needs a ShopUIRefs and an InventoryPanel child.");
                return;
            }

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            GameObject panel = panelT.gameObject;
            for (int i = panelT.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(panelT.GetChild(i).gameObject);

            InventoryGridRefs refs = BuildPanel(panel);

            ui.inventoryPanel = panel;
            ui.inventoryCloseButton = refs.closeButton;
            ui.inventoryRowContainer = refs.gridContent;   // legacy field, kept pointing somewhere sensible

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[InventoryGridBuilder] Inventory grid built in " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static InventoryGridRefs BuildPanel(GameObject panel)
    {
        RectTransform prt = (RectTransform)panel.transform;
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

        float top = PanelH / 2f;

        // -- Header ------------------------------------------------
        MakeText(panel.transform, "TitleText", "Inventory", new Vector2(-520f, top - 45f), new Vector2(420f, 56f),
                 36, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
        refs.statsText = MakeText(panel.transform, "StatsText", "Defense +0    Damage +0",
                 new Vector2(-520f, top - 92f), new Vector2(420f, 34f), 22, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        refs.closeButton = MakeButton(panel.transform, "CloseButton", "X", new Vector2(PanelW / 2f - 50f, top - 45f),
                 new Vector2(70f, 56f), 30, out _);

        // -- Equipment (left) ---------------------------------------
        const float eqX = -500f, eqY = 30f;
        MakeBox(panel.transform, "EquipmentBox", new Vector2(eqX, eqY), new Vector2(460f, 500f));
        MakeText(panel.transform, "EquipmentTitle", "Equipment", new Vector2(eqX, eqY + 215f), new Vector2(420f, 40f),
                 26, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
        refs.headSlot   = MakeCell(panel.transform, "Slot_Head",   new Vector2(eqX,          eqY + 100f), SlotColor);
        refs.weaponSlot = MakeCell(panel.transform, "Slot_Weapon", new Vector2(eqX - 150f,   eqY - 60f),  SlotColor);
        refs.chestSlot  = MakeCell(panel.transform, "Slot_Chest",  new Vector2(eqX,          eqY - 60f),  SlotColor);
        refs.shieldSlot = MakeCell(panel.transform, "Slot_Shield", new Vector2(eqX + 150f,   eqY - 60f),  SlotColor);

        // -- Item grid (right) --------------------------------------
        float gridW = Columns * Cell + (Columns - 1) * Gap + 2f * Gap;   // 948
        const float gridX = 250f, gridY = 30f, gridH = 500f;
        MakeText(panel.transform, "ItemsTitle", "Items", new Vector2(gridX, gridY + 275f), new Vector2(gridW, 40f),
                 26, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);

        GameObject scrollGO = new GameObject("ItemScrollView",
            typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        scrollGO.transform.SetParent(panel.transform, false);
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
        refs.cellTemplate = MakeCell(panel.transform, "CellTemplate", new Vector2(gridX, gridY), CellColor);
        refs.cellTemplate.gameObject.SetActive(false);

        // -- Details bar (bottom) -----------------------------------
        float detY = -top + 95f;
        MakeBox(panel.transform, "DetailsBox", new Vector2(0f, detY), new Vector2(PanelW - 60f, 150f));
        refs.detailsTitle = MakeText(panel.transform, "DetailsTitle", "Select an item",
                 new Vector2(-170f, detY + 42f), new Vector2(1060f, 40f), 26, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
        refs.detailsBody = MakeText(panel.transform, "DetailsBody", "",
                 new Vector2(-170f, detY - 20f), new Vector2(1060f, 80f), 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
        refs.actionButton = MakeButton(panel.transform, "ActionButton", "Equip", new Vector2(PanelW / 2f - 190f, detY),
                 new Vector2(280f, 90f), 28, out refs.actionLabel);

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

    // One 140x140 square: background (button), swatch / icon, name, E badge, blocked cover, gold frame.
    private static InventoryCellView MakeCell(Transform parent, string name, Vector2 pos, Color color)
    {
        Image bg = MakeImage(parent, name, pos, new Vector2(Cell, Cell), color, true);
        Button b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        InventoryCellView view = bg.gameObject.AddComponent<InventoryCellView>();
        view.button = b;

        view.swatch = MakeImage(bg.transform, "Swatch", new Vector2(0f, 14f), new Vector2(76f, 76f), Color.white);
        view.icon = MakeImage(bg.transform, "Icon", new Vector2(0f, 14f), new Vector2(90f, 90f), Color.white);
        view.icon.preserveAspect = true;
        view.label = MakeText(bg.transform, "Label", "", new Vector2(0f, -48f), new Vector2(Cell - 8f, 40f),
                              16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        view.label.resizeTextForBestFit = true;
        view.label.resizeTextMinSize = 10;
        view.label.resizeTextMaxSize = 16;

        Image badge = MakeImage(bg.transform, "EquippedBadge", new Vector2(Cell / 2f - 20f, Cell / 2f - 20f),
                                new Vector2(30f, 30f), Gold);
        MakeText(badge.transform, "E", "E", Vector2.zero, new Vector2(30f, 30f), 20, FontStyle.Bold,
                 Color.black, TextAnchor.MiddleCenter);
        view.equippedBadge = badge.gameObject;

        Image blocked = MakeImage(bg.transform, "BlockedOverlay", Vector2.zero, new Vector2(Cell, Cell),
                                  new Color(0f, 0f, 0f, 0.6f));
        view.blockedOverlay = blocked.gameObject;

        // Gold frame: four thin bars, so the cell itself stays visible inside it.
        RectTransform frame = MakeRect(bg.transform, "SelectedFrame", Vector2.zero, new Vector2(Cell, Cell));
        const float t = 5f;
        MakeImage(frame, "Top",    new Vector2(0f,  Cell / 2f - t / 2f), new Vector2(Cell, t), Gold);
        MakeImage(frame, "Bottom", new Vector2(0f, -Cell / 2f + t / 2f), new Vector2(Cell, t), Gold);
        MakeImage(frame, "Left",   new Vector2(-Cell / 2f + t / 2f, 0f), new Vector2(t, Cell), Gold);
        MakeImage(frame, "Right",  new Vector2( Cell / 2f - t / 2f, 0f), new Vector2(t, Cell), Gold);
        view.selectedFrame = frame.gameObject;

        view.swatch.gameObject.SetActive(false);
        view.icon.gameObject.SetActive(false);
        view.equippedBadge.SetActive(false);
        view.blockedOverlay.SetActive(false);
        view.selectedFrame.SetActive(false);
        return view;
    }
}
