using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// Spawned by PlayerAttack.FireProjectile on the ranged clip's DealAttackDamage event (Launch),
// or by an enemy archer (LaunchFrom).
// Flies straight, damages the first Enemy it touches, and is removed on anything solid.
// Damage, speed and range come from the AbilityDefinition - not from this prefab.
// An enemy's arrow is a trigger: it hits the player or a summon, flies through somebody who
// dodges at that moment, and hurts other enemies only if the archer says so.
[RequireComponent(typeof(Rigidbody))]
public class ArrowProjectile : MonoBehaviour
{
    [Tooltip("Optional effect spawned at the impact point (hit spark comes in the VFX step).")]
    [FormerlySerializedAs("explosion")]
    [SerializeField] private GameObject impactEffect;

    [Tooltip("Rotation that makes the model's tip point along the flight direction. " +
            "KayKit arrow (fbx(unity)) is modelled tip-down (-Y): use (270, 0, 0).")]
    [SerializeField] private Vector3 modelRotation = new Vector3(270f, 0f, 0f);

    [Tooltip("Optional TrailRenderer on a CHILD object of the bolt. Detached on despawn so it " +
             "fades out instead of vanishing together with the bolt.")]
    [SerializeField] private TrailRenderer trail;

    [Tooltip("Optional particle effects on CHILD objects (fireball flames, sparks). On despawn " +
            "they stop emitting, are detached, and delete themselves when the last particle dies. " +
            "Set their Simulation Space to World so the flames trail behind in flight.")]
    [SerializeField] private ParticleSystem[] particles;

    // In the air right now. EnemyBlock looks here for one that comes at it.
    public static readonly List<ArrowProjectile> InFlight = new List<ArrowProjectile>();
    public Vector3 Velocity => rb.linearVelocity;
    public int Id { get; private set; }      // counts up, later shots have a higher one
    public ICombatTarget Shooter => owner != null ? owner.CombatSelf : null;
    private static int lastId;

    private float despawnTime;   // out-of-range time, set in Launch

    private Rigidbody rb;
    private PlayerAttack owner;
    private AbilityDefinition ability;
    private int damage;
    private bool spent;   // ContinuousDynamic can report two contacts in one step

    // From an enemy archer. Copies: he may be dead and gone before the arrow lands.
    private bool fromEnemy;
    private Enemy enemyShooter;
    private float armourDamage = 1f;
    private float friendDamage;
    private AudioClip[] impactClips;
    private static readonly Color EnemyTrail = new Color(1f, 0.55f, 0.4f);

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Id = ++lastId;
    }

    void OnEnable() => InFlight.Add(this);
    void OnDisable() => InFlight.Remove(this);

    void Update()
    {
        if (!spent && Time.time >= despawnTime) Despawn();   // flew projectileRange metres
    }

    // Called once, right after Instantiate.
    public void Launch(PlayerAttack owner, AbilityDefinition ability, int damage, Vector3 direction)
    {
        this.owner = owner;
        this.ability = ability;
        this.damage = damage;

        // Face the flight direction, then turn the model so its tip leads.
        // Done here (not in Instantiate) so the prefab's model offset is never lost.
        direction = direction.normalized;
        transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(modelRotation);

        // Never collide with the shooter.
        Collider arrowCollider = GetComponentInChildren<Collider>();
        if (arrowCollider != null)
        {
            foreach (Collider ownerCollider in owner.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(arrowCollider, ownerCollider);
        }

        // Velocity uses the direction, not transform.forward: with the model offset,
        // the object's own forward axis no longer points where the arrow flies.
        float speed = Mathf.Max(0.1f, ability.projectileSpeed);
        rb.linearVelocity = direction * speed;

        // Not Destroy(gameObject, t): a timed Destroy would skip Despawn and kill the trail.
        despawnTime = Time.time + ability.projectileRange / speed;
    }

    // The same for an enemy archer.
    public void LaunchFrom(Enemy shooter, EnemyArcher archer, Vector3 direction, float range)
    {
        fromEnemy = true;
        enemyShooter = shooter;
        armourDamage = archer.armourDamage;
        friendDamage = archer.friendDamage;
        impactClips = shooter.attackHitClips;
        damage = shooter.attackDamage;
        direction = direction.normalized;
        transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(modelRotation);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.isTrigger = true;
        if (trail != null)
        {
            trail.startColor = EnemyTrail;
            trail.endColor = new Color(EnemyTrail.r, EnemyTrail.g, EnemyTrail.b, 0f);
        }

        float speed = Mathf.Max(0.1f, archer.projectileSpeed);
        rb.linearVelocity = direction * speed;
        despawnTime = Time.time + range / speed;
    }

    void OnTriggerEnter(Collider other)
    {
        if (spent || !fromEnemy || other.isTrigger) return;
        if (other.GetComponentInParent<ArrowProjectile>() != null) return;

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null)
        {
            if (enemy == enemyShooter || enemy.IsDead || friendDamage <= 0f) return;   // flies on
            enemy.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(damage * friendDamage)));
            PlayImpact();
            Despawn();
            return;
        }

        ICombatTarget target = other.GetComponentInParent<ICombatTarget>();
        if (target != null)
        {
            if (!target.TakeDamage(damage, armourDamage)) return;   // dodged: flies on
            PlayImpact();
            Despawn();
            return;
        }

        // Wall, tree, ground.
        if (impactEffect != null)
            Instantiate(impactEffect, transform.position, Quaternion.LookRotation(-rb.linearVelocity.normalized));
        Despawn();
    }

    private void PlayImpact()
    {
        AudioClip clip = AbilityDefinition.Pick(impactClips);
        if (clip == null) return;
        Vector3 ear = Camera.main != null ? Camera.main.transform.position : transform.position;   // top-down camera is far away
        AudioSource.PlayClipAtPoint(clip, ear, 0.8f);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (spent || fromEnemy) return;
        spent = true;

        Enemy enemy = collision.collider.GetComponentInParent<Enemy>();
        if (enemy != null)
        {
            ICombatTarget shooter = owner != null ? owner.CombatSelf : null;
            bool hitBody = enemy.TakeDamage(damage, ability.damageType, shooter, HitImpact.From(ability));   // shooter = who it aggros on
            if (owner != null) owner.OnProjectileHit(ability, hitBody);
        }

        // An enemy hit gets its typed spark from CombatFeedback; walls / ground get this one.
        if (impactEffect != null && enemy == null)
        {
            // Spawn at the real contact point, facing out of the surface that was hit.
            Vector3 point = transform.position;
            Quaternion facing = Quaternion.identity;
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.GetContact(0);
                point = contact.point;
                facing = Quaternion.LookRotation(contact.normal);
            }
            Instantiate(impactEffect, point, facing);
        }

        Despawn();
    }


    // The one exit for both endings (hit / out of range). The trail is detached so it
    // fades out on its own; autodestruct removes it once its last point has faded.
    private void Despawn()
    {
        spent = true;

        if (trail != null)
        {
            trail.transform.SetParent(null, true);
            trail.emitting = false;
            trail.autodestruct = true;
        }

        // Same idea for particles: let the flames already in the air burn out naturally.
        if (particles != null)
        {
            foreach (ParticleSystem ps in particles)
            {
                if (ps == null) continue;
                ps.transform.SetParent(null, true);
                var main = ps.main;
                main.stopAction = ParticleSystemStopAction.Destroy;   // removes itself when empty
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        Destroy(gameObject);
    }




}