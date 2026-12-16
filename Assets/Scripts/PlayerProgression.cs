// ============================================================
//  PlayerProgression.cs  -  Assets/Scripts/
//  Attach to the Player root (next to PlayerRefs / PlayerClass).
//
//  The ONE place that owns this player's level and XP.
//    - Takes XP from GameEvents.OnEnemyKilled (any killer: the
//      player, a summon, later a co-op partner - XP is shared).
//    - On level-up: tells PlayerClass to re-apply the stats
//      (full heal, new damage, maybe a skill upgrade) and raises
//      GameEvents.OnLevelUp(this). Feedback (VFX / sound, HUD)
//      only listens.
//  Per player, no statics: a second (co-op) player gets its
//  own copy of this component and its own level.
// ============================================================
using UnityEngine;

public class PlayerProgression : MonoBehaviour
{
    [SerializeField] private ProgressionDefinition progression;

    [Tooltip("Gets XP for every enemy killed by anyone (shared XP, D2 party style). " +
             "Turn off for a player that should only earn XP some other way.")]
    [SerializeField] private bool takesKillXp = true;

    public ProgressionDefinition Definition => progression;
    public int Level { get; private set; } = 1;
    public int Xp { get; private set; }                 // XP inside the current level
    public int XpToNext => progression != null ? progression.XpToNext(Level) : 0;
    public bool IsMaxLevel => progression == null || Level >= progression.maxLevel;

    // 0..1 for the XP bar (1 at the level cap).
    public float Progress01 => IsMaxLevel ? 1f : (float)Xp / Mathf.Max(1, XpToNext);

    private PlayerClass playerClass;

    void Awake()
    {
        playerClass = GetComponent<PlayerClass>();
        if (progression == null)
            Debug.LogWarning($"{name}: PlayerProgression has no ProgressionDefinition - levels are off.", this);
    }

    void OnEnable()  => GameEvents.OnEnemyKilled += HandleEnemyKilled;
    void OnDisable() => GameEvents.OnEnemyKilled -= HandleEnemyKilled;

    void Start()
    {
        // UI subscribes in OnEnable: announce the starting level / XP.
        GameEvents.XpChanged(this);
    }

    private void HandleEnemyKilled(Enemy enemy, int xp)
    {
        // Later (co-op): share only within range of the enemy, or split by player count.
        if (takesKillXp) AddXp(xp);
    }

    public void AddXp(int amount)
    {
        if (amount <= 0 || IsMaxLevel) return;
        Xp += amount;

        bool leveled = false;
        while (!IsMaxLevel && Xp >= XpToNext)   // one big kill can give two levels
        {
            Xp -= XpToNext;
            Level++;
            leveled = true;
        }
        if (IsMaxLevel) Xp = 0;

        if (leveled)
        {
            if (playerClass != null) playerClass.RefreshStats();   // full heal + growth + skill upgrade
            Debug.Log($"{name}: level {Level}");
            GameEvents.LevelUp(this);
        }
        GameEvents.XpChanged(this);
    }

    // Loading a save / New Game. No level-up feedback, just the new state.
    public void SetProgress(int level, int xp)
    {
        int cap = progression != null ? progression.maxLevel : 1;
        Level = Mathf.Clamp(level, 1, Mathf.Max(1, cap));
        Xp = IsMaxLevel ? 0 : Mathf.Clamp(xp, 0, Mathf.Max(0, XpToNext - 1));
        if (playerClass != null) playerClass.RefreshStats();
        GameEvents.XpChanged(this);
    }

#if UNITY_EDITOR
    // Testing: right-click the component in Play mode.
    [ContextMenu("Give 100 XP")]
    private void GiveTestXp() => AddXp(100);

    [ContextMenu("Level up")]
    private void TestLevelUp() => AddXp(Mathf.Max(1, XpToNext - Xp));
#endif
}
