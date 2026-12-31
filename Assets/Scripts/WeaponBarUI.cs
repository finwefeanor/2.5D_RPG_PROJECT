// ============================================================
//  WeaponBarUI.cs  -  Assets/Scripts/
//  On the HUDCanvas root. One round button per weapon the player can
//  use, at the bottom of the screen; the held one is gold. Click / tap
//  = switch. Hidden with fewer than two weapons.
//  Shows and asks only: WeaponSwitcher on the Player decides.
//  HudLayout picks the look: touch, or smaller with the key below it.
// ============================================================
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponBarUI : MonoBehaviour
{
    [SerializeField] private float gap = 12f;

    [Header("Touch look (canvas units, 1920 x 1080)")]
    [SerializeField] private float touchSize = 105f;
    [Tooltip("Middle of the bar, from the bottom middle of the screen.")]
    [SerializeField] private Vector2 touchPlace = new Vector2(-110f, 80f);

    [Header("Keyboard look")]
    [SerializeField] private float keyboardSize = 80f;
    [Tooltip("RIGHT end of the bar, from the bottom middle: it grows away from the skill circle.")]
    [SerializeField] private Vector2 keyboardPlace = new Vector2(-175f, 105f);

    private static readonly Color Resting = new Color(0.22f, 0.2f, 0.18f, 0.75f);
    private static readonly Color Held = new Color(0.85f, 0.65f, 0.2f, 0.9f);

    private class Slot
    {
        public RectTransform rect;
        public Image back;
        public Image icon;
        public GameObject key;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private int shown;
    private bool keyboard;

    void OnEnable() => GameEvents.OnWeaponsChanged += Redraw;
    void OnDisable() => GameEvents.OnWeaponsChanged -= Redraw;

    public void SetKeyboardLook(bool on)
    {
        keyboard = on;
        Arrange();
    }

    private void Redraw(WeaponSwitcher switcher)
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player != null && switcher.gameObject != player.gameObject) return;   // co-op: only our player

        shown = switcher.Weapons.Count > 1 ? switcher.Weapons.Count : 0;
        while (slots.Count < shown) slots.Add(MakeSlot(slots.Count));
        for (int i = 0; i < shown; i++)
        {
            ItemData item = switcher.Weapons[i];
            slots[i].icon.sprite = item.icon;
            slots[i].icon.enabled = item.icon != null;
            slots[i].back.color = item == switcher.Chosen ? Held : Resting;
        }
        Arrange();
    }

    private void Arrange()
    {
        float size = keyboard ? keyboardSize : touchSize;
        float width = shown * size + (shown - 1) * gap;
        float left = keyboard ? keyboardPlace.x - width : touchPlace.x - width * 0.5f;
        float height = keyboard ? keyboardPlace.y : touchPlace.y;

        for (int i = 0; i < slots.Count; i++)
        {
            slots[i].rect.gameObject.SetActive(i < shown);
            slots[i].rect.sizeDelta = new Vector2(size, size);
            slots[i].rect.anchoredPosition = new Vector2(left + size * 0.5f + i * (size + gap), height);
            slots[i].key.SetActive(keyboard);
        }
    }

    private Slot MakeSlot(int index)
    {
        Vector2 bottom = new Vector2(0.5f, 0f);
        Image back = MenuUI.Image(transform, "Weapon" + (index + 1), Resting, bottom, bottom);
        back.sprite = UiShapes.Circle;
        back.gameObject.AddComponent<Button>().onClick.AddListener(() => GameEvents.WeaponPressed(index));

        Image icon = MenuUI.Image(back.transform, "Icon", Color.white, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.88f));
        icon.preserveAspect = true;
        icon.raycastTarget = false;   // the click goes to the Button

        var go = new GameObject("Key", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(back.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = bottom;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(80f, 34f);
        rt.anchoredPosition = new Vector2(0f, -4f);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = (index + 1).ToString();
        text.fontSize = 24f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.9f, 0.5f);
        text.raycastTarget = false;

        return new Slot { rect = back.rectTransform, back = back, icon = icon, key = go };
    }
}
