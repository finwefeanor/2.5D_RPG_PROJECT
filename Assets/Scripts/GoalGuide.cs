// ============================================================
//  GoalGuide.cs  -  Assets/Scripts/
//  On the GameManager prefab, next to MiniMap. Shows what to do:
//    - the current goal (GoalMarker) as text above the map. It comes
//      and goes with the map (M), and stays while the arrow is on
//    - option, off by default (GameSettings.GoalArrow): a gold arrow,
//      at the edge of the screen towards the goal, or above it once it
//      is in view, with the distance
//    - short messages (GameEvents.Notice): "The chest is open"
//  No goals in a scene = no text and no arrow. Builds its own UI.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class GoalGuide : MonoBehaviour
{
    [Tooltip("The arrow disappears when the player is this close (metres).")]
    [SerializeField] private float hideDistance = 4f;

    [Tooltip("Seconds a message stays.")]
    [SerializeField] private float noticeTime = 3.5f;

    // Free space to the edge of the screen for the arrow, canvas units (1920 x 1080):
    // the buttons are there.
    private const float SideEdge = 110f;
    private const float MapEdge = 310f;    // right side with the map under the small buttons
    private const float TopEdge = 190f;
    private const float BottomEdge = 210f;

    private static readonly Vector2 GoalSize = new Vector2(480f, 40f);
    private const float ScreenEdge = 20f;

    private MiniMap map;
    private RectTransform canvas;
    private GameObject goalBox;
    private Text goalText;
    private RectTransform arrow;
    private Text distanceText;
    private Text notice;
    private float noticeUntil;
    private string shownGoal;
    private bool textOn;
    private bool arrowOn;
    private float rightEdge;

    void Awake()
    {
        map = GetComponent<MiniMap>();
        BuildUI();
    }

    void OnEnable()
    {
        GameEvents.OnNotice += ShowNotice;
        GameEvents.OnSettingsChanged += Apply;
    }

    void OnDisable()
    {
        GameEvents.OnNotice -= ShowNotice;
        GameEvents.OnSettingsChanged -= Apply;
    }

    void Start() => Apply();

    private void Apply()
    {
        arrowOn = GameSettings.GoalArrow;
        textOn = GameSettings.Map || arrowOn;
        rightEdge = GameSettings.Map && !GameSettings.TouchControls ? MapEdge : SideEdge;

        // Over the middle of the map, but never out of the screen: the text is wider than the map.
        Vector2 at = map != null ? map.TopEdge : new Vector2(0f, -170f);
        at.x = Mathf.Min(at.x, -ScreenEdge - GoalSize.x * 0.5f);
        at.y += 7f + GoalSize.y * 0.5f;
        ((RectTransform)goalBox.transform).anchoredPosition = at;
    }

    private void ShowNotice(string message)
    {
        notice.text = message;
        noticeUntil = Time.time + noticeTime;
    }

    void LateUpdate()
    {
        float left = noticeUntil - Time.time;
        notice.gameObject.SetActive(left > 0f);
        Color c = notice.color;
        c.a = Mathf.Clamp01(left / 0.6f);   // fades out at the end
        notice.color = c;

        GoalMarker goal = GoalMarker.Current;
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        Camera cam = Camera.main;
        bool shown = textOn && goal != null && player != null && cam != null;
        goalBox.SetActive(shown);
        if (!shown)
        {
            arrow.gameObject.SetActive(false);
            return;
        }

        if (shownGoal != goal.Text) goalText.text = shownGoal = goal.Text;

        Vector3 way = goal.transform.position - player.transform.position;
        way.y = 0f;
        float distance = way.magnitude;
        bool pointing = arrowOn && distance > hideDistance;
        arrow.gameObject.SetActive(pointing);
        if (pointing) PlaceArrow(cam.WorldToScreenPoint(goal.Point), Mathf.RoundToInt(distance));
    }

    private void PlaceArrow(Vector3 screen, int metres)
    {
        // Screen pixels -> canvas units, measured from the middle.
        Vector2 size = canvas.rect.size;
        Vector2 at = new Vector2(screen.x / Screen.width - 0.5f, screen.y / Screen.height - 0.5f) * size;
        if (screen.z < 0f) at = -at;   // behind the camera the picture is upside down

        // The free area is not symmetrical: its own middle is where the arrow points from.
        Vector2 min = new Vector2(-size.x * 0.5f + SideEdge, -size.y * 0.5f + BottomEdge);
        Vector2 max = new Vector2(size.x * 0.5f - rightEdge, size.y * 0.5f - TopEdge);
        bool inView = screen.z > 0f && at.x > min.x && at.x < max.x && at.y > min.y && at.y < max.y;

        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 8f;
        if (inView)
        {
            arrow.anchoredPosition = at + new Vector2(0f, 40f + bob);
            arrow.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 180f);   // points down at it
        }
        else
        {
            Vector2 middle = (min + max) * 0.5f;
            Vector2 half = (max - min) * 0.5f;
            Vector2 direction = at - middle;
            if (direction.sqrMagnitude < 1f) direction = Vector2.up;
            float reach = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(direction.x)),
                                    half.y / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
            direction *= reach;
            arrow.anchoredPosition = middle + direction + direction.normalized * bob;
            arrow.GetChild(0).localRotation =
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }
        distanceText.text = metres + " m";
        ((RectTransform)distanceText.transform).anchoredPosition = new Vector2(0f, inView ? 52f : -52f);   // never between arrow and goal
    }

    // -----------------------------------------------------------------------

    private void BuildUI()
    {
        canvas = (RectTransform)MenuUI.Canvas(transform, "GoalCanvas", -1);   // under the HUD, pause menu and shop

        Image box = MenuUI.Image(canvas, "Goal", new Color(0f, 0f, 0f, 0.45f), Vector2.one, Vector2.one);
        box.raycastTarget = false;
        box.rectTransform.sizeDelta = GoalSize;
        goalBox = box.gameObject;
        goalText = MenuUI.Text(box.transform, "Text", "", 24, FontStyle.Bold, MenuUI.Gold, TextAnchor.MiddleCenter,
                               new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f));

        notice = MenuUI.Text(canvas, "Notice", "", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                             new Vector2(0.2f, 0.68f), new Vector2(0.8f, 0.78f));
        notice.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

        Vector2 centre = new Vector2(0.5f, 0.5f);
        var holder = new GameObject("Arrow", typeof(RectTransform));
        holder.transform.SetParent(canvas, false);
        arrow = (RectTransform)holder.transform;
        arrow.sizeDelta = Vector2.zero;

        Image picture = MenuUI.Image(arrow, "Picture", MenuUI.Gold, centre, centre);
        picture.sprite = UiShapes.Arrow;
        picture.raycastTarget = false;
        ((RectTransform)picture.transform).sizeDelta = new Vector2(64f, 64f);

        distanceText = MenuUI.Text(arrow, "Distance", "", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, centre, centre);
        RectTransform label = (RectTransform)distanceText.transform;
        label.sizeDelta = new Vector2(120f, 34f);
        distanceText.gameObject.AddComponent<Shadow>();
        arrow.gameObject.SetActive(false);
        goalBox.SetActive(false);
    }
}
