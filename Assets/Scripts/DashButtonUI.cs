using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// On the HUDCanvas DashButton (the old JUMP button). UI only:
//  - finger DOWN raises GameEvents.DashPressed (the canvas never references the Player, rule 1),
//  - shows the charges as small dots under the label,
//  - a dark radial overlay unwinds while the next charge refills; the button dims at 0 charges.
// Builds its overlay and dots in code (nothing to wire). Subscribes in OnEnable; the player's
// PlayerDash announces itself in Start (GameEvents.DashChanged).
public class DashButtonUI : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] private float dotSize = 16f;
    [SerializeField] private float dotGap = 8f;

    private static readonly Color DotFull = new Color(1f, 0.9f, 0.5f, 1f);
    private static readonly Color DotEmpty = new Color(1f, 1f, 1f, 0.2f);

    private PlayerDash dash;
    private Image overlay;
    private RectTransform dotRow;
    private Image[] dots = new Image[0];
    private CanvasGroup group;

    void Awake() => BuildUI();

    void OnEnable()  => GameEvents.OnDashChanged += HandleDashChanged;
    void OnDisable() => GameEvents.OnDashChanged -= HandleDashChanged;

    public void OnPointerDown(PointerEventData eventData) => GameEvents.DashPressed();

    private void HandleDashChanged(PlayerDash d)
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player != null && d.gameObject != player.gameObject) return;   // co-op: only our player
        dash = d;
        RebuildDots(d.MaxCharges);
        Redraw();
    }

    void Update()
    {
        if (dash != null && dash.Charges < dash.MaxCharges) Redraw();   // the refill overlay moves
    }

    private void Redraw()
    {
        if (dash == null) return;
        int max = dash.MaxCharges;
        group.alpha = max == 0 ? 0f : (dash.Charges > 0 ? 1f : 0.5f);
        group.blocksRaycasts = max > 0;
        overlay.fillAmount = dash.Charges >= max ? 0f : 1f - dash.Recharge01;
        for (int i = 0; i < dots.Length; i++)
            dots[i].color = i < dash.Charges ? DotFull : DotEmpty;
    }

    private void BuildUI()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        // Radial overlay with the button's own sprite (Filled needs a sprite).
        Image bg = GetComponent<Image>();
        var go = new GameObject("RechargeOverlay", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        go.transform.SetSiblingIndex(0);   // under the label
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        overlay = go.GetComponent<Image>();
        overlay.sprite = bg != null ? bg.sprite : null;
        overlay.type = Image.Type.Filled;
        overlay.fillMethod = Image.FillMethod.Radial360;
        overlay.fillOrigin = (int)Image.Origin360.Top;
        overlay.fillClockwise = false;
        overlay.color = new Color(0f, 0f, 0f, 0.55f);
        overlay.fillAmount = 0f;
        overlay.raycastTarget = false;

        var row = new GameObject("ChargeDots", typeof(RectTransform));
        row.transform.SetParent(transform, false);
        dotRow = (RectTransform)row.transform;
        dotRow.anchorMin = dotRow.anchorMax = new Vector2(0.5f, 0.22f);
        dotRow.sizeDelta = new Vector2(200f, dotSize);
    }

    private void RebuildDots(int count)
    {
        if (dots.Length == count) return;
        foreach (Image d in dots) if (d != null) Destroy(d.gameObject);
        dots = new Image[count];
        float width = count * dotSize + (count - 1) * dotGap;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Dot" + i, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(dotRow, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(dotSize, dotSize);
            rt.anchoredPosition = new Vector2(-width / 2f + dotSize / 2f + i * (dotSize + dotGap), 0f);
            dots[i] = go.GetComponent<Image>();
            dots[i].sprite = overlay.sprite;   // round, like the button
            dots[i].raycastTarget = false;
        }
    }
}
