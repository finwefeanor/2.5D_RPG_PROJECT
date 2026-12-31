// ============================================================
//  MiniMap.cs  -  Assets/Scripts/
//  On the GameManager prefab. Small see-through map, top right:
//  the player is the arrow in the middle, up = up on the screen.
//    - floor: where one can walk (the NavMesh), drawn ONCE into a
//      texture shortly after the start
//    - walls: everything that carves the NavMesh (NavMeshObstacle)
//    - dots and diamonds: MapIcon on enemies, chest, portal, merchant
//  No second camera, so it costs next to nothing on a phone.
//  On / off: M or the settings (GameSettings.Map). Builds its own UI.
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

public class MiniMap : MonoBehaviour
{
    [SerializeField] private KeyCode key = KeyCode.M;

    [Tooltip("Metres from the player to the edge of the map. More = smaller picture, sees further.")]
    [SerializeField] private float radius = 24f;

    [Tooltip("Width in canvas units (1920 x 1080).")]
    [SerializeField] private float size = 260f;

    [Tooltip("Centre with touch controls off, from the top-right corner: under the small buttons. " +
             "The goal text stands above the map.")]
    [SerializeField] private Vector2 keyboardPlace = new Vector2(-150f, -315f);

    [Tooltip("Centre with touch controls on: left of the big buttons (SKILL and ATTACK are below them).")]
    [SerializeField] private Vector2 touchPlace = new Vector2(-760f, -185f);

    [Header("Colours - alpha = how much it covers")]
    [SerializeField] private Color background = new Color(0f, 0f, 0f, 0.3f);
    [SerializeField] private Color floor = new Color(0.85f, 0.95f, 0.8f, 0.2f);
    [SerializeField] private Color walls = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color rim = new Color(1f, 0.85f, 0.35f, 0.5f);

    private const float PixelsPerMetre = 4f;
    private const int MaxPixels = 512;
    private const float IconEdge = 0.9f;   // icons stay inside this part of the radius

    // Middle of the upper edge, from the top-right corner of the screen (GoalGuide writes above it).
    public Vector2 TopEdge => Place + new Vector2(0f, size * 0.5f);
    private Vector2 Place => GameSettings.TouchControls ? touchPlace : keyboardPlace;

    private RectTransform map;
    private RawImage ground;
    private RectTransform arrow;
    private readonly List<Image> icons = new List<Image>();
    private bool on;

    // The drawn square of the world: its lower left corner and its width in metres.
    private Vector2 corner;
    private float extent;

    void Awake() => BuildUI();

    void OnEnable() => GameEvents.OnSettingsChanged += Apply;
    void OnDisable() => GameEvents.OnSettingsChanged -= Apply;

    // Walls cut their holes into the NavMesh a moment after the start, and a sand level may still be baking.
    IEnumerator Start()
    {
        Apply();
        for (int i = 0; i < 5; i++)
        {
            yield return new WaitForSeconds(1f);
            if (DrawGround()) yield break;
        }
    }

    private void Apply()
    {
        on = GameSettings.Map;
        map.anchoredPosition = Place;
    }

    void Update()
    {
        if (key != KeyCode.None && Time.timeScale > 0f && Input.GetKeyDown(key)) GameSettings.Map = !GameSettings.Map;
    }

    void LateUpdate()
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        bool shown = on && player != null;
        if (map.gameObject.activeSelf != shown) map.gameObject.SetActive(shown);
        if (!shown) return;

