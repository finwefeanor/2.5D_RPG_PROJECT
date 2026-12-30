// ============================================================
//  HealthPotion.cs  -  Assets/Scripts/
//  Red flask, dropped by some enemies (Enemy.potionPrefab / potionChance)
//  or placed in a level. The player walks over it: part of his health
//  comes back at once. With full health it stays where it is.
// ============================================================
using UnityEngine;

public class HealthPotion : MonoBehaviour
{
    [Tooltip("Part of the maximum health it gives back.")]
    [Range(0f, 1f)]
    [SerializeField] private float share = 0.3f;

    [SerializeField] private AudioClip sound;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.6f;

    [Header("Look")]
    [Tooltip("The part that turns and bobs.")]
    [SerializeField] private Transform flask;
    [SerializeField] private float turnSpeed = 70f;
    [SerializeField] private float bobHeight = 0.08f;

    private float restHeight;
    private bool used;

    void Start()
    {
        if (flask != null) restHeight = flask.localPosition.y;
    }

    void Update()
    {
        if (flask == null) return;
        flask.Rotate(0f, turnSpeed * Time.deltaTime, 0f, Space.World);
        Vector3 p = flask.localPosition;
        p.y = restHeight + Mathf.Sin(Time.time * 2.5f) * bobHeight;
        flask.localPosition = p;
    }

    void OnTriggerEnter(Collider other) => TryDrink(other);

    // Standing on it when the first hit comes: drink it then.
    void OnTriggerStay(Collider other) => TryDrink(other);

    private void TryDrink(Collider other)
    {
        if (used || !other.CompareTag("Player")) return;
        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player == null || !player.Heal(Mathf.CeilToInt(player.maxHealth * share))) return;

        used = true;
        UiSound.Play(sound, volume);
        Destroy(gameObject);
    }
}
