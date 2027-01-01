using UnityEngine;
using System;

public static class GameEvents
{
    public static event Action<int, int> OnPlayerHealthChanged;
    public static event Action OnInventoryChanged;


    public static event Action OnPlayerDied;

    public static event Action<int> OnGoldChanged;

    public static event Action<CharacterClassDefinition> OnPlayerClassChanged;
    public static void PlayerClassChanged(CharacterClassDefinition c) => OnPlayerClassChanged?.Invoke(c);

    public static event Action OnInteractPressed;
    public static event Action OnAttackPressed;
    public static void AttackPressed() => OnAttackPressed?.Invoke();
    public static event Action OnDashPressed;                       // DASH button (HUD; Space on PC)
    public static void DashPressed() => OnDashPressed?.Invoke();
    public static event Action<PlayerDash> OnDashChanged;           // charges used / refilled, for the HUD
    public static void DashChanged(PlayerDash d) => OnDashChanged?.Invoke(d);
    public static event Action<WeaponSwitcher> OnWeaponsChanged;    // other weapons to choose from, or another one chosen
    public static void WeaponsChanged(WeaponSwitcher w) => OnWeaponsChanged?.Invoke(w);
    public static event Action<int> OnWeaponPressed;                // weapon button on the HUD, 0 = the first
    public static void WeaponPressed(int index) => OnWeaponPressed?.Invoke(index);
    public static event Action OnPlayerTeleported;                  // blink: the camera snaps instead of gliding
    public static void PlayerTeleported() => OnPlayerTeleported?.Invoke();
    public static event Action OnSkillPressed;                      // SKILL button (HUD)
    public static void SkillPressed() => OnSkillPressed?.Invoke();
    public static event Action<float> OnSkillUsed;                  // cooldown seconds, for the HUD overlay
    public static void SkillUsed(float cooldown) => OnSkillUsed?.Invoke(cooldown);
    public static void InteractPressed() => OnInteractPressed?.Invoke();

    // Touch buttons for things the keyboard does with Esc / Tab (HUDMenuButtons).
    public static event Action OnPausePressed;                      // pause button (HUD)
    public static void PausePressed() => OnPausePressed?.Invoke();
    public static event Action OnInventoryPressed;                  // bag button (HUD)
    public static void InventoryPressed() => OnInventoryPressed?.Invoke();

    public static event Action OnSkillMenuPressed;                  // skills button (HUD; K on PC)
    public static void SkillMenuPressed() => OnSkillMenuPressed?.Invoke();

    // Controls help screen (ControlsHelpMenu).
    public static event Action OnControlsHelpRequested;             // pause menu "Controls" button
    public static void ControlsHelpRequested() => OnControlsHelpRequested?.Invoke();
    public static event Action OnSettingsRequested;                 // main menu / pause menu "Settings" button
    public static void SettingsRequested() => OnSettingsRequested?.Invoke();
    public static event Action OnSettingsChanged;                   // an option in GameSettings has a new value
    public static void SettingsChanged() => OnSettingsChanged?.Invoke();
    public static event Action OnClassSelectClosed;                 // a class was picked
    public static void ClassSelectClosed() => OnClassSelectClosed?.Invoke();

    public static void GoldChanged(int gold) => OnGoldChanged?.Invoke(gold);
    public static void PlayerDied() => OnPlayerDied?.Invoke();

    public static void PlayerHealthChanged(int current, int max) => OnPlayerHealthChanged?.Invoke(current, max);
    public static void InventoryChanged() => OnInventoryChanged?.Invoke();

    public static event Action<int, int> OnPlayerArmourChanged;     // current, max (0 = wears none)
    public static void PlayerArmourChanged(int current, int max) => OnPlayerArmourChanged?.Invoke(current, max);
    public static event Action<PlayerHealth, int> OnPlayerHealed;    // potion: health points given back
    public static void PlayerHealed(PlayerHealth player, int amount) => OnPlayerHealed?.Invoke(player, amount);
    public static event Action<string> OnNotice;                    // short message on the screen (GoalGuide)
    public static void Notice(string message) => OnNotice?.Invoke(message);

    // -- Progression (Phase B) -------------------------------------------------
    // An enemy died (by anyone: the player, a summon, later a co-op partner). Every
    // PlayerProgression listens and takes the XP, so XP is shared by design. The enemy is
    // passed along so a later co-op rule can share only within range.
    public static event Action<Enemy, int> OnEnemyKilled;
    public static void EnemyKilled(Enemy enemy, int xp) => OnEnemyKilled?.Invoke(enemy, xp);

    // -- Hit feel (C3) -----------------------------------------------------------
    // Every hit on an enemy (damage 0 = a shove). CombatFeedback shows numbers / sparks /
    // the victim's hit stop; the enemy's own HitReaction does the flash and lean.
    public static event Action<EnemyDamageReport> OnEnemyDamaged;
    public static void EnemyDamaged(EnemyDamageReport report) => OnEnemyDamaged?.Invoke(report);

    // Freeze this Animator for a moment (the melee attacker's side of the hit stop).
    public static event Action<Animator, float> OnHitStop;
    public static void HitStop(Animator animator, float seconds) => OnHitStop?.Invoke(animator, seconds);

    // Camera shake, 0..1 (adds up, capped at 1). Once per swing / landing, not per enemy.
    public static event Action<float> OnCameraShake;
    public static void CameraShake(float amount) => OnCameraShake?.Invoke(amount);

    // These carry the PlayerProgression that changed, so with several players each HUD
    // can react only to its own player.
    public static event Action<PlayerProgression> OnXpChanged;
    public static void XpChanged(PlayerProgression p) => OnXpChanged?.Invoke(p);
    public static event Action<PlayerProgression> OnLevelUp;
    public static void LevelUp(PlayerProgression p) => OnLevelUp?.Invoke(p);
}