        Vector3 middle = player.transform.position;
        arrow.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
        if (extent > 0f)
            ground.uvRect = new Rect((middle.x - radius - corner.x) / extent, (middle.z - radius - corner.y) / extent,
                                     2f * radius / extent, 2f * radius / extent);
        PlaceIcons(middle);
    }

    private void PlaceIcons(Vector3 middle)
    {
        int used = 0;
        foreach (MapIcon icon in MapIcon.All)
        {
            if (!icon.Visible) continue;
            Vector3 to = icon.transform.position - middle;
            Vector2 at = new Vector2(to.x, to.z) / radius;   // 1 = the edge of the map
            float distance = at.magnitude;
            if (distance > IconEdge)
            {
                if (!icon.Place) continue;
                at *= IconEdge / distance;
            }

            Image image = used < icons.Count ? icons[used] : MakeIcon();
            used++;
            image.gameObject.SetActive(true);
            image.sprite = icon.Place ? UiShapes.Diamond : UiShapes.Dot;
            image.color = icon.Color;
            image.rectTransform.sizeDelta = new Vector2(icon.Size, icon.Size);
            image.rectTransform.anchoredPosition = at * (size * 0.5f);
        }
        for (int i = used; i < icons.Count; i++) icons[i].gameObject.SetActive(false);
    }

    // -----------------------------------------------------------------------
    //  The ground, once
    // -----------------------------------------------------------------------

    // False = no NavMesh (yet). The map then shows only its icons.
    private bool DrawGround()
    {
        NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
        if (mesh.indices == null || mesh.indices.Length == 0) return false;

        Vector2 min = Flat(mesh.vertices[0]);
        Vector2 max = min;
        foreach (Vector3 v in mesh.vertices)
        {
            min = Vector2.Min(min, Flat(v));
            max = Vector2.Max(max, Flat(v));
        }

        // A free border: beyond the texture its last pixels are repeated, so they have to be empty.
        corner = min - Vector2.one * 2f;
        extent = Mathf.Max(max.x - min.x, max.y - min.y) + 4f;
        int pixels = Mathf.Min(MaxPixels, Mathf.CeilToInt(extent * PixelsPerMetre));

        var picture = new Color32[pixels * pixels];
        Color32 empty = new Color(floor.r, floor.g, floor.b, 0f);
        for (int i = 0; i < picture.Length; i++) picture[i] = empty;

        for (int i = 0; i < mesh.indices.Length; i += 3)
            Fill(picture, pixels, Flat(mesh.vertices[mesh.indices[i]]), Flat(mesh.vertices[mesh.indices[i + 1]]),
                 Flat(mesh.vertices[mesh.indices[i + 2]]), floor);

        foreach (NavMeshObstacle wall in FindObjectsByType<NavMeshObstacle>())
            if (wall.carving) FillFootprint(picture, pixels, wall);

        var texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(picture);
        texture.Apply();
        ground.texture = texture;
        ground.enabled = true;
        return true;
    }

    // The box seen from above. A round obstacle counts as the box around it.
    private void FillFootprint(Color32[] picture, int pixels, NavMeshObstacle wall)
    {
        Vector3 half = wall.shape == NavMeshObstacleShape.Capsule
            ? new Vector3(wall.radius, 0f, wall.radius)
            : wall.size * 0.5f;
        Transform t = wall.transform;
        Vector2 a = Flat(t.TransformPoint(wall.center + new Vector3(-half.x, 0f, -half.z)));
        Vector2 b = Flat(t.TransformPoint(wall.center + new Vector3(half.x, 0f, -half.z)));
        Vector2 c = Flat(t.TransformPoint(wall.center + new Vector3(half.x, 0f, half.z)));
        Vector2 d = Flat(t.TransformPoint(wall.center + new Vector3(-half.x, 0f, half.z)));
        Fill(picture, pixels, a, b, c, walls);
        Fill(picture, pixels, a, c, d, walls);
    }

    // One triangle (world metres) into the picture.
    private void Fill(Color32[] picture, int pixels, Vector2 a, Vector2 b, Vector2 c, Color32 color)
    {
        float scale = pixels / extent;
        a = (a - corner) * scale;
        b = (b - corner) * scale;
        c = (c - corner) * scale;

        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int right = Mathf.Min(pixels - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int top = Mathf.Min(pixels - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

        for (int y = bottom; y <= top; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float ab = Side(a, b, p), bc = Side(b, c, p), ca = Side(c, a, p);
                bool inside = (ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f);
                if (inside) picture[y * pixels + x] = color;
            }
        }
    }

    // Which side of the line a-b the point is on (sign).
    private static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

    private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    // -----------------------------------------------------------------------

    private void BuildUI()
    {
        Transform canvas = MenuUI.Canvas(transform, "MapCanvas", -1);   // under the HUD, pause menu and shop
        Vector2 corner11 = Vector2.one;

        Image disc = MenuUI.Image(canvas, "Map", background, corner11, corner11);
        disc.sprite = UiShapes.Circle;
        disc.raycastTarget = false;   // clicks go through to the game
        map = disc.rectTransform;
        map.sizeDelta = new Vector2(size, size);
        disc.gameObject.AddComponent<Mask>();   // cuts the ground to the circle

        var picture = new GameObject("Ground", typeof(RectTransform), typeof(RawImage));
        picture.transform.SetParent(map, false);
        MenuUI.Anchor((RectTransform)picture.transform, Vector2.zero, Vector2.one);
        ground = picture.GetComponent<RawImage>();
        ground.raycastTarget = false;
        ground.enabled = false;   // white until there is a picture

        Image edge = MenuUI.Image(map, "Rim", rim, Vector2.zero, Vector2.one);
        edge.sprite = UiShapes.Ring;
        edge.raycastTarget = false;

        Vector2 centre = new Vector2(0.5f, 0.5f);
        Image self = MenuUI.Image(map, "Player", MenuUI.Gold, centre, centre);
        self.sprite = UiShapes.Arrow;
        self.raycastTarget = false;
        arrow = self.rectTransform;
        arrow.sizeDelta = new Vector2(24f, 24f);

        map.gameObject.SetActive(false);
    }

    private Image MakeIcon()
    {
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Image image = MenuUI.Image(map, "Icon", Color.white, centre, centre);
        image.raycastTarget = false;
        arrow.SetAsLastSibling();   // the player stays on top
        icons.Add(image);
        return image;
    }
}
