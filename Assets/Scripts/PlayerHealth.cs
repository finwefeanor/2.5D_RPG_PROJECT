using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Player health: armour, flinch, death.
// Armour (sum of the worn items' points) is lost before health and fills up again after a while
// without a hit. A hit the armour stops completely doesn't flinch and clanks instead of hurting.
// Lives on the Player root. The hurt sound normally comes from the Hit_A clip's
// PlayHitSound Animation Event (so it matches the visible flinch); when a hit does
// NOT flinch, TakeDamage plays it directly instead - but at most once per
// flinchImmunity window, the same pace as the flinches. One random clip from
// hurtClips each time (Diablo 2 uses 5 per class, soft and hard grunts).
public class PlayerHealth : MonoBehaviour, ICombatTarget
{
    public int health = 100;
    public int maxHealth = 100;
    public AudioSource playerHitSound;
    public AudioSource playerDieSound;

    [Tooltip("Hurt grunts, one picked at random per hurt sound (never the same twice in a row), " +
             "played through playerHitSound. Empty = playerHitSound's own clip.")]
    public AudioClip[] hurtClips;

    [Tooltip("Random pitch offset per hurt sound (+/-).")]
    [Range(0f, 0.3f)]
    public float hurtPitchVariation = 0.06f;

    private float nextHurtSoundTime = 0f;   // one hurt sound per flinchImmunity window
    private int lastHurtClip = -1;
    // Health UI listens to GameEvents.OnPlayerHealthChanged (the old per-player event was unused).

    [Header("Armour")]
    [Tooltip("Seconds without a hit until the armour starts to fill up again.")]
    public float armourRefillDelay = 5f;
    [Tooltip("Seconds it takes from empty to full.")]
    public float armourRefillTime = 2f;
    [Tooltip("Hit stopped by the armour, one at random, through playerHitSound.")]
    public AudioClip[] armourClips;
    [Range(0f, 1f)]
    public float armourVolume = 0.45f;

    private float armour;          // points left; whole ones count
    private float armourRefillAt;  // Time.time
    private int shownArmour = -1;
    private int shownMaxArmour = -1;
    private int lastArmourClip = -1;

    public int MaxArmour => equipmentManager != null ? equipmentManager.GetTotalDefense() : 0;
    public int Armour => Mathf.FloorToInt(armour + 0.001f);

    [Header("Flinch (stun-lock protection)")]
    [Tooltip("After a flinch, further hits still deal damage but don't play Hit_A again for " +
             "this long. Stops a crowd from stun-locking the player. 0 = flinch on every hit.")]
    public float flinchImmunity = 1.5f;

    [Tooltip("Off = hits taken during an attack animation never interrupt it (hyper armour); " +
             "the damage still lands. On = any hit can cancel a swing.")]
    public bool flinchWhileAttacking = false;

    private float nextFlinchTime = 0f;

    [Header("Death UI")]
    private GameObject deathScreenUI; // resolved from PlayerUIRefs in Start

    private bool isDead = false;

    private float radius;   // world capsule radius - enemies measure edge to edge

    // --- ICombatTarget: what an enemy needs to chase and hit the player ---
    public Transform Root => transform;
    public float Radius => radius;
    public bool IsAlive => !isDead;
    // TakeDamage(int) below already matches the interface - it IS the implementation.

    private EquipmentManager equipmentManager;
    private PlayerAttack playerAttack;
    private PlayerController playerController;
    private PlayerDash dash;

    [SerializeField] private Animator animator;

    // Called by PlayerClass after it spawns the class's visual.
    public void SetAnimator(Animator a) => animator = a;

    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DeathHash = Animator.StringToHash("Death");
    private static readonly int isDeadHash = Animator.StringToHash("isDead");

    void Start()
    {
        equipmentManager = GetComponent<EquipmentManager>();
        playerAttack = GetComponent<PlayerAttack>();
        playerController = GetComponent<PlayerController>();
        dash = GetComponent<PlayerDash>();

        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            Vector3 s = transform.lossyScale;
            radius = capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        }

        var ui = PlayerUIRefs.Instance;
        if (ui != null) deathScreenUI = ui.deathScreenPanel;
        else Debug.LogWarning("PlayerHealth: no PlayerHealthBarCanvas in scene.", this);

