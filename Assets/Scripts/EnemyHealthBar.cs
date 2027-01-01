using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class EnemyHealthBar : MonoBehaviour
{
    private Slider slider;
    private Enemy enemy;
    private Transform cam;
    private EnemyBlock block;
    private RectTransform shieldFill;   // null = no shield strength

    void Start()
    {
        slider = GetComponentInChildren<Slider>();
        enemy = GetComponentInParent<Enemy>();
        cam = Camera.main.transform;

        if (enemy != null)
            enemy.OnHealthChanged += UpdateBar;

        block = enemy != null ? enemy.GetComponent<EnemyBlock>() : null;
        if (block != null && block.HasStrength && slider != null) BuildShieldBar();
    }

    // Second, thin bar for a shield with strength (EnemyBlock).
    private void BuildShieldBar()
    {
        RectTransform health = (RectTransform)slider.transform;
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Image back = MenuUI.Image(health.parent, "ShieldBar", new Color(0f, 0f, 0f, 0.55f), middle, middle);
        back.rectTransform.sizeDelta = new Vector2(health.sizeDelta.x, 6f);
        back.rectTransform.anchoredPosition = health.anchoredPosition + new Vector2(0f, 9f);
        shieldFill = MenuUI.Image(back.transform, "Fill", new Color(0.68f, 0.78f, 0.88f), Vector2.zero, Vector2.one).rectTransform;
    }

    void UpdateBar(int current, int max)
    {
        slider.maxValue = max;
        slider.value = current;
    }

    void LateUpdate()
    {
        if (shieldFill != null) shieldFill.anchorMax = new Vector2(block.Strength01, 1f);

        // Billboard — always face the camera
        //transform.rotation = Quaternion.LookRotation(transform.position - cam.position);
        Vector3 direction = transform.position - cam.position;
        //direction.y = 0f; // strip vertical component — bar stays upright regardless of camera pitch
        direction.x = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    void OnDestroy()
    {
        if (enemy != null)
            enemy.OnHealthChanged -= UpdateBar;
    }
}
