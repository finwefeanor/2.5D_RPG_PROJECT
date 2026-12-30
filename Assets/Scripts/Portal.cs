// ============================================================
//  Portal.cs  -  Assets/Scripts/
//  On the Portal prefab. The player walks in -> the game is saved
//  and the target scene loads. The save is what carries class,
//  level, gold and items over: the next scene loads it at start,
//  the same way Continue does.
//
//  The trigger is on the prefab root. Per scene only Target Scene
//  has to be set; that scene must be ticked in File -> Build Profiles.
// ============================================================
using UnityEngine;
using UnityEngine.SceneManagement;

public class Portal : MonoBehaviour
{
    [Tooltip("Exact name of the scene to load. It must be ticked in File -> Build Profiles.")]
    [SerializeField] private string targetScene = "newTestingScene";

    [Header("Look")]
    [Tooltip("The glowing cubes in the gate. They turn all the time.")]
    [SerializeField] private Transform spinner;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float spinSpeed = 70f;

    // A player who starts the scene inside the portal must step out and in again.
    private const float ArmDelay = 1f;

    private bool isLoading;

    void Update()
    {
        if (spinner != null) spinner.Rotate(0f, 0f, -spinSpeed * Time.deltaTime);
    }

    void OnTriggerEnter(Collider other)
    {
        if (isLoading || Time.timeSinceLevelLoad < ArmDelay || !other.CompareTag("Player")) return;

        if (!Application.CanStreamedLevelBeLoaded(targetScene))
        {
            Debug.LogError($"Portal: scene '{targetScene}' is not in the build. Tick it in File -> Build Profiles, " +
                           "or change Target Scene on this portal.", this);
            return;
        }

        isLoading = true;   // the player has more than one collider
        SaveSystem.Save(GameManager.Instance != null ? GameManager.Instance.Player : null, targetScene);
        SceneManager.LoadScene(targetScene);
    }
}