        GameEvents.PlayerHealthChanged(health, maxHealth); // initial value for UI
        ShowArmour();
    }

    void Update()
    {
        if (isDead) return;
        int max = MaxArmour;
        if (armour > max) armour = max;   // something was taken off
        else if (armour < max && Time.time >= armourRefillAt)
            armour = Mathf.Min(max, armour + max * Time.deltaTime / Mathf.Max(0.01f, armourRefillTime));
        ShowArmour();
    }

    // Tells the HUD, only when a number changed.
    private void ShowArmour()
    {
        int max = MaxArmour;
        if (Armour == shownArmour && max == shownMaxArmour) return;
        shownArmour = Armour;
        shownMaxArmour = max;
        GameEvents.PlayerArmourChanged(shownArmour, shownMaxArmour);
    }

    // Takes what it can from the hit and gives back the rest. cost = armour points per point of damage.
    private int ThroughArmour(int damage, float cost)
    {
        armourRefillAt = Time.time + armourRefillDelay;
        if (Armour <= 0 || damage <= 0) return damage;
        int needed = Mathf.CeilToInt(damage * cost);
        int caught = needed <= Armour ? damage : Mathf.FloorToInt(Armour / cost);
        armour = Mathf.Max(0, Armour - needed);
        ShowArmour();
        lastArmourClip = RandomSound.Layer(playerHitSound, armourClips, armourVolume, lastArmourClip);
        return damage - caught;
    }

    public bool TakeDamage(int damage) => TakeDamage(damage, 1f);

    public bool TakeDamage(int damage, float armourDamage)
    {
        if (isDead) return false;
        if (dash != null && dash.IsInvulnerable) return false;   // dodged (dash / blink window)

        damage = ThroughArmour(damage, armourDamage);
        if (damage <= 0) return true;   // hit the armour only: no pain, no flinch

        health -= damage;
        GameEvents.PlayerHealthChanged(health, maxHealth);

        if (health <= 0)
        {
            Die();
            return true;
        }

        // Damage always lands; the FLINCH is limited, the same way Enemy limits it:
        //  - never mid-swing (unless flinchWhileAttacking), so the player can fight back,
        //  - at most once per flinchImmunity seconds, so two skeletons can't chain-stun.
        bool attacking = playerAttack != null && playerAttack.IsAttacking;
        bool jumping = playerController != null && playerController.IsAirborne;   // keep the fall
        bool canFlinch = Time.time >= nextFlinchTime && !jumping && (flinchWhileAttacking || !attacking);

        if (canFlinch && animator != null)
        {
            animator.SetTrigger(HitHash);   // Hit_A's PlayHitSound event plays the sound
            nextFlinchTime = Time.time + flinchImmunity;
            nextHurtSoundTime = nextFlinchTime;   // that sound is this window's one
        }
        else if (Time.time >= nextHurtSoundTime)
        {
            // No flinch (mid-swing, mid-jump or inside the immunity window): play the hurt
            // sound here, but only once per window - a crowd hitting a high-immunity
            // player no longer grunts on every hit.
            PlayHitSound();
            nextHurtSoundTime = Time.time + flinchImmunity;
        }
        return true;
    }

    // False = nothing to heal (full or dead): a potion stays where it is.
    public bool Heal(int amount)
    {
        if (isDead || amount <= 0 || health >= maxHealth) return false;

        int before = health;
        health = Mathf.Min(maxHealth, health + amount);
        GameEvents.PlayerHealthChanged(health, maxHealth);
        GameEvents.PlayerHealed(this, health - before);
        return true;
    }

    // Hit_A clip, flinch frame (through PlayerAnimationEventRelay). Also called by
    // TakeDamage for hits that don't flinch.
    public void PlayHitSound()
    {
        lastHurtClip = RandomSound.Play(playerHitSound, hurtClips, hurtPitchVariation, lastHurtClip);
    }

    void Die()
    {
        if (isDead) return;
        isDead = true;

        var refs = GetComponent<PlayerRefs>();
        if (refs.Controller != null) refs.Controller.enabled = false;
        if (refs.Attack != null) refs.Attack.enabled = false;

        if (animator != null)
        {
            animator.SetBool(isDeadHash, true);
            animator.SetTrigger(DeathHash);
        }

        GameEvents.PlayerDied();

        StartCoroutine(HandleDeath());
    }

    IEnumerator HandleDeath()
    {
        if (deathScreenUI != null) deathScreenUI.SetActive(true);

        if (playerDieSound != null) playerDieSound.Play();

        float waitTime = playerDieSound != null && playerDieSound.clip != null ? playerDieSound.clip.length : 6.0f;
        yield return new WaitForSecondsRealtime(waitTime);

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
