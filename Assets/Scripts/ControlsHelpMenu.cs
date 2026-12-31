// ============================================================
//  ControlsHelpMenu.cs  -  Assets/Scripts/
//  On the GameManager prefab and on the MainMenu prefab.
//
//  "How to play", two pages:
//    What is what - the things on the screen and in the world
//    Controls     - keyboard and touch, the scheme in use first
//  Opens by itself the FIRST time a class is picked (remembered
//  in PlayerPrefs), and from the main menu and the pause menu.
//  The game is paused while it is open. Builds its own UI in
//  code (MenuUI), so there is nothing to wire. To change a text,
//  change the lists below.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class ControlsHelpMenu : MonoBehaviour
{
    private const string SeenKey = "HowToPlaySeen";

    [Tooltip("Show the screen automatically the first time the game is played (after the class " +
             "is picked). Off on the MainMenu prefab. Right-click the component -> Reset Seen Flag to see it again.")]
    public bool showOnFirstStart = true;

    public static bool IsOpen { get; private set; }

    // Esc belongs to this screen while it is open, and for the rest of the frame it closed in
    // (script order is not fixed: PauseMenu.Update may run after this Update in the same frame).
    public static bool OwnsEscape => IsOpen || closedFrame == Time.frameCount;
    private static int closedFrame = -1;

    private const string Intro = "Fight your way through the enemies, collect gold and better gear, " +
                                 "level up and learn stronger skills.";

    private static readonly string[,] ScreenThings =
    {
        { "Big bar, top left", "Your health. Empty = the level starts again" },
        { "Thin yellow bar", "Experience. Full = next level, and you are healed" },
        { "Gold",         "Dropped by enemies. Spend it at the merchant" },
        { "Round map",    "You are the arrow. Red: enemies, gold: treasure, blue: portal, green: merchant. Above it: your goal" },
        { "Weapon circles", "The weapons you can use. Click one to switch, gold = in your hand" },
        { "Skill circle", "Your class skill. Dark = still recharging" },
        { "Dash circle",  "Each dot is one dash you have left" },
        { "BAG",          "Your weapons and armour. Drag a weapon onto another to change their numbers" },
        { "SKILLS",       "Choose the skill. New ones open as you level up" },
    };

    private static readonly string[,] WorldThings =
    {
        { "Merchant",        "Go close and press E (or USE) to buy and sell" },
        { "Bar on an enemy", "Its health. No bar left = gold and experience for you" },
        { "Red flask",       "Walk over it to heal. Some enemies drop one" },
        { "Treasure chest",  "Opens when its guards are dead" },
        { "Shield raised",   "This enemy blocks hits from the front. Attack from behind, or right after the block" },
        { "Stars",           "This enemy can't move or hit for a moment" },
        { "Ice",             "Frozen solid. Hit it while it can't fight back" },
        { "Summons",         "The mage's skeletons fight on your side" },
        { "Saving",          "Pause menu, then Save" },
    };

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
        { "1 / 2 / 3",       "Switch the weapon" },
        { "X",               "Back to the last weapon" },
        { "Shift (hold)",    "Stand still while attacking" },
        { "E",               "Talk to the merchant (shop)" },
        { "Tab",             "Inventory" },
        { "M",               "Map and goal on / off" },
        { "Esc",             "Pause menu" },
    };

    private static readonly string[,] TouchControls =
    {
        { "Left stick",      "Move - push further to run" },
        { "ATTACK",          "Attack - tap again for a combo" },
        { "Tap an enemy",    "Walk to it and attack" },
        { "SKILL",           "Class skill" },
        { "DASH",            "Dash (charges refill)" },
        { "Weapon circles",  "Switch the weapon" },
        { "USE",             "Talk to the merchant (shop)" },
        { "BAG (top right)", "Inventory" },
        { "SKILLS (top right)", "Choose the class skill" },
        { "II (top right)",  "Pause menu" },
    };

    private GameObject panel;
    private GameObject[] pages;
    private Button[] tabs;
    private RectTransform keyboardColumn;
    private RectTransform touchColumn;
    private RectTransform screenColumn;
    private RectTransform worldColumn;
    private Text nextLabel;
    private int page;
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
        ShowPage(0);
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

    private void ShowPage(int number)
    {
        page = number;
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == page);
            tabs[i].GetComponent<Image>().color = i == page ? MenuUI.ButtonColor : MenuUI.ButtonOff;
        }
        nextLabel.text = page < pages.Length - 1 ? "Next" : "Got it";
    }

    private void Next()
    {
        if (page < pages.Length - 1) ShowPage(page + 1);
        else Close();
    }

    // Landscape: two columns side by side. Portrait: one above the other.
    private void ApplyLayout(bool portrait)
    {
        Vector2 firstMin  = portrait ? new Vector2(0.05f, 0.47f) : new Vector2(0.04f, 0.15f);
        Vector2 firstMax  = portrait ? new Vector2(0.95f, 0.78f) : new Vector2(0.49f, 0.78f);
        Vector2 secondMin = portrait ? new Vector2(0.05f, 0.14f) : new Vector2(0.52f, 0.15f);
        Vector2 secondMax = portrait ? new Vector2(0.95f, 0.45f) : new Vector2(0.97f, 0.78f);

        MenuUI.Anchor(screenColumn, firstMin, firstMax);
        MenuUI.Anchor(worldColumn, secondMin, secondMax);

        // The controls in use come first.
        bool touch = GameSettings.TouchControls;
        MenuUI.Anchor(keyboardColumn, touch ? secondMin : firstMin, touch ? secondMax : firstMax);
        MenuUI.Anchor(touchColumn, touch ? firstMin : secondMin, touch ? firstMax : secondMax);
    }

    // ---------------------------------------------------------
    //  UI built in code
    // ---------------------------------------------------------

    private void BuildUI()
    {
        Transform canvas = MenuUI.Canvas(transform, "ControlsHelpCanvas", 60);   // above class picker (50), pause menu, shop, HUD

        // Full-screen dim background - also blocks clicks on the game behind it.
        panel = MenuUI.Image(canvas, "ControlsHelpPanel", MenuUI.Dim, Vector2.zero, Vector2.one).gameObject;
        Transform box = MenuUI.Image(panel.transform, "Box", MenuUI.Box, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f)).transform;

        MenuUI.Text(box, "Title", "How to play", 46, FontStyle.Bold, MenuUI.Gold, TextAnchor.MiddleLeft,
                    new Vector2(0.04f, 0.87f), new Vector2(0.44f, 0.98f));
        tabs = new[]
        {
            MenuUI.Button(box, "TabWhatIsWhat", "What is what", 28, () => ShowPage(0), new Vector2(0.46f, 0.88f), new Vector2(0.70f, 0.97f)),
            MenuUI.Button(box, "TabControls", "Controls", 28, () => ShowPage(1), new Vector2(0.72f, 0.88f), new Vector2(0.96f, 0.97f)),
        };

        pages = new[] { MakePage(box, "WhatIsWhat"), MakePage(box, "Controls") };
        MenuUI.Text(box, "Intro", Intro, 28, FontStyle.Italic, Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.86f));
        screenColumn   = MakeColumn(pages[0].transform, "On the screen", ScreenThings);
        worldColumn    = MakeColumn(pages[0].transform, "In the world", WorldThings);
        keyboardColumn = MakeColumn(pages[1].transform, "Keyboard and mouse", KeyboardControls);
        touchColumn    = MakeColumn(pages[1].transform, "Touch screen", TouchControls);

        Button next = MenuUI.Button(box, "NextButton", "Next", 30, Next, new Vector2(0.4f, 0.025f), new Vector2(0.6f, 0.115f));
        nextLabel = next.GetComponentInChildren<Text>();
    }

    private static GameObject MakePage(Transform box, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(box, false);
        MenuUI.Anchor((RectTransform)go.transform, Vector2.zero, Vector2.one);
        return go;
    }

    // One column: heading + one line per entry (gold name, white text). The text shrinks to fit.
    private static RectTransform MakeColumn(Transform parent, string heading, string[,] rows)
    {
        var go = new GameObject(heading, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        MenuUI.Text(go.transform, "Heading", heading, 34, FontStyle.Bold, MenuUI.Gold, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0.88f), Vector2.one);

        string hex = ColorUtility.ToHtmlStringRGB(MenuUI.Gold);
        var lines = new System.Text.StringBuilder();
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            if (i > 0) lines.Append('\n');
            lines.Append($"<color=#{hex}><b>{rows[i, 0]}</b></color>   {rows[i, 1]}");
        }

        Text body = MenuUI.Text(go.transform, "Lines", lines.ToString(), 30, FontStyle.Normal, Color.white, TextAnchor.UpperLeft,
                                Vector2.zero, new Vector2(1f, 0.86f));
        body.lineSpacing = 1.25f;
        return (RectTransform)go.transform;
    }
}
