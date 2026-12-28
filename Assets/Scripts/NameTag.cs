// ============================================================
//  NameTag.cs  -  Assets/Scripts/
//  Title floating above a character ("Merchant"). Put it on the
//  character's root. Builds its text in code, sits just above
//  the highest renderer and always faces the camera.
// ============================================================
using TMPro;
using UnityEngine;

public class NameTag : MonoBehaviour
{
    public string title = "Merchant";
    public Color color = new Color(1f, 0.85f, 0.35f);

    [Tooltip("Text size in the world. 5 = letters about 0.35 m high.")]
    public float fontSize = 5f;

    [Tooltip("Metres between the top of the model and the text.")]
    public float gap = 0.35f;

    private Transform tag3D;
    private Material outlined;

    void Start()
    {
        float top = transform.position.y + 2f;
        bool found = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))) continue;
            top = found ? Mathf.Max(top, r.bounds.max.y) : r.bounds.max.y;
            found = true;
        }

        // Child of the root, so it moves along; LateUpdate undoes the turning.
        GameObject go = new GameObject(title + " (name tag)");
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        tag3D = go.transform;   // after AddComponent: TMP swaps the Transform for a RectTransform
        tag3D.SetParent(transform, false);
        tag3D.position = new Vector3(transform.position.x, top + gap, transform.position.z);

        text.rectTransform.sizeDelta = new Vector2(8f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = fontSize;
        text.color = color;
        text.text = title;

        // Dark outline, so it reads on sand as well as on dark stone (like the damage numbers).
        if (text.font != null)
        {
            outlined = new Material(text.font.material) { name = "NameTag (outline)" };
            outlined.EnableKeyword("OUTLINE_ON");
            outlined.SetFloat("_OutlineWidth", 0.25f);
            outlined.SetColor("_OutlineColor", Color.black);
            ShaderUtilities.UpdateShaderRatios(outlined);
            text.fontSharedMaterial = outlined;
        }
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (tag3D != null && cam != null) tag3D.rotation = cam.transform.rotation;
    }

    void OnDestroy()
    {
        if (outlined != null) Destroy(outlined);
    }
}
