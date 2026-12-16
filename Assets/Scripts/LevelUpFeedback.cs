// ============================================================
//  LevelUpFeedback.cs  -  Assets/Scripts/
//  Attach to the Player root.
//
//  Listens to GameEvents.OnLevelUp and, for THIS player only,
//  spawns the level-up VFX on the player and plays the sound
//  (both from the ProgressionDefinition). Decides nothing.
// ============================================================
using UnityEngine;

public class LevelUpFeedback : MonoBehaviour
{
    [Tooltip("Height above the player's feet where the effect spawns.")]
    public float vfxHeight = 0.1f;

    private PlayerProgression progression;

    void Awake() => progression = GetComponent<PlayerProgression>();

    void OnEnable()  => GameEvents.OnLevelUp += HandleLevelUp;
    void OnDisable() => GameEvents.OnLevelUp -= HandleLevelUp;

    private void HandleLevelUp(PlayerProgression who)
    {
        if (who != progression || who == null || who.Definition == null) return;
        ProgressionDefinition def = who.Definition;

        if (def.levelUpVfx != null)
        {
            GameObject vfx = Instantiate(def.levelUpVfx, transform.position + Vector3.up * vfxHeight,
                                         Quaternion.identity, transform);   // follows the player
            Destroy(vfx, def.vfxLifetime);
        }

        // Played at the camera: the top-down camera is far away, a 3D sound at the feet would be faint.
        if (def.levelUpSound != null)
        {
            Vector3 at = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(def.levelUpSound, at, def.levelUpVolume);
        }
    }
}
