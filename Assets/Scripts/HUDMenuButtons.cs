using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// On the HUDCanvas root. Adds touch buttons in the top-right corner, because phones have no
// Esc / Tab / K: II = pause menu, BAG = inventory, SKILLS = skill tree. They only fire GameEvents
// (rule 1); PauseMenu, InventoryUIController and SkillMenu listen. Built in code and styled like the other round
// HUD buttons (it borrows the ATTACK button's sprite).
public class HUDMenuButtons : MonoBehaviour
{
    [Tooltip("Button size in canvas units (HUD reference resolution 1920 x 1080).")]
    [SerializeField] private float size = 160f;

    [Tooltip("Centre of the right-most button, measured from the top-right corner.")]
    [SerializeField] private Vector2 margin = new Vector2(130f, 130f);

    [Tooltip("Space between the buttons.")]
    [SerializeField] private float gap = 40f;

    void Start()
    {
        Sprite sprite = null;
        var attackButton = GetComponentInChildren<AttackButtonRelay>(true);
        if (attackButton != null)
        {
            var image = attackButton.GetComponent<Image>();
            if (image != null) sprite = image.sprite;
        }

        MakeButton("PauseButton", "II", sprite, 0, GameEvents.PausePressed);
        MakeButton("BagButton", "BAG", sprite, 1, GameEvents.InventoryPressed);
        MakeButton("SkillsButton", "SKILLS", sprite, 2, GameEvents.SkillMenuPressed);
    }

    private void MakeButton(string name, string label, Sprite sprite, int slot, UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(-margin.x - slot * (size + gap), -margin.y);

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
    }
}
