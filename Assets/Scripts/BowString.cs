// ============================================================
//  BowString.cs  -  Assets/Scripts/
//  On the Bow prefab: pulls the string back (the model's blend shape
//  "Draw") and shows an arrow on it. Who holds the bow says how far:
//  EnemyArcher, or CharacterVisualController for the player.
//  Visual only.
// ============================================================
using UnityEngine;

public class BowString : MonoBehaviour
{
    public SkinnedMeshRenderer bow;
    [Tooltip("Arrow on the string, hidden while the string is not pulled.")]
    public Transform arrow;
    [Tooltip("Metres the string moves back when it is fully drawn.")]
    public float drawLength = 0.5f;
    [Tooltip("The way the arrow flies, in the bow's own axes.")]
    public Vector3 forward = Vector3.left;

    private float pull;        // 0 = loose, 1 = fully drawn
    private Vector3 arrowRest; // on the loose string

    void Awake()
    {
        if (arrow != null) arrowRest = arrow.localPosition;
        Apply(true);
    }

    public void Draw(float amount)
    {
        pull = Mathf.Clamp01(amount);
        Apply(pull <= 0.02f);
    }

    // The shot: string back, the arrow is gone.
    public void Release()
    {
        pull = 0f;
        Apply(true);
    }

    // Put down without a shot.
    public void Relax() => Release();

    private void Apply(bool hideArrow)
    {
        if (bow != null && bow.sharedMesh != null && bow.sharedMesh.blendShapeCount > 0)
            bow.SetBlendShapeWeight(0, pull * 100f);
        if (arrow == null) return;
        if (arrow.gameObject.activeSelf == hideArrow) arrow.gameObject.SetActive(!hideArrow);
        arrow.localPosition = arrowRest - forward * (pull * drawLength);
    }
}
