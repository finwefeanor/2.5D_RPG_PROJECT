# 2.5D RPG Project - Developer Guide

A top-down 3D action RPG for Android, built in **Unity 6.5 (6000.5.8f1)** with **KayKit** skeleton
models and animations. Branch: `upgrade/unity6`.

This document explains how the code is organised, why it is organised that way, and how each
system works. Read sections 1-4 once; after that, use it as a reference.

> Written against commit `16dbb0b` + the next-phase patch (damage types, aggro on damage, controls
> screen, touch pause / bag buttons, canvas scaling).
> When the code and this guide disagree, the code wins - fix the guide in the same commit.

---

## Contents

1. [Quick start](#1-quick-start)
2. [Folder layout](#2-folder-layout)
3. [The five architecture rules](#3-the-five-architecture-rules)
4. [Startup order - what runs when](#4-startup-order---what-runs-when)
5. [The Player](#5-the-player)
6. [Classes (Mage / Barbarian / Rogue)](#6-classes-mage--barbarian--rogue)
7. [Combat - abilities, combos, animation events](#7-combat---abilities-combos-animation-events)
8. [Enemies](#8-enemies)
9. [Items, inventory, equipment, shop, saving](#9-items-inventory-equipment-shop-saving)
10. [UI](#10-ui)
11. [Input, camera, mobile controls](#11-input-camera-mobile-controls)
12. [Data assets (current values)](#12-data-assets-current-values)
13. [Editor tools](#13-editor-tools)
14. [How do I... (recipes)](#14-how-do-i-recipes)
15. [Working with patches](#15-working-with-patches)
16. [Known issues and legacy code](#16-known-issues-and-legacy-code)
17. [Roadmap](#17-roadmap)
18. [Script index (A-Z)](#18-script-index-a-z)
19. [Environment: sand ground, sand shader, trails](#19-environment-sand-ground-sand-shader-trails)
20. [Progression (Phase B): XP, levels, saves, skill upgrades](#20-progression-phase-b-xp-levels-saves-skill-upgrades)
21. [Phase C - feel: movement and dash](#21-phase-c---feel-movement-and-dash)

---

## 1. Quick start

| | |
|---|---|
| Unity | 6.5 - `6000.5.8f1` |
| Render pipeline | URP, **Forward+** renderer (no per-object light limit), GlobalVolume prefab |
| Main test scene | `Assets/Scenes/newTestingScene.unity` |
| Target | Android (also builds for Linux / Windows Mono for testing) |
| Orientation (Android / iOS) | Auto Rotation, **landscape only** (both sides; portrait off), so the game starts in landscape even when the phone is held upright. Desktop builds are unaffected |
| Input | Old Input Manager (`Input.GetKeyDown`, `Input.GetAxisRaw`) + on-screen joystick / buttons |

**Controls (keyboard)**

| Key | Action | Handled by |
|---|---|---|
| WASD / arrows | Move | `PlayerController` |
| Caps Lock | Toggle walk / run (starts in run) | `PlayerController` |
| Space | Dash (Mage: blink) | `PlayerDash` |
| Left mouse | Attack the clicked enemy - too far: walk to it first (21.4) - else toward the cursor (press again mid-swing = combo). Ignored over UI and on phones | `PlayerAttack` |
| J | Attack with auto-aim: the nearest enemy in the cone (21.4) | `PlayerAttack` |
| Right mouse / Q | Class skill (cooldown). Same aim rules: mouse = clicked enemy / point, Q = auto | `PlayerAttack.TrySkill` |
| Shift (hold) | Stand still: attack without walking while a move key is held | `PlayerAttack.StandStill` |
| E | Open / close shop (near the merchant) | `ShopKeeperInteraction` |
| K | Open / close the skill screen (21.7) | `SkillMenu` |
| F1 / F2 / F3 / F4 | Put row 1 / 2 / 3 / 4 of the skill screen on the skill button, without opening it | `SkillMenu.rowKeys` |
| 1 - 6 | Switch to that weapon (21.12) | `WeaponSwitcher` |
| X | Back to the last weapon | `WeaponSwitcher` |
| Tab | Open / close inventory | `InventoryUIController` |
| M | Map and goal text on / off | `MiniMap` |
| Esc | Pause menu. Closes the how-to-play, settings or skill screen first when one is open | `PauseMenu` |
| C | Re-open the class picker (editor + development builds only) | `ClassSelectMenu` |

**Controls (touch)**: `VirtualJoystick` (move; tilt = speed), ATTACK, SKILL, DASH and USE buttons, weapon circles, plus
**II** (pause), **BAG** (inventory) and **SKILLS** in the top-right corner - all on `HUDCanvas`. Tapping an enemy
walks to it and attacks (21.4). On by default on phones, off on a PC; Settings -> Touch controls changes it (21.10).

**How to play screen**: shown once, the first time a class is picked (`ControlsHelpMenu`, PlayerPrefs key
`HowToPlaySeen`), and any time from the main menu or the pause menu. Right-click the component -> *Reset Seen Flag*
to see it on the next start again.

**Building a scene from scratch**: `RPG Scene Builder -> Build MVP Scene` (flat field, 4 enemies, light to run) or
`Build Village Scene` (greybox village, 7 enemies). Both ask whether to make a new scene file or add to the open one,
and leave a scene that is ready for Play: core prefabs, light, camera, bloom, ground and a baked NavMesh. To use the new
scene in a build, add it in File -> Build Profiles. The main menu (scene `MainMenu`, first in the build) starts the scene
named in **Game Scene** on `MainMenu.prefab`; now `Scene_Level1`. Pressing Play in a game scene skips the menu.

---

## 2. Folder layout

```
Assets/
  Scripts/            runtime code (all MonoBehaviours, ScriptableObjects, static classes)
  Editor/             editor-only tools (menu items, builders, AttackEventTool, ClipMuscleEditWindow)
  Data_Abilities/     AbilityDefinition assets   (Unarmed_Punch, Attack_1H_Slice, ...)
  Data_Classes/       CharacterClassDefinition assets (Class_Mage, Class_Barbarian, Class_Rogue),
                      Progression_Default (XP curve, level cap, level-up VFX + sound)
  Data_Items/         ItemData assets            (Axe, Blade, Shield, Hat_For_Mage, ...)
  Data_BodyParts/     BodyPartSet assets: parts of one KayKit character another one wears (21.13)
  Animators/          MageAnimationController (shared by ALL player visuals) + LegsMask (Avatar Mask),
                      EnemyAnimationController (+ EnemyRunnerAnimationController override),
                      SummonAnimationController (Mage's summoned skeletons),
                      Zombie/ (ZombieMuscles_Walk / _Idle / _Attack recipes, Zombie_* clips made with
                      Clip Muscle Edit, ZombieAnimationController override),
                      Knight/ (KnightAnimationController: the Knight's OWN controller, not an override - 8.5)
  Shaders/            FrostCoat, IceCrystal, GroundIce + FrostCommon.hlsl (21.8),
                      Sand.shader (RPG/Sand) + SandMat, SandStamp.shader + M_SandStamp (trail painting),
                      SG_Sand.shadergraph (first attempt, unused - see 19)
  PlayerNoFriction.physicMaterial   on the player capsule (no sticking to walls)
  Icons/Items/        item icons made by Generate Item Icons (13), one PNG Sprite per ItemData
  Materials/Enemies/  Enemy_Base / _Runner / _Boss / _Zombie _Mat: tinted copies of SkeletonMat1, one per
                      enemy type (8.5). Enemy_Knight_Mat = KayKit knight texture. Summons keep SkeletonMat1
  Audio and Sounds/   every clip (wav / ogg / mp3). Bone_Hit_* / Bone_Death_* / Player_Hurt_* are
                      generated (section 8.6)
  Prefabs/
    VFX/              VFX_Fireball, VFX_Iceball (fireball copy, colours swapped to blue), VFX_HitSparks
    Core/             everything Build MVP Scene spawns:
                      GameManager, Player, Merchant, Enemy_0_with_sword (+ Boss_Variant),
                      Enemy_1_Runner, Enemy_2_Zombie, Enemy_3_Knight, Enemy_4 - 9 (variants of the Knight, 8.5), Summon_Prefab (spawned by the Mage skill, not placed),
                      ShopCanvas, PlayerHealthBarCanvas, PauseMenuCanvas, HUDCanvas, GlobalVolume
    *PlayerVisual     MagePlayerVisual, BarbarianPlayerVisual, RoguePlayerVisual
                      (spawned at runtime by PlayerClass - NOT placed in scenes)
    ItemButtonPrefab, InventoryRowPrefab, CubeCollectible (gold pickup)
    Cemetery, Inn     whole small levels as one prefab each (21.14)
  Scenes/             Scene_Level1 (start), newTestingScene (sand), Scene_Cemetery, Scene_Inn, MainMenu,
                      SampleScene (+ backup), scene2
```

---

## 3. The five architecture rules

Every design decision in this project follows from these. If a change breaks one of them, it is
probably the wrong change.

### Rule 1 - Prefabs never reference other prefabs

Unity cannot save a reference from one prefab to an object inside another prefab (for example,
`Merchant.prefab -> ShopCanvas/GoldText`). It works in the scene and silently becomes `None` when you
spawn the prefab somewhere else. So **no Inspector drag-links cross a prefab boundary**. Instead,
scripts find each other at runtime in one of three ways:

| Need | Use | Example |
|---|---|---|
| "Give me the player" | `GameManager.Instance.Player` (a `PlayerRefs`) | `ClassSelectMenu.Choose()` |
| "Something happened, whoever cares should react" | `GameEvents` static events | gold changed -> HUD, shop |
| "Give me a UI object inside canvas X" | A `...Refs` component on that canvas root with a static `Instance` | `ShopUIRefs.Instance.goldText` |

References **inside** one prefab are fine and are drag-linked normally (that is what the `Refs`
components hold).

### Rule 2 - One place decides each thing

Each question has exactly one owner. Everyone else asks the owner.

| Question | The one place |
|---|---|
| Which attack does the player do right now? | `EquipmentManager.CurrentAttack` |
| Which enemy is under the cursor / finger? | `PlayerTargeting` |
| How does the player walk to a clicked enemy? | `PlayerApproach` (started and ended by `PlayerAttack`) |
| Which skill is on the skill button? | `PlayerClass.CurrentSkill` (chosen branch + level). The tree is data in `CharacterClassDefinition` |
| May this player use this item? | `EquipmentManager.CanUse(item)` -> `ItemData.CanBeUsedBy(class)` |
| Which model / animator does the player have? | `PlayerClass.BindVisual()` |
| What is shown on the model (hat, cloak, weapon)? | `CharacterVisualController.RefreshVisuals()` |
| What are the player's base stats? | `PlayerClass.ApplyStats()` from the `CharacterClassDefinition` |
| What does an attack look / sound / hit like? | Its `AbilityDefinition` asset |

### Rule 3 - The animation is the clock

Gameplay code never contains clip lengths or "wait 0.4 seconds then deal damage" timers.

- Code only **requests** an action (`animator.SetTrigger("Attack")`).
- The **Animator** reports when the action really starts / ends, through `StateMachineBehaviour`s
  (`PlayerAttackState`, `EnemyAttackState`) on the state nodes.
- The **contact frame** inside the clip fires Animation Events (`PlayAttackSound`, `DealAttackDamage`)
  that do the actual damage and sound.

Result: change a clip's speed, swap a clip, or add a 3-second attack, and the timing stays correct
with zero code changes.

### Rule 4 - Data lives in ScriptableObjects, not in `if` statements

There is no `if (class == Mage)` or `if (weapon == Axe)` anywhere. A class, an attack and an item are
each an asset. New content = new asset, not new code.

- `CharacterClassDefinition` - a class
- `AbilityDefinition` - an attack
- `ItemData` - an item

### Rule 5 - UI listens, it never polls

UI scripts subscribe to `GameEvents` in `OnEnable` and unsubscribe in `OnDisable`. They also do one
**pull** in `Start` (read the current value directly) because an event may have fired before they
subscribed. This "subscribe + initial pull" pattern is used by `PlayerStatsHUD`, `PlayerHealthUI`,
`ShopManager` and `InventoryUIController`.

---

## 4. Startup order - what runs when

Unity runs all `Awake`s, then all `OnEnable`s, then all `Start`s. The order *between* scripts is not
guaranteed unless forced, so the code is written to not depend on it - with one deliberate exception:
`PlayerClass` has `[DefaultExecutionOrder(-100)]` so it always runs first.

```
AWAKE
  PlayerClass (-100)       spawn class visual -> BindVisual -> ApplyStats
                           (old visual is deactivated first, so nobody finds it)
  GameManager              becomes the singleton
  PlayerRefs               caches components, GameManager.RegisterPlayer(this)
  EquipmentManager         caches PlayerClass
  InventoryManager         caches EquipmentManager
  CharacterVisualController subscribes to OnEquipmentChanged
  ...Refs components       set their static Instance
  PlayerStatsHUD           builds its Text label

ONENABLE
  UI scripts               subscribe to GameEvents

START
  PlayerClass              GameEvents.PlayerClassChanged(class)      -> HUD shows class name
  InventoryManager         SaveSystem.Load(...) then GoldChanged(gold) -> HUD / shop show gold
  PlayerHealth             GameEvents.PlayerHealthChanged(...)       -> health bar
  Enemy                    agent setup only - targets are found by physics in Update (8.2)
  ShopManager / InventoryUIController / PauseMenu  resolve their UI via ...Refs.Instance
  ClassSelectMenu          builds its canvas, opens (Time.timeScale = 0)
  PlayerStatsHUD           initial pull of gold + class
```

`GameManager.Instance` has a lazy getter (`FindAnyObjectByType` if not set yet), so
`PlayerRefs.Awake` can register even if `GameManager.Awake` has not run yet.

---

## 5. The Player

### 5.1 Structure

```
Player  (prefab: Prefabs/Core/Player)          <- all LOGIC lives here
  Rigidbody, CapsuleCollider (radius 0.5, PlayerNoFriction material), tag "Player"
  PlayerClass             which class, spawns the visual, applies stats
  PlayerRefs              cache of the components below + registers with GameManager
  PlayerController        movement
  PlayerAttack            attacks + combos
  PlayerHealth            health, damage, death; an ICombatTarget (enemies can attack it)
  PlayerTargeting         enemy under the cursor / finger, highlight (21.4)
  PlayerApproach          path to a clicked enemy that is out of reach (21.4)
  PlayerSummons           the Mage's summoned skeletons: cap, spawn points, DespawnAll (7.7)
  EquipmentManager        what is equipped, current attack, class restrictions
  InventoryManager        owned items + gold
  CharacterVisualController  shows equipment on the model
  InventoryUIController   inventory grid (slots, cells, details)
  ItemDatabase            name -> ItemData lookup (for loading saves)
  SandStamper             leaves a trail in sand (radius 0.3) - section 19
  AttackPoint (child)     centre of the attack hit sphere  
  FirePoint (child)       where projectiles spawn (chest height). Must stay on the ROOT:
                          the visual is destroyed on a class switch, and anything inside it dies too

  <ClassName>PlayerVisual  (spawned at runtime by PlayerClass)  <- all VISUALS live here
    Animator  (MageAnimationController - shared by every class)
    CharacterVisual        refs into this model: animator, hand sockets, head/chest pieces
    PlayerAnimationEventRelay  forwards Animation Events up to the Player root
    CharacterMotor         (legacy root-motion helper, see section 16)
    KayKit skeleton mesh + bones (handslot.r / handslot.l)
```

**Why the split?** Animation Events can only call methods on components that sit on the **same
GameObject as the Animator**. Logic lives on the root so swapping the visual (class change) doesn't
destroy any game state. The relay bridges the two.

### 5.2 `PlayerRefs` - the player's address book

Sits on the Player root. In `Awake` it caches `Health`, `Attack`, `Controller`, `Inventory`,
`Equipment`, `Class`, `Animator` and registers itself: `GameManager.Instance.RegisterPlayer(this)`.

Any script anywhere gets the player with:

```csharp
PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
if (player != null) player.Inventory.AddGold(5);
```

`SetAnimator(Animator)` is called by `PlayerClass` when the visual is swapped at runtime, so
`PlayerRefs.Animator` never points at a destroyed animator.

**Adding a new player component:** add a property here and one `GetComponent` line in `Awake`. This
is the only file that changes.

### 5.3 `PlayerController` - movement

- `Update`: reads `Horizontal` / `Vertical` axes; if both are ~0, reads the `VirtualJoystick` instead.
  Input is clamped to length 1 (no faster diagonals; half stick tilt = half speed).
- **Walk / run**: `moveSpeed` is the **run** speed (overwritten by the class in `ApplyStats`, so the Rogue
  is faster in both modes). Walk = `moveSpeed * walkSpeedRatio` (0.45, one ratio for all classes).
  Caps Lock toggles; `startRunning` = true. No stamina (yet).
- Animator: `MoveSpeed` float drives the Locomotion blend tree (7.2); `IsGrounded` bool (with
  `coyoteTime`, so stepping off a bump doesn't flash the fall pose).
  - **`MoveSpeed` = the Rigidbody's REAL horizontal speed** (m/s, damped by `speedDampTime`), not the
    input. Pushing into a wall or an enemy = idle, a rooted attack = idle legs. Same rule for every
    character: movement parameters come from real velocity, never from intent.
  - **Legs layer weight**: layer 1 (`LegsWhileAttacking`) goes to 1 while `PlayerAttack.IsAttacking`
    AND the real speed is above 0.1 m/s, otherwise to 0 (0.1 s blend). The legs then run from the
    copy of Locomotion while the upper body plays the attack (7.2). The layer is addressed by index
    1 - keep it second in the Layers list.
  - Any movement input calls `PlayerAttack.TryCancelIntoMovement()` (7.8).
- **No jump** since Phase C (21): the JUMP button became DASH. Falling still works: walking or dashing
  off a ledge leaves the ground, `IsGrounded` false plays Jump_Idle (falling) and Jump_Land on landing
  (`gravityMultiplier` 2, `airControl` 12, `coyoteTime` 0.12 s for the falling pose).
  - Grounded = sphere probe at the feet (`groundLayers`: everything except Player, Enemy, Ignore Raycast,
    UI; triggers ignored) and not rising.
  - `IsAirborne`: `PlayerAttack` buffers attack presses instead of attacking, `PlayerHealth` doesn't
    flinch (Hit_A mid-air would skip the landing).
- **Scripted paths** (leap 7.9, dash 21): `BeginLeap(dir, distance, maxDrop)` turns, clears the path
  (walls; the end point needs ground no deeper than `maxDrop` below - leap 3 m, dash 10 m),
  `SetLeapProgress` / `FinishLeap` / `CancelLeap` follow the animation's progress. `Teleport(dir,
  distance, maxDrop)` = the Mage's blink (same clearing, instant move).
- `FixedUpdate`: rotates toward the move direction (`turnSpeed` deg/s). Grounded: velocity = direction *
  speed * `PlayerAttack.MoveFactor`. Airborne: horizontal velocity moves toward the input by
  `airControl`, plus extra gravity. `MoveFactor` 0 also stops the turning (a rooted swing keeps facing
  its target).
- `rootMotionActive` makes it skip movement (only used by the legacy `CharacterMotor`).
- **Slopes**: on the ground the vertical speed comes from the surface (`FollowGround`: a ball the size of the capsule's end is
  lowered onto the next step's spot), so the body neither flies off a crest nor counts as falling while it climbs. Drops up to
  `stickDistance` (0.4 m) are followed, deeper ones are a fall. Steeper than `maxClimb` = left to the physics (steps, rocks).
- **Uphill is slower** (`HillPace`, also enemies and summons): the climb over the last ~1.2 m, from 5 degrees on, down to 60 %
  at 24 degrees. Small bumps change nothing. The animation follows by itself (it plays by the real speed).
- **Leap** (7.9): while `isLeaping`, `FixedUpdate` ignores input and moves the body along the leap
  path (`leapStart + leapDir * distance * progress`, progress fed by `PlayerAttack`). `BeginLeap` turns
  to the target and shortens the leap for walls (SphereCast at `leapProbeHeight`) and for missing
  ground (down-rays, steps back 0.5 m). The legs layer stays off during the leap. `MoveInput` exposes
  the stick / WASD direction for aiming.

How much the player may move during an attack is decided by `PlayerAttack.attackMovement` and the
ability's `moveWhileAttacking` (7.8). Attack clips use *Bake Into Pose* so the clip itself doesn't move
the character; the Rigidbody does.

### 5.4 `PlayerHealth` - health, damage, death

- **Armour** = the armour points of everything worn (`EquipmentManager.GetTotalDefense`). A second bar above the health:
  a hit takes the armour first, only the rest goes to the health. `armourRefillDelay` (5 s) without a hit and it fills up
  again in `armourRefillTime` (2 s). Nothing worn = no bar. A hit the armour stops completely clanks (`armourClips`)
  and doesn't flinch. Every hit counts, also one of the armour only: it starts the 5 s again.
- `TakeDamage(damage)`: armour, then health. Fires `GameEvents.PlayerArmourChanged` / `PlayerHealthChanged`.
- **Flinch (stun-lock protection)** - the `Hit` trigger (Hit_A) is only set when:
  - the player is **not mid-attack** (`PlayerAttack.IsAttacking`), unless `flinchWhileAttacking` is
    ticked - so a swing the player committed to always finishes (hyper armour), and
  - at least `flinchImmunity` seconds (1.5) passed since the last flinch - so 2-3 skeletons hitting
    in turn can't chain-stun the player. Same idea as `Enemy.flinchImmunity`.
- The hurt **sound** normally comes from the `PlayHitSound` Animation Event on `Hit_A`, so it matches
  the flinch. Hits that don't flinch (mid-swing, mid-jump, inside the immunity window) play it from
  `TakeDamage` - but **at most once per `flinchImmunity` window**, so a high immunity (e.g. 5) means
  a rare grunt, not one on every hit. The flinch itself counts as that window's sound.
- One clip from `hurtClips` per hurt sound (`RandomSound`: never the same twice in a row, +/-
  `hurtPitchVariation`): GruntVoice01, wounded-character_trimmed, zombie-hit, Player_Hurt_Low,
  Player_Hurt_Soft. Diablo 2 uses 5 per class (soft and hard grunts, one voice per class).
- **`ICombatTarget`**: `Root` = transform, `Radius` = capsule radius (cached in `Start`),
  `IsAlive` = not dead, `TakeDamage`. That is all an enemy needs to chase and hit the player (8.2).
- `Die()`: disables `PlayerController` and `PlayerAttack`, sets `isDead` + `Death` on the Animator,
  fires `GameEvents.PlayerDied` (enemies stop attacking), shows the death panel from
  `PlayerUIRefs`, waits for the death sound, then **reloads the scene**.
- `maxHealth` / `health` are overwritten by the class at startup and on a class switch (full heal).

---

## 6. Classes (Mage / Barbarian / Rogue)

### 6.1 The pieces

| Piece | Type | Job |
|---|---|---|
| `CharacterClassDefinition` | ScriptableObject (`Create -> RPG -> Character Class`) | Describes one class: name, description, icon, visual prefab, level-1 stats, unarmed attack |
| `PlayerClass` | MonoBehaviour on Player root | Applies a class: spawns visual, binds it, applies stats. `SetClass()` for runtime switches |
| `CharacterVisual` | MonoBehaviour on each visual prefab root | Holds refs **inside** the model: `animator`, `rightHandSocket`, `leftHandSocket`, `headPiece`, `chestPiece` |
| `ClassSelectMenu` | MonoBehaviour on GameManager prefab | "Choose your class" screen |

`CharacterClassDefinition` fields:

```
className, description, icon
visualPrefab      CharacterVisual prefab spawned under the Player (null = keep the prefab's own visual)
maxHealth, baseAttackDamage
attackSpeed       multiplies every ability's animationSpeed (Rogue 1.25 = 25% faster swings)
moveSpeed
unarmedAttack     AbilityDefinition used when the right hand is empty
skill             AbilityDefinition for the class skill (Right mouse / Q / SKILL button), any weapon.
                  Null = no skill (the SKILL button hides). Barbarian = Skill_Leap.
```

### 6.2 What `PlayerClass` does at startup (`Awake`, order -100)

1. **SpawnVisual** - finds the existing `CharacterVisual` child (the Mage visual baked into the
   Player prefab), remembers its local position / rotation / scale, **deactivates** it (Destroy only
   happens at the end of the frame - deactivating hides it from `GetComponentInChildren` this frame),
   destroys it and instantiates `classDefinition.visualPrefab` in its place.
2. **BindVisual** - the *one place* that connects the visual to the root scripts:
   `PlayerController.animator`, `PlayerAttack.SetAnimator`, `PlayerHealth.SetAnimator`,
   `PlayerRefs.SetAnimator`, `CharacterVisualController.BindVisual(v)` (sockets + head/chest pieces).
3. **ApplyStats** - health (full), base damage, attack speed, move speed, unarmed attack.

In `Start` it fires `GameEvents.PlayerClassChanged` so the HUD can show the class name.

### 6.3 Switching class at runtime - `PlayerClass.SetClass(newClass)`

Called by `ClassSelectMenu`. Order matters:

| # | Step | Why |
|---|---|---|
| 1 | `PlayerAttack.ResetAttackState()` | The old Animator is about to be destroyed mid-swing; its `OnStateExit` will never arrive, so the attack counters would stay stuck at "attacking" forever |
| 1b | `PlayerSummons.DespawnAll()` | Summons belong to the class that cast them - a Barbarian has no skeletons. They fall apart like at the end of their lifetime |
| 2 | `SpawnVisual` | New model |
| 3 | `BindVisual` | Everyone now points at the new Animator / sockets / pieces |
| 4 | `ApplyStats` | New stats, **full heal** |
| 5 | `EquipmentManager.UnequipUnusable()` | Mage hat on a Barbarian -> unequipped (still owned) |
| 6 | `CharacterVisualController.Refresh()` | Re-spawn weapons / show pieces on the **new** model |
| 7 | `GameEvents.PlayerHealthChanged` | Health bar shows the new max |
| 8 | `GameEvents.PlayerClassChanged` | HUD name, shop labels ("Mage only"), inventory labels |

### 6.4 Visual prefabs

| Prefab | Source model | Head piece | Chest piece |
|---|---|---|---|
| `MagePlayerVisual` | KayKit Skeleton_Mage | `Skeleton_Mage_Hat` | mage outfit object |
| `BarbarianPlayerVisual` | KayKit Skeleton_Warrior (Humanoid rig) | `Skeleton_Warrior_Helmet` | `Skeleton_Warrior_Cloak` |
| `RoguePlayerVisual` | KayKit Skeleton_Rogue (Humanoid rig) | `Skeleton_Rogue_Hood` | `Skeleton_Rogue_Cape` |

Every visual root needs: `Animator` (MageAnimationController), `CharacterVisual`,
`PlayerAnimationEventRelay`, `CharacterMotor`. Adding `CharacterVisual` (or right-click -> Reset)
auto-fills the Animator and the `handslot.r` / `handslot.l` sockets.

The head / chest pieces are **parts of the model** that start hidden and are switched on when an item
in that slot is equipped. The chest piece gets its **own material copy** (in
`CharacterVisualController.BindVisual`) so tinting it with the item's `outfitColor` doesn't recolour
every skeleton sharing the KayKit material.

### 6.5 Class select screen - `ClassSelectMenu`

- Lives on `GameManager.prefab`. Inspector: `classes` (array), `showOnStart`, `reopenKey` (C).
- Builds its **own** UI in code (Canvas, sortingOrder 50, scaler 1920x1080): a dim full-screen panel,
  a title, and one clickable card per class showing name, description and stats. Nothing to wire.
- `Open()` saves and sets `Time.timeScale = 0`; `Choose(c)` calls
  `GameManager.Instance.Player.Class.SetClass(c)` then `Close()` restores the time scale.
- The reopen key should only work in the editor / development builds (wrap the `Update` body in
  `#if UNITY_EDITOR || DEVELOPMENT_BUILD`). In a release build a mid-game switch would be a free full
  heal and would break per-class progression.

---

## 7. Combat - abilities, combos, animation events

### 7.1 `AbilityDefinition` - one attack as data

`Create -> RPG -> Ability`. Fields:

| Field | Meaning |
|---|---|
| `animatorIndex` | Written to Animator int `AttackIndex`; picks the clip inside `Attacks_SubState`. 0-9 = one-handed melee, 10-19 = unarmed, 20-29 = ranged weapons, 30-39 = magic |
| `animationSpeed` | Clip playback speed. Multiplied by the class's `attackSpeed` and written to Animator float `AttackSpeed` |
| `damageMultiplier` | x `PlayerAttack.baseAttackDamage` |
| `shieldDamage` | x the shield strength a blocked hit costs (21.9). Crossbow 1.5, the rest 1 |
| `damageType` | `Physical` / `Fire` / `Ice` / `Poison` (`DamageType` enum). Passed with every hit; the enemy picks its hurt sound by it (8.6). Fireball = Fire, Iceball = Ice, everything else Physical. Later: hit VFX, resistances |
| `range` | Melee only: radius of the hit sphere around `AttackPoint` |
| `leapDistance` | Leap only (7.9): max travel in metres. 0 = not a leap |
| `leapFrom` / `leapTo` | Leap only: normalized take-off / landing times in the clip (JumpChop 0.14 / 0.52) |
| `leapMaxSpeedUp` | Leap only: cap on how much faster the airborne part plays for a short leap (3) |
| `leapTargetAngle` | Leap only: full cone (deg) around the aim in which an enemy becomes the target (90) |
| `animationLoops` | > 1 = looping clip played this many times, one hit per loop (whirlwind). Clip needs Loop Time; the state's exit time = the same number. 0-1 times then cover the whole attack |
| `fullBodyClip` | The clip keeps the legs too: no LegsWhileAttacking while moving |
| `moveTowardAim` | Without stick input the body walks to the clicked enemy / cursor during the attack |
| `hitAngle` | Melee arc for this attack in degrees. 0 = `PlayerAttack.meleeHitAngle` |
| `contactVfxYaw` / `contactVfxScale` / `projectileScale` | Turn / size of the contact VFX, size of the projectile |
| `description` | Skill only: text on the skill screen (21.7) |
| `freezeDuration` | Seconds the hit enemies are frozen solid (21.8). Use this or `stunDuration` |
| `ignoresBlock` | A raised shield doesn't stop it (21.9): Frost Nova, Smoke Bomb |
| `groundIce` | Prefab with `GroundIce`: ice over the ground, as big as `aoeRadius`, for `freezeDuration` (21.8) |
| `delivery` | What the contact-frame event does. `Melee` = hit sphere + front arc (`PlayerAttack.meleeHitAngle`). `Projectile` = spawns `projectilePrefab` at `FirePoint`. `Summon` = `PlayerSummons.Spawn` (7.7) |
| `summonPrefab` | Summon only: prefab with a `Summon` component |
| `summonCount` | Summon only: how many appear per cast |
| `summonLifetime` | Summon only: seconds before each one falls apart |
| `maxActiveSummons` | Summon only: cap on living summons; casting past it removes the oldest first |
| `summonSpacing` | Summon only: metres between summons when they appear side by side |
| `projectilePrefab` | `ArrowProjectile` prefab (Projectile only) |
| `projectileSpeed` | Metres per second |
| `projectileRange` | Metres flown before the projectile is removed |
| `nextInCombo` | Attack that follows if the player presses again mid-swing (null = no combo). Must use a different clip |
| `comboInputOpens` | Normalized time (0-1) from which a press is remembered. Earlier presses are ignored, so mashing doesn't chain |
| `comboChainAt` | Normalized time at which a remembered press starts the next attack. Keep it **after** the contact frame |
| `cancelFrom` | Normalized time from which a QUEUED attack / skill may cut this clip's follow-through (only after the contact event fired). 1 = never. Lower = faster chaining = more DPS |
| `moveCancelFrom` | Normalized time from which MOVEMENT input may cut the follow-through (`RootThenCancel` mode only, after the contact event). Default 0.7. Meant to be <= `cancelFrom` (walking away may come earlier than the next swing) |
| `moveWhileAttacking` | 0-1 speed factor while the swing is committed, in the rooted modes (`RootThenCancel` / `RootUntilEnd`). 0 = rooted, 1 = full speed. Ignored in `Free` mode (7.8) |
| `displayName` | Skill only: text on the SKILL button (empty = "SKILL") |
| `cooldown` | Skill only: seconds before it can be used again, counted from the press |
| `swingSounds[]` | Random one plays every swing, hit or miss |
| `hitSounds[]` | Random one plays only when something was hit (empty = the AudioSource's own clip) |

**Where the player's attack comes from**: `EquipmentManager.CurrentAttack` = the right-hand item's
`attack` if it has one, otherwise the class's `unarmedAttack`.

### 7.2 Player Animator (`MageAnimationController`, shared by all classes)

Parameters: `MoveSpeed` (float, m/s), `Dash` (trigger), `DashSpeed` (float), `IsGrounded` (bool,
default true), `Jump` (trigger, unused since Phase C),
`Attack` (trigger), `AttackIndex` (int), `AttackSpeed` (float), `ComboNext` (trigger), `Hit` (trigger),
`Death` (trigger), `isDead` (bool).

```
Base Layer
  Locomotion (default) = 1D blend tree on MoveSpeed (see the speed table below)
  AnyState --Dash-----------> Dash (Dodge_Forward at DashSpeed, PlayerDashState) --exit 0.9--> Locomotion
  AnyState --Jump-----------> Jump_Start (unused since Phase C - nothing sets Jump)
  Jump_Idle  --IsGrounded---> Jump_Land (speed 1.3)
  Jump_Land  --exit 0.55----> Locomotion      (or --Attack--> Attacks_SubState)
  Locomotion --!IsGrounded--> Jump_Idle       (walked off a ledge)
  Hit_A --exit--> Locomotion;  Attacks_SubState exit --> Locomotion
  Hit_A, Death_A ...
  AnyState --Attack-------> Attacks_SubState
  AnyState --ComboNext----> Attacks_SubState
  Attacks_SubState   (has the PlayerAttackState behaviour on the sub-state node)
     Entry --AttackIndex==0--> Melee_1H_Attack_Slice_Horizontal
     Entry --AttackIndex==1--> Melee_1H_Attack_Jump_Chop  (Barbarian Leap skill only)
     Entry --AttackIndex==5--> Melee_1H_Attack_Chop       (Axe, events at 0.594, exit 0.85)
     Entry --AttackIndex==20-> Ranged_2H_Shoot         (crossbow, events at 0.28, exit 0.95)
     Entry --AttackIndex==21-> Ranged_Bow_Draw -> Ranged_Bow_Release   (bow: frames 11-30 of the draw at 2x, then the shot,
                                 events at 0.04 = the hand lets go, exit 0.42. Both states are one attack)
     Entry --AttackIndex==30-> Ranged_Magic_Shoot      (staff fireball)
     Entry --AttackIndex==31-> Ranged_Magic_Summon     (Mage skill, events at ~0.744)
     Entry --AttackIndex==3--> Melee_1H_Attack_Slice_Diagonal  (Blade combo 2, events at 0.433)
     Entry --AttackIndex==4--> Melee_1H_Attack_Stab            (Blade combo 3, events at 0.271)
     Entry --AttackIndex==6 / 7-> Melee_2H_Attack_Slice / _Chop      (Great Axe, events at 0.38 / 0.53)
     Entry --AttackIndex==8--> Melee_2H_Attack_Spinning       (Whirlwind: loops, event at 0.5, exit time 4)
     Entry --AttackIndex==32-> Ranged_Magic_Raise             (Frost Nova, events at 0.21)
     Entry --AttackIndex==40 / 41 / 42-> Melee_Dualwield_Attack_Slice / _Chop / _Stab  (Daggers: 2, 2 and 1 hits)
     Entry --AttackIndex==50-> Throw                          (Smoke Bomb, events at 0.55)
     Entry --AttackIndex==10-> Melee_Unarmed_Attack_Punch_A
     Entry --AttackIndex==11-> Melee_Unarmed_Attack_Kick
     every state: Speed multiplier = AttackSpeed parameter

LegsWhileAttacking  (layer 1, Override, Avatar Mask = LegsMask, default weight 0)
  Locomotion (default) = a COPY of the base Locomotion blend tree (same rows, same speeds)
  Weight set every frame by PlayerController (5.3): 1 while attacking AND really moving.
```

**Locomotion speeds (feet match the ground).** The KayKit clips are in place, so the thresholds are
set by hand and each row's **speed** (the clock column in the blend tree Inspector) = threshold /
the clip's natural speed. At each threshold the feet then cover exactly the ground the body moves.

| Motion | Threshold (m/s) | Speed | Why |
|---|---|---|---|
| Idle_B | 0 | 1 | |
| Walking_B | 2.2 | **2** | 2.2 / 1.1 (natural ~1.1 m/s). Walk = run speed x 0.45 = 2.07-2.52 |
| Running_A | 5 | **1.47** | 5 / 3.4 (natural ~3.4 m/s). Mage run = 5 |
| Running_A (2nd row) | 6 | **1.76** | 6 / 3.4. Covers the Rogue (5.6), above the old top of 5 |

The rows exist in **both** Locomotion trees (Base Layer and LegsWhileAttacking) - change both
together. Leave *Adjust Time Scale* alone: it computes speeds from root motion, which these clips
don't have. Between thresholds the match is approximate (blend of two speeds) but close.

**LegsMask / rig type**: the KayKit characters and their clips are **Humanoid** (`animationType` 3),
so Avatar Masks are edited on the body diagram. `LegsMask` = legs + foot IK green; body, head, arms,
hands and root red. Result in `Free` mode: the legs run while the upper body, hips and spine play the
attack (the lean of the swing is kept).

Clip import settings for attacks: root transform rotation / position Y / position XZ all
**Bake Into Pose**, *Based Upon* = Original. The Animator has *Animate Physics* ticked
(Update Mode stays Normal).

### 7.3 One attack, start to finish

```
Left mouse / J / ATTACK button
  -> PlayerAttack.TryAttack()
       in the air or dashing?  -> queue the press (queueTime)
       already attacking?  -> combo attack: QueueComboInput()  (see 7.4)
                              no combo:     queue the press (queueTime)
       still in recovery?  -> queue the press (queueTime)
       a queued press fires as soon as the player is free, if it is <= queueTime (2 s) old;
       only one action is queued (attack OR skill) - the newest press wins
       attack = EquipmentManager.CurrentAttack
  -> StartAttack(attack, "Attack")
       activeAttack = attack                        (snapshot - equipping mid-swing can't change it)
       ResolveAim(attack)                           (clicked enemy / cursor / auto-aim, 21.4)
       Animator: AttackSpeed = attack.animationSpeed * attackSpeed
                 AttackIndex = attack.animatorIndex
                 SetTrigger(Attack)
       NO damage, NO sound, NO timer here

Animator enters the attack state
  -> PlayerAttackState.OnStateEnter  -> PlayerAttack.OnAttackAnimationStart(stateHash)
  -> PlayerAttackState.OnStateUpdate -> PlayerAttack.OnAttackAnimationUpdate(hash, normalizedTime)  (every frame)

Contact frame (Animation Events on the clip)
  -> PlayerAnimationEventRelay.PlayAttackSound  -> PlayerAttack.PlayAttackSound   (swing sound, random pitch)
  -> PlayerAnimationEventRelay.DealAttackDamage -> PlayerAttack.DealAttackDamage
       damage = round(baseAttackDamage * activeAttack.damageMultiplier) + sum(item.damageBonus)
       delivery == Projectile:
         FireProjectile: Instantiate(projectilePrefab) at FirePoint,
                         Launch(owner, ability, damage, flat direction to the target / cursor / forward)
         ArrowProjectile flies (Rigidbody, no gravity, ContinuousDynamic), ignores the player's colliders
         OnCollisionEnter: Enemy? -> TakeDamage + owner.OnProjectileHit (hit sound). Destroyed on anything solid
                           or after projectileRange metres
       delivery == Melee:
         Physics.OverlapSphere(AttackPoint, activeAttack.range, enemyLayers)
         skip enemies outside the meleeHitAngle front arc (flat Vector3.Angle - distance independent)
         Enemy.TakeDamage(damage) on each hit
         hit anything? -> one hit sound (once per swing, not per enemy)
Animator leaves the attack state
  -> PlayerAttackState.OnStateExit -> PlayerAttack.OnAttackAnimationEnd()
       nextAttackTime = now + attackRecovery     (recovery starts when the LAST swing ends)

       `ArrowProjectile.modelRotation` turns the mesh so its tip leads (KayKit arrow is modelled tip-down:
270, 0, 0). The spawn rotation is set in `Launch`, not on the prefab root - `Instantiate` would
overwrite a root rotation.
```

### 7.4 Combos

Examples:
- `Unarmed_Punch -> Unarmed_Kick -> Unarmed_Punch -> ...` (each points at the other).
- Blade: `Attack_1H_Slice -> Attack_1H_SliceDiagonal -> Attack_1H_Stab` (Stab is the finisher, chain ends).
  (`Attack_1H_BladeChop`, the slower top-down chop, is no longer used by any item.)
  `Attack_1H_SliceDiagonal` is no longer in any combo (kept for later).

Contact frames for new clips can be estimated from the FBX: the frame of peak angular speed of the
right arm chain matches the hand-placed events of Slice / JumpChop / Kick / Punch within ~1 frame.

1. During a swing, a press calls `QueueComboInput()`. It is ignored if
   `swingTime < comboInputOpens` (too early = mashing) or there is no `nextInCombo`.
2. Otherwise `comboQueued = true`. Every frame, `TryChainCombo()` checks: has the swing reached
   `comboChainAt`? If yes, `StartAttack(nextInCombo, "ComboNext")`.
3. `ComboNext` is an **AnyState** transition into the sub-state machine, so the next clip crossfades
   in from the middle of the current one.
4. If the player swapped weapons mid-combo (`CurrentAttack != comboRoot`), the queued press is dropped.

**The crossfade problem and `attackStatesActive`**: during a crossfade Unity *enters* the new state
before it *exits* the old one. A simple `isAttacking` bool would be set true by the new state and then
false by the old one's exit - in the middle of the new swing. So `PlayerAttack` counts:
`attackStatesActive++` on enter, `--` on exit, and only treats the chain as over when it reaches 0.
`OnAttackAnimationUpdate` also ignores the older state (`stateHash != currentSwingHash`) so only the
newest swing's time drives the combo window.

When the chain ends (finished, or interrupted by `Hit_A` / death), the `ComboNext` trigger is reset so
it can't fire later by surprise.

### 7.5 Class skill (weapon attack vs class skill)

- The **basic attack belongs to the weapon** (`EquipmentManager.CurrentAttack`, unarmed fallback).
  The **skill belongs to the class** (`CharacterClassDefinition.skill`), so it works with any weapon.
- A skill is an ordinary `AbilityDefinition`; it goes through the same pipeline (`StartAttack` ->
  animation -> contact-frame `DealAttackDamage` -> delivery branch). Only the source and the cooldown differ.
- `PlayerAttack.TrySkill()` (Right mouse / Q / `GameEvents.SkillPressed` from the SKILL button):
  - no skill, or `SkillCooldownLeft(skill) > 0` -> ignored;
  - mid-swing / recovery / jumping -> remembered (`bufferedSkillTime`, same `queueTime` action queue);
  - otherwise: `skillReadyAt[skill] = now + cooldown`, `comboRoot = null` (skills never chain),
    `StartAttack(skill)`, then `GameEvents.SkillUsed(cooldown)` for the HUD.
- A basic-attack press during a skill is queued and swings right after it.
- **Cancel window**: a queued attack / skill may cut the current clip's follow-through once
  `swingTime >= activeAttack.cancelFrom` AND this swing's `DealAttackDamage` already fired
  (`contactDone`) - the hit always lands first. `TryCancelIntoQueued()` runs every frame of the swing
  (from `OnAttackAnimationUpdate`) and starts the next action through the `ComboNext` crossfade,
  like a combo step. Never into the SAME clip (`animatorIndex` equal): a state crossfading into
  itself would make `swingTime` jump between the two copies, so repeating an attack waits for the
  clip's normal exit. Nothing queued = nothing cut.
- **Every skill has its own cooldown** (`skillReadyAt`, one entry per `AbilityDefinition`): use one, press F2, use the next.
  `SkillButtonUI` shows the cooldown of the skill that is on the button (`SkillCooldownLeft`). No mana for now.
- `ResetAttackState` (class switch) clears all cooldowns.
- Skill assets are separate from weapon attacks: `Skill_Leap` uses the JumpChop clip (AttackIndex 1)
  with its own damage (1.8), range (2), cooldown (3 s) and a 6 m leap (7.9). The Axe has its own overhead
  `Attack_1H_Chop` (AttackIndex 5), so the jump chop is Barbarian-only.
- Which of the class's skills is on the button: the skill screen or F1-F4 (21.7). Later: weapon-type
  requirements, mana.

### 7.5 Animation Events and relays

Animation Events call methods by name on components **on the Animator's GameObject**. Logic lives on
the parent, so each character has a relay on the visual:

| Relay (on the visual) | Forwards to | Methods |
|---|---|---|
| `PlayerAnimationEventRelay` | `PlayerAttack`, `PlayerHealth` | `PlayAttackSound`, `DealAttackDamage`, `PlayHitSound` |
| `AnimationEventRelay` (enemies, summons) | the `ICombatAnimationReceiver` on the root: `Enemy` or `Summon` | `PlayAttackSound`, `DealAttackDamage`, `PlayHitSound` |

`Hit_A` is shared by player and enemies, which is why both relays have `PlayHitSound`.

**`ICombatAnimationReceiver`** (5 methods: `OnAttackAnimationStart / End`, `DealAttackDamage`,
`PlayAttackSound`, `PlayHitSound`) lets one relay and one `EnemyAttackState` serve every character
that runs an enemy-style controller. `Enemy` and `Summon` implement it; the relay finds it with
`GetComponentInParent<ICombatAnimationReceiver>()`. In the editor, Ctrl+Click on a call goes to the
interface - use **Go to Implementations** (Ctrl+F12) to reach `Enemy` / `Summon`.

Events are stored in the FBX `.meta` (clip import settings) as normalized time, so they scale with
playback speed. Use **Tools -> RPG -> Attack Events** to place them (section 13).

### 7.6 StateMachineBehaviours

| Behaviour | On | Calls |
|---|---|---|
| `PlayerAttackState` | `Attacks_SubState` node in MageAnimationController | `PlayerAttack.OnAttackAnimationStart / Update / End` |
| `EnemyAttackState` | Attack states in EnemyAnimationController and SummonAnimationController | `ICombatAnimationReceiver.OnAttackAnimationStart / End` (Enemy or Summon) |
| `SummonAwakenState` | `Skeletons_Awaken_Floor` in SummonAnimationController | `Summon.OnAwakened()` when the rise clip is left |

All find their target with `animator.GetComponentInParent<...>()` and cache it. **Every attack state
needs `EnemyAttackState`** - without it `isAttacking` never changes and the character requests a new
swing every frame.

### 7.7 Summons (Mage skill)

`Ranged_Magic_Summon` (AttackIndex 31, delivery `Summon`) is `Class_Mage.skill`. The clip's contact
event calls `PlayerAttack.DealAttackDamage`, whose Summon branch calls
`PlayerSummons.Spawn(ability, damage)`.

- **Damage**: `round(baseAttackDamage x damageMultiplier)`, **without** item `damageBonus` (the Axe's
  +25 on every skeleton hit would be absurd). Summons scale with the character, not the weapon.
- **`PlayerSummons`** (Player root) - the one place that decides how many summons exist:
  - spawn points: a row in front of the player (`spawnForward`, ability `summonSpacing`), each moved
    onto the NavMesh with `NavMesh.SamplePosition` (an agent created off the mesh never moves);
  - cap: past `maxActiveSummons` the oldest despawns first; `FreeSlot()` gives each one its own
    follow slot;
  - `DespawnAll()` on `GameEvents.OnPlayerDied` and on a class switch (6.3).
- **`Summon`** (summon prefab root; also an `ICombatAnimationReceiver` and an `ICombatTarget`):
  ```
  awakening  -> nothing until the rise clip ends (SummonAwakenState; awakenTimeout = safety net)
  no target  -> stand on its slot around the player (followRadius, 4 diagonals, then a wider ring);
                walk back once the player is further than followDistance
  target     -> nearest living Enemy within aggroRange of the summon AND leashRange of the player;
                kept until it dies or leaves the leash (searched every retargetInterval, only when idle)
  in range   -> stop, face, swing (attackIndex: 0 slice, 1 stab). Damage on the contact event, with
                the same range / dodge / arc rules as Enemy
  ```
  - Health (`maxHealth` 15), flinch limited by `flinchImmunity`, hurt / death clips through
    `RandomSound`. At 0 HP, or when `summonLifetime` runs out, or pushed out by the cap ->
    `Despawn()`: death clip, collider + agent off, removed after `despawnDelay`.
  - **Walk speed matches the feet**: Animator float `WalkSpeed` (multiplier on Running_A) =
    agent velocity / `walkAnimSpeed` (3.3 m/s, measured from the clip), clamped 0.5-3, plus `FootSync` (8.2).
    Skeletons_Walking limps: its planted foot moves 0.2-1.1 m/s, so it slides at any constant speed.
  - Capsule + agent radius 0.5. `SandStamper` radius 0.25, strength 0.8 (lighter trail, 19).
- **`SummonAnimationController`**: Skeletons_Awaken_Floor (default) -> Idle_B, Move (Running_A,
  loops, `WalkSpeed`), Slice_Horizontal / Stab (both with `EnemyAttackState`), Hit_A, Death_A.
- **Layer `Summon` (9)**: the player walks through own summons (Summon / Player off in the collision
  matrix), fireballs and arrows pass through them (projectile Rigidbody `Exclude Layers` = Summon),
  enemies find them through `playerLayer` (8.2).
- **Variants** (later): a Prefab Variant of `Summon_Prefab` with another `moveSpeed`; for another walk
  clip an Animator Override Controller of SummonAnimationController and that clip's `walkAnimSpeed`.
  Second `AbilityDefinition` with `summonPrefab` = the variant.

### 7.8 Moving while attacking (`PlayerAttack.attackMovement`)

One dropdown on the Player prefab decides how attacks and movement mix. **Value: `Free`** - decided
as the default for now (it looks right with the legs layer). The rooted modes stay available.

| Mode | While the swing is committed (before the hit) | After the hit |
|---|---|---|
| `Free` | Full speed. Legs run from the `LegsWhileAttacking` layer, upper body attacks | Full speed |
| `RootThenCancel` | Speed x ability `moveWhileAttacking` (0 = rooted) | From `moveCancelFrom`, movement input cuts the follow-through: CrossFade to `Base Layer.Locomotion` (0.1 s) |
| `RootUntilEnd` | Speed x `moveWhileAttacking` | Rooted until the clip ends (Diablo 2 style) |

- **`MoveFactor`** (property, 0-1): read by `PlayerController.FixedUpdate` every physics step.
  1 when `Free`, when not attacking, or once the swing was cut by movement; otherwise the ability's
  `moveWhileAttacking`. It only reads state the swing already tracks - no new timers (rule 3).
- **`TryCancelIntoMovement()`**: called by `PlayerController.Update` on any movement input. Cuts only
  in `RootThenCancel`, only after the contact event (`contactDone`), not while a combo step is pending,
  and only past `moveCancelFrom`. The crossfade leaves `Attacks_SubState`, so `PlayerAttackState`'s
  exit ends the attack normally.
- `cancelFrom` (queued attack cuts the clip) and `moveCancelFrom` (movement cuts the clip) are
  separate on purpose: walking away may be allowed earlier than chaining the next swing.
- A dodge / evade is not planned for now (only needed if a rooted mode becomes the default).

---

### 7.9 Leap (abilities with `leapDistance` > 0)

D2-style Leap Attack: the leap length comes from the situation, the airtime follows the length,
and the chop always lands after touchdown.

- **Clock**: the clip's normalized time (`swingTime`, from `PlayerAttackState`). `leapFrom` = take-off,
  `leapTo` = landing - measured from the JumpChop hips curve (frames ~5.5 and ~21 of 40). No seconds and
  no clip lengths in code, so it works at any `animationSpeed`.
- **Take-off** (`PlayerAttack.StartLeap`, when `swingTime` reaches `leapFrom`):
  - aim = stick / WASD direction, else facing;
  - target = nearest living enemy inside `leapTargetAngle` whose EDGE is within `leapDistance`
    (`FindLeapTarget`); land `LeapGap` (0.1 m) in front of it. No target = the full distance (escape);
  - `PlayerController.BeginLeap` turns to the direction and shortens it for walls / missing ground;
  - the airborne part plays faster for a short leap:
    `AttackSpeed = animationSpeed * attackSpeed * clamp(leapDistance / distance, 1, leapMaxSpeedUp)`.
    Full distance ~0.53 s in the air, 3 m twice as fast, an adjacent enemy = a quick hop in place.
- **Flight**: every animator update `SetLeapProgress(InverseLerp(leapFrom, leapTo, swingTime))`;
  the controller follows the path with a capped velocity (`leapMaxSpeed`). The Rigidbody stays on the
  ground - the clip's own arc lifts the model.
- **Landing** (`swingTime >= leapTo`): `AttackSpeed` back to normal, `FinishLeap` (one last physics step
  onto the end point). The contact event (0.576) then deals the damage.
- Cancelled by a new swing, the chain ending early, or a class switch (`CancelLeap`).
- Scene-view gizmo (`DrawLeapGizmo`, Player selected): faint circle = reach (edge to edge), cyan
  lines = target cone and aim.
- Later: mouse targeting (clicked enemy / ground point = the wanted distance), improved leap through
  progression (phase B), a Game-view indicator.

---

## 8. Enemies

### 8.1 Structure

```
Enemy_0_with_sword  (Prefabs/Core)
  Enemy, NavMeshAgent + CapsuleCollider (radius 0.5), AudioSources, SandStamper (19)
  EnemyHealthBar (world-space canvas child)
  Skeleton_Minion (visual)
    Animator (EnemyAnimationController, EnemyAttackState on the Attack state)
    AnimationEventRelay
Enemy_0_with_sword_Boss_Variant   prefab variant: bigger, more HP, neverFlinch, 360 degree swing
Enemy_1_Runner                    prefab variant: runs (Running_A via EnemyRunnerAnimationController),
                                  faster swings, less HP (8.5)
Enemy_3_Knight                    NOT a variant: a copy with another model, controller and sounds (8.5)
```

### 8.2 Behaviour (`Enemy.Update`)

```
dead / player dead               -> do nothing
mid-swing (or requested)        -> TickAttackMove(): stand, or follow with walking legs
target invalid (dead, destroyed, further than detectRange + loseTargetMargin) -> drop it
no target -> every retargetInterval: FindTarget()
no target -> idle
EdgeDistanceToTarget() <= attackRange -> TickAttack()
otherwise                             -> TickChase()
```

- **Targets = `ICombatTarget`** (`Root`, `Radius`, `IsAlive`, `TakeDamage`), implemented by
  `PlayerHealth` and `Summon`. `FindTarget()`: `Physics.OverlapSphere(detectRange, playerLayer)`,
  then `GetComponentInParent<ICombatTarget>()` on each collider, nearest alive one wins. `playerLayer`
  = **Player + Summon**. The enemy never knows whether it is fighting the player or a skeleton.
- **Sticky**: the target is kept until it dies or walks away, so the enemy doesn't flip between two
  targets every frame. Effect: an enemy that chases you turns to your summons once you run off.
- **`SetTarget()`** is the one place that changes the target; it also sets the agent's
  `stoppingDistance` (each target has its own radius).
- `IsValidTarget` casts to `UnityEngine.Object` for the null check: an interface variable hides
  Unity's "destroyed object == null".

- **Edge distance**: ranges are measured between the capsules' surfaces, so a scaled-up boss doesn't
  need a bigger `attackRange` just because its body is wider. Radii include `lossyScale`.
- **TickChase**: `NavMeshAgent.SetDestination(target)`. The agent paths around obstacles (boxes,
  walls). `stoppingDistance = max(attackRange, 0.05) + bodyRadius + target.Radius` so the agent stops
  at the edge of attack range instead of pushing into the target.
  - **Facing factor**: `agent.speed = moveSpeed x clamp(dot(forward, desiredVelocity), 0.3, 1)`. While
    the body still turns toward the path it slows down, so it doesn't drift sideways with the walk
    clip playing forward.
  - **`ForwardSpeed()`** = real agent velocity along the facing direction (sideways drift, being
    pushed by another agent, and walking backwards don't count). `isMoving` = `ForwardSpeed() > 0.15`
    (blocked by another enemy = idle), and `MoveAnimSpeed` uses it too.
- **Aggro on damage**: every hit arrives as `TakeDamage(damage, type, attacker)`; the attacker is the
  player (`PlayerAttack.CombatSelf` - melee and its projectiles) or a `Summon`. The enemy switches to
  the attacker and stays **locked** for `aggroMemory` (4 s, renewed by each hit from the same
  attacker). While locked it keeps chasing up to `aggroChaseRange` (12 m) instead of
  `detectRange + loseTargetMargin`, so an archer shooting from range gets chased. A hit from someone
  else during the lock does not steal the target (no spinning between the player and a summon).
  `TakeDamage(int)` still exists = physical hit with no attacker (no aggro).
- **Stopping**: when attacking / idle the agent is stopped and its `velocity` is zeroed, so it doesn't
  slide into the player with leftover momentum. `isOnNavMesh` is checked before every agent call.
- **TickAttack**: stop, `FaceTarget()` (`turnSpeed` deg/s). Swing only when recovery is over **and**
  the target is inside the `attackAngle` cone in front. Sets `AttackSpeed` (= `attackAnimSpeed`),
  `AttackIndex` + `Attack` trigger - nothing else.
- **Moving while attacking** (`TickAttackMove`): from the request to the end of the clip the swing is committed.
  Target still in range = the enemy stands. Target stepped back = it follows at `moveSpeed x attackMoveFactor`
  (0.6), turning only `attackTurnSpeed` (90 deg/s), so a dodge to the side still works. The legs walk from the
  Animator layer `LegsWhileAttacking` (`LegsMask`, one state with the move clip at `MoveAnimSpeed`), weight 1
  only while the body really moves - the player's system (5.3). The layer is in EnemyAnimationController
  (runner, zombie and boss get it through their overrides) and in KnightAnimationController.
  `attackMoveFactor` 0 = rooted swings.
- **DealAttackDamage** (contact-frame event): the swing is committed but can still miss:
  - target stepped back beyond `attackRange + dodgeMargin` -> miss
  - target outside the `hitAngle` arc -> miss (360 = full circle, used by the boss)
  - otherwise `target.TakeDamage(attackDamage)`: returns false when the target avoided it (dash window)
- **Attack sounds**: `PlayAttackSound` (contact-frame event) plays only the swing, `attackSwingClips`, hit or
  miss. The impact, `attackHitClips`, plays from `DealAttackDamage` and only when the hit landed. So a dodged
  swing is just air. Never put an impact sound in the swing list. `Summon` works the same way. The clip on
  the AudioSource itself is not used.
- **Flinch**: `TakeDamage` always removes health, but plays `Hit_A` at most once per `flinchImmunity`
  seconds - so a combo can't stun-lock an enemy forever. `neverFlinch` disables it (bosses).
- **Hurt sound**: `PlayHitSound` (Hit_A event, so only on a flinch) plays one clip from `getHitClips`
  through `enemyGetHitSound`; **death**: one clip from `dieClips` through `enemyDieSound`. Both via
  `RandomSound` (8.6). Empty array = the AudioSource's own clip.
- **Death**: drops a `CubeCollectible` gold pickup worth `goldReward`, plays the death animation,
  destroys itself after 2.5 s.
- **Move clip speed**: with `moveClipSpeed` > 0 the move state plays at `ForwardSpeed()` /
  `moveClipSpeed` (Animator float `MoveAnimSpeed`, clamped 0.5-2.5), so the feet match the ground.
  0 = off, the clip always plays at speed 1 (then the feet slide).
- **Feet and speed** (`FootSync`, enemies and summons): the agent is never faster than the legs show. While idle blends
  into the run (0.25 s) the speed grows with the blend, in a flinch the body stands. Controllers need the state tags
  **Move** (walk / run state, base layer) and **Flinch** (Hit_A); without Move the enemy only creeps at 0.35 m/s.
- **Swing into walk** (`Enemy.WalkOn`): when the target has walked off and the hit is done, the rest of the swing blends
  into the walk, at the same step the legs layer shows. The stab now also leaves its clip at 68 %: from there on
  Melee_1H_Attack_Stab drags the planted foot back over the floor.
- **Player death**: listens to `GameEvents.OnPlayerDied` and stops attacking the corpse.

The ground needs a `NavMeshSurface` (AI Navigation package). **Re-bake** it after moving obstacles.

### 8.3 Inspector values that matter

| Field | Effect |
|---|---|
| `attackRange` | Edge-to-edge distance at which it starts swinging |
| `detectRange` | Distance at which it starts chasing |
| `attackRecovery` | Pause after a swing ends before the next can start |
| `attackAngle` | Must face the player within this cone to *start* a swing |
| `hitAngle` | Player must be inside this arc at the contact frame to *get hit* |
| `dodgeMargin` | How far past `attackRange` a committed swing still connects |
| `flinchImmunity` / `neverFlinch` | Stun-lock protection (a push / stun hit ignores the immunity, 21.3) |
| `knockbackResist` | 0 = full knockback / stun, 1 = immune (Boss variant 0.8) |
| `knockbackTime` | Seconds a knockback slide takes (0.25) |
| `moveSpeed`, `turnSpeed` | Chase speed / facing speed |
| `moveClipSpeed` | m/s the move clip covers at speed 1 (Walking_B ~1.1, Running_A ~3.3). 0 = don't scale |
| `attackMoveFactor` | Speed during a swing when the target steps back, x `moveSpeed` (0.6). 0 = rooted |
| `attackTurnSpeed` | deg/s the body may turn while it does that (90) |
| `attackAnimSpeed` | Attack clip playback speed (events stay on the right frame - normalized time) |
| `playerLayer` | What it can attack: **Player + Summon** |
| `retargetInterval`, `loseTargetMargin` | How often an idle enemy searches; how far beyond `detectRange` a target is dropped |
| `aggroChaseRange`, `aggroMemory` | After a hit it follows the attacker up to this far, for this many seconds. Shot from further away: 5 m more than the shot's distance |
| `goldReward`, `goldPickupPrefab` | Loot |

### 8.4 `EnemyHealthBar`

World-space slider above the enemy. Subscribes to the enemy's own `OnHealthChanged` (per-enemy C#
event, not `GameEvents`) and billboards toward the camera in `LateUpdate`. An enemy whose shield has strength (21.9) gets
a second, thin steel bar above it.

### 8.5 Enemy types

| Prefab | Base | Move clip | HP | Move speed | Attack | Notes |
|---|---|---|---|---|---|---|
| `Enemy_0_with_sword` | - | **Running_A** (`moveClipSpeed` 3.3) | 90 | 3 | Slice, dmg 2, recovery 0.4 | detectRange 6, gives up at 12, chases an attacker up to 16; gold 8, XP 15 |
| `Enemy_0_with_sword_Boss_Variant` | variant | Walking_B (`moveClipSpeed` 2.1) | 150 | 2.6 | recovery 0.7, dmg 4, hitAngle 270 | scale 2, neverFlinch, knockbackResist 0.8 |
| `Enemy_1_Runner` | variant | **Running_A** (`moveClipSpeed` 3.3) | 20 | 4.2 | `attackAnimSpeed` 1.3, recovery 0.15 | detectRange 7, flinchImmunity 0.8, gold 8 |
| `Enemy_2_Zombie` | variant | **Zombie_Walk** (`moveClipSpeed` 0.7) | 60 | 0.9 | Zombie_Attack (double claw), dmg 3, recovery 0.9 | no sword, no cloak, turnSpeed 200, detectRange 5, gold 6 |
| `Enemy_3_Knight` | own prefab | **Running_A** (`moveClipSpeed` 3.4) | 120 | 3.4 | 4 attacks (list), dmg 4, recovery 0.6 | Blocks with the shield (21.9). detectRange 7, flinchImmunity 2, knockbackResist 0.3, gold 15, XP 25 |
| `Enemy_4_Knight_Strong` | variant of the Knight | Running_A | 220 | 3.1 | dmg 6 | scale 1.25, blocks everything from the front until its shield strength (2) is gone, then staggers 1.6 s (21.9), gold 30, XP 60 |
| `Enemy_5_Skeleton_Knight` | variant of the Knight | Running_A | 120 | 3.4 | dmg 4 | horned skull, knight body, bone arms and legs (21.13). Fights like the Knight. gold 15, XP 25 |
| `Enemy_6_Skeleton_Knight_Strong` | variant of the Knight | Running_A | 220 | 3.1 | dmg 6 | horned skull, full plate. Fights like the strong Knight. gold 30, XP 60 |
| `Enemy_7_Skeleton_Knight_Elite` | variant of the Knight | Running_A | 350 | 3.2 | dmg 8 | skull in the Knight's helmet with visor, red cape, scale 1.35, shield strength 3, strikes back more often, always a potion, gold 60, XP 150 |
| `Enemy_8_Skeleton_Archer` | variant of the Knight | Running_HoldingBow | 60 | 3.4 | dmg 4 | hooded skeleton with a bow: quick, normal damage (21.15). gold 15, XP 25 |
| `Enemy_9_Skeleton_Crossbow` | variant of the Knight | Running_HoldingRifle | 70 | 3.2 | dmg 8 | the same with a crossbow: double damage to armour, reloads 2 s after every shot (21.15). gold 20, XP 35 |

The base skeleton and the runner share the same run. The runner is a Prefab Variant (inherits every fix to the base) whose Animator uses
**`EnemyRunnerAnimationController`** - an *Animator Override Controller* of EnemyAnimationController
that swaps only Walking_B -> Running_A. States, parameters and `EnemyAttackState` stay shared.
`moveSpeed` 4.2 is just under the slowest class (Barbarian 4.6), so the player can still outrun it.
Running_B (~5 m/s, measured roughly) is the faster option, but its clip has Loop Time off.

**Zombie**: Prefab Variant made by `RPG Scene Builder -> Build Zombie Variant + Enemy Colours` (13).
Its Animator uses **`ZombieAnimationController`** (override of EnemyAnimationController): Walking_B ->
Zombie_Walk, Idle_B -> Zombie_Idle, Idle_A -> Zombie_CombatIdle (21.5), all three attack states -> Zombie_Attack (Dualwield_Chop with
the zombie muscles, contact at 0.70 = the second claw). The clips come from the Clip Muscle Edit
recipes in `Animators/Zombie` (13). Bone sounds for now.

**Knight** (first human enemy, a test for "humans are the enemies"): `Enemy_3_Knight` is a standalone prefab
(the model child differs, so it can't be a variant: changes to the base prefab don't reach it). KayKit
`Knight.fbx` (now imported as Humanoid) with `sword_1handed` and `shield_badge_color` in the hand slots. No glowing orb, no facing cube, health bar a bit higher (helmet).
- **`KnightAnimationController`** started as a copy of EnemyAnimationController and is its own asset, so new
  attacks here never touch the skeletons. Moves with Running_A. All attacks have `EnemyAttackState` and use
  `AttackSpeed`; which ones it uses is the list `Enemy.attackMoves` (21.9):

  | attackIndex | Clip | Contact |
  |---|---|---|
  | 0 | Slice_Horizontal | 0.21 |
  | 1 | Stab | 0.27 |
  | 2 | Slice_Diagonal | 0.43 |
  | 3 | Chop (overhead, slow) | 0.59 |

  Unused states of the original were left out. New attack: 14, "Add a new enemy type".
- **Visor**: the FBX visor is skinned to the head bone, so moving its Transform does nothing. The prefab hides it
  and shows the same mesh as a normal object, `Visor (rotate X)`, a child of the head bone with its pivot on the
  hinge. Rotation X: 0 = open, 50 = closed (now).
- New controllers need the `LegsWhileAttacking` layer, or the feet slide during a moving swing.
- As a boss: scale it up like the Boss variant, `neverFlinch`, `knockbackResist` 0.8, more HP.
- In the ORIGINAL controller the Stab state has no `EnemyAttackState`: add it before a skeleton uses `attackIndex` 1.

**Drops**: gold always, a health potion sometimes: `Potion Prefab` + `Potion Chance` on `Enemy`. Now: runner 0.1,
skeleton 0.15, zombie 0.2, Knight 0.35, strong Knight 0.6, boss 1 (21.11).

**Colours**: every enemy type has its own tinted body material (`Materials/Enemies`): base white,
runner pale yellow, boss dark red, zombie green. Set by the same builder; change the colour on the
material, not on the prefab.

Clip speeds were measured from the FBX: the planted foot's backward speed during ground contact.
Walking_B ~1.1, Running_A ~3.4, Skeletons_Walking ~0.7 m/s.

### 8.6 Sounds: `RandomSound`, and why skeletons don't grunt

- `RandomSound.Play(source, clips, pitchVariation, lastIndex)` (static): one clip from a set,
  **never the same one twice in a row**, random pitch, `PlayOneShot`. Returns the index to keep.
  `Enemy` and `Summon` keep the last index in a **static** field, so two skeletons hit or killed back
  to back sound different too.
- **Diablo 2 reference** (`MonSounds.txt` / `Sounds.txt`, 1.13 data): skeletons have **no voice** - no
  attack shout, no idle sound; 7 get-hit and 5 death variants (bone sounds), very quiet bone-rattle
  footsteps (even quieter for a necromancer's skeletons). Zombies have attack / idle groans. Every
  player class has 5 get-hit grunts in its own voice.
- Skeletons (enemy and summon): hurt = Skeleton_Hit_01/02 + Bone_Hit_01-04; death =
  skeleton-death_by_mellau_preview + Bone_Death_01-03. `zombie-hit` (a voiced "uhh") is player-only.
  `EnemyDeathVoice(2).wav` (identical files, a human voice) is used by the Knight.
- Knight: hurt = impactPlate_light / _heavy (metal plate), death = EnemyDeathVoice, swing = sword_whoosh, impact = stab_knife_02 (same as skeletons).
  First picks from the clips in the project.
- Zombie attack: swing = `Zombie_Swing_01/02` (soft arm whoosh, `Dash_Whoosh` slowed down and low-passed), impact =
  impactPunch_heavy_002-004. Set as overrides on the variant. `attackSwingVolume`: 0.25 for swords (at 0.5 the
  whoosh was as loud as the stab), 0.3 for the zombie.
- `Bone_Hit_*` / `Bone_Death_*` were **generated** (modal "bone clack" synthesis + noise + small room)
  and matched to Skeleton_Hit_01/02 by noisiness / brightness. `Player_Hurt_Low` / `_Soft` are
  pitched variants of the existing grunts. Replace any that sound synthetic with real recordings.
- Hurt sounds follow the flinch (Hit_A event), so `flinchImmunity` also limits how often a skeleton
  makes them. A scene override of 0 = a hurt sound on every hit.
- **By damage type**: `Physical` hits use `getHitClips`. Other types use the matching entry of
  `elementalHitClips` (type + clips); no entry, or an empty list = **no hurt sound**. Skeletons have
  none, so a fireball no longer plays the bone crack - its own impact sound (the ability's
  `hitSounds`) still plays. A future zombie can add a Fire entry with burning groans. Ice hits work the same way (no
entry = only the ice ball's own shatter).
- `Ice_Cast_01-03` / `Ice_Hit_01-03` (Ice_Staff) were **generated**: swept-noise whoosh + inharmonic
  'crystal' partials for the cast; crack + low thump + falling shard pings for the hit, small room.
  Replace with recordings when available.

---

## 9. Items, inventory, equipment, shop, saving

### 9.1 `ItemData` (ScriptableObject, `Create -> RPG -> Item`)

| Field | Meaning |
|---|---|
| `itemName`, `icon`, `description` | Identity. **`itemName` is the save key** - renaming breaks old saves. `icon` is filled by Generate Item Icons |
| `price` | Shop price |
| `slot` | `None, Head, Chest, RightHand, LeftHand` |
| `defenseBonus` | Armour points: size of the armour bar (5.4) |
| `bodyParts` | Chest items: a `BodyPartSet` the body wears meanwhile, real armour (21.13). Empty = the class's own chest piece |
| `damageBonus` | Added to every player hit |
| `attack` | `AbilityDefinition` this item grants in the RightHand slot |
| `allowedClasses` | Empty = every class. Otherwise only these classes may buy / equip |
| `requiredLevel` | Player level needed to buy / equip (1 = none). `EquipmentManager.WhyCantUse` gives "Needs level 3" |
| `equipPrefab`, `equipPositionOffset`, `equipRotationOffset` | Weapon / shield model spawned at the hand socket |
| `outfitColor` | Tint for the chest piece, the colour swatch (no icon) and the generated icon |

`CanBeUsedBy(class)` and `AllowedClassNames()` ("Mage, Rogue" / "Any") live on `ItemData`.

### 9.2 Ownership vs equipment

| Script | Owns |
|---|---|
| `InventoryManager` | The list of **owned** items and **gold**. `AddGold`, `SpendGold`, `AddItem` (auto-equips into its slot), `RemoveItem`, `EquipOwnedItem`, `OwnsItem` |
| `EquipmentManager` | A `Dictionary<EquipSlot, ItemData>` of **equipped** items. `Equip` (refuses unusable items), `Unequip`, `UnequipUnusable`, `GetTotalDefense`, `GetTotalDamageBonus`, `CurrentAttack`, `CanUse`. Fires `OnEquipmentChanged` |
| `CharacterVisualController` | Listens to `OnEquipmentChanged`. Shows / hides head + chest pieces, tints the chest, spawns weapon / shield prefabs at the hand sockets |

An item can be owned but not equipped (bought a second hat, or switched to a class that can't use it).

### 9.3 Shop

```
Merchant (prefab)
  ShopKeeperInteraction   trigger collider; E / Interact button toggles the shop while in range,
                          auto-closes when the player walks away
  ShopUIController        opens / closes ShopUIRefs.shopPanel
  ShopManager             itemsForSale list -> one grid cell per item, Buy / Sell

ShopCanvas (prefab)
  ShopUIRefs              shopPanel, goldText, itemButtonContainer, itemButtonPrefab, close button,
                          inventoryPanel, inventoryRowContainer, inventoryRowPrefab, inventory close button
```

`ShopManager` - Diablo-2 style, **same layout as the inventory** (9.4; panel 1800x900 at 1920x1080,
built by `Build Inventory + Shop Grid`, refs in `InventoryGridRefs` on `ShopCanvas/ShopPanel`):
- Left: **your gear** (equipment slots, to compare). Right: the merchant's items, one cell each with
  the **price** in the corner (gold = affordable, red = too expensive, grey "Owned").
- Bottom: details (slot, price, bonuses, attack + damage type, classes, description), **Buy** button
  showing the price or why not ("Owned", "Mage only", "Need 10 g"). **Sell**: tab *Your items*, select, press Sell (21.12).
- Tap a cell = select, tap it again (or Buy) = buy. `TryBuyItem`: `SpendGold` + `AddItem` (which equips).
- Several merchants share ONE ShopPanel: only the merchant whose shop is open draws it and owns its
  buttons (`ShopKeeperInteraction.OpenShop` -> `ShopManager.Show()` / `Hide()`, X wired on open).
- Header: "Gold: N". Redraws on `OnGoldChanged`, `OnInventoryChanged`, `OnEquipmentChanged`,
  `OnPlayerClassChanged`.

### 9.4 Inventory panel - `InventoryUIController`

On the Player. Tab, the HUD BAG button (`GameEvents.OnInventoryPressed`) or the X button toggles it.
Diablo-2 style, wide panel (1800x900 at 1920x1080, cells 160, labels 22-44), built by **`RPG Scene
Builder -> Build Inventory + Shop Grid`** (13); its refs live in `InventoryGridRefs` on `ShopCanvas/InventoryPanel`:

- **Left - equipment**: Head, Weapon (RightHand), Chest, Shield (LeftHand) slots. Empty = slot name.
- **Right - items**: a scrolling 6-column grid, one `InventoryCellView` per owned item (copied from the
  inactive `CellTemplate`): icon (or the item's `outfitColor` swatch), name, gold **E** badge when
  equipped, dark cover when the current class can't use it.
- **Bottom - details**: name, slot, armour / damage bonus, attack (+ damage type), allowed classes,
  description; **Equip / Unequip** button ("Mage only" and disabled when the class can't use it).
  Header: total Armour / Damage from equipment.
- Tap a cell = select (gold frame). Tap the selected cell again, or the button = equip / unequip.
  Tapping a filled slot selects its item.
- Redraws on `OnInventoryChanged`, `OnEquipmentChanged` and `OnPlayerClassChanged`. A selection that
  is no longer owned is cleared.

### 9.5 Gold

- Enemies drop a `GoldPickup` (`CubeCollectible` prefab: spins, bobs). On trigger with the `Player`
  tag -> `InventoryManager.AddGold(amount)`.
- Every gold change fires `GameEvents.GoldChanged(gold)` -> HUD + shop.

### 9.6 Saving - `SaveSystem` (static, PlayerPrefs)

| Key | Value |
|---|---|
| `SaveScene` | scene name, where Continue goes. A portal saves the scene behind it |
| `SaveClass` | class asset name (`Class_Barbarian`) |
| `SaveLevel`, `SaveXp` | int, int (XP inside the level) |
| `SaveGold` | int |
| `SaveOwnedItems` | comma-separated `itemName`s |
| `SaveEquipped_<Slot>` | `itemName` or empty, one per slot |

- **Save**: the pause menu's Save button (`SaveSystem.Save(PlayerRefs)`). Portals save too (21.10).
- **Load**: `InventoryManager.Start` -> `SaveSystem.Load(PlayerRefs, ItemDatabase)`. Order: **class ->
  level / XP -> gold / items**, because equipping checks the class and `requiredLevel`.
- A save with a class skips the class picker (`SaveSystem.HasProgress`, `ClassSelectMenu.OpensOnStart`).
  Older saves (no class) still load their items and show the picker.
- **Clear**: pause menu New Game (-> class picker, level 1), or `RPG Scene Builder -> Clear Save Data`.
- Not saved yet: health (a load starts at full), position / checkpoint (20.6).
- `ItemDatabase` (on the Player) must list every `ItemData` **and every class** - use `RPG Scene Builder
  -> Refresh Item Database` after creating items or classes.

---

## 10. UI

| Canvas prefab | Scripts | Contents |
|---|---|---|
| `PlayerHealthBarCanvas` | `PlayerHealthUI`, `PlayerStatsHUD`, `PlayerUIRefs` | Health slider, class + gold text under it, death panel |
| `ShopCanvas` | `ShopUIRefs` | Shop panel, inventory panel |
| `PauseMenuCanvas` | `PauseMenu`, `PauseUIRefs` | Pause panel. The prefab has Continue / Save / New Game / Restart / Quit; `PauseMenu.AddButtons` adds How to play / Settings / Save + Main menu as copies and puts all in the order of `ButtonOrder` |
| `HUDCanvas` | `VirtualJoystick`, `AttackButtonRelay`, `InteractButtonRelay`, `DashButtonUI`, `SkillButtonUI`, `HUDMenuButtons`, `WeaponBarUI`, `HudLayout` | Touch controls, or the small keyboard look (21.10). `HUDMenuButtons` builds II (pause), BAG (inventory) and SKILLS top-right in code, using the ATTACK button's sprite |
| (built in code) `ClassSelectCanvas` | `ClassSelectMenu` on GameManager | Class picker (sorting order 50) |
| (built in code) `ControlsHelpCanvas` | `ControlsHelpMenu` on GameManager and MainMenu | How to play: "What is what" + "Controls" (sorting order 60). Columns side by side in landscape, stacked in portrait; text shrinks to fit |
| (built in code) `GoalCanvas` | `GoalGuide` on GameManager | Short messages; goal text above the map; gold arrow if the option is on (sorting order -1, under the HUD), 21.11 |
| (built in code) `MapCanvas` | `MiniMap` on GameManager | Round see-through map (sorting order -1), 21.12 |
| (built in code) `SettingsCanvas` | `SettingsMenu` on GameManager and MainMenu | Graphics, touch controls, volume (sorting order 60) |
| (built in code) `MainMenuCanvas` | `MainMenu` on MainMenu | Picture, title, buttons |

**Canvas scaling**: HUD = Scale With Screen Size, reference 1920x1080, match 0.5 (same scale as the old
1080x1920 - with match 0.5 only the reference AREA matters - but it reads right for a landscape game).
HUD sizes in canvas units: ATTACK 300 (label 58), SKILL / DASH / USE 210 (label 44), joystick 340 with
a 140 handle, II / BAG 160 (label 44). On a 2400x1080 phone the canvas scale is ~1.12, so ATTACK is
~335 px. Pause buttons: 380x72 (label 34) at 1280x720, ~1.7x on a 1080p phone. `PauseMenuCanvas`
and `PlayerHealthBarCanvas` = Scale With Screen Size, reference **1280x720**, match 0.5 (before:
Constant Pixel Size, tiny on phones) - about 1.5x on a 1080p screen. Code-built canvases use
1920x1080, match 0.5. `ShopCanvas` = Scale With Screen Size 1920x1080, match 0.5 (set by Build
Inventory + Shop Grid).

**Modal screens and the time scale**: the class picker and the controls screen set
`Time.timeScale = 0` and restore the EXACT value they found (the controls screen opened from the pause
menu restores 0). `PauseMenu.TogglePause` does nothing while another screen holds the time at 0, so
Resume can't un-freeze the game under the picker.

**Music**: `MusicManager` on the GameManager prefab creates its own 2D AudioSource and loops
`Music_Crypt_Loop.ogg` (generated, licence-free, 64 s seamless, Load Type Streaming) at volume 0.35.

- **`PlayerHealthUI`**: slider driven by `GameEvents.OnPlayerHealthChanged`.
- **`PlayerStatsHUD`**: builds a two-line Text (`Mage` / gold-coloured `Gold: 120`) anchored under the
  `Slider` child's bottom-left corner. Listens to `OnGoldChanged` and `OnPlayerClassChanged`. Phase B
  adds the level here.
- **`PauseMenu`**: Esc toggles; `Time.timeScale = 0` while paused. Restart / New Game reset the time
  scale before reloading (otherwise the new scene loads frozen).

### `GameEvents` - the full list

| Event | Fired by | Listened to by |
|---|---|---|
| `OnPlayerHealthChanged(current, max)` | `PlayerHealth`, `PlayerClass.SetClass` | `PlayerHealthUI` |
| `OnPlayerArmourChanged(current, max)` | `PlayerHealth` | `PlayerStatsHUD` |
| `OnGoldChanged(gold)` | `InventoryManager` | `PlayerStatsHUD`, `ShopManager` |
| `OnInventoryChanged()` | `InventoryManager` | `InventoryUIController`, `ShopManager`, `WeaponSwitcher` |
| `OnPlayerClassChanged(class)` | `PlayerClass` | `PlayerStatsHUD`, `ShopManager`, `InventoryUIController` |
| `OnPlayerHealed(player, amount)` | `PlayerHealth.Heal` | `CombatFeedback` (green number) |
| `OnNotice(text)` | `TreasureChest` | `GoalGuide` (short message on the screen) |
| `OnPlayerDied()` | `PlayerHealth` | `Enemy` |
| `OnAttackPressed()` | `AttackButtonRelay` (UI button) | `PlayerAttack` |
| `OnInteractPressed()` | `InteractButtonRelay` (UI button) | `ShopKeeperInteraction` |
| `OnDashPressed()` / `OnSkillPressed()` | `DashButtonUI` / `SkillButtonUI` | `PlayerDash` / `PlayerAttack` |
| `OnDashChanged(PlayerDash)` | `PlayerDash` | `DashButtonUI` |
| `OnWeaponPressed(index)` | `WeaponBarUI` | `WeaponSwitcher` |
| `OnWeaponsChanged(WeaponSwitcher)` | `WeaponSwitcher` | `WeaponBarUI`, `InventoryUIController` |
| `OnSkillUsed(cooldown)` | `PlayerAttack` | `SkillButtonUI` |
| `OnPausePressed()` | `HUDMenuButtons` (II) | `PauseMenu.TogglePause` |
| `OnInventoryPressed()` | `HUDMenuButtons` (BAG) | `InventoryUIController.TogglePanel` |
| `OnControlsHelpRequested()` | How to play button (pause menu, main menu) | `ControlsHelpMenu.Open` |
| `OnSettingsRequested()` | Settings button (pause menu, main menu) | `SettingsMenu.Open` |
| `OnSettingsChanged()` | `GameSettings` | `HudLayout`, `MiniMap`, `GoalGuide` |
| `OnClassSelectClosed()` | `ClassSelectMenu.Close` | `ControlsHelpMenu` (first-start popup) |
| `OnEnemyDamaged(EnemyDamageReport)` | `Enemy.TakeDamage` / `Enemy.Shove` | `CombatFeedback` (numbers, sparks, victim hit stop) |
| `OnHitStop(Animator, seconds)` | `PlayerAttack` (melee hit) | `CombatFeedback` (freezes that Animator) |
| `OnCameraShake(amount)` | `PlayerAttack`, `PlayerDash` (shove) | `TopDownCameraController` |

Pattern for a new event: add `public static event Action<T> OnX;` and
`public static void X(T v) => OnX?.Invoke(v);`. Always unsubscribe in `OnDisable` - static events
outlive scene reloads, so a missing `-=` keeps a destroyed object subscribed.

---

## 11. Input, camera, mobile controls

- **Keyboard**: each script reads its own key (table in section 1).
- **Mobile buttons**: a relay on the same canvas fires a `GameEvents` event, so the canvas never
  references the Player prefab (rule 1).
  - **ATTACK** (bottom-right, 240 px round, centre (-230, 300) from the corner - mirrors the joystick):
    `AttackButtonRelay.OnPointerDown` fires on finger DOWN. The Button's `OnClick` list is empty on
    purpose (OnClick fires on release - laggy, and wiring both would attack twice per tap).
  - **USE** (160 px, up-left of ATTACK): Button `OnClick` -> `InteractButtonRelay` (release is fine there).
  - **DASH** (the old JUMP button, `DashButton`): `DashButtonUI.OnPointerDown` -> `GameEvents.DashPressed`;
    charge dots under the label, a radial overlay while the next charge refills, dimmed at 0 charges
    (all built in code, fed by `GameEvents.OnDashChanged`). Button `OnClick` is empty (press tint only).
  - **SKILL** (160 px, above ATTACK at (-230, 520)): `SkillButtonUI` - pointer down ->
    `GameEvents.SkillPressed`; label = the skill's `displayName`; child `CooldownOverlay` (Image Filled /
    Radial 360, black 65%) unwinds on `GameEvents.OnSkillUsed`; a `CanvasGroup` hides the button when the
    class has no skill (`OnPlayerClassChanged` + initial pull from `GameManager.Instance.Player.Class`).
  - Both use the built-in round Knob sprite, dark translucent, white bold labels.
  - **II / BAG** (130 px, top-right, centres 110 px from the corner, 30 px apart): built by
    `HUDMenuButtons`; Button `OnClick` -> `GameEvents.PausePressed` / `InventoryPressed`.
- **`VirtualJoystick`**: drag handler on the `JoystickBackground` image (HUDCanvas, bottom-left,
  260 px, centre at (230, 300) px from the corner so the thumb can pull down/left without leaving the
  screen). Input is measured from the circle's centre (pivot-independent), clamped to 1, with a
  `deadZone` (0.1). Exposes `Horizontal` / `Vertical` and a static `Instance`. `PlayerController`
  reads it when the keyboard axes are idle.
- **`TopDownCameraController`** (on Main Camera, in the scene): follows
  `GameManager.Instance.Player` with `offset (0, 22, -14)`, `pitchAngle 58`. Dead-zone follow: the
  camera stays still while the player is inside a box around its focus (`deadZone` 3.5 x 2 m, drawn as
  a yellow gizmo); past the edge the focus is dragged along and the camera slides after it with
  SmoothDamp (`slideTime` 0.45 s - higher = slower). Snaps on the first frame; `snapOnBlink` (off) snaps
  on `GameEvents.PlayerTeleported`. Tuning: smaller `deadZone` / `slideTime` = tighter, D2-like follow.
  Camera shake on `GameEvents.CameraShake(amount)`: trauma 0..1, offset = `shakeMaxOffset` (0.5 m) x
  trauma^2 in the screen plane, decays `shakeDecay` (1.8) per second, real time.

---

## 12. Data assets (current values)

### Classes

| Class | HP | Base dmg | Attack speed | Move speed | Unarmed attack | Visual |
|---|---|---|---|---|---|---|
| Mage | 30 | 10 | 1.0 | 6.3 (walk 2.84) | Unarmed_Punch | MagePlayerVisual |
| Barbarian | 50 | 14 | 0.9 | 6.0 (walk 2.7) | Unarmed_Punch | BarbarianPlayerVisual |
| Rogue | 25 | 9 | 1.25 | 7.0 (walk 3.15) | Unarmed_Punch | RoguePlayerVisual |

Class skills: Barbarian = `Skill_Leap` (-> `Skill_Leap_2` at level 3); Mage = `Ranged_Magic_Summon`; Rogue = `Skill_ShadowStep` (21.6).
Dashes (21): Barbarian `Dash_Barbarian` (4.5 m, 2 charges), Rogue `Somersault_Rogue` (6 m leap, 2 charges; 21.6),
Mage `Blink_Mage` (5.5 m teleport, 2 charges). Run speeds raised ~25% in Phase C (were 4.6 / 5.0 / 5.6).

Growth per level (20.2): Mage +3 HP / +1 dmg, Barbarian +6 HP / +1.5 dmg (rounded), Rogue +3 HP / +1.2 dmg.
XP: `Progression_Default` = `100 * level^1.5` per level (100, 283, 520, 800, ...), max level 10.
Enemy `xpReward`: base 10, runner 8, zombie 15, boss 100.

### Abilities

| Ability | AttackIndex | Anim speed | Dmg mult | Range | Combo |
|---|---|---|---|---|---|
| Unarmed_Punch | 10 | 1.15 | 0.5 | 1.2 | -> Unarmed_Kick (at 0.5) |
| Unarmed_Kick | 11 | 1.0 | 0.7 | 1.4 | -> Unarmed_Punch (at 0.55) |
| Attack_1H_Slice | 0 | 1.3 | 1.0 | 1.5 | -> Attack_1H_SliceDiagonal (opens 0.15, at 0.42) |
| Attack_1H_BladeChop | 5 | 1.4 | 1.2 | 1.5 | -> Attack_1H_Stab (opens 0.3, at 0.66; Chop contact 0.594). Not used by any item now |
| Attack_1H_SliceDiagonal | 3 | 1.35 | 1.2 | 1.5 | -> Attack_1H_Stab (opens 0.25, at 0.6) |
| Attack_1H_Stab | 4 | 1.25 | 1.5 | 1.8 | none (finisher) |
| Attack_1H_Chop (Axe) | 5 | 1.1 | 1.3 | 1.4 | none. Sounds: JumpChop_Slam_01-03 / JumpChop_Hit_01-03 |
| Ranged_Bow_Release (Crossbow; plays the clip Ranged_2H_Shoot) | 20 | 1.0 | 1.7 | Projectile: speed 20, range 15, `shieldDamage` 1.5 | none |
| Attack_Bow | 21 | 1.2 | 1.0 | Projectile: speed 18, range 15 | none |
| Attack_Staff_Fireball (Mage_Staff) | 30 | 1.0 | 1.2 | Projectile: speed 12, range 14, damage type **Fire** | none |
| Attack_Staff_Iceball (Ice_Staff) | 30 | 1.0 | 1.1 | Projectile `VFX_Iceball`: speed 13, range 14, damage type **Ice** | none. Sounds Ice_Cast_01-03 / Ice_Hit_01-03 |
| Ranged_Magic_Summon (Mage skill) | 31 | 1.0 | 0.4 (per skeleton hit, no item bonus) | Summon: 2 per cast, 20 s, max 4, spacing 3 | none. Cooldown currently 0 (testing; planned 12 s, animationSpeed 1.5) |
| Skill_ShadowStep (Rogue skill) | 4 | 1.4 | 2.5 | 1.8 | none. Cooldown **4 s**, step 7 m, stun 0.6 (21.6) |
| Skill_Leap (Barbarian skill) | 1 | 1.0 | 1.8 | 2.0 | none. Cooldown **3 s**, displayName Leap, JumpChop sounds. **Leap 6 m**, window 0.14-0.52, speed-up cap 3, cone 90 (7.9) |

Cancel and movement windows (normalized time, all after the contact frame):

| Ability | `cancelFrom` | `moveCancelFrom` | `moveWhileAttacking` |
|---|---|---|---|
| Unarmed_Punch | 0.55 | 0.46 | 0 |
| Unarmed_Kick | 0.5 | 0.5 | 0 |
| Attack_1H_Slice | 0.25 | 0.25 | 1 |
| Attack_1H_SliceDiagonal | 0.46 | 0.46 | 1 |
| Attack_1H_BladeChop | 0.62 | 0.62 | 1 |
| Attack_1H_Stab | 0.3 | 0.3 | 1 |
| Attack_1H_Chop | 0.62 | 0.62 | 1 |
| Ranged_Bow_Release | 0.55 | 0.34 | 1 |
| Attack_Bow | 0.22 | 0.22 | 1 |
| Attack_Staff_Fireball | 0.22 | 0.22 | 1 |
| Attack_Staff_Iceball | 0.22 | 0.22 | 1 |
| Ranged_Magic_Summon | 0.77 | 0.77 | 1 |
| Skill_Leap | 0.7 | 0.7 (default, not saved in the asset yet) | 0 (default) |

Impact values (hit stop, shake, knockback, stun, AoE): table in 21.3.

> Balance note: `cancelFrom` was lowered to the `moveCancelFrom` value on most abilities while
> testing movement. Lower `cancelFrom` = faster attack chaining = more DPS. Re-check when balancing;
> the plan was `cancelFrom` >= `moveCancelFrom`.

### Items (price 10, plate armour 90 / 180)

| Item | Slot | Armour | Dmg | Grants attack | Classes |
|---|---|---|---|---|---|
| Blade | RightHand | 0 | 0 | Attack_1H_Slice | any |
| Axe | RightHand | 0 | 25 | Attack_1H_Chop | any |
| Shield | LeftHand | 8 | 0 | - | Barbarian |
| Hat_For_Mage | Head | 1 | 0 | - | Mage |
| ChestItem_For_Mage | Chest | 2 | 3 | - | Mage |
| Helmet_For_Warrior | Head | 4 | 0 | - | Barbarian |
| Cloak_For_Warrior | Chest | 10 | 0 | - | Barbarian |
| Breastplate | Chest | 15 | 0 | - | Barbarian |
| Full_Plate | Chest | 20 | 0 | - | Barbarian, level 2 |
| Hood_For_Rogue | Head | 1 | 0 | - | Rogue |
| Cape_For_Rogue | Chest | 2 | 0 | - | Rogue |
| Crossbow (60 gold) | RightHand | 0 | 0 | Ranged_Bow_Release | Rogue |
| Bow (two-handed, held in the left hand) | RightHand | 0 | 0 | Attack_Bow | Rogue |
| Mage_Staff | RightHand | 0 | 0 | Attack_Staff_Fireball | Mage |
| Ice_Staff | RightHand | 0 | 0 | Attack_Staff_Iceball | Mage |

> Only the Barbarian gets real armour (up to 32: plate 20 + shield 8 + helmet 4). Mage and Rogue reach 3.

> Balance note: the Axe's `damageBonus 25` is huge compared to base damage 9-14. Expect it to be
> retuned when the progression phase adds stat growth.

---

## 13. Editor tools

| Menu | Script | What it does |
|---|---|---|
| `RPG Scene Builder -> Build MVP Scene` | `MvpSceneBuilder` | Smallest playable scene: 60 m grass field with baked NavMesh, core prefabs, skeleton + runner + zombie + knight. New scene file or the open scene; adds only what is missing. Only spawns - never wires (rule 1) |
| `RPG Scene Builder -> Build Village Scene` | `RPGSceneBuilder` | Greybox village from primitives (`_RPGScene`, materials in `Materials/Village`, made on first use) with the same core prefabs, 7 enemies and a baked NavMesh |
| `RPG Scene Builder -> Rebuild / Clear Village (scenery only)` | `RPGSceneBuilder` | Rebuilds (+ bakes) or deletes `_RPGScene`. Characters and UI stay |
| `RPG Scene Builder -> Build Inventory + Shop Grid` | `InventoryGridBuilder` | Rebuilds `ShopCanvas/InventoryPanel` and `ShopCanvas/ShopPanel` in the same D2-style grid layout (9.3, 9.4) and sets the ShopCanvas scaler to 1920x1080 / 0.5. Safe to run again. On 4:3 tablets the 1800-wide panels are a bit wider than the screen |
| `RPG Scene Builder -> Generate Item Icons` | `ItemIconGenerator` | Renders a 256 px icon for every `ItemData` into `Assets/Icons/Items` and assigns `ItemData.icon`. Weapons / shields: the `equipPrefab`, face-on. Head / chest pieces: the piece on the first allowed class's visual. A non-white `outfitColor` tints the icon. Transparent background (rendered on black and on white, alpha from the difference). Safe to run again - re-run after adding or changing items |
| `RPG Scene Builder -> Set Up Dash Animations` | `DashAnimationSetup` | Makes `Rig_Medium_MovementAdvanced.fbx` Humanoid (avatar copied from CombatMelee), bakes Dodge_* root motion, adds `Dash` / `DashSpeed` + the `Dash` state (Dodge_Forward, `PlayerDashState`, Any State -> Dash -> Locomotion) to `MageAnimationController`, and a 7.5 m/s Running_A row to the locomotion blend trees. Safe to run again |
| `RPG Scene Builder -> Refresh Item Database` | `ItemDatabaseAutoFill` | Adds every new `ItemData` and class to the `ItemDatabase` on the **Player prefab** and drops old copies of the lists from the open scene's Player. The scene builders run it too |
| `RPG Scene Builder -> Clear Save Data` | `SaveMenu` | Deletes the PlayerPrefs save |
| `Tools -> RPG -> Attack Events` | `AttackEventTool` | Pick an FBX + clip, type the contact frame; writes `PlayAttackSound` + `DealAttackDamage` events at that normalized time into the FBX import settings |
| `Tools -> RPG -> Clip Muscle Edit` | `ClipMuscleEditWindow` + `ClipMusclePreset` | Pick a preset = a **recipe** (source clip, muscle edits, output name, loop mode, attack events + contact time). Previews live on a skeleton in the Scene view (AnimationMode, nothing saved in the scene, root re-based on where the character stands), saves a standalone `.anim` (overwrite keeps the GUID). Loop / root-motion settings come from the source FBX's import settings; `Loop` can force loop on/off. Muscle edits: `value * scale + offset` per frame, "Both sides" = left + right; **Reset to defaults** / **Zero all**. Refuses to save over its own source. Recipes: `Animators/Zombie/ZombieMuscles_*` |
| `RPG Scene Builder -> Build Zombie Variant + Enemy Colours` | `EnemyVariantBuilder` | Gives each enemy prefab its tinted material (`Materials/Enemies`), knights included. Creates `Enemy_2_Zombie` only if it is missing; an existing one keeps its tuned stats |
| `RPG Scene Builder -> Bake Sand NavMesh` | `SandNavMeshMenu` | Bakes the NavMesh of every `SandGround` in the open scene and saves the scene |
| `RPG Scene Builder -> Encounter Builder` | `EncounterBuilderWindow` | Enemy mix (prefab + count, default: base / runner / zombie / knight / strong knight / boss), formation (Cluster / Circle / Line), radius, min spacing, facing, seed. **Place at Scene View centre** = one `Encounter_N` group snapped to the ground and onto the NavMesh (logs how many missed it). Cyan preview circle in the Scene view. Ctrl+Z removes the group. No walls - players can roam / escape |

---

## 14. How do I... (recipes)

### Add a new class

1. Make the visual: drag the KayKit FBX into a scene, set its rig to **Humanoid**, add `Animator`
   (MageAnimationController), `CharacterVisual` (Reset to auto-fill), `PlayerAnimationEventRelay`,
   `CharacterMotor`. Assign `headPiece` / `chestPiece` if the model has them. Save as
   `Prefabs/<Name>PlayerVisual`.
2. `Create -> RPG -> Character Class` in `Data_Classes`. Fill stats, `visualPrefab`, `unarmedAttack`.
3. Add it to `ClassSelectMenu.classes` on the GameManager prefab.
4. Optional: class-only items -> add the class to their `allowedClasses`.

No code changes.

### Add a new attack / combo step

1. Add the clip as a state inside `Attacks_SubState`, with an Entry transition `AttackIndex == N`
   and Speed multiplier parameter `AttackSpeed`. Bake Into Pose on the clip.
2. `Tools -> RPG -> Attack Events` -> set the contact frame on that clip.
3. `Create -> RPG -> Ability`, set `animatorIndex = N`, damage, range, sounds.
4. Use it: as a weapon's `attack`, a class's `unarmedAttack`, or another ability's `nextInCombo`.
   Keep `comboChainAt` **after** the contact frame.

### Add a new item

1. `Create -> RPG -> Item` in `Data_Items`. Pick a slot. Weapons: set `attack` + `equipPrefab` (+ offsets).
2. `RPG Scene Builder -> Refresh Item Database` (otherwise it won't load from a save).
3. Add it to `ShopManager.itemsForSale` on the Merchant prefab.

### Add a new enemy type

Make a prefab variant of `Enemy_0_with_sword` and change Inspector values (section 8.3). For a new
attack clip, add a state + `AttackIndex` transition in EnemyAnimationController (with
`EnemyAttackState` and the `AttackSpeed` multiplier), set the variant's `attackIndex`, and place its
events with the Attack Events tool.

**Other move clip** (like the runner): `Create -> Animator Override Controller`, Controller =
EnemyAnimationController, override Walking_B with the clip (Loop Time on!), assign it to the
variant's Animator. Set `moveClipSpeed` to the clip's own speed so the feet match.

**Other head, arms, armour** on a KayKit character: no new model, a `BodyPartSet` (21.13).

**Other model** (zombie, ...): duplicate the base prefab (not a variant - the visual child changes),
swap the visual, keep `AnimationEventRelay` on the Animator object. Example: `Enemy_3_Knight` (8.5). The
model must be imported as Humanoid (Rig tab), and give it its own material with Emission on, or the hit flash
and the highlight don't show. Clips must fit the rig (KayKit
Rig_Medium for all KayKit characters).

### Add a summon type

Prefab Variant of `Summon_Prefab` (change `moveSpeed`, `maxHealth`, `attackIndex`, sounds) + a new
`AbilityDefinition` with delivery `Summon` and `summonPrefab` = the variant. Another walk clip ->
Animator Override Controller of SummonAnimationController + `walkAnimSpeed`.

### React to something in UI

Subscribe to the matching `GameEvents` event in `OnEnable`, unsubscribe in `OnDisable`, do one
initial pull in `Start`. If no event exists, add one (section 10).

### Need a UI object from another prefab

Add the field to that canvas's `...Refs` component, drag-link it **inside** that prefab, read it at
runtime through `...Refs.Instance`.

---

## 15. Working with patches

Changes from Claude arrive as `.patch` files (git diffs), sometimes with a few **full files** next to
them. Patches are faster than copy-pasting, but you review **after** applying instead of while typing.
This section is the workflow for doing that safely.

### 15.1 Applying

```bash
# 1. Close Unity. It can rewrite prefabs / .meta files while you apply.
# 2. Start clean - commit or stash your own work first:
git status

# 3. See what the patch touches, then check it applies:
git apply --stat  ~/Downloads/some-change.patch
git apply --check ~/Downloads/some-change.patch

# 4. Apply:
git apply ~/Downloads/some-change.patch

# 5. Full files (if any were sent): open the existing file, select all, paste, save.
#    Same result as copying the file over it.
```

**Why some files come as full files instead of in the patch:** a patch only applies if the
surrounding lines match your file exactly. Some older files contain non-ASCII characters
(em dashes and box-drawing characters) in their header comments; on this machine those made
`git apply` fail. Those files are sent whole. New code is kept ASCII-only to avoid this - please do the
same in your own comments.

The `trailing whitespace` warnings during `git apply` come from Unity's YAML (`m_Name: `) and are
harmless.

### 15.2 Reviewing after applying

```bash
git status                     # changed (M) and new (??) files
git add -N .                   # make NEW files show up in git diff (intent-to-add, not staged)
git diff --stat                # how big each change is
git diff -- Assets/Scripts     # code only, skips prefab YAML noise
git diff -- Assets/Prefabs     # prefab changes: usually "component added" + field values
```

In VS Code the **Source Control** panel shows the same diffs side by side - click a file to review it.

What to check in each patch:
- Does every changed method do what the explanation said? (Explanations come as before/after pairs.)
- New `GameEvents` subscription -> is there a matching unsubscribe in `OnDisable`?
- New cross-object reference -> does it go through `GameManager` / `GameEvents` / `...Refs`
  (rule 1), not an Inspector link across prefabs?
- Prefab diffs: only the components / fields the explanation mentioned.
- New `.cs` files always come with a `.meta` (fixed GUID) - keep both, or prefab links break.

### 15.3 Undoing

```bash
git apply -R ~/Downloads/some-change.patch   # reverse exactly that patch
# or throw away ALL uncommitted changes (careful):
git checkout -- . && git clean -fd Assets/
```

### 15.4 After testing

Open Unity, let it import, test, then commit with a message describing the feature, and push.
Claude reviews by cloning the branch - it never pushes to the repo.

---

## 16. Known issues and legacy code

**Legacy / unused (safe to delete after a check):**

| File | Status |
|---|---|
| `PlayerInventory.cs` | Pre-EquipmentManager outfit system. Not on any prefab |
| `Interactions.cs` (`NPCInteraction`, `ShopkeeperInteraction`) | 2D-era port. Not used; `NPCInteraction` still calls `PlayerInventory`. Note the near-duplicate name of the real `ShopKeeperInteraction` |
| `DebugInventoryTester.cs` | Temporary I/U/G/H test keys. Not on any prefab |
| `AttackStateLogger.cs` | Debug behaviour, replaced by `EnemyAttackState`. Not on any animator |
| `UsesRootMotion.cs` + `CharacterMotor.cs` | Root-motion experiment. `UsesRootMotion` is on no state, so `CharacterMotor` never activates. Attacks use Bake Into Pose instead |
| `Prefabs/Enemy_0.prefab`, `Enemy_0_backup.prefab`, `SampleScene_backup.unity` | Old copies |
| Assets/README.md | Only points to this guide |

**Known issues:**

- `PauseMenu.Resume` still sets `Time.timeScale = 1` directly. `TogglePause` refuses to pause while
  another screen holds the time at 0, which covers the class picker and the controls screen; a
  shared "pause stack" would be the clean fix once there are more modal screens.
- Many `Debug.Log` calls in hot paths (`SaveSystem`, shop) - remove or wrap
  before release.
- `PlayerRefs.Start` has a temporary verification log.
- `2.5D_RPG_PROJECT.slnx` is committed; it is generated by Unity and belongs in `.gitignore` with
  `*.sln` / `*.csproj`.
- The old `com.unity.ide.vscode` package conflicts with `com.unity.ide.visualstudio` - remove it from
  `Packages/manifest.json`.
- Death always reloads the scene; there is no respawn point or game-over menu.
- The class is not saved; the picker appears on every start.
- A dying enemy keeps its collider for 2.5 s, so bolts stop on corpses (fixed in the VFX step).
- **Foot sliding**: fixed for the player (real-velocity `MoveSpeed`, per-row blend tree speeds,
  legs layer - 5.3 / 7.2), the runner (`moveClipSpeed`), summons (`walkAnimSpeed`) and all enemies during a swing (8.2). The base
  skeleton runs (Running_A) since the walk clip can't go 3 m/s, and `FootSync` covers starting, turning and flinching (8.2).
- `PlayerController` sets the legs layer weight by **index 1**. Adding a layer above
  `LegsWhileAttacking` breaks it silently (cache `GetLayerIndex("LegsWhileAttacking")` when the
  animator is bound if layers are ever added).
- `Ranged_Magic_Summon.cooldown` is 0 for testing; base `Enemy_0_with_sword` has 500 HP (testing).
- **Sand test island** (19.2): `Ground (1)`, a flat copy of `Ground`, lies under `SandGround`, switched off - can be deleted.
  Its NavMesh asset was deleted (two NavMeshSurfaces collecting *All* baked two overlapping NavMeshes
  over the main area too - enemies chased badly until one was removed). Delete the `Ground (1)` object
  and re-bake `Ground`'s surface when the island is worked on again.

---

## 17. Roadmap

| Phase | Content | Status |
|---|---|---|
| Combat core | AbilityDefinition, animation-driven hits, combos, sounds, attack speed, enemy flinch / arcs / dodge | Done |
| Classes | CharacterClassDefinition, PlayerClass, 3 class visuals, class-restricted wearables | Done |
| Phase A | Wearables for every class, scrollable shop + inventory | Done (`3d8180a`) |
| NavMesh enemies | NavMeshAgent chase, obstacle avoidance, no pushing | Done locally |
| Class select + HUD | Class picker, class + gold under the health bar | Done |
| **B - Progression** | `PlayerProgression`, `ProgressionDefinition`, per-class growth, `Enemy.xpReward`, XP bar, level-up VFX / sound, item `requiredLevel`, save class / level / XP, skill upgrades (20) | Done locally |
| **B - In Progress** | `ClassIdentity` (locomotion, delivery types, crossbow, staff, VFX) |
| C - Skills | Ability loadout / skill bar, `requiredLevel`, resources (mana / rage / energy) | |
| D - Ranged | Projectile system: crossbow, mage staff, VFX | |
| E - Enemy variety | Enemies using `AbilityDefinition`, archers, summoners | Runner done |
| Mage skill | Summon skeletons: PlayerSummons / Summon, awaken, follow, target, health; enemies target summons (`ICombatTarget`) | Done |
| Sound pass | `RandomSound`, bone hit / death sets, player hurt set, one hurt sound per flinch window | Done |
| Movement feel | Real-velocity anim params, attack movement modes, legs layer, locomotion speeds, enemy facing factor | Done (base enemy walk open) |
| Sand area | `SandGround` dunes, `RPG/Sand` shader, trails (`SandTrailPainter` / `SandStamper`) | First version on a test island - next: island cleanup, sea, dust |
| **Next phase - UI** | Controls screen + touch II / BAG buttons, canvas scaling (done); wider inventory grid, shop canvas scaling | In progress |
| **C - Feel** | C1 faster movement, C2 class dashes (21); C3 hit feedback + knockback / stun / AoE; C4 auto-aim (+ Rogue Shadow Step); C5 mouse / tap targeting | C1 + C2 done locally |
| **Next phase - Gameplay** | Damage types + typed hurt sounds, aggro on damage (done); Blade chop step, summon variants / footsteps, zombie, VFX | In progress |

### 17.1 TODO (next steps)

UI
- [x] Controls screen (first start + Pause -> Controls), touch II / BAG buttons (10, 11).
- [x] Scaling the `PlayerHealthBarCanvas` and `PauseMenuCanvas` (Scale With Screen Size 1280x720).
- [x] **Inventory grid** (9.4): equipment slots + item grid + details / Equip button; `ShopCanvas` scaling.
- [x] Item icons: `RPG Scene Builder -> Generate Item Icons` renders every item (13).
- [x] Encounter Builder (13): enemy groups with one click (mix, formation, radius).
- [ ] Arena layouts (walls / props around an encounter), saved encounter presets, waves.

Gameplay
- [x] Damage types: `DamageType` on `AbilityDefinition`, typed hurt sounds (no bone crack on fire).
- [ ] Damage types, part 2: per-type hit VFX (fire burst, ice shards), resistances per enemy.
- [x] Summon polish 1: aggro on damage - the enemy turns on whoever hit it (summon or player), 8.2.
- [ ] Summon polish 2: summon variants (`FastSkeletonSummon`: Prefab Variant + Override Controller +
      `walkAnimSpeed`), quiet bone-rattle footsteps (D2 style).
- [x] Blade combo: Slice -> BladeChop (Chop clip, speed 1.4) -> Stab (7.4).
- [x] Ice ball: `Ice_Staff` (shop, Mage) -> `Attack_Staff_Iceball`, `VFX_Iceball`, generated sounds.
- [ ] Ice, part 2: slow / freeze effect on hit, an ice area attack (needs a new delivery type).
- [x] Leap with distance (7.9): auto-target in a cone, airtime follows distance, walls / edges safe.
- [x] Leap distance scaling through progression: `Skill_Leap_2` (9 m, x2.2) at level 3 (20.3).
- [ ] Game-view indicators (leap reach / target), sword trails.
- [ ] Per-class hurt voices (`hurtClips` on `CharacterClassDefinition`) once there are recordings.
- [x] Base enemy feet: Running_A + `FootSync` (8.2).
- [ ] Re-check `cancelFrom` vs `moveCancelFrom` when balancing (12).
- [x] Player foot sliding (5.3, 7.2). `attackMovement` = `Free` (7.8). Dodge / evade: not needed now.

Content
- [x] Zombie enemy (8.5): Enemy_2_Zombie, Zombie_Walk / _Idle / _Attack, own colour; all enemy types
      tinted.
- [ ] Zombie voice (attack / idle groans, hit, death) and a Fire entry in `elementalHitClips`.
- [ ] Zombie bite / head-butt attack: the head lean at the end of `Melee_Dualwield_Attack_Slice`.
- [ ] VFX: ice damage, different fire damages, a summon effect (skeletons rising from the ground,
      timed with Skeletons_Awaken_Floor).
- [ ] Sand island (19): delete `Ground (1)`, re-bake, sharper trails (smaller ground or 2048 map),
      `cellsPerMetre` 1 at 150 m; then sea + shoreline foam, sand-dust puffs, sand footsteps, props.

Progression / later (20.6)
- [x] Skill screen (21.7): several skills per class, pick which one sits on right mouse / Q / SKILL.
- [ ] Skill points, more tiers, keyboard shortcuts to switch skills (F1-F4).
- [ ] Rogue skills (brainstorm, 20.6).
- [ ] Save position / checkpoints once there are levels; auto-save.
- [ ] Death penalty (some gold), later.
- [ ] Co-op groundwork follow-ups (20.5).

---

## 18. Script index (A-Z)

| Script | Lives on | One-line job |
|---|---|---|
| `AbilityDefinition` | asset | One attack: clip index, speed, damage, range, combo, sounds |
| `AnimationEventRelay` | enemy / summon visual | Forwards Animation Events to the `ICombatAnimationReceiver` (`Enemy` / `Summon`) |
| `AimLine` | made by `EnemyArcher` | The line along which an archer will shoot (21.15) |
| `ArrowProjectile` | projectile prefab | Flies straight, damages the first Enemy it touches, removed on contact or after projectileRange. Enemy arrows: 21.15 |
| `AttackButtonRelay` | HUDCanvas | Attack button -> `GameEvents.AttackPressed` |
| `AttackStateLogger` | - | Legacy debug behaviour |
| `BodyPartSet` | asset | Parts of one KayKit character for another one (21.13) |
| `BodyParts` | enemy root / player visual | Wears a `BodyPartSet` on its own bones |
| `CharacterClassDefinition` | asset | One class: visual, stats, unarmed attack |
| `CombatFeedback` | GameManager | Damage numbers, typed hit sparks, per-Animator hit stop (21.3) |
| `CharacterMotor` | player visuals | Legacy root-motion helper |
| `CharacterVisual` | player visual root | Refs inside the model: animator, sockets, head / chest pieces |
| `BowString` | Bow prefab | String and arrow of a bow (21.15) |
| `CharacterVisualController` | Player | Shows equipment on the current model |
| `ClassSelectMenu` | GameManager | Class picker screen (built in code) |
| `ClipMuscleEditWindow` | editor | Tools -> RPG -> Clip Muscle Edit: muscle-edited copies of Humanoid clips, live preview |
| `ClipMusclePreset` | asset (editor) | Recipe for one generated clip: source clip, muscle edits, output name, loop, attack events |
| `ControlsHelpMenu` | GameManager, MainMenu | How to play screen built in code; first start + main menu + pause menu |
| `DamageType` | - | Enum Physical / Fire / Ice / Poison, set on `AbilityDefinition` |
| `DebugInventoryTester` | - | Legacy test keys |
| `Enemy` | enemy root | AI: find the nearest `ICombatTarget`, chase (NavMesh), attack, flinch, knockback / stun, die, drop gold / potion |
| `EnemyArcher` | enemy root (archers) | Aim, shoot, reload, keep the distance (21.15) |
| `EnemyAttackState` | enemy / summon Animator | Reports attack start / end to the `ICombatAnimationReceiver` |
| `EnemyHealthBar` | enemy child canvas | World-space HP bar |
| `DashButtonUI` | HUDCanvas/DashButton | DASH button: press -> `GameEvents.DashPressed`, charge dots, refill overlay |
| `DashDefinition` | asset | One class's dash: mode (Dash / Blink), distance, clip window, invulnerability, charges, VFX, sounds |
| `EncounterBuilderWindow` | editor | RPG Scene Builder -> Encounter Builder: place enemy groups |
| `EnemyBlock` | enemy root (Knight) | Shield: when it is up, what it stops, the opening after a block (21.9) |
| `SurroundSpots` | static | Gives every melee enemy an own spot around its target, the rest wait outside (21.9) |
| `EnemyVariantBuilder` | editor | RPG Scene Builder -> Build Zombie Variant + Enemy Colours |
| `EquipmentManager` | Player | Equipped items, current attack, class restrictions |
| `GameEvents` | static | Global event hub |
| `FootSync` | static | Agent speed and clip speed that fit the legs (enemies, summons) |
| `GameSettings` | static | The options (touch controls, graphics, volume): stores, applies at start |
| `GameManager` | GameManager | Singleton; holds `Player` (`PlayerRefs`) |
| `GoalGuide` | GameManager | Shows the current goal: text, arrow, distance; short messages |
| `GoalMarker` | TreasureChest, Portal | "I am a goal": order, text |
| `GoldPickup` | CubeCollectible | Spinning gold, adds gold on touch |
| `HealthPotion` | HealthPotion | Red flask: gives back part of the health on touch |
| `HitFeedbackDefinition` | asset | How hits look: spark + number colour per damage type, number size / motion, hit stop cap |
| `FrozenLook` | added to a frozen enemy | Ice coat (extra material), spikes at the feet, burst at the end (21.8) |
| `GroundIce` | VFX_GroundIce | Frost Nova's ice on the ground: disc on the real ground + spikes (21.8) |
| `HillPace` | plain class | Slower uphill: player, enemies, summons |
| `IceMesh` | - | Builds ice spikes as one mesh, for the two above |
| `HitImpact` | - | Struct: hitStop / knockback / stun / freeze / weight travelling with a hit; also `EnemyDamageReport` |
| `HitReaction` | enemy root | White flash (emission) + procedural lean away from the hit |
| `ICombatAnimationReceiver` | interface | What `AnimationEventRelay` / `EnemyAttackState` call: `Enemy`, `Summon` |
| `ICombatTarget` | interface | What an enemy can attack: `PlayerHealth`, `Summon` |
| `InteractButtonRelay` | HUDCanvas | Interact button -> `GameEvents.InteractPressed` |
| `ShadowTrailVfx` | VFX_ShadowTrail | Motes and smoke along the Shadow Step path (21.6) |
| `SlashVfx` | VFX_Slash_* | Draws a blade's arc / thrust streak as a sweeping, fading mesh (21.5) |
| `SkillMenu` | GameManager | Skill tree screen (K / SKILLS button) and the F1-F4 keys |
| `SkillButtonUI` | HUDCanvas | Skill button: pointer down -> `GameEvents.SkillPressed`, cooldown overlay, hide when no skill |
| `HudLayout` | HUDCanvas | Touch look / keyboard look of the HUD |
| `HUDMenuButtons` | HUDCanvas | Builds the II (pause), BAG (inventory) and SKILLS buttons |
| `Interactions` | - | Legacy 2D-era NPC / shopkeeper |
| `InventoryManager` | Player | Owned items + gold; loads the save |
| `InventoryCellView` | inventory / shop cell, slot | One square: icon or swatch, name, price corner (shop), E badge, blocked cover, selection frame |
| `InventoryGridRefs` | ShopCanvas/InventoryPanel + ShopPanel | Refs of a grid panel (written by Build Inventory + Shop Grid) |
| `InventoryDrag` | (added in code) | Drag and drop of one inventory square |
| `InventoryUIController` | Player | Inventory grid: slots, item cells, details, equip / unequip |
| `ItemIconGenerator` | editor | RPG Scene Builder -> Generate Item Icons |
| `ItemData` | asset | One item |
| `ItemDatabase` | Player | Name -> item / class lookup for saves |
| `MainMenu` | MainMenu | Main menu: continue, new game, how to play, settings, quit |
| `MapIcon` | enemies, Merchant, Portal, TreasureChest | How this thing looks on the map |
| `MiniMap` | GameManager | Small map: walkable ground, walls, icons |
| `MenuUI` | static | Building blocks for the menus made in code (text, button, image) |
| `MusicManager` | GameManager | Looping 2D background music (`Music_Crypt_Loop`, Streaming) |
| `ProgressionDefinition` | asset | XP curve, level cap, level-up VFX + sound |
| `LevelUpFeedback` | Player | Level-up VFX + sound for its own player |
| `PauseMenu` | PauseMenuCanvas | Pause (Esc / II button), save, new game, restart, main menu, quit; adds the extra buttons |
| `PauseUIRefs` | PauseMenuCanvas | Pause panel ref |
| `PlayerAnimationEventRelay` | player visuals | Forwards Animation Events to `PlayerAttack` / `PlayerHealth` |
| `PlayerApproach` | Player | Path to a clicked enemy out of reach: NavMesh corners, sidestep, give up |
| `PlayerAttack` | Player | Attacks, combos, damage, sounds, attack movement modes (`MoveFactor`) |
| `PlayerAttackState` | `Attacks_SubState` | Reports swing start / progress / end to `PlayerAttack` |
| `PlayerClass` | Player | Applies / switches class |
| `PlayerController` | Player | Movement: walk / run, falling, ground check, legs layer weight, leap / dash paths, blink |
| `PlayerDash` | Player | Dash / blink: charges, direction, invulnerability; cancels attacks |
| `PlayerDashState` | Dash state (behaviour) | Feeds the Dash clip's normalized time to `PlayerDash` |
| `PlayerHealth` | Player | Armour, HP, death |
| `PlayerHealthUI` | PlayerHealthBarCanvas | Health slider |
| `PlayerInventory` | - | Legacy outfit system |
| `PlayerRefs` | Player | Component cache, registers with GameManager |
| `PlayerProgression` | Player | Level + XP, takes kill XP, level-up -> `PlayerClass.RefreshStats` |
| `PlayerStatsHUD` | PlayerHealthBarCanvas | Armour bar, XP bar, class + level + gold around the health bar |
| `PlayerSummons` | Player | Spawns / caps / despawns the Mage's summons |
| `Portal` | Portal | Walk in: saves and loads Target Scene |
| `RandomSound` | static | One clip from a set, never twice in a row, random pitch |
| `PlayerTargeting` | Player | Enemy under the cursor / finger, highlight |
| `NavMeshAtStart` | Cemetery, Inn | Makes the NavMesh at the start when nobody baked it; also used by `SandGround` |
| `NameTag` | Merchant | Floating title that faces the camera |
| `PlayerUIRefs` | PlayerHealthBarCanvas | Death panel ref |
| `SandGround` | sand ground object | Generates the sand grid mesh + dunes (edit mode too), never saved into the scene |
| `SandStamper` | Player / enemy / summon root | Registers as something that leaves a sand trail (radius, strength) |
| `SandTrailPainter` | sand ground object | Draws stampers' movement into the trail map (`_SandTrailMap` / `_SandTrailArea` globals) |
| `SandWind` | sand ground object | Wind-blown sand and a puff per step |
| `SaveSystem` | static | PlayerPrefs save / load / clear |
| `SceneSetup` | editor | Shared by both scene builders: new / open scene, light, camera, volume, core prefabs, enemies, NavMesh bake |
| `SceneBuilderNote` | various | Inspector note text |
| `Summon` | summon root | Summoned skeleton: awaken, follow, target enemies, attack, health, despawn |
| `SummonAwakenState` | SummonAnimationController | Tells `Summon` the rise clip ended |
| `SettingsMenu` | GameManager, MainMenu | Settings screen; the values are in `GameSettings` |
| `ShopKeeperInteraction` | Merchant | Range trigger, opens / closes the shop |
| `ShopManager` | Merchant | Shop grid (same layout as the inventory), buying |
| `ShopUIController` | Merchant | Shows / hides the shop panel |
| `ShopUIRefs` | ShopCanvas | Refs inside the shop + inventory canvas |
| `TopDownCameraController` | Main Camera | Dead-zone follow of the player, camera shake |
| `TorchLight` | TreasureRuin, LanternPost, TreasureChest | Flickering light, with or without a flame |
| `TreasureChest` | TreasureChest | Opens when the enemies around it are dead, gives an item and gold |
| `UiShapes` | static | Circle, ring, dot, diamond, arrow for the HUD, drawn in code |
| `UiSound` | static | Plays one sound at the same loudness everywhere (pickups, chest) |
| `UsesRootMotion` | - | Legacy root-motion behaviour |
| `VirtualJoystick` | HUDCanvas | On-screen joystick |
| `WeaponBarUI` | HUDCanvas | Round weapon buttons at the bottom |
| `WeaponSwitcher` | Player | Switch weapons while fighting: 1-6, X, weapon buttons |

---

## 19. Environment: sand ground, sand shader, trails

Goal: a desert / beach area in the style of top-down "sand + tracks" scenes - warm smooth sand, soft
dunes, sparse wind ripples, and grooves with pushed-up rims wherever something walked.

### 19.1 The pieces

| Piece | Where | Job |
|---|---|---|
| `SandGround` | the sand ground object | Generates a grid mesh with dunes (`size`, `cellsPerMetre`, `duneHeight`, `duneSpacing`, `crestSharpness`, `windAngle`, `flatBorder`, `seed`). `[ExecuteAlways]`: rebuilt in `OnEnable`, also in edit mode; the mesh is `DontSave`, so nothing goes into the .unity file. Right-click the component -> **Rebuild Mesh** |
| `SandMat` (`RPG/Sand`) | its MeshRenderer | Hand-written URP shader, fully procedural (no textures) |
| `SandTrailPainter` | the same object | Owns the trail map (render texture), a 48 m window that moves with the player. One footprint per step for every stamper on this sand |
| `SandWind` | the same object | Specks and faint clouds in the wind, a puff per step. Particle systems built in code, material `Vfx_Smoke_Blend` |
| `M_SandStamp` (`Hidden/RPG/SandStamp`) | painter's `stampMaterial` | Moves the map with the window, crumbles it, draws the prints: R = groove, G = rim |
| `SandStamper` | roots of player, enemies, summon | "I leave prints": `radius` (m), `strength` (0-1). Registers in a static list. `InAir` (leap, dash, somersault, fall) = no prints |

The ground is a **separate object** from the normal floor: dunes are real geometry, so the MeshCollider,
the player capsule and the NavMesh bake follow them. The normal floor stays a flat plane.

### 19.2 Setting up a sand area (scene)

1. **GameObject -> Create Empty**, name it `SandGround`, position where the area goes (Y = floor height).
2. Add Component: `SandGround` (adds MeshFilter + MeshRenderer), then `MeshCollider`, then
   `SandTrailPainter`, `SandWind` (material `Vfx_Smoke_Blend`) and `NavMeshSurface` (Collect Objects = Current Object
   Hierarchy).
3. MeshRenderer -> Materials -> Element 0 = `SandMat`. Cast Shadows On (dunes shade each other).
4. `SandTrailPainter.stampMaterial` = `M_SandStamp`. Leave `sandRenderer` / `sandCollider` empty
   (they default to this object).
5. Do **not** tick *Static* (static batching runs at build time, before the mesh exists). The
   *Navigation Static* flag is not needed either: `NavMeshSurface` collects it as it is.
6. **RPG Scene Builder -> Bake Sand NavMesh** now and after changing the dune values. Not baked = `SandGround` makes the
   NavMesh at every start (a moment of loading, a warning in the Console).
7. Only one painter may be active at a time (the trail map is a global texture).
8. Never put a second `NavMeshSurface` with Collect Objects = **All** in the scene: each one bakes
   the WHOLE scene, the NavMeshes overlap and agents path badly everywhere. One surface (on `Ground`)
   covers every area, or use Collect Objects = Children / Volume per area.

**Current test island** (`newTestingScene`): `SandGround` 150 x 150 m with copies of enemies and a merchant. It has its
own `NavMeshSurface` (Collect Objects = Current Object Hierarchy, Build Height Mesh on), so agents stand on the dunes. Before, only the
flat `Ground (1)` below was baked and every enemy sank to it, however high it was placed. The NavMeshes of grass and sand
are not connected: an enemy stays on its own side.

### 19.3 How the trails work

```
SandTrailPainter.Update (every frame)
  window: more than 3 m off the player -> moves by whole pixels, the old map is shifted along
  for each SandStamper.Active:
     in the air, off the sand, or more than maxStampHeight above it -> nothing
     back on the sand after that -> both feet at once, 1.4x deeper (landing)
     every 0.72 m of walking (x scale) -> one print, left and right in turn; place, angle, size vary a little
     each print also raises SandTrailPainter.Stepped -> SandWind puffs
  every 16 prints (and once at the end): Graphics.Blit(old map -> new map, SandStamp), swap
  fadeSeconds (14): grains fade at different speeds, so a print crumbles instead of dimming

Trail map  (RGHalf, ARGB32 fallback; resolution 1024 over windowSize 48 m = 5 cm per pixel)
  R = groove depth 0-1,  G = rim 0-1. A fresh groove erases old rims under it.

RPG/Sand reads  _SandTrailMap + _SandTrailArea (xy = corner, z = size m, w = m per texel)
  height = rim x (1 - groove) x RimHeight - groove x GrooveDepth
  normal = bent by the height slope (5 taps: centre + one texel each side)
  colour = groove tint, rims slightly lighter, ripples wiped where something walked
  prints fade out towards the border of the window
  optional: Move Vertices (vertex displacement) - only useful on a dense mesh
```

The size of the sand no longer matters, only the window does. Sharper prints: smaller `windowSize` or `resolution` 2048.

### 19.4 `RPG/Sand` material values

| Group | Property | Default | Notes |
|---|---|---|---|
| Colour | Sand Colour / Patch Colour | (0.886, 0.757, 0.561) / (0.80, 0.63, 0.43) | Large soft patches mix the two |
| | Patch Size / Strength | 20 m / 0.7 | |
| | Grain Size / Strength | 7 per m / 0.03 | Keep low - the reference look is smooth |
| | Smoothness | 0.12 | |
| Wind Ripples | Spacing / Wind Angle / Warp / Strength | 0.7 m / 35 deg / 0.8 / 0.35 | Normal only. Same Wind Angle as `SandGround.windAngle`. Fade out automatically when too fine for the screen |
| Sparkle | Cells / Density / Intensity | 12 per m / 0.05 / 0.6 | Only in direct sun (uses the main light's shadow) |
| Trails | Groove Colour / Depth / Rim Height / Groove Shading | (0.70, 0.55, 0.37) / 0.07 m / 0.035 m / 1.5 | |
| Wet Sand | Wet Colour / Below Height / Blend | (0.62, 0.50, 0.36) / -100 / 0.3 m | Set Below Height to the sea level once there is water |

`SandGround` defaults: 50 x 50 m, 2 cells per m (~10k vertices), dunes 2.5 m high, 20 m apart,
sharpness 0.4, wind 35 deg, flat border 5 m.

### 19.5 Shader notes

- Passes: ForwardLit (Forward+ `_CLUSTER_LIGHT_LOOP`, main + additional lights and shadows, soft
  shadow variants, fog), ShadowCaster, DepthOnly, DepthNormals. Keywords checked against URP 17.5.0.
- No lightmap / baked GI support (ambient = light probes / SH). The sand is lit in real time.
- Everything is in world space, so the ground can be any size without stretching.
- **Lighting matters as much as the shader** for the reference look: a warm sun (about
  `(1, 0.93, 0.82)`, intensity 1.2-1.5, 35-50 deg high), soft shadows (URP asset -> Shadows -> Soft
  Shadows, costs some GPU on phones), and a slightly blue ambient.

### 19.6 Not done yet (17.1)

Sea + shoreline foam, footstep sounds on sand, desert props.

---

## 20. Progression (Phase B): XP, levels, saves, skill upgrades

### 20.1 Who decides what

| Thing | Decided by | Data from |
|---|---|---|
| Level, XP, level-up | `PlayerProgression` (Player) | `ProgressionDefinition` (`Data_Classes/Progression_Default`) |
| Stats for the level (HP, damage), full heal | `PlayerClass.ApplyStats` (via `RefreshStats`) | `CharacterClassDefinition` (base + per level) |
| Which skill is on Q / SKILL | `PlayerClass.CurrentSkill` | `CharacterClassDefinition.SkillAt(level)` |
| May this player equip / buy an item | `EquipmentManager.WhyCantUse` (class + `requiredLevel`) | `ItemData` |
| XP per kill | `Enemy.xpReward` -> `GameEvents.EnemyKilled(enemy, xp)` | enemy prefab |
| Level-up VFX + sound | `LevelUpFeedback` (Player) - only listens | `ProgressionDefinition` |
| XP bar, "Lv N" | `PlayerStatsHUD` - only listens | |
| Saved class / level / XP | `SaveSystem` (9.6) | |

`CharacterClassDefinition`, `ProgressionDefinition`, `AbilityDefinition`, `ItemData` are all
**ScriptableObject assets** (data, edited in the Inspector). `PlayerClass` and `PlayerProgression` are
**components on the Player** that read them.

### 20.2 XP and levels

- `Enemy.Die` -> `GameEvents.EnemyKilled(this, xpReward)`. Every `PlayerProgression` takes it: XP goes
  to the player whoever killed the enemy (the player, a summon).
- XP needed for level L -> L+1: `xpBase * L^xpExponent` = 100, 283, 520, 800, 1118, ... `maxLevel` 10.
  `Xp` counts inside the current level; one big kill can give several levels.
- Level-up: `PlayerClass.RefreshStats()` -> `ApplyStats` (max HP = `maxHealth + healthPerLevel * (L-1)`,
  damage = `baseAttackDamage + round(damagePerLevel * (L-1))`, **full heal**), `UnequipUnusable`,
  `PlayerClassChanged` (skill button + shop / inventory redraw), then `GameEvents.LevelUp(this)` and
  `XpChanged(this)`.
- Feedback: `VFX_LevelUp` (gold spark fountain, a recoloured copy of `VFX_HitSparks`) on the player,
  `LevelUp.wav` (generated bell arpeggio C-E-G-C) played at the camera.
- Testing: right-click `PlayerProgression` in Play mode -> *Give 100 XP* / *Level up*.
- Death costs nothing (for now). Enemies do NOT scale with the player (Diablo-style fixed enemies;
  difficulty comes from the Encounter Builder mix).

### 20.3 Skill upgrades

`CharacterClassDefinition.skillUpgrades` = list of (level, ability). `SkillAt(level)` returns the highest
unlocked one, else `skill`. Barbarian: `Skill_Leap` -> **`Skill_Leap_2` at level 3** (leap 9 m, damage
x2.2, button label "LEAP II"). A running cooldown survives the level-up (`SkillButtonUI` resets only on a
class change).

### 20.4 Item level requirements

`ItemData.requiredLevel` (default 1). Shop: Buy shows "Needs level 3" and is disabled; inventory: dark
cover + the same reason on the button; details show "Requires level N". Set it per item in the Inspector
(all items are 1 today).

### 20.5 Co-op groundwork (not built, but nothing here blocks it)

- Per player, no statics: `PlayerProgression`, `LevelUpFeedback`, `PlayerClass` live on the Player, so a
  second player prefab gets its own level, XP, class and stats.
- XP sharing is the event: every `PlayerProgression` listening to `EnemyKilled` gets the XP (D2 party
  style). The enemy is passed along, so "only players within N m" is a one-line rule later;
  `takesKillXp` can turn it off per player.
- `OnXpChanged` / `OnLevelUp` carry the `PlayerProgression`, so each HUD can filter its own player
  (`PlayerStatsHUD` already does).
- **Needs a design change later** (examine before co-op):
  - `GameManager.Player` is ONE player -> a list / player index; every `...Instance.Player` user.
  - `SaveSystem` keys are global -> one prefix per player slot (`P1_SaveLevel`), or one save per player.
  - Input: keyboard / touch events in `GameEvents` are global (`AttackPressed`, ...) -> per-player input.
  - UI singletons (`ShopUIRefs`, `PauseUIRefs`, HUD) assume one player; split-screen or shared HUD?
  - Camera follows one player.
  - Networked co-op (not local) is a much bigger change: authority over enemies, XP, loot.

### 20.6 Later / to brainstorm

- **Skill slots and a skill tree**: several skills per class (Barbarian: Leap, Dash, War Cry / shout,
  Stun ...); choose which one sits on Q / SKILL from the inventory screen, PC keys 1-4. Data idea: a
  `learnedSkills` list + `equippedSkill` per player (saved), `CharacterClassDefinition.skills` with
  `requiredLevel` each; `PlayerClass.CurrentSkill` stays the one place that answers.
- **Rogue skills** (brainstorm): ideas to discuss - Shadow Step / dash behind the target, Smoke Bomb
  (enemies lose the target), Fan of Bolts (crossbow spread), Poison Bolt (`DamageType.Poison`, damage
  over time), Caltrops / trap on the ground, Evasion (short dodge window). Add your own here.
- **Position / checkpoints** in the save once there are real levels (or only at checkpoints).
- **Auto-save** (on level-up, on leaving a level).
- **Death penalty**: lose some gold.
- **Float damage**: `baseAttackDamage` is an int; switch to float if growth per level needs fractions.

---

## 21. Phase C - feel: movement and dash

Playtest feedback (Ravenswatch-like goal: fast movement, dashing, zig-zag) -> Phase C:
C1 movement, C2 dash, C3 hit feedback + knockback / stun / AoE, C4 auto-aim (+ Rogue Shadow Step),
C5 mouse / tap targeting.

### 21.1 C1 - faster movement
- Run speeds ~25% up: Barbarian 6.0, Mage 6.3, Rogue 7.0 (walk = x0.45). Enemies unchanged, so kiting
  and escaping work.
- `turnSpeed` 720 -> 1440 deg/s (a full turn-around in ~0.12 s). Ground velocity is already instant (no
  acceleration ramp).
- Locomotion blend trees got a Running_A row at 7.5 m/s (timeScale scaled from the 6 m/s row) via
  *Set Up Dash Animations*, so the Rogue's 7 m/s doesn't slide the feet.

### 21.2 C2 - the dash (every class)
- **Input**: the DASH button (old JUMP) and Space -> `GameEvents.DashPressed` -> `PlayerDash.TryDash`.
  The jump is gone; ledges are left by walking / dashing off (falling, 5.3).
- **Data**: `CharacterClassDefinition.dash` -> a `DashDefinition` asset (`Data_Abilities`):

  | Asset | Mode | Distance | Clip speed | Charges | Refill / charge | Feedback |
  |---|---|---|---|---|---|---|
  | `Dash_Barbarian` | Dash | 4.5 m | 1.2 | 2 | 1.5 s | Dash_Whoosh_01-02 |
  | `Somersault_Rogue` | Dash + somersault | 6 m | 0.6 | 2 | 2.5 s | Dash_Whoosh_01-02 |
  | `Dash_Rogue` (spare) | Dash | 4 m | 1.5 | 3 | 1.2 s | Dash_Whoosh_01-02 |
  | `Blink_Mage` | Blink | 5.5 m | - | 2 | 1.8 s | `VFX_Blink_Out` / `VFX_Blink_In`, Blink_01-02 |

- **Dash mode**: direction = stick / WASD, else facing. Cancels a running attack
  (`PlayerAttack.AbortForDash`: the swing's remaining updates and its contact event are ignored) and a
  leap. Plays the Animator `Dash` state (Dodge_Forward, 12 frames) at `animationSpeed`; `PlayerDashState`
  reports the clip time, the body follows the controller's path between `moveFrom` / `moveTo`
  (0 / 0.85). **Invulnerable** between `invulnerableFrom` / `invulnerableTo` (0 / 0.8):
  `PlayerHealth.TakeDamage` ignores hits.
- **Blink mode** (Mage): instant `PlayerController.Teleport`, invulnerable `blinkInvulnerableTime`
  (0.25 s), no animation; a cast keeps going from the new spot.
- **Walls / edges**: walls shorten the path; the end point needs ground at most `maxDrop` (10 m) below,
  so dashing down from high ground works but not off the island edge.
- **Charges**: refill one at a time (`rechargeTime` each); a class switch refills them, a level-up doesn't.
- **Through enemies**: while the body slides, the Rigidbody ignores the Enemy and Summon layers
  (`PlayerController.SetPassThroughEnemies`, `Rigidbody.excludeLayers`) - like the Mage's blink. Walls
  still block. Anything on a `groundLayers` layer (Default!) counts as a wall for the dash path check
  and for the body, so enemy / summon parts must not carry non-trigger colliders on Default. (The
  skeleton's glowing "Sphere" orb had one - a primitive's leftover SphereCollider - and it stopped
  dashes into groups; removed from Enemy_0_with_sword and Summon_Prefab.)
- No attacks while the body slides (`PlayerDash.IsDashMoving`); a press is buffered and fires as soon as
  the slide stops, cutting the clip's tail. A press right after a dash cut a swing is buffered too
  (it used to queue a combo step on the dying swing and get lost).
- **Camera**: dead-zone follow (see `TopDownCameraController`), so a blink is a slow slide, not a jump.
  A blink still raises `GameEvents.PlayerTeleported`; the camera's `snapOnBlink` (off) uses it.
- Generated sounds (`Dash_Whoosh_01-02`, `Blink_01-02`) and `VFX_Blink` (purple burst, a recoloured
  `VFX_HitSparks`) - first versions.

### 21.3 C3 - hit feel, knockback, stun, AoE

**Who does what**

| Piece | Job |
|---|---|
| `AbilityDefinition` *Impact* | Data per attack: `hitStop`, `shake`, `knockback`, `stunDuration`, `freezeDuration`, `aoeRadius` |
| `HitImpact` | The hitStop / knockback / stun / freeze bundle that travels with a hit |
| `PlayerAttack` | Melee: hits, then ONE attacker hit stop (`GameEvents.HitStop` on its own Animator) and ONE shake per swing. `aoeRadius` > 0 = every enemy around the player (leap landing), and it shakes even on a miss |
| `ArrowProjectile` | Passes the impact; its own `impactEffect` now only for walls / ground (enemies get a typed spark) |
| `Enemy` | Decides: damage, push direction (away from the attacker), knockback (`knockbackResist`), stun, flinch. Reports every hit (`GameEvents.EnemyDamaged`) |
| `HitReaction` (enemy root) | White flash + procedural lean away from the hit |
| `CombatFeedback` (GameManager) | Damage numbers, typed sparks, the victim's hit stop. Look = `Data_Feedback/HitFeedback_Default` |
| `TopDownCameraController` | Camera shake (`GameEvents.CameraShake`, trauma-based, real time) |

**Hit stop** is per Animator (`Animator.speed = 0` for a moment), not `Time.timeScale`: menus own
timeScale, and in co-op one player's hit must not freeze the other. Victim: every hit with `hitStop`
> 0. Attacker: melee only (a bolt lands long after the cast). Capped by `maxHitStop` (0.15 s).

**Knockback** = a short slide with `NavMeshAgent.Move` (stays on the NavMesh), starting after the hit
stop and slowing to a stop over `knockbackTime`. The enemy can't chase or attack while sliding.
**Stun** = no chasing / attacking for `stunDuration` (x `1 - knockbackResist`); a never-flinch enemy's
running swing plays on but its contact misses. A stun or a push of 0.8 m and more plays **Hit_A even inside the flinch
immunity** (except `neverFlinch`). Smaller pushes (arrow, light swings) belong to the flinch: none while the immunity
lasts, or quick shots would hold an enemy in place forever. A killing blow slides the corpse too.

**Flash**: `_EmissionColor` through a MaterialPropertyBlock (enemy materials have emission on), fades
over 0.12 s real time - visible during the hit stop. **Lean**: Spine + Chest tilt away from the
attacker (12 deg, more for knockback hits, max 28), in 0.05 s, back in 0.22 s, applied in `LateUpdate`
on top of any clip. If the Animator didn't write a pose (frozen / culled), the old lean is removed
first, so it never piles up.

**Damage numbers**: a runtime overlay canvas (sorting order -5, under the HUD, same 1920x1080
scaling), pool of 24 TextMeshPro texts with one shared outlined material. Colour by damage type
(white / fire orange / ice blue / poison green), bigger for push / stun hits, smaller and fainter for
summon hits. They rise 1.2 m and fade over 0.8 s. A shove (damage 0) shows no number.

**Sparks**: `VFX_HitSparks` (physical), `VFX_HitSparks_Fire` / `_Ice` / `_Poison` (recoloured
copies), at chest height on the side the hit came from, flying back toward the attacker.

**Enemy hit clip**: the enemy Animator's Hit_A state plays `Animators/Enemy/Enemy_NewHit` (recipe
`EnemyMuscles_HitA`, Clip Muscle Edit) at speed **1.3**; the Runner, Zombie and Boss share it. KayKit's
Hit_A has no spine / chest motion (those muscles are flat 0, so scaling them does nothing) - the
torso recoil is `HitReaction`'s lean. The recipe's Head Nod x1.8 peaks at -1.2 (past the muscle's
normal +-1); lower it if the head snaps too far.

**Barbarian dash shove** (`DashDefinition` *Shove*, on for `Dash_Barbarian`): enemies within
`shoveRadius` (0.9 m) of the sliding body are knocked aside - sideways off the dash line plus a bit
forward - `shoveDistance` 2.5 m, stunned `shoveStun` 0.6 s, no damage, once per enemy per dash; shake
0.2 on the first one.

**Impact values**

| Ability | hitStop | shake | knockback | stun | aoeRadius |
|---|---|---|---|---|---|
| Unarmed_Punch | 0.03 | 0 | 0 | 0 | 0 |
| Unarmed_Kick | 0.05 | 0 | 0.5 | 0 | 0 |
| Attack_1H_Slice | 0.04 | 0 | 0 | 0 | 0 |
| Attack_1H_SliceDiagonal | 0.06 | 0.12 | 0.4 | 0 | 0 |
| Attack_1H_BladeChop / Chop | 0.07 | 0.15 | 0.6 | 0 | 0 |
| Attack_1H_Stab | 0.06 | 0.1 | 0.8 | 0 | 0 |
| Attack_Staff_Fireball | 0.04 | 0.1 | 0.5 | 0 | 0 |
| Attack_Staff_Iceball | 0.04 | 0 | 0.3 | 0.4 | 0 |
| Ranged_Bow_Release | 0.03 | 0 | 0.5 | 0 | 0 |
| Attack_Bow | 0.03 | 0 | 0.3 | 0 | 0 |
| Skill_ShadowStep | 0.08 | 0.25 | 0 | 0.6 | 0 |
| Skill_Leap | 0.09 | 0.45 | 2 | 0.6 | 2.5 |
| Skill_Leap_2 | 0.1 | 0.55 | 2.5 | 0.8 | 3 |

Summon hits use no impact (no freeze / push), only the number, spark, flash and lean.

Also fixed in C3: `PlayerAttack.OnDrawGizmosSelected` tested `attackPoint == null` before using it
(NullReferenceException when selected with no attack point; no sphere drawn otherwise).

### 21.4 C4 + C5 - aiming

Each press remembers where it came from (`PlayerAttack.RememberPress`); `StartAttack -> ResolveAim`
picks this swing's aim, combo steps included:

| Press | Aim |
|---|---|
| Mouse on an enemy | That enemy (ray, then the closest one within 0.4 m of the cursor). Out of reach: walk there first |
| Tap on an enemy (phone) | The same, within 0.9 m of the finger |
| Mouse on the ground | Toward the cursor (a flat plane at the player's feet) |
| J / ATTACK / Q / SKILL | Nearest living enemy inside `aimAssistAngle` around the stick direction (or facing); reach = `aimAssistRange` (melee, edge to edge) or `projectileRange` |

- `PlayerController` turns the body to the aim until the contact frame (`TryGetAimFacing`), then movement
  turns it again. Running one way while attacking another slides the feet a bit: there are no strafe legs yet
  (KayKit has Running_Strafe_Left / _Right and Walking_Backwards for a 2D legs blend tree).
- Projectiles fly at the target's position at release - no homing.
- The leap lands at the clicked enemy or point; with Q it keeps its own cone (`leapTargetAngle`).
- `aimAssistAngle`: melee 120, crossbow and staffs 60, 0 = off.
- The enemy health bar canvas has no active GraphicRaycaster - otherwise clicks on the bar count as UI.

**Version 2: walk to the target, highlight, hold, tap**

- **Walk, then attack**: `PlayerAttack.StartApproach` compares the gap to the enemy with the weapon's reach
  (melee: attack point + `range`; projectiles: `projectileRange` - 0.5), and also needs no wall in between.
  Out of reach -> `PlayerApproach` walks there, on arrival the attack starts. So ranged weapons only walk when
  the enemy is too far (or behind a wall).
  - The path is a `NavMesh.CalculatePath`, updated every 0.15 s. No NavMeshAgent on the player:
    `PlayerController` follows `PlayerApproach.Direction` like stick input. `MoveInput` stays the real stick.
  - Standing enemies aren't on the NavMesh: one in the way is sidestepped. Stuck for 0.7 s = gives up.
  - **Cancelled by** WASD / stick, dash or blink, Shift, J / Q / a new click, the target's death, a class switch.
  - WASD or Shift held while clicking = attack from here, as before. No NavMesh = attack from here.
  - Mid-swing it waits for the combo window, so an enemy that was pushed away is followed.
  - **Skills never walk**: the leap and the Shadow Step cover distance themselves.
- **Highlight**: `PlayerTargeting` lights the enemy under the cursor and the one being walked to
  (`HitReaction.SetHighlight`, colour `highlightColor` per enemy). It shares the emission with the hit flash.
  Off: `PlayerTargeting.highlight`.
- **Hold the button**: `PlayerAttack.holdAttack`, **Off** by default (undecided). `StopOnKill` = keeps attacking the
  clicked enemy until release or its death; `NextEnemy` = then goes on with the enemy under the cursor.
  Pressed on the ground, both keep attacking toward the cursor. Mouse only, not the phone's ATTACK button.
- **Phone**: tap an enemy = walk and attack. ATTACK keeps its auto-aim.

### 21.5 VFX and animation pass

The effect prefabs in `Prefabs/VFX` are edited directly. The script that first built them is gone (it would have
overwritten later changes).

**Where an effect is set** (visual only, nothing decides hits):

| Field | Used for |
|---|---|
| `AbilityDefinition.contactVfx` + `contactVfxHeight` / `contactVfxRoll` | Contact frame, hit or miss: blade slash, leap landing dust, cast flash (projectiles: at the fire point) |
| `AbilityDefinition.summonVfx` | Under each summon as it appears |
| `DashDefinition.vfx` / `arriveVfx` | Dash start / blink arrival |
| `HitFeedbackDefinition` sparks, `stunVfx` | Hit effect per damage type; stars over a stunned head (`minStunShown` 0.25 s) |
| `ArrowProjectile.impactEffect` | Projectile against walls / ground |
| `HitReaction` flash colours | White physical, orange fire, blue ice, green poison |

- **Slash** (`SlashVfx`): a mesh arc drawn in code. One prefab for all cuts, tilted by `contactVfxRoll`
  (Slice 0, SliceDiagonal -35, chops -75); the stab is a separate streak. Follows the player.
- **Fire vs ice**: fire = glowing flame, embers, dark smoke; ice = hard tumbling crystals, falling flakes,
  pale mist.
- **Blink sounds** are generated: a short suck-in, a soft low thump and a glassy shimmer, no rising sweep.

**Combat idle** (enemies): the Idle state is a blend tree on `CombatIdle` (0 = Idle_B, 1 = Idle_A), set by
`Enemy.UpdateIdlePose`: 1 while it has a target. The zombie overrides Idle_A with `Zombie_CombatIdle` (its
idle legs, with head and arms halfway between its walk and its attack start), so it no longer drops its head between swings.
Idle_A in the skeleton pack's `Rig_Medium_General.fbx` is set to loop for this.

**Crossbow**: it used the longbow clip, which left the barrel pointing about 70 deg to the left. Now
`Ranged_2H_Shoot`, plus `ItemData.aimWhileAttacking`: while attacking, `CharacterVisualController` points the
model (+Z = barrel) where the player faces. The real bow uses `Ranged_Bow_*` (AttackIndex 21).
**Import rule for the KayKit ranged clips**: tick *Bake Into Pose* for all three Root Transform rows. The stance
is turned ~42 deg; unbaked, Unity treats that as turning the object and the head looks away from the
target. *Based Upon: Original* keeps the side stance and aims straight ahead (all clips of the archers and the bow).
A red "loop match" light is fine on a clip that plays once.

**Steeper diagonal slice** (optional): recipe `Animators/Player/PlayerMuscles_SliceDiagonal`. Save
`Player_SliceDiagonal.anim`, then put it on the state Melee_1H_Attack_Slice_Diagonal in
`MageAnimationController`.

### 21.6 Shadow Step (Rogue skill)

`AbilityDefinition.stepDistance` > 0 makes any ability a step. `PlayerAttack.StartAttack -> ShadowStep`:

1. Target = the usual aim (21.4): clicked enemy, or Q / SKILL = nearest in the cone (140 deg, 7 m).
2. `PlayerController.TryTeleportTo` puts the player at the enemy's back. If that spot has a wall, no ground
   or somebody on it, it tries around the enemy; in a tight crowd bodies may overlap and get pushed apart.
3. No target in reach, or a wall in between: a plain step toward the aim (up to 7 m, stops at walls).
4. 0.3 s without damage (`stepInvulnerableTime`), then the Stab clip hits as usual (x2.5, stun 0.6 s).

- **Dagger**: `swapWeapon` shows another model in the right hand during the ability (`Skeleton_Blade` at 0.6
  for now). An equipped melee weapon is kept and does the stab itself. Damage is the same either way.
- **VFX** (`ShadowTrailVfx`): pale motes at both ends of the path that melt into indigo smoke, no flash or
  ring, so it can't be confused with the Mage's blink. Sounds `ShadowStep_01-02` (generated).

**Somersault leap (Rogue's Space)**: `Somersault_Rogue`, a Dash with `somersault` on. 6 m in ~0.6 s, 2 charges,
2.5 s each, no damage until touchdown. The capsule follows the normal dash path along the ground and passes
through enemies; only the model flies: a 2.2 m arc, one forward flip, knees and back curled in code
(`PlayerDash.LateUpdate`), because the pack has no flip clip. It can't jump over walls.
**Big enemies**: the model curves past their side and comes back to the path before landing (`PlayerDash.PlanSwing`), the body
still goes straight. On the dash asset: `Swing Past Big Enemies` off = always straight, `Big Enemy Height` = from which collider
height on (normal 2, strong knight 2.5, elite 2.7, skeleton boss 4). With `Somersault Height` 3 the flip clears the elite, so 3
here too = over the elite, around the boss only. The quick lunge is still
there: put `Dash_Rogue` back into `Class_Rogue.dash`.

### 21.7 Weapons batch 1, skill screen

**Weapons** (`Data_Items`, sold by the merchant)

| Item | Class | Price | Level | Damage + | Attack |
|---|---|---|---|---|---|
| Daggers (pair, two-handed) | Rogue | 60 | 1 | 3 | Dual_Slice -> Dual_Chop -> Dual_Stab. Slice and Chop hit twice |
| Wand | Mage | 50 | 1 | 0 | `Attack_Wand_Bolt`: small fast ice bolts, x0.6 damage |
| Long Sword | all | 80 | 2 | 12 | Blade combo |
| Great Axe (two-handed) | Barbarian | 200 | 4 | 30 | 2H_Slice (200 deg arc, knockback) -> 2H_Chop (stun) |

Axe now costs 120, Ice Staff 80. Blade, Crossbow, Mage staff stay at 10 (starter weapons).
- `ItemData.twoHanded`: weapon and LeftHand item (shield) take each other off (`EquipmentManager.Equip`).
- `ItemData.offHandPrefab`: second model in the left hand (Daggers).
- An attack clip may have several event pairs: every pair hits. The item damage bonus is added to EVERY hit,
  so keep it low on multi-hit weapons.
- KayKit Adventurers / FantasyWeaponsBits weapons fit the hand slot with rotation 0.
- The four icons were rendered outside Unity; `Generate Item Icons` replaces them (same GUIDs).

**Skill screen** (`SkillMenu`, K or the SKILLS button, pauses the game): one row per skill, stronger versions to
the right (automatic by level). Data: `CharacterClassDefinition.skill` + `skillUpgrades` = row 1, `moreSkills` = the
other rows with `requiredLevel`. Saved as `SaveSkill` (ability asset name). All skills share one cooldown.

| Class | Row 1 | Row 2 (level 2) |
|---|---|---|
| Barbarian | Leap -> Leap II | Whirlwind: 4 spins, 2.6 m, x0.6 per spin, cooldown 6 s -> Whirlwind II at level 4: `animationSpeed` 3 instead of 1.5 |
| Mage | Summon | Frost Nova: 4 m, x1 ice, frozen 2.5 s (21.8), cooldown 7 s |
| Rogue | Shadow Step | Smoke Bomb: 3.5 m, x0.4, stun 2 s, cooldown 8 s |

F1 / F2 / F3 / F4 (`SkillMenu.rowKeys`) pick row 1-4 while playing; a locked row does nothing, a running cooldown
goes on. New skill: make the ability, add it to `moreSkills`. Longer whirlwind: `animationLoops` AND the exit time of the
Spinning state in MageAnimationController.
Fast test of levels: Play mode, right-click `PlayerProgression` -> Level up.

**Also**: merchant title (`NameTag`), skeleton materials glow about half as much (emission 0.46 -> 0.24).

### 21.8 Ice: frozen enemies and frozen ground

`AbilityDefinition.freezeDuration` > 0 freezes every enemy the hit reaches; `groundIce` adds the ice on the ground.
Any ability can use them (an ice bolt that freezes = one number).

| Piece | Job |
|---|---|
| `Enemy` | Decides: `IsFrozen` / `FrozenUntil`. Frozen = stunned + the pose is held. Time x (1 - `knockbackResist`). Hits still hurt and push, but no flinch and no lean. When the ice breaks it plays Hit_A, so a frozen swing is cancelled |
| `CombatFeedback` | Holds the Animator while `IsFrozen` (same mechanism as the hit stop) and adds `FrozenLook` |
| `FrozenLook` | Adds the material `Ice_FrostCoat` on top of the enemy's own ones and takes it off again; spikes at the feet; `thawVfx` at the end or on death |
| `GroundIce` (VFX_GroundIce) | Disc sampled onto the ground (rays on `PlayerController.groundLayers`) + ring of spikes. Spreads, stays for `freezeDuration`, melts |
| `HitFeedback_Default` | `frostCoat`, `iceSpikes`, `thawVfx` |

Look: `Materials/Vfx/Ice_FrostCoat`, `Ice_Ground`, `Ice_Crystal` (colours, opacity, frost amount, crack width). The
values under "Set by..." are written by the scripts. Spikes: `spikes` / `spikeLength` on VFX_GroundIce.
The coat covers meshes with one material (all KayKit characters); on a mesh with several parts only the last is coated.

### 21.9 Knight: block, stagger, sword attacks; surround spots

**Block** (`EnemyBlock`, optional component next to `Enemy`). It may raise the shield for `guardTime` seconds, at most
once per `cooldown`:

| When | Chance |
|---|---|
| after its own swing | `chance` |
| right after a hit from the front - this catches the 2nd hit of a fast combo | `chanceWhenHit` (0 = never) |
| an arrow / spell of its target flies at it, 0.45 s before it arrives | `chanceProjectile`, once per shot |

Never in the middle of a flinch: first the arm, then the block.

**Against an archer / caster** (attacker further away than `guardDistance`): no opening - the shield stays up as long as it
catches shots (at most `longestGuard`), and the enemy walks closer behind it (`walkFactor` x `moveSpeed`, legs from layer
LegsWhileAttacking). Answers: go around it, let it come, `ignoresBlock` skills. It stands and turns slowly (`turnSpeed`).
A hit from the front is caught: `damageReduction` 1 = nothing gets through, no stun, no freeze, less push. Then comes the
opening:

| `opening` | What happens |
|---|---|
| None | Shield stays up |
| Flinch | Short: the shield is knocked down for `openingTime` |
| Stagger | Long: Hit_B, then head down (Skeletons_Inactive_Standing_Pose) with stun stars for `openingTime` |

Flinch / stagger / stun: a **flinch** (Hit_A) is only an animation, the enemy acts again at once. A **stun** comes from the
player's ability. A **stagger** is the enemy's own price for blocking; `Enemy.OpenUp` can be used for other things too.

- Only its front (`frontAngle`), only itself. From behind, Barbarian charge and abilities with `ignoresBlock` get through.
- The Animator needs `Guard`, `BlockHit`, `Staggered` and the five block / stagger states (KnightAnimationController).
- A blocked hit shows "Block" or the smaller damage in `blockColor`, and plays Shield_Block_01-03 instead of the
  weapon's hit sound (`Enemy.TakeDamage` returns false).
- **Shield strength** (`strength`, 0 = off): the shield holds until its strength is used up, only then comes the opening. A
  blocked hit costs the ability's `damageMultiplier` (`HitImpact.weight`), a shot from a distance `shotShare` (0.5) of it, a
  summon's hit 0.5. `strengthRefill` (6 s) without a blocked hit = as new; after a break it starts new as well. While it holds,
  the enemy strikes back at once with `counterChance`. Bar over its head (8.4).
  With strength 2: the 3-hit dagger combo breaks it with the last hit, sword and axe with 2 hits, the crossbow with 4 bolts.
- Weak = `Enemy_3_Knight` (0.5, flinch 0.5 s; chances 0.5 / 0.6 / 0.7, cooldown 3), strong = `Enemy_4_Knight_Strong` (1, strength 2, stagger 1.6 s;
  0.7 / 0.7 / 0.9, cooldown 2.5).

**Attack list** (`Enemy.attackMoves`): index, weight, damage factor, own hit arc. One at random per swing, never the same
twice in a row. Empty = `attackIndex` as before. The Knight uses all four.

**Surround spots** (`SurroundSpots`, `Enemy.surround`, all melee enemies): 8 spots around the target in reach, waiting rings
2.3 m further out, a lane between them to walk around. Handed out 4 times a second: who fights chooses first, then the
closest; a big body takes two spots; spots behind a wall are left out. Only the NavMesh destination changes. Ranged
enemies: `surround` off.

### 21.10 Main menu, settings, how to play, touch on / off

**Main menu**: `Assets/Scenes/MainMenu.unity` holds only `MainMenu.prefab` (camera, EventSystem, music, `MainMenu`,
`SettingsMenu`, `ControlsHelpMenu`). Fields on the prefab: **Game Scene** (must be in File -> Build Profiles), **Title**,
**Background** (`Art/UI/MainMenu_Background.jpg`, rendered from the KayKit models, CC0). Continue shows only with a save.
New Game deletes the save at once, without asking (on purpose). The class picker still opens in the game scene.

**Settings** (`GameSettings` = values, `SettingsMenu` = screen). They work at once and survive New Game.

| Option | PlayerPrefs key | Default |
|---|---|---|
| Graphics: Low / Medium / High | `OptGraphics` | the platform's default in Project Settings -> Quality: Android Medium, PC High |
| Touch controls: Off / On | `OptTouchControls` | On on phones (`Application.isMobilePlatform`), Off on PC and in the editor |
| Volume 0-100 % | `OptVolume` | 100 % |
| Map: Off / On (also key M) | `OptMap` | On |
| Goal arrow: Off / On | `OptGoalArrow` | Off |
| Aim line of enemy archers: Off / On | `OptAimLine` | On |

**Graphics levels** are the levels of Project Settings -> Quality, each with its own URP asset:

| Level | URP asset | Render scale | Shadow map / distance | Other |
|---|---|---|---|---|
| Low | `URP_Low` | 0.7 | 1024 / 25 | no HDR, no post-processing (bloom) |
| Medium | `URP_Medium` | 0.85 | 1024 / 40 | |
| High | `New Universal Render Pipeline Asset` | 1 | 2048 / 50 | unchanged |

To tune one, change its URP asset. A new level in the Quality list shows up in the settings screen by itself. In the
editor the level goes back when Play stops. Phones aim at 60 FPS (Unity's default there is 30).

**HUD** (`HudLayout`): touch = the layout of the prefab. Keyboard = no joystick, ATTACK and USE; skill and dash are small
circles at the bottom with their key; II / BAG / SKILLS are smaller and show their key. `Bar Size`, `Bar Height`, `Bar Gap`
on HUDCanvas, `Keyboard Scale` on its `HUDMenuButtons`. Joystick transparency = the alpha of the Image colour on
`JoystickBackground` (0.22) and `JoystickHandle` (0.45).

**How to play** texts: the lists at the top of `ControlsHelpMenu`.

**Portal** (`Prefabs/Portal.prefab`, primitives + `Materials/Portal_*`): the player walks in -> `SaveSystem.Save`, then
**Target Scene** loads. The save carries class, level, gold and items over, so a portal is also a checkpoint; health is full
again and the enemies are back, as after any scene load. Per scene: drag the prefab in, front (local -Z) to the camera, set
Target Scene, tick that scene in Build Profiles. The pillars carve the NavMesh, no new bake needed. The player appears at
the scene's Player position, not at the portal there. Continue in the main menu opens the
scene of the save: the open scene for the pause menu, the target for a portal. Older saves: the menu's Game Scene.

**Level 1** (`Scene_Level1`): 25 enemies in camps with gold behind them, easy near the start, knights and the boss at the far
end, where the portal is. The treasure ruin (21.11) is to the right of the start.

### 21.11 Potions, treasure chest, guidance

**Health potion** (`Prefabs/HealthPotion`): walk over it -> `PlayerHealth.Heal` gives back `Share` (0.3) of the maximum
health, rounded up. At full health it stays on the ground. Dropped by enemies (8.5) or dragged into a scene. The flask is
`bottle_C_green` of the dungeon pack with `T_Potion_Red`: the same atlas with green turned to red.

**Treasure chest** (`Prefabs/TreasureChest`): works alone, in any scene, front = local +Z (yaw 180 = to the camera).
- Guards = every enemy within `Guard Radius` (8 m, red circle when selected) when the level starts. Nothing to wire.
- When they are dead it glows; the player opens it by coming within `Open Distance` (2.4 m).
- Gives the first item of `Rewards` that fits the class and level and isn't owned, plus `Gold` (60). No item left = double
  gold. An item with an empty `Only For` is for every class. New items also need to be in the `ItemDatabase` (saves).
- Not saved: after loading the scene again the chest and its guards are back, like all enemies.

**Treasure ruin** (`Prefabs/TreasureRuin`): only scenery, dungeon + Halloween pack, two materials (`Dungeon_Props`,
`Halloween_Props`). Walls, barrels, graves and trees have colliders and carve the NavMesh, so no new bake. The floor has no
collider and sticks out 2 cm. `Prefabs/LanternPost`: marks a way at any place. `TorchLight` = the fire of all of them.

**Guidance** (`GoalMarker` + `GoalGuide`) - the goal text stands above the map and goes with it (M); the arrow is OFF by default, Settings -> Goal arrow; the short messages always come. A `GoalMarker` on anything the player should find. The one with the lowest
`Order` is shown: text above the map, gold arrow at the edge of the screen, or above the goal once it is in view. Now: chest 10,
portal 100, so the portal comes last. No marker in a scene = nothing is shown. A new goal: add `GoalMarker`, set order and
text, and call `Complete()` from the script that knows when it is done.

### 21.12 Map and weapon switching

**Map** (`MiniMap` on GameManager): top right with the keyboard, left of the big buttons with touch controls. M or
Settings -> Map. No second camera: one second after the start the walkable ground (NavMesh) and everything that carves it
(`NavMeshObstacle`) are drawn once into a texture, then only the window moves. So a new wall with a carving obstacle shows
up by itself. `Radius` = metres to the edge (24), `Size`, places and colours (alpha = how see-through) are on the component.
- `MapIcon` puts something on the map: colour, size, `Place` = a diamond that waits at the edge while it is far away
  (merchant green, chest gold, portal blue). Without it a dot, only when near (enemies). It sits on the two base enemy
  prefabs; the variants inherit it, boss and strong Knight have a bigger `Size`.

**Weapon switching** (`WeaponSwitcher` on the Player, `WeaponBarUI` on HUDCanvas): 1-6 = that weapon, X = back to the last
one, or click / tap its circle. The list = owned weapons this class and level may use, in the order of the inventory;
with one weapon there is no bar.
- **Changing the numbers**: drag one weapon onto another in the inventory, they change places
  (`InventoryManager.SwapItems`, `InventoryDrag`). The number is in the corner of each weapon. The order is saved.
  Dragging an item onto its equipment slot wears it.
- A switch waits until the running swing or shot has landed (`PlayerAttack.CanSwitchWeapon`), so a bolt is never lost. A
  combo ends with the switch, the next press uses the new weapon.
- A two-handed weapon puts the shield away; the next one-handed weapon brings it back (`EquipmentManager`). A shield the
  player took off himself stays off.
- Weapon and skill are separate: the class skill stays the same with every weapon.

**Selling** (`ShopManager`): tab *Your items* in the shop, select, **Sell**. `Sell Share` (0.5) = part of the price he pays.
A double tap never sells. Worn items can be sold too; for a sold weapon the next usable one goes into the hand. He keeps
what he bought until the scene is loaded again, so it can be bought back at the full price.

### 21.13 Body parts: skeleton knights, plate armour

All medium KayKit characters have the same skeleton (Rig_Medium), so one can wear the parts of another: the meshes are
drawn on the bones of the wearer and follow every animation. Nothing is copied into the prefab, no new model is needed.
- **`BodyPartSet`** (`Create -> RPG -> Body Part Set`, in `Data_BodyParts`): `From` = the FBX the parts come from, `Parts` = what to
  take, `Hides` = what disappears on the wearer, `Material` (empty = from the FBX). Names are the ends of the object names in
  the FBX: Head, Jaw, Eyes, Helmet, HelmetVisor, Body, ArmLeft, ArmRight, LegLeft, LegRight, Cape, Cloak, Hat, Hood.
- **`BodyParts`** on an enemy root wears `Look` from the start. Shown in the editor too, but not saved there. The player gets it
  from `CharacterVisualController`, which wears the `bodyParts` of the chest item.
- **New combination**: a new Body Part Set, a prefab variant of `Enemy_3_Knight`, add `BodyParts`, drag the set into `Look`.
- Heads and helmets hang on one bone only, so a head swap can't clip in any animation. Arms, legs and bodies bend with
  several bones: look at the shoulders and hips once, thick arms can stick out of a thin body.
- A paid KayKit character works the same way if it is a medium one. The large characters have another skeleton.
- Now: `Skull_Horned_Bone_Limbs` (Enemy_5), `Skull_Horned` (6), `Skull` (7), `Plate_Breast` and `Plate_Full` (Barbarian).

### 21.14 Cemetery and inn

Two small story places without enemies, each in its own scene. From `Scene_Level1`: gate *Cemetery* on the left edge, gate *Inn*
next to the start. Back: the gate *Grassland*, and in the inn the door on the right. Like every portal they save and the player
appears at the start of the other scene, so Level 1 has its enemies and the chest back.

| | `Prefabs/Cemetery` (28 x 24 m) | `Prefabs/Inn` (16 x 12 m) |
|---|---|---|
| Made of | Halloween pack | Dungeon pack |
| Groups in the prefab | Floor, Path, Fence, Crypt, Graves, Trees, Props, Lights | Floor, Walls, Bar, Stores, Tables, Decoration, Lights |
| Space for people | in front of the crypt, between the grave rows, at the candles | behind the counter, at the tables |

- Everything solid has a collider and carves the NavMesh. Invisible walls (`Edge`) stand around the level, `Solid` = one collider for
  the bar made of many boards, `Open Grave` = nobody falls into the hole. The crypt is solid, its door can't be entered yet.
- **`NavMeshAtStart`** on the prefab root makes the NavMesh when the level starts, no bake needed. Baked by hand = it does nothing.
- The bar: the free pack has no counter, so it is built from wooden floor tiles (standing = front, lying = top) and shelves.
- Moving a piece: open the prefab, move it, done. Keep 1.5 m free between solid things, or nobody gets through.
- Camera (closer in the inn), light and background colour are in the scenes, not in the prefabs.
- A door as a portal: a trigger + `Portal` without a spinner + `NameTag` + `MapIcon`, see `Door` in `Scene_Inn`.

### 21.15 Archers: bow and crossbow

`EnemyArcher` on the enemy root next to `Enemy` (`Enemy_8`, `Enemy_9`). It decides what to do next, `Enemy` keeps health, stun,
target and movement. `attackRange` = how far it shoots, `attackDamage` = the arrow, `attackRecovery` = pause after a shot.

| Step | What it does | The player's answer |
|---|---|---|
| Aim | stands, turns with the target, the aim line gets stronger | get ready |
| Lock | the last `lockTime` it doesn't turn any more, the line turns bright | step aside |
| Shoot | the arrow flies straight along the line | it misses |
| Reload | crossbow only, `reloadTime` 2 s, stands | go and hit it |

- **Too close**: below `walkBackDistance` (6 m) it walks backwards between its shots. Below `runDistance` (3 m) it runs `runLength` (6 m)
  away: with stamina at `sprintSpeed` 5.2, without at its normal `moveSpeed` 3.4 (Barbarian 6, Mage 6.3, Rogue 7). Stamina is back after
  `staminaRefill` 8 s. After running it shoots once before it runs again. A tired crossbow skeleton finishes loading first; a
  sprint or a hit interrupts the loading, it goes on where it was. In a corner it stands and shoots.
- **`cleverness`**: *Simple* shoots even if a friend stands in the way (use a knight as your shield), *Careful* waits until the line is
  free, *Clever* walks to a place with a free line, *Expert* also aims ahead of you when you run. Level 1: Simple.
- **Arrow** (`ArrowProjectile.LaunchFrom`): a trigger with a red trail. Somebody who dodges at that moment isn't hit, it flies on.
  Walls stop it. `friendDamage` 0.5 = half damage to other enemies, 0 = flies through them.
- **`armourDamage`** = armour points one point of damage costs: bow 1, crossbow 2. Without armour both do their normal damage.
- **Aim line** (`AimLine`): the real way of the arrow. Settings -> Aim line switches it off for players who want it harder.
- **Animator**: `Animators/Archer/ArcherAnimationController` (crossbow) and `BowAnimationController` (the same with the bow clips): Aim,
  Shoot (the arrow leaves on its event), Reload, Walking_Backwards, Running_Holding.
- **`BowString`** on `Prefabs/Bow`, visual only: the string (the model's blend shape "Draw") follows the right hand, with an arrow on it,
  from the moment the hand is behind the grip. `Nock(latest)`: after that many seconds it has the string in any case (player 0.15,
  when the attack has blended in). Never test this against the bow's own rotation: the hand still turns while the clip blends in, and the humanoid import can shift it.
  The hand sits beside the string in the KayKit clips, so the upper body turns about 17 degrees until hand, arrow and aim are one
  line. `lean` (45) tilts the drawn bow to the side, or its tip would be in the head.
- **New archer**: a prefab variant of Enemy_8 or 9, other numbers, another `look` in `BodyParts`.

**The Rogue**: the bow (10 gold) is quick with normal damage, about the old crossbow. The crossbow (60 gold) is slower, 1.7x damage and
breaks shields much faster (strong knight: 2 bolts instead of 4 arrows). No reload for the player.
`ItemData.heldInLeftHand` = the weapon sits in the left hand.

### 21.16 Next / todo and brainstorm
- People for the cemetery and the inn, dialogue (story).
- Stronger archers for later levels: *Clever* / *Expert*, a skeleton mage with a slow fireball.
- Decide `holdAttack` (21.4); the same for holding ATTACK on the phone.
- More body part combinations: other heads for the skeletons, armour for later characters.
- Mana / energy for skills: undecided, cooldowns only for now.
- Knight as a boss: fixed attack patterns, shield bash (Melee_Block_Attack).
- Check the touch layout on real phones (small and long screens).
- **Hero models** from KayKit Adventurers (Barbarian, Mage, Rogue) instead of the skeletons - undecided.
- **Rogue melee attack** with short blades / daggers. Few weapon models now: may need another KayKit pack.
- **Rogue projectiles**: darts, a boomerang that stuns several enemies.
- **Barbarian shield**: shield item + KayKit clips (Melee_Block, _Blocking, _Block_Hit, _Block_Attack).
  Shield bash / shield dash - undecided whether it is a skill or comes with the item.
- **Mage AoE**: big ice / fire ball with its own VFX and SFX; also a vacuum (pull enemies in) or a portal.
- Slow on Ice (ice part 2).
- Strafe legs (21.4), player damage numbers (red), re-dash before the clip ends for faster zig-zags.
