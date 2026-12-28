// ============================================================
//  ControlsHelpMenu.cs  -  Assets/Scripts/
//  Sits on the GameManager prefab, next to ClassSelectMenu.
//
//  "Controls" screen: keyboard on one side, touch on the other
//  (stacked on a portrait screen). Opens by itself the FIRST
//  time a class is picked (remembered in PlayerPrefs), and from
//  the pause menu's Controls button. The game is paused while it
//  is open. Builds its own UI in code, like ClassSelectMenu, so
//  there is nothing to wire.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class ControlsHelpMenu : MonoBehaviour
{
    private const string SeenKey = "ControlsHelpSeen";

    [Tooltip("Show the screen automatically the first time the game is played (after the class " +
             "is picked). Right-click the component -> Reset Seen Flag to see it again.")]
    public bool showOnFirstStart = true;

    public static bool IsOpen { get; private set; }

    // Esc belongs to this screen while it is open, and for the rest of the frame it closed in
    // (script order is not fixed: PauseMenu.Update may run after this Update in the same frame).
    public static bool OwnsEscape => IsOpen || closedFrame == Time.frameCount;
    private static int closedFrame = -1;

    private static readonly string[,] KeyboardControls =
    {
        { "WASD / Arrows",   "Move" },
        { "Caps Lock",       "Walk / run" },
        { "Space",           "Dash (charges refill)" },
        { "Left mouse",      "Attack - click a far enemy to walk to it" },
        { "J",               "Attack the nearest enemy" },
        { "Right mouse / Q", "Class skill" },
        { "K",               "Skills - choose the class skill" },
        { "F1 / F2 / F3",    "Switch the class skill" },
        { "Shift (hold)",    "Stand still while attacking" },
        { "E",               "Talk to the merchant (shop)" },
        { "Tab",             "Inventory" },
        { "Esc",             "Pause menu" },
    };

    private static readonly string[,] TouchControls =
    {
        { "Left stick",      "Move - push further to run" },
        { "ATTACK",          "Attack - tap again for a combo" },
        { "Tap an enemy",    "Walk to it and attack" },
        { "SKILL",           "Class skill" },
        { "DASH",            "Dash (charges refill)" },
        { "USE",             "Talk to the merchant (shop)" },
        { "BAG (top right)", "Inventory" },
        { "SKILLS (top right)", "Choose the class skill" },
        { "II (top right)",  "Pause menu" },
    };

    private GameObject panel;
    private RectTransform keyboardColumn;
    private RectTransform touchColumn;
    private float timeScaleBefore = 1f;

    void OnEnable()
    {
        GameEvents.OnControlsHelpRequested += Open;
        GameEvents.OnClassSelectClosed     += OpenFirstTime;
    }

    void OnDisable()
    {
        GameEvents.OnControlsHelpRequested -= Open;
        GameEvents.OnClassSelectClosed     -= OpenFirstTime;
    }

    void OnDestroy()
    {
        if (IsOpen) IsOpen = false;   // static: don't carry "open" into a reloaded scene
    }

    void Start()
    {
        BuildUI();
        panel.SetActive(false);

        // With a class picker at start, wait for it (OnClassSelectClosed). Without one, now.
        var picker = GetComponent<ClassSelectMenu>();
        if (picker == null || !picker.enabled || !picker.OpensOnStart) OpenFirstTime();
    }

    void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void OpenFirstTime()
    {
        if (!showOnFirstStart || PlayerPrefs.GetInt(SeenKey, 0) == 1) return;
        Open();
    }

    public void Open()
    {
        if (panel == null || IsOpen) return;

        // Keep the exact time scale: opened from the pause menu it is 0 and must stay 0.
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;

        ApplyLayout(Screen.height > Screen.width);
        panel.SetActive(true);
        IsOpen = true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.SetActive(false);
        Time.timeScale = timeScaleBefore;
        IsOpen = false;
        closedFrame = Time.frameCount;

        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
    }

    [ContextMenu("Reset Seen Flag")]
    private void ResetSeenFlag()
    {
        PlayerPrefs.DeleteKey(SeenKey);
        PlayerPrefs.Save();
    }

    // Landscape: keyboard left, touch right. Portrait: keyboard on top, touch below.
    private void ApplyLayout(bool portrait)
    {
        if (portrait)
        {
            SetAnchors(keyboardColumn, new Vector2(0.05f, 0.52f), new Vector2(0.95f, 0.86f));
            SetAnchors(touchColumn,    new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.49f));
        }
        else
        {
            SetAnchors(keyboardColumn, new Vector2(0.04f, 0.15f), new Vector2(0.49f, 0.86f));
            SetAnchors(touchColumn,    new Vector2(0.51f, 0.15f), new Vector2(0.96f, 0.86f));
        }
    }

    // ---------------------------------------------------------
    //  UI built in code
    // ---------------------------------------------------------

    private void BuildUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color gold = new Color(1f, 0.85f, 0.35f);

        var canvasGO = new GameObject("ControlsHelpCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;   // above the class picker (50), pause menu, shop and HUD

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight  = 0.5f;

        // Full-screen dim background - also blocks clicks on the game behind it.
        panel = MakeImage(canvasGO.transform, "ControlsHelpPanel", new Color(0f, 0f, 0f, 0.8f));
        SetAnchors((RectTransform)panel.transform, Vector2.zero, Vector2.one);

        GameObject box = MakeImage(panel.transform, "Box", new Color(0.13f, 0.12f, 0.11f, 0.97f));
        SetAnchors((RectTransform)box.transform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));

        Text title = MakeText(box.transform, "Title", "Controls", font, 48, FontStyle.Bold, gold, TextAnchor.MiddleCenter);
        SetAnchors(title.rectTransform, new Vector2(0f, 0.88f), new Vector2(1f, 0.99f));

        keyboardColumn = MakeColumn(box.transform, "Keyboard", "Keyboard", KeyboardControls, font, gold);
        touchColumn    = MakeColumn(box.transform, "Touch", "Touch screen", TouchControls, font, gold);

        // Close button
        GameObject button = MakeImage(box.transform, "CloseButton", new Color(0.35f, 0.28f, 0.15f, 1f));
        SetAnchors((RectTransform)button.transform, new Vector2(0.4f, 0.025f), new Vector2(0.6f, 0.115f));
        var closeButton = button.AddComponent<Button>();
        var colors = closeButton.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.6f);
        colors.pressedColor     = new Color(0.8f, 0.7f, 0.4f);
        closeButton.colors = colors;
        closeButton.onClick.AddListener(Close);

        Text label = MakeText(button.transform, "Label", "Got it", font, 30, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetAnchors(label.rectTransform, Vector2.zero, Vector2.one);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 30;
    }

    // One column: heading + one line per control ("<key>  -  action"), text shrinks to fit.
    private static RectTransform MakeColumn(Transform parent, string name, string heading,
        string[,] rows, Font font, Color keyColor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var column = (RectTransform)go.transform;

        Text header = MakeText(column, "Heading", heading, font, 34, FontStyle.Bold, keyColor, TextAnchor.MiddleLeft);
        SetAnchors(header.rectTransform, new Vector2(0f, 0.86f), Vector2.one);

        string hex = ColorUtility.ToHtmlStringRGB(keyColor);
        var lines = new System.Text.StringBuilder();
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            if (i > 0) lines.Append('\n');
            lines.Append($"<color=#{hex}><b>{rows[i, 0]}</b></color>   {rows[i, 1]}");
        }

        Text body = MakeText(column, "Lines", lines.ToString(), font, 28, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
        SetAnchors(body.rectTransform, Vector2.zero, new Vector2(1f, 0.84f));
        body.supportRichText = true;
        body.lineSpacing = 1.25f;
        body.resizeTextForBestFit = true;
        body.resizeTextMinSize = 12;
        body.resizeTextMaxSize = 30;

        return column;
    }

    private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static GameObject MakeImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private static Text MakeText(Transform parent, string name, string content, Font font, int size,
        FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var t = go.GetComponent<Text>();
        t.font               = font;
        t.text               = content;
        t.fontSize           = size;
        t.fontStyle          = style;
        t.color              = color;
        t.alignment          = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow   = VerticalWrapMode.Truncate;   // best fit needs a fixed box
        t.raycastTarget      = false;
        return t;
    }
}
