// ============================================================
//  PlayerClass.cs  -  Assets/Scripts/
//  Attach to the Player root (next to PlayerRefs).
//
//  Decides WHICH class this player is:
//    1. spawns the class's visual as the Player's child
//       (replacing the one baked into the Player prefab),
//    2. hands that visual's Animator / sockets / pieces to the
//       Player-root scripts,
//    3. applies the class's stats for the current level
//       (PlayerProgression owns the level).
//
//  Runs before every other Player script's Awake (execution
//  order -100), so they all start with the right class.
//  SetClass() repeats the same steps at runtime (class-select
//  menu). One Player prefab for every class.
// ============================================================
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class PlayerClass : MonoBehaviour
{
    [SerializeField] private CharacterClassDefinition classDefinition;
 
    public CharacterClassDefinition Definition => classDefinition;
    public CharacterVisual Visual { get; private set; }

    // Level from PlayerProgression (1 when there is none, e.g. in edit mode).
    public int Level
    {
        get
        {
            PlayerProgression p = GetComponent<PlayerProgression>();
            return p != null ? p.Level : 1;
        }
    }

    // Branch of the class's skill tree that is on the skill button (0 = the class's first skill).
    public int SkillBranch { get; private set; }

    // The ONE place that says which skill this player has now (class + chosen branch + level).
    public AbilityDefinition CurrentSkill
    {
        get
        {
            if (classDefinition == null) return null;
            int level = Level;
            int branch = classDefinition.IsBranchUnlocked(SkillBranch, level) ? SkillBranch : 0;
            return classDefinition.SkillAt(branch, level);
        }
    }

    // Skill screen / loaded save: put this branch on the skill button. False = locked.
    public bool ChooseSkill(int branch)
    {
        if (classDefinition == null || !classDefinition.IsBranchUnlocked(branch, Level)) return false;
        if (branch == SkillBranch) return true;
        SkillBranch = branch;
        GameEvents.PlayerClassChanged(classDefinition);   // same announcement as an upgraded skill
        return true;
    }

    // Saves store the asset name of the branch's first skill, so reordering the tree is safe.
    public string ChosenSkillName
    {
        get
        {
            AbilityDefinition a = classDefinition != null ? classDefinition.BranchSkill(SkillBranch) : null;
            return a != null ? a.name : "";
        }
    }

    public void ChooseSkill(string abilityName)
    {
        if (classDefinition == null || string.IsNullOrEmpty(abilityName)) return;
        for (int i = 0; i < classDefinition.BranchCount; i++)
        {
            AbilityDefinition a = classDefinition.BranchSkill(i);
            if (a != null && a.name == abilityName) ChooseSkill(i);
        }
    }
 
    void Awake()
    {
        Visual = SpawnVisual(classDefinition);
        if (Visual == null)
        {
            Debug.LogError($"{name}: PlayerClass found no CharacterVisual. " +
                           "Add the component to the root of the visual prefab.", this);
            return;
        }
 
        BindVisual(Visual);
 
        if (classDefinition != null) ApplyStats(classDefinition);
        else Debug.LogWarning($"{name}: PlayerClass has no class assigned - using Player prefab values.", this);
    }
 
    void Start()
    {
        // UI subscribes in OnEnable; by Start everyone is listening.
        GameEvents.PlayerClassChanged(classDefinition);
    }
 
    // Switches class at runtime: new visual, new stats, full health.
    // Items the new class can't use are unequipped (they stay owned).
    // Meant for the class-select screen / testing, not mid-combat.
    public void SetClass(CharacterClassDefinition newClass)
    {
        if (newClass == null || newClass == classDefinition) return;
        classDefinition = newClass;
        SkillBranch = 0;   // another class, another tree
 
        // A swing on the old Animator never gets its OnStateExit - clear it.
        PlayerAttack attack = GetComponent<PlayerAttack>();
        if (attack != null) attack.ResetAttackState();

        // Summons belong to the class that cast them: a Barbarian has no skeletons.
        PlayerSummons summons = GetComponent<PlayerSummons>();
        if (summons != null) summons.DespawnAll();
 
        Visual = SpawnVisual(classDefinition);
        if (Visual == null) return;
 
        BindVisual(Visual);
        ApplyStats(classDefinition);
 
        EquipmentManager equipment = GetComponent<EquipmentManager>();
        if (equipment != null) equipment.UnequipUnusable();
 
        // Re-show weapons / head / chest pieces on the NEW model.
        CharacterVisualController visuals = GetComponent<CharacterVisualController>();
        if (visuals != null) visuals.Refresh();
 
        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null) GameEvents.PlayerHealthChanged(health.health, health.maxHealth);
 
        GameEvents.PlayerClassChanged(classDefinition);
    }
 
    // Level-up / loaded save: same class, new level. Re-applies the stats (full heal) and
    // re-announces the class so the skill button picks up an upgraded skill.
    public void RefreshStats()
    {
        if (classDefinition == null) return;
        ApplyStats(classDefinition);

        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null) GameEvents.PlayerHealthChanged(health.health, health.maxHealth);

        // Level-gated items: nothing gets LESS usable on level-up, but a loaded save might.
        EquipmentManager equipment = GetComponent<EquipmentManager>();
        if (equipment != null) equipment.UnequipUnusable();

        GameEvents.PlayerClassChanged(classDefinition);
    }

    // Replaces the current visual child with the class's own one.
    private CharacterVisual SpawnVisual(CharacterClassDefinition c)
    {
        CharacterVisual existing = GetComponentInChildren<CharacterVisual>();
        if (c == null || c.visualPrefab == null) return existing;
 
        Vector3 localPos = Vector3.zero;
        Quaternion localRot = Quaternion.identity;
        Vector3 localScale = Vector3.one;
 
        if (existing != null)
        {
            localPos   = existing.transform.localPosition;
            localRot   = existing.transform.localRotation;
            localScale = existing.transform.localScale;
 
            // Deactivate first: Destroy() only happens at the end of the frame, and
            // GetComponentInChildren<Animator>() elsewhere this frame must not find it.
            existing.gameObject.SetActive(false);
            Destroy(existing.gameObject);
        }
 
        CharacterVisual spawned = Instantiate(c.visualPrefab, transform);
        spawned.name = c.visualPrefab.name;
        spawned.transform.localPosition = localPos;
        spawned.transform.localRotation = localRot;
        spawned.transform.localScale    = localScale;
        return spawned;
    }
 
    // The ONE place that connects the visual to the Player-root scripts.
    private void BindVisual(CharacterVisual v)
    {
        PlayerController controller = GetComponent<PlayerController>();
        if (controller != null) controller.animator = v.animator;
 
        PlayerAttack attack = GetComponent<PlayerAttack>();
        if (attack != null) attack.SetAnimator(v.animator);
 
        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null) health.SetAnimator(v.animator);
 
        PlayerRefs refs = GetComponent<PlayerRefs>();
        if (refs != null) refs.SetAnimator(v.animator);
 
        CharacterVisualController visuals = GetComponent<CharacterVisualController>();
        if (visuals != null) visuals.BindVisual(v);
    }
 
    private void ApplyStats(CharacterClassDefinition c)
    {
        int level = Level;

        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.maxHealth = c.MaxHealthAt(level);
            health.health    = health.maxHealth;   // start at full (also the level-up heal)
        }
 
        PlayerAttack attack = GetComponent<PlayerAttack>();
        if (attack != null)
        {
            attack.baseAttackDamage = c.DamageAt(level);
            attack.attackSpeed      = c.attackSpeed;
        }
 
        PlayerController controller = GetComponent<PlayerController>();
        if (controller != null) controller.moveSpeed = c.moveSpeed;
 
        EquipmentManager equipment = GetComponent<EquipmentManager>();
        if (equipment != null && c.unarmedAttack != null) equipment.SetUnarmedAttack(c.unarmedAttack);
    }
}
