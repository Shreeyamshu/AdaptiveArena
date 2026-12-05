# Adaptive Arena — Phase 1 (Foundation Prototype)

Adaptive Arena is a wave-based survival prototype. This repository currently contains
**Phase 1: a playable foundation** — a ruined 64 × 64 arena, a third-person player (with an
optional first-person view) carrying a gun and a sword, a telemetry component that records
the player's combat behaviour, one basic enemy driven by a small finite-state machine, and a
prototype side-alcove spawner.

> Phase 1 deliberately contains **no boss, no wave progression, and no adaptive AI**.
> Those are later phases. The goal here is a clean, verified base to build them on.

For the implementation write-up (asset provenance, script inventory, design rationale,
and viva questions) see [`VIVA_NOTES.md`](VIVA_NOTES.md).

---

## Requirements

| Item | Value |
| --- | --- |
| Unity version | **2022.3.58f1** (LTS) |
| Render pipeline | Built-in (no URP/HDRP) |
| Input | Legacy Input Manager |
| Colour space | Linear |
| NavMesh package | `com.unity.ai.navigation` 1.1.5 |

Open the project with Unity **2022.3.58f1**. Using a different editor version may trigger
an upgrade prompt; the project was authored and verified against 58f1.

---

## Quick Start

1. Open the project in Unity 2022.3.58f1.
2. Open the scene `Assets/_Project/Scenes/Arena.unity`.
3. Press **Play**.
4. The two recessed side alcoves spawn one basic enemy each; they begin patrolling.

### Controls

| Input | Action |
| --- | --- |
| `W A S D` | Move (camera-relative) |
| Mouse | Orbit third-person camera / look in first person |
| `Left Mouse Button` | Attack with the equipped weapon (hold for auto-rate) |
| `1` | Equip Gun |
| `2` | Equip Sword |
| `Mouse Wheel` | Cycle Gun ↔ Sword |
| `V` | Toggle first-person / third-person camera |
| `Esc` | Release cursor (click to re-lock) |
| `R` | Reset telemetry statistics |

The HUD shows player health, equipped weapon, crosshair, live telemetry, and the health of
the enemy currently under the crosshair.

---

## What Phase 1 Implements

- **Arena** — 64 × 64 walled arena with a formal north gate and two recessed side spawn
  alcoves (no gate-shaped side entrances), central/outer cover, ruined walls, broken
  pillars, rocks, trees, dusk lighting, fog and gate glow.
- **Player** — CharacterController movement, orbit camera with collision plus an optional
  first-person view (`V`), health, gun (camera raycast + tracer), sword (arc overlap),
  weapon switching (`1`/`2` or mouse wheel), respawn-free death state.
- **Telemetry** — records ranged/melee shots and hits, damage taken, average attack distance,
  time spent moving and time alive. Record-only; nothing consumes it yet.
- **Basic enemy** — NavMeshAgent with Patrol → Chase → Attack → ReturnToPatrol FSM,
  line-of-sight checks, attack cooldown, health and death.
- **Prototype spawner** — spawns exactly one enemy at each side alcove anchor (no waves).
- **HUD** — health, weapon, crosshair, telemetry readout, enemy health, death message.
- **GameManager** — `R` resets telemetry (hook for a future round manager).

The north gate anchor (`BossSpawnPoint`) is intentionally unused in this phase.

---

## Project Layout

```
Assets/_Project/
  Scenes/Arena.unity              Generated, text-serialized arena scene
  Data/ArenaNavMesh.asset         Baked NavMesh (kept external so scene stays text)
  Prefabs/
    Player/Player.prefab
    Enemies/BasicEnemy.prefab
  Materials/                      Generated arena/character/weapon materials
  Scripts/
    Player/   PlayerMotor, ThirdPersonCamera, PlayerHealth
    Combat/   IDamageable, WeaponBase, RangedWeapon, MeleeWeapon, WeaponSwitcher
    Enemies/  EnemyHealth, BasicEnemy
    AI/       IEnemyState, EnemyStateMachine, PatrolState, ChaseState,
              AttackState, ReturnToPatrolState
    Environment/ PrototypeSideGateSpawner
    UI/       HUDController
    Data/     PlayerTelemetry
    Managers/ GameManager
  Editor/
    ArenaBuilder.cs               Rebuilds the whole scene/prefabs/materials/NavMesh
    Phase1Validator.cs            Static scene/config validation
    PlayModeSmokeTest.cs          Optional automated Play Mode smoke test
```

Layers used: `Player` (8), `Enemy` (9), `Environment` (10).

---

## Verifying the Build

### Editor menu tools

- **Adaptive Arena → Build Phase 1 Arena Scene** — regenerates the scene, prefabs,
  materials and baked NavMesh. *Warning: overwrites generated assets.*
- **Adaptive Arena → Validate Phase 1 Scene** — static checks (layers, objects,
  components, anchors, prefab, build settings, NavMesh coverage).
- **Adaptive Arena → Run Play Mode Smoke Test** — enters play mode, waits ~3 s, and
  verifies spawns, NavMesh agents, FSM init, telemetry, weapon switching + wheel cycle,
  camera first/third toggle, damage, and that no runtime exceptions occurred.

### Batch commands

```powershell
$unity = "C:\Program Files\Unity 2022.3.58f1\Editor\Unity.exe"
$project = "C:\Users\user\AdaptiveArena"

# Static validation
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase1Validator.ValidateBatch `
  -logFile .\validate.log

# Play Mode smoke test
& $unity -batchmode -nographics -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.PlayModeSmokeTest.RunBatch `
  -logFile .\smoke.log
```

Expected log markers: `VALIDATION_PASS` and `SMOKE_PASS`.

### Verified results

- Compile: **0 errors, 0 warnings**.
- Static validation: **44/44 checks pass** (`RESULT: PASS`, `VALIDATION_PASS`).
- Play Mode smoke test: **19/19 checks pass** (`RESULT: PASS`, `SMOKE_PASS`) — 2 enemies
  spawned and on the NavMesh, FSM initialised, gun/sword switch (`1`/`2` and wheel cycle)
  and record attacks, `V` camera toggle changes and restores the view, enemy health
  decreases, 0 runtime exceptions.

### Manual play checklist

1. Move with WASD; camera follows and does not clip through walls.
2. Equip gun (`1` or wheel) and fire (`LMB`); tracer appears and Ranged Shots increments.
3. Equip sword (`2` or wheel) and swing; Melee Attacks increments; get close and hit an enemy.
4. Press `V`; the camera switches to first person and back to third person on the next press.
5. Walk into an enemy's detection range; it should Patrol → Chase → Attack.
6. Let an enemy hit you; health drops and Damage Taken rises.
7. Press `R`; telemetry resets.

---

## Phase 1 Scope / Known Limitations

- No boss, waves, adaptive AI, scoring, audio, or save system.
- Enemy AI is a simple FSM; no adaptive/conditional spawning yet.
- Telemetry is recorded but not consumed by any system.
- Scene/prefabs/materials/NavMesh are generated by `ArenaBuilder`; edit the builder and
  rebuild, or edit generated assets directly (regeneration will overwrite them).
- Player death disables movement/weapons but does not reload the scene.

## Suggested Next Phase

1. **Wave manager** — count enemies, spawn waves from the boss/side anchors.
2. **Boss** — scale up the enemy with distinct phases and attacks.
3. **Adaptive layer** — read `PlayerTelemetry` (accuracy, attack distance, movement,
   damage taken) to bias enemy composition and behaviour.
4. **Feedback & polish** — audio, hit VFX, UI summaries between waves.
