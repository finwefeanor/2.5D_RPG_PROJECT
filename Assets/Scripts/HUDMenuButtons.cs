using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// On the HUDCanvas root. Adds touch buttons in the top-right corner, because phones have no
// Esc / Tab / K: II = pause menu, BAG = inventory, SKILLS = skill tree. They only fire GameEvents
// (rule 1); PauseMenu, InventoryUIController and SkillMenu listen. Built in code and styled like the other round
// HUD buttons (it borrows the ATTACK button's sprite).
// With touch controls off HudLayout asks for the keyboard look: smaller, with the key on it.
public class HUDMenuButtons : MonoBehaviour
{
    [Tooltip("Button size in canvas units (HUD reference resolution 1920 x 1080).")]
    [SerializeField] private float size = 160f;

    [Tooltip("Centre of the right-most button, measured from the top-right corner.")]
    [SerializeField] private Vector2 margin = new Vector2(130f, 130f);

    [Tooltip("Space between the buttons.")]
    [SerializeField] private float gap = 40f;

    [Tooltip("Size with touch controls off, 1 = as big as on the phone.")]
    [SerializeField] private float keyboardScale = 0.55f;

    private class MenuButton
    {
        public RectTransform rect;
        public TextMeshProUGUI text;
        public string label;
        public string key;
        public int slot;
    }

    private readonly List<MenuButton> buttons = new List<MenuButton>();

    // Awake: HudLayout uses the buttons in its Start.
    void Awake()
    {
        Sprite sprite = null;
        var attackButton = GetComponentInChildren<AttackButtonRelay>(true);
        if (attackButton != null)
        {
            var image = attackButton.GetComponent<Image>();
            if (image != null) sprite = image.sprite;
        }

        MakeButton("PauseButton", "II", sprite, "Esc", 0, GameEvents.PausePressed);
        MakeButton("BagButton", "BAG", sprite, "Tab", 1, GameEvents.InventoryPressed);
        MakeButton("SkillsButton", "SKILLS", sprite, "K", 2, GameEvents.SkillMenuPressed);
        SetKeyboardLook(false);
    }

    public void SetKeyboardLook(bool keyboard)
    {
        float scale = keyboard ? keyboardScale : 1f;
        foreach (MenuButton b in buttons)
        {
            b.rect.localScale = Vector3.one * scale;
            b.rect.anchoredPosition = new Vector2(-margin.x - b.slot * (size + gap), -margin.y) * scale;
            b.text.text = keyboard ? $"{b.label}\n<size=30><color=#FFE680>{b.key}</color></size>" : b.label;
        }
    }

    private void MakeButton(string name, string label, Sprite sprite, string key, int slot, UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = new Color(0f, 0f, 0f, 0.45f);

        go.GetComponent<Button>().onClick.AddListener(onClick);

        var textGO = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(go.transform, false);
        var textRt = (RectTransform)textGO.transform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        var text = textGO.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = label.Length > 4 ? 32 : 44;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;   // the click goes to the Button

        buttons.Add(new MenuButton { rect = rt, text = text, label = label, key = key, slot = slot });
    }
}
