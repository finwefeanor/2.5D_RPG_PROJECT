// ============================================================
//  PlayerStatsHUD.cs  -  Assets/Scripts/
//  Sits on the PlayerHealthBarCanvas prefab root.
//
//  Under the health bar: a thin gold XP bar, then
//  "Class  Lv N" and the gold. Builds its own UI in code,
//  positioned from the "Slider" child, so there is nothing to
//  wire. Event-driven:
//    GameEvents.OnPlayerClassChanged  -> class name
//    GameEvents.OnGoldChanged         -> gold
//    GameEvents.OnXpChanged           -> XP bar + level (own player only)
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class PlayerStatsHUD : MonoBehaviour
{
    [Tooltip("Gap in pixels between the bottom of the health bar and the XP bar.")]
    public float gapBelowBar = 3f;
    public float xpBarHeight = 6f;
    public int fontSize = 18;

    private static readonly Color XpBack = new Color(0f, 0f, 0f, 0.55f);
    private static readonly Color XpFill = new Color(0.95f, 0.78f, 0.25f, 1f);

    private Text label;
    private RectTransform xpFill;
    private string className = "";
    private int gold;
    private int level = 1;
    private float xp01;

    void Awake() => BuildUI();

    void OnEnable()
    {
        GameEvents.OnGoldChanged        += HandleGold;
        GameEvents.OnPlayerClassChanged += HandleClass;
        GameEvents.OnXpChanged          += HandleXp;
    }

    void OnDisable()
    {
        GameEvents.OnGoldChanged        -= HandleGold;
        GameEvents.OnPlayerClassChanged -= HandleClass;
        GameEvents.OnXpChanged          -= HandleXp;
    }

    void Start()
    {
        // Initial pull, in case the events fired before we subscribed.
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player != null)
        {
            if (player.Inventory != null) gold = player.Inventory.gold;
            if (player.Class != null && player.Class.Definition != null)
                className = player.Class.Definition.className;
            if (player.Progression != null)
            {
                level = player.Progression.Level;
                xp01 = player.Progression.Progress01;
            }
        }
        Redraw();
    }

    private void HandleGold(int newGold) { gold = newGold; Redraw(); }

    private void HandleClass(CharacterClassDefinition c)
    {
        className = c != null ? c.className : "";
        Redraw();
    }

    // Only this HUD's player (co-op: each player's HUD filters its own).
    private void HandleXp(PlayerProgression p)
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (p == null || player == null || p != player.Progression) return;
        level = p.Level;
        xp01 = p.Progress01;
        Redraw();
    }

    private void Redraw()
    {
        if (label != null)
            label.text = $"{className}  <color=#F2D14D>Lv {level}</color>\n<color=#F2D14D>Gold: {gold}</color>";
        if (xpFill != null)
            xpFill.anchorMax = new Vector2(Mathf.Clamp01(xp01), 1f);
    }

    private void BuildUI()
    {
        // Where the health bar ends (top-left anchored canvas units).
        float left = 10f, bottom = -30f, width = 160f;
        var bar = transform.Find("Slider") as RectTransform;
        if (bar != null)
        {
            left   = bar.anchoredPosition.x - bar.sizeDelta.x * bar.pivot.x;
            bottom = bar.anchoredPosition.y - bar.sizeDelta.y * bar.pivot.y;
            width  = bar.sizeDelta.x;
        }

        // XP bar: dark back + gold fill that grows from the left (anchorMax.x = progress).
        var back = new GameObject("XpBar", typeof(RectTransform), typeof(Image));
        back.transform.SetParent(transform, false);
        var brt = (RectTransform)back.transform;
        brt.anchorMin = brt.anchorMax = new Vector2(0f, 1f);
        brt.pivot = new Vector2(0f, 1f);
        brt.sizeDelta = new Vector2(width, xpBarHeight);
        brt.anchoredPosition = new Vector2(left, bottom - gapBelowBar);
        var backImg = back.GetComponent<Image>();
        backImg.color = XpBack;
        backImg.raycastTarget = false;

        var fill = new GameObject("XpFill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(back.transform, false);
        xpFill = (RectTransform)fill.transform;
        xpFill.anchorMin = Vector2.zero;
        xpFill.anchorMax = new Vector2(0f, 1f);
        xpFill.offsetMin = xpFill.offsetMax = Vector2.zero;
        var fillImg = fill.GetComponent<Image>();
        fillImg.color = XpFill;
        fillImg.raycastTarget = false;

        // Text under the XP bar.
        var go = new GameObject("StatsText", typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot     = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(300f, fontSize * 2.6f);
        rt.anchoredPosition = new Vector2(left, bottom - gapBelowBar - xpBarHeight - 3f);

        label = go.GetComponent<Text>();
        label.font               = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize           = fontSize;
        label.fontStyle          = FontStyle.Bold;
        label.color              = Color.white;
        label.alignment          = TextAnchor.UpperLeft;
        label.supportRichText    = true;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow   = VerticalWrapMode.Overflow;
        label.raycastTarget      = false;

        go.GetComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
    }
}
