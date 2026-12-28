// ============================================================
//  SkillMenu.cs  -  Assets/Scripts/
//  Sits on the GameManager prefab, next to ClassSelectMenu.
//
//  The class's skill tree: one row per skill, its stronger
//  versions to the right. Click an unlocked skill to put it on
//  the right mouse button / Q / SKILL button.
//  Opens with K or the SKILLS button; the game is paused while
//  it is open. Builds its own UI in code, nothing to wire.
//  F1, F2, F3... pick row 1, 2, 3 directly, also while playing.
//
//  Shows and asks only. The tree is data in
//  CharacterClassDefinition, the choice belongs to PlayerClass.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class SkillMenu : MonoBehaviour
{
    [Tooltip("Key that opens / closes the screen on PC.")]
    public KeyCode key = KeyCode.K;

    [Tooltip("Pick row 1, 2, 3... of the skill tree without opening the screen (like Diablo 2).")]
    public KeyCode[] rowKeys = { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4 };

    // Esc closes this screen; PauseMenu must ignore it for that frame (like ControlsHelpMenu).
    public static bool OwnsEscape => isOpen || closedFrame == Time.frameCount;
    private static bool isOpen;
    private static int closedFrame = -1;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.35f);
    private static readonly Color Dim = new Color(0.6f, 0.6f, 0.6f);
    private static readonly Color CardColor = new Color(0.2f, 0.18f, 0.16f, 1f);
    private static readonly Color CardLocked = new Color(0.11f, 0.11f, 0.11f, 1f);
    private static readonly Color CardChosen = new Color(0.36f, 0.27f, 0.12f, 1f);
    private static readonly Color LineOn = new Color(0.75f, 0.6f, 0.25f, 1f);
    private static readonly Color LineOff = new Color(0.3f, 0.3f, 0.3f, 1f);

    private const float CardWidth = 520f, CardHeight = 170f;
    private const float UpgradeWidth = 400f, Gap = 90f, RowGap = 30f, TrunkWidth = 60f;

    private Font font;
    private GameObject panel;
    private Text title;
    private RectTransform tree;
    private float timeScaleBefore = 1f;

    void OnEnable() => GameEvents.OnSkillMenuPressed += Toggle;
    void OnDisable() => GameEvents.OnSkillMenuPressed -= Toggle;

    void OnDestroy()
    {
        isOpen = false;   // static: don't carry "open" into a reloaded scene
    }

    void Start()
    {
        BuildFrame();
        panel.SetActive(false);
    }

    void Update()
    {
        if (key != KeyCode.None && Input.GetKeyDown(key)) Toggle();
        else if (isOpen && Input.GetKeyDown(KeyCode.Escape)) Close();

        // Not under another screen (pause, class picker): the time stands still there too.
        if (!isOpen && Time.timeScale == 0f) return;
        for (int i = 0; i < rowKeys.Length; i++)
            if (rowKeys[i] != KeyCode.None && Input.GetKeyDown(rowKeys[i])) Choose(i);
    }

    private static PlayerClass Player
    {
        get
        {
            PlayerRefs refs = GameManager.Instance != null ? GameManager.Instance.Player : null;
            return refs != null ? refs.Class : null;
        }
    }

    private void Toggle()
    {
        if (isOpen) Close();
        else Open();
    }

    private void Open()
    {
        // Another screen already stopped the time (pause, class picker, controls): not on top of it.
        if (Time.timeScale == 0f || Player == null || Player.Definition == null) return;
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;
        isOpen = true;
        panel.SetActive(true);
        DrawTree();
    }

    private void Close()
    {
        if (!isOpen) return;
        panel.SetActive(false);
        Time.timeScale = timeScaleBefore;
        isOpen = false;
        closedFrame = Time.frameCount;
    }

    private void Choose(int branch)
    {
        if (Player == null || !Player.ChooseSkill(branch)) return;   // no such row, or still locked
        if (isOpen) DrawTree();
    }

    // ---------------------------------------------------------
    //  The tree
    // ---------------------------------------------------------

    private void DrawTree()
    {
        for (int i = tree.childCount - 1; i >= 0; i--)
        {
            GameObject old = tree.GetChild(i).gameObject;
            old.SetActive(false);   // Destroy waits for the end of the frame
            Destroy(old);
        }

        PlayerClass player = Player;
        CharacterClassDefinition c = player.Definition;
        int level = player.Level;
        title.text = $"{c.className} skills  -  level {level}";

        int rows = c.BranchCount;
        float height = rows * CardHeight + (rows - 1) * RowGap;
        float width = TrunkWidth + CardWidth + Gap + UpgradeWidth;
        float left = -width / 2f;
        float cardX = left + TrunkWidth + CardWidth / 2f;

        // Trunk: from the middle of the first row to the middle of the last one.
        if (rows > 1) Line(new Vector2(left, 0f), new Vector2(6f, height - CardHeight), LineOn);

        for (int i = 0; i < rows; i++)
        {
            AbilityDefinition skill = c.BranchSkill(i);
            if (skill == null) continue;

            float y = height / 2f - CardHeight / 2f - i * (CardHeight + RowGap);
            bool unlocked = c.IsBranchUnlocked(i, level);
            bool chosen = unlocked && player.SkillBranch == i;

            if (rows > 1)
                Line(new Vector2(left + TrunkWidth / 2f, y), new Vector2(TrunkWidth, 6f), unlocked ? LineOn : LineOff);

            string state = chosen ? "ON THE SKILL BUTTON" : unlocked ? "Click to use" : "Needs level " + c.BranchLevel(i);
            if (i < rowKeys.Length && rowKeys[i] != KeyCode.None) state = rowKeys[i] + "   -   " + state;
            GameObject card = Card(skill, state, new Vector2(cardX, y), new Vector2(CardWidth, CardHeight),
                                   chosen ? CardChosen : unlocked ? CardColor : CardLocked, unlocked, chosen);
            if (unlocked)
            {
                int branch = i;
                card.AddComponent<Button>().onClick.AddListener(() => Choose(branch));
            }

            // Stronger versions replace the skill by themselves at their level.
            float x = cardX + CardWidth / 2f;
            foreach (CharacterClassDefinition.SkillUpgrade u in c.BranchUpgrades(i))
            {
                if (u == null || u.ability == null) continue;
                bool has = unlocked && level >= u.level;
                Line(new Vector2(x + Gap / 2f, y), new Vector2(Gap, 6f), has ? LineOn : LineOff);
                Card(u.ability, has ? "Active" : "Automatic at level " + u.level,
                     new Vector2(x + Gap + UpgradeWidth / 2f, y), new Vector2(UpgradeWidth, CardHeight),
                     has ? CardColor : CardLocked, has, false);
                x += Gap + UpgradeWidth;
            }
        }
    }

    private GameObject Card(AbilityDefinition skill, string state, Vector2 at, Vector2 size,
                            Color background, bool unlocked, bool chosen)
    {
        GameObject card = MakeImage(tree, "Card_" + skill.name, background);
        Place((RectTransform)card.transform, at, size);

        string skillName = string.IsNullOrEmpty(skill.displayName) ? skill.name : skill.displayName;
        Label(card.transform, skillName, 32, FontStyle.Bold, unlocked ? Gold : Dim, 0.68f, 0.96f);
        Label(card.transform, skill.description, 21, FontStyle.Normal, unlocked ? Color.white : Dim, 0.27f, 0.68f);
        string cooldown = skill.cooldown > 0f ? $"Cooldown {skill.cooldown:0.#} s   -   " : "";
        Label(card.transform, cooldown + state, 20, chosen ? FontStyle.Bold : FontStyle.Italic,
              chosen ? Gold : Dim, 0.05f, 0.25f);
        return card;
    }

    private void Line(Vector2 at, Vector2 size, Color color)
    {
        GameObject line = MakeImage(tree, "Line", color);
        line.GetComponent<Image>().raycastTarget = false;
        Place((RectTransform)line.transform, at, size);
    }

    // ---------------------------------------------------------
    //  UI built in code
    // ---------------------------------------------------------

    private void BuildFrame()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGO = new GameObject("SkillCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;   // above HUD and shop, below the class picker (50)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Full-screen dim background - also blocks clicks on the game behind it.
        panel = MakeImage(canvasGO.transform, "SkillPanel", new Color(0f, 0f, 0f, 0.85f));
        Anchor((RectTransform)panel.transform, Vector2.zero, Vector2.one);

        title = MakeText(panel.transform, "Title", 48, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
        Anchor(title.rectTransform, new Vector2(0f, 0.87f), new Vector2(1f, 0.97f));
        Text hint = MakeText(panel.transform, "Hint", 26, FontStyle.Italic, Color.white, TextAnchor.MiddleCenter);
        Anchor(hint.rectTransform, new Vector2(0f, 0.81f), new Vector2(1f, 0.87f));
        hint.text = "Choose the skill for the right mouse button / Q / SKILL button. F1, F2, F3 do it while playing";

        var treeGO = new GameObject("Tree", typeof(RectTransform));
        treeGO.transform.SetParent(panel.transform, false);
        tree = (RectTransform)treeGO.transform;
        Anchor(tree, new Vector2(0.02f, 0.14f), new Vector2(0.98f, 0.8f));

        GameObject close = MakeImage(panel.transform, "CloseButton", new Color(0.35f, 0.28f, 0.15f, 1f));
        Anchor((RectTransform)close.transform, new Vector2(0.42f, 0.03f), new Vector2(0.58f, 0.11f));
        close.AddComponent<Button>().onClick.AddListener(Close);
        Text label = MakeText(close.transform, "Label", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Anchor(label.rectTransform, Vector2.zero, Vector2.one);
        label.text = "Close";
    }

    private static void Place(RectTransform rt, Vector2 at, Vector2 size)
    {
        rt.anchoredPosition = at;
        rt.sizeDelta = size;
    }

    private static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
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

    // One text line / block of a card, between two heights (0..1), shrinks to fit.
    private void Label(Transform card, string content, int size, FontStyle style, Color color, float from, float to)
    {
        Text t = MakeText(card, "Text", size, style, color, TextAnchor.MiddleLeft);
        Anchor(t.rectTransform, new Vector2(0.04f, from), new Vector2(0.96f, to));
        t.text = content;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 12;
        t.resizeTextMaxSize = size;
    }

    private Text MakeText(Transform parent, string name, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;   // clicks go to the card's Button
        return t;
    }
}
