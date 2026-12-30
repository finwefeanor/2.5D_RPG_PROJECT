// ============================================================
//  MenuUI.cs  -  Assets/Scripts/
//  Building blocks for the menus made in code (MainMenu,
//  SettingsMenu, ControlsHelpMenu), so they share one look.
//  Positions are anchors (0..1 of the parent), so a menu fits
//  every screen without extra work.
// ============================================================
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public static class MenuUI
{
    public static readonly Color Gold = new Color(1f, 0.85f, 0.35f);
    public static readonly Color Box = new Color(0.13f, 0.12f, 0.11f, 0.97f);
    public static readonly Color Dim = new Color(0f, 0f, 0f, 0.8f);
    public static readonly Color ButtonColor = new Color(0.35f, 0.28f, 0.15f, 1f);
    public static readonly Color ButtonOff = new Color(0.22f, 0.21f, 0.20f, 1f);   // the options not chosen

    private static Font font;
    private static Font MenuFont => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    public static Transform Canvas(Transform parent, string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return go.transform;
    }

    public static Image Image(Transform parent, string name, Color color, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Anchor((RectTransform)go.transform, min, max);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    // Shrinks to fit its box, never grows above size.
    public static Text Text(Transform parent, string name, string content, int size, FontStyle style, Color color,
                            TextAnchor align, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Anchor((RectTransform)go.transform, min, max);

        var t = go.GetComponent<Text>();
        t.font = MenuFont;
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;   // best fit needs a fixed box
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 12;
        t.resizeTextMaxSize = size;
        t.raycastTarget = false;                          // clicks go to the button behind it
        return t;
    }

    // The label is a child, its Text is returned through GetComponentInChildren<Text>().
    public static Button Button(Transform parent, string name, string label, int size, UnityAction onClick,
                                Vector2 min, Vector2 max)
    {
        Image image = Image(parent, name, ButtonColor, min, max);
        var button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.6f);
        colors.pressedColor = new Color(0.8f, 0.7f, 0.4f);
        colors.selectedColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        Text(image.transform, "Label", label, size, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
             new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));
        return button;
    }

    public static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
