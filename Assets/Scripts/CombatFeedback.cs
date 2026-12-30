// ============================================================
//  CombatFeedback.cs  -  Assets/Scripts/
//  Attach to the GameManager prefab (one per scene).
//
//  The ONE place that shows hits on screen (C3):
//    - damage numbers  (GameEvents.OnEnemyDamaged), healing in green (OnPlayerHealed)
//    - hit sparks by damage type
//    - hit stop: freezes an Animator for a moment (the victim on
//      every hit; the melee attacker through GameEvents.OnHitStop).
//      Per Animator, NOT Time.timeScale - menus own timeScale, and
//      with co-op later one player's hit must not freeze the other.
//    - frozen enemies: the same freeze, held as long as
//      Enemy.IsFrozen, plus the ice (FrozenLook)
//  The flash and the lean are on the enemy itself (HitReaction);
//  camera shake is on the camera (GameEvents.OnCameraShake).
//  The look comes from a HitFeedbackDefinition asset.
// ============================================================
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CombatFeedback : MonoBehaviour
{
    public HitFeedbackDefinition definition;

    [Tooltip("Damage numbers kept ready. When all are in use, the oldest is reused.")]
    public int poolSize = 24;

    // --- Hit stop ---
    private class Freeze
    {
        public float speedBefore;
        public float until;
        public Enemy ice;      // set = also held until this enemy is no longer frozen
    }
    private readonly Dictionary<Animator, Freeze> frozen = new Dictionary<Animator, Freeze>();
    private readonly List<Animator> releaseList = new List<Animator>();

    // --- Damage numbers ---
    private class Number
    {
        public RectTransform rect;
        public TextMeshProUGUI text;
        public Vector3 world;      // anchor point above the enemy
        public float age;
        public float alpha;        // full opacity for this number
        public bool active;
    }
    private Number[] numbers;
    private Material numberMaterial;
    private Camera cam;

    // --- Stun stars: one per stunned enemy ---
    private readonly Dictionary<Enemy, GameObject> stunEffects = new Dictionary<Enemy, GameObject>();
    private readonly List<Enemy> stunOver = new List<Enemy>();

    void Awake()
    {
        BuildNumberCanvas();
    }

    void OnEnable()
    {
        GameEvents.OnEnemyDamaged += HandleEnemyDamaged;
        GameEvents.OnHitStop += FreezeAnimator;
        GameEvents.OnPlayerHealed += HandleHealed;
    }

    void OnDisable()
    {
        GameEvents.OnEnemyDamaged -= HandleEnemyDamaged;
        GameEvents.OnHitStop -= FreezeAnimator;
        GameEvents.OnPlayerHealed -= HandleHealed;
        ReleaseAll();
    }

    void OnDestroy()
    {
        if (numberMaterial != null) Destroy(numberMaterial);
    }

    private void HandleEnemyDamaged(EnemyDamageReport r)
    {
        if (r.enemy == null || definition == null) return;

        Enemy e = r.enemy;
        float height = e.BodyHeight > 0f ? e.BodyHeight : 2f;

        // Spark at chest height on the side the hit came from.
        GameObject sparkPrefab = r.blocked && definition.blockSpark != null ? definition.blockSpark : definition.SparkFor(r.type);
        if (sparkPrefab != null)
        {
            Vector3 point = e.transform.position + Vector3.up * (height * 0.6f) - r.pushDirection * e.BodyRadius;
            Vector3 facing = -r.pushDirection + Vector3.up * 0.3f;   // sparks fly back toward the attacker
            GameObject spark = Instantiate(sparkPrefab, point, Quaternion.LookRotation(facing));
            Destroy(spark, definition.sparkLifetime);
        }

        if (r.damage > 0 || r.blocked) SpawnNumber(e.transform.position + Vector3.up * (height + 0.2f), r);

        if (e.animator != null) FreezeAnimator(e.animator, r.impact.hitStop);

        // A real stun / freeze, after the enemy's resistance (the Boss shrugs most of it off).
        float keep = 1f - Mathf.Clamp01(e.knockbackResist);
        float freeze = r.impact.freeze * keep;
        if (!r.killed && freeze > 0f)
        {
            HoldWhileFrozen(e);
            if (freeze >= definition.minStunShown) FrozenLook.Show(e, definition);
        }

        float stun = Mathf.Max(r.impact.stun * keep, r.stagger);   // a stagger is not softened
        if (!r.killed && definition.stunVfx != null && stun >= definition.minStunShown && !stunEffects.ContainsKey(e))
            stunEffects[e] = Instantiate(definition.stunVfx, e.transform.position + Vector3.up * (height + 0.15f),
                                         Quaternion.identity, e.transform);
    }

    private void UpdateStunEffects()
    {
        if (stunEffects.Count == 0) return;
        stunOver.Clear();
        foreach (KeyValuePair<Enemy, GameObject> kv in stunEffects)
            if (kv.Key == null || kv.Key.IsDead || !kv.Key.IsStunned) stunOver.Add(kv.Key);

        foreach (Enemy e in stunOver)
        {
            if (stunEffects[e] != null) Destroy(stunEffects[e]);
            stunEffects.Remove(e);
        }
    }

    // ---------------------------------------------------------------------
    // Hit stop
    // ---------------------------------------------------------------------

    public void FreezeAnimator(Animator a, float seconds)
    {
        if (a == null || seconds <= 0f) return;
        float cap = definition != null ? definition.maxHitStop : 0.15f;
        float until = Time.time + Mathf.Min(seconds, cap);

        if (frozen.TryGetValue(a, out Freeze f))
        {
            f.until = Mathf.Max(f.until, until);   // already frozen: extend, keep the first speed
            return;
        }
        frozen[a] = new Freeze { speedBefore = a.speed, until = until };
        a.speed = 0f;
    }

    // Enemy decides how long (IsFrozen). A dead enemy is not frozen, so it can fall.
    private void HoldWhileFrozen(Enemy e)
    {
        Animator a = e.animator;
        if (a == null) return;
        if (!frozen.TryGetValue(a, out Freeze f))
        {
            f = new Freeze { speedBefore = a.speed, until = Time.time };
            frozen[a] = f;
            a.speed = 0f;
        }
        f.ice = e;
    }

    private void UpdateFreezes()
    {
        if (frozen.Count == 0) return;
        releaseList.Clear();
        foreach (KeyValuePair<Animator, Freeze> kv in frozen)
        {
            bool inIce = kv.Value.ice != null && kv.Value.ice.IsFrozen;
            if (kv.Key == null || (Time.time >= kv.Value.until && !inIce)) releaseList.Add(kv.Key);
        }

        foreach (Animator a in releaseList)
        {
            if (a != null) a.speed = frozen[a].speedBefore;
            frozen.Remove(a);
        }
    }

    private void ReleaseAll()
    {
        foreach (KeyValuePair<Animator, Freeze> kv in frozen)
            if (kv.Key != null) kv.Key.speed = kv.Value.speedBefore;
        frozen.Clear();
    }

    // ---------------------------------------------------------------------
    // Damage numbers
    // ---------------------------------------------------------------------

    private void BuildNumberCanvas()
    {
        GameObject canvasObject = new GameObject("DamageNumbers", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;   // under the HUD buttons (0) and the shop (10)

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();   // same scaling as the HUD
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        TMP_FontAsset font = definition != null && definition.numberFont != null
            ? definition.numberFont : TMP_Settings.defaultFontAsset;
        if (font != null && font.material != null)
        {
            // One shared outlined material for all numbers (colour comes per number from vertex colour).
            numberMaterial = new Material(font.material) { name = "DamageNumber (outline)" };
            numberMaterial.EnableKeyword("OUTLINE_ON");
            numberMaterial.SetFloat("_OutlineWidth", definition != null ? definition.outlineWidth : 0.25f);
            numberMaterial.SetColor("_OutlineColor", Color.black);
            ShaderUtilities.UpdateShaderRatios(numberMaterial);
        }

        numbers = new Number[Mathf.Max(1, poolSize)];
        for (int i = 0; i < numbers.Length; i++)
        {
            GameObject go = new GameObject("Number", typeof(RectTransform));
            go.transform.SetParent(canvasObject.transform, false);
            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            if (numberMaterial != null) text.fontSharedMaterial = numberMaterial;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(300f, 100f);
            go.SetActive(false);
            numbers[i] = new Number { rect = rect, text = text };
        }
    }

    private void SpawnNumber(Vector3 world, EnemyDamageReport r)
    {
        float scale = r.byPlayer ? 1f : definition.otherSourceScale;
        ShowNumber(world,
                   r.blocked && r.damage <= 0 ? "Block" : r.damage.ToString(),
                   (r.impact.IsHeavy ? definition.heavyNumberSize : definition.numberSize) * scale,
                   r.blocked ? definition.blockColor : definition.ColorFor(r.type),
                   r.byPlayer ? 1f : Mathf.Lerp(0.6f, 1f, definition.otherSourceScale));
    }

    private void HandleHealed(PlayerHealth player, int amount)
    {
        if (definition == null) return;
        ShowNumber(player.transform.position + Vector3.up * 2.3f, "+" + amount, definition.heavyNumberSize, HealColor, 1f);
    }

    private static readonly Color HealColor = new Color(0.45f, 1f, 0.45f);

    private void ShowNumber(Vector3 world, string content, float size, Color color, float alpha)
    {
        if (numbers == null) return;

        // A free one, else the oldest.
        Number n = null;
        foreach (Number candidate in numbers)
        {
            if (!candidate.active) { n = candidate; break; }
            if (n == null || candidate.age > n.age) n = candidate;
        }

        float jitter = definition.numberJitter;
        n.world = world + new Vector3(Random.Range(-jitter, jitter), 0f, Random.Range(-jitter, jitter) * 0.5f);
        n.age = 0f;
        n.active = true;

        n.alpha = alpha;
        n.text.text = content;
        n.text.fontSize = size;
        n.text.color = color;
        n.text.alpha = n.alpha;
        n.rect.gameObject.SetActive(true);
        n.rect.SetAsLastSibling();   // newest on top
        PlaceNumber(n, 0f);
    }

    void Update()
    {
        UpdateFreezes();
        UpdateStunEffects();
        UpdateNumbers();
    }

    private void UpdateNumbers()
    {
        if (numbers == null || definition == null) return;
        float life = Mathf.Max(0.05f, definition.numberLifetime);

        foreach (Number n in numbers)
        {
            if (!n.active) continue;
            n.age += Time.deltaTime;   // scaled: numbers pause with the game
            float t = n.age / life;
            if (t >= 1f)
            {
                n.active = false;
                n.rect.gameObject.SetActive(false);
                continue;
            }
            PlaceNumber(n, t);
        }
    }

    // Rise with ease-out, pop in, fade over the last 40%.
    private void PlaceNumber(Number n, float t)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float rise = definition.numberRise * (1f - (1f - t) * (1f - t));
        Vector3 screen = cam.WorldToScreenPoint(n.world + Vector3.up * rise);
        bool visible = screen.z > 0f;
        n.text.enabled = visible;
        if (!visible) return;

        n.rect.position = new Vector3(screen.x, screen.y, 0f);
        float pop = t < 0.15f ? Mathf.Lerp(1.5f, 1f, t / 0.15f) : 1f;
        n.rect.localScale = new Vector3(pop, pop, 1f);
        n.text.alpha = n.alpha * (t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f);
    }
}
