// ============================================================
//  HudLayout.cs  -  Assets/Scripts/
//  On the HUDCanvas root. Two looks of the same HUD, chosen by
//  GameSettings.TouchControls (also while playing):
//    touch    - the layout of the prefab: stick, big round buttons
//    keyboard - no stick, ATTACK or USE; skill and dash become
//               small circles at the bottom with their key under
//               them, and still show cooldown and charges
//  Moves and hides only. What the buttons do is their own job.
// ============================================================
using TMPro;
using UnityEngine;

public class HudLayout : MonoBehaviour
{
    [Header("Keyboard look (canvas units, 1920 x 1080)")]
    [Tooltip("Size of the skill and dash circles.")]
    [SerializeField] private float barSize = 115f;
    [Tooltip("Height of their centre above the bottom edge.")]
    [SerializeField] private float barHeight = 105f;
    [Tooltip("Space between them.")]
    [SerializeField] private float barGap = 30f;

    // One button that moves, with its place in the prefab.
    private class Slot
    {
        public RectTransform rect;
        public Vector2 anchorMin, anchorMax, position;
        public Vector3 scale;
        public GameObject key;
    }

    private Slot skill;
    private Slot dash;
    private HUDMenuButtons menuButtons;
    private WeaponBarUI weaponBar;
    private GameObject[] touchOnly;

    void OnEnable() => GameEvents.OnSettingsChanged += Apply;
    void OnDisable() => GameEvents.OnSettingsChanged -= Apply;

    // Start, not Awake: VirtualJoystick must have announced itself before it gets hidden.
    void Start()
    {
        skill = MakeSlot(GetComponentInChildren<SkillButtonUI>(true), "Right mouse");
        dash = MakeSlot(GetComponentInChildren<DashButtonUI>(true), "Space");
        menuButtons = GetComponent<HUDMenuButtons>();
        weaponBar = GetComponent<WeaponBarUI>();
        touchOnly = new[]
        {
            ObjectOf(GetComponentInChildren<VirtualJoystick>(true)),
            ObjectOf(GetComponentInChildren<AttackButtonRelay>(true)),
            ObjectOf(GetComponentInChildren<InteractButtonRelay>(true)),
        };
        Apply();
    }

    private void Apply()
    {
        if (touchOnly == null) return;   // before Start
        bool touch = GameSettings.TouchControls;

        foreach (GameObject go in touchOnly)
            if (go != null) go.SetActive(touch);

        Place(skill, touch, -1);
        Place(dash, touch, 1);
        if (menuButtons != null) menuButtons.SetKeyboardLook(!touch);
        if (weaponBar != null) weaponBar.SetKeyboardLook(!touch);
    }

    // side -1 = left of the middle, 1 = right of it.
    private void Place(Slot slot, bool touch, int side)
    {
        if (slot == null) return;
        slot.key.SetActive(!touch);
        slot.rect.anchorMin = touch ? slot.anchorMin : new Vector2(0.5f, 0f);
        slot.rect.anchorMax = touch ? slot.anchorMax : new Vector2(0.5f, 0f);
        slot.rect.anchoredPosition = touch ? slot.position : new Vector2(side * (barSize + barGap) / 2f, barHeight);
        // Scaled, not resized: label, dots and overlay shrink with it.
        slot.rect.localScale = touch ? slot.scale : Vector3.one * (barSize / slot.rect.sizeDelta.x);
    }

    private static Slot MakeSlot(Component button, string keyName)
    {
        if (button == null) return null;
        var rect = (RectTransform)button.transform;
        return new Slot
        {
            rect = rect,
            anchorMin = rect.anchorMin,
            anchorMax = rect.anchorMax,
            position = rect.anchoredPosition,
            scale = rect.localScale,
            key = MakeKeyLabel(rect, keyName)
        };
    }

    private static GameObject MakeKeyLabel(RectTransform button, string keyName)
    {
        var go = new GameObject("Key", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(button, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(button.sizeDelta.x * 1.3f, 50f);
        rt.anchoredPosition = new Vector2(0f, -6f);

        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = keyName;
        text.fontSize = 38f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.9f, 0.5f);
        text.raycastTarget = false;
        return go;
    }

    private static GameObject ObjectOf(Component c) => c != null ? c.gameObject : null;
}
