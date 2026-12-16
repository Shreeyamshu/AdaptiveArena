# Adaptive Arena — Phase 2 (Wave Survival + Character Visuals)

Adaptive Arena is a wave-based survival prototype. This repository currently contains
**Phase 1 (foundation), Phase 1.5 (environment polish) and Phase 2 (waves + characters)**:
a ruined 64 x 64 arena, a third-person player (with an optional first-person view) carrying a
gun and a sword, a telemetry component that records the player's combat behaviour, and an
imported low-poly Warrior player fighting imported Orc enemies across a configurable 3-5 wave
survival run with intermissions, a run summary and restart.

> Phase 2 contains **no boss, no adaptive AI and no extra enemy varieties**. Telemetry is
> still recorded only; consuming it is Phase 3.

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
3. Press **Play**. Wave 1 starts automatically; enemies spawn from the recessed side alcoves.

### Controls

| Input | Action |
| --- | --- |
| `W A S D` | Move (camera-relative) |
| `Left Shift` | Sprint (Run animation) |
| Mouse | Orbit third-person camera / look in first person |
| `Left Mouse Button` | Attack with the equipped weapon (hold for auto-rate) |
| `1` | Equip Gun |
| `2` | Equip Sword |
| `Mouse Wheel` | Cycle Gun ↔ Sword |
| `V` | Toggle first-person / third-person camera |
| `Esc` | Release cursor (click to re-lock) |
| `R` | Restart the run while dead/complete, otherwise reset telemetry |

The HUD shows player health, equipped weapon, crosshair, live telemetry, the health of the
enemy under the crosshair, plus the wave counter/total, enemies remaining, wave/intermission
announcements, the intermission countdown, and the death/RunComplete panels.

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
- **HUD** — health, weapon, crosshair, telemetry readout, enemy health, death message.
- **GameManager** — telemetry reset seam (now forwards restart to `WaveManager`).

> The Phase 1 prototype alcove spawner (`PrototypeSideGateSpawner`) has been superseded by
> `EnemySpawner` + `WaveManager` in Phase 2. Its script is preserved unchanged as historical
> reference but is not added to the scene.

The north gate anchor (`BossSpawnPoint`) is intentionally unused.

---

## What Phase 1.5 Adds

- **CC0 environment art** - Quaternius *Ultimate Modular Ruins* / *Ultimate Nature* and
  Kenney *Castle* / *Nature* / *Graveyard* kits (33.4 MB, 738 FBX) imported under
  `Assets/ThirdParty/`.
- **559 generated wrapper prefabs** in `Assets/_Project/Prefabs/Environment/`, produced by
  `EnvironmentAssetBuilder` (normalised scale/rotation, colliders, static flags, layer 10),
  and the `Assets/_Project/Data/EnvironmentKit.asset` catalogue used by `ArenaBuilder`.
- **Lighting pass** - cool directional moonlight with soft shadows, trilight ambient,
  exponential-squared fog (density 0.005), warm north-gate and cool alcove point lights.
- **Procedural twilight skybox** - `M_Sky_Twilight.mat` (no sun disk).
- **Ruined north gate, stone corner towers and modular wall facades.**
- Lighting is written into the scene's `RenderSettings` by `ArenaBuilder.ConfigureLighting()`;
  no separate `LightingSettings` asset is used because the project has no baked lightmaps/GI
  and therefore no lighting profile to switch.

See [`THIRD_PARTY_ASSETS.md`](THIRD_PARTY_ASSETS.md) for licences and provenance.

---

## What Phase 2 Adds

- **Wave survival run** — `WaveManager` owns the run state (`WaveInProgress → Intermission →
  ... → RunComplete`, plus `PlayerDead`). `WaveDefinition` is a serializable class stored as
  `WaveDefinition[]` on the manager (no ScriptableObject assets). Defaults are 5 waves; the
  supported range is 3-5 and is validated before a run starts.
- **Default progression** (enemies / spawn interval / max active / intermission):
  3 / 1.4 s / 2 / 5 s → 5 / 1.2 s / 3 / 5 s → 7 / 1.0 s / 4 / 6 s → 9 / 0.9 s / 5 / 6 s →
  12 / 0.8 s / 6 / 0 s.
- **EnemySpawner** — alternating left/right alcove anchors, NavMesh sampling, spawn interval,
  max-active cap, and death tracking via `EnemyHealth.OnDied`. It only spawns; the manager
  decides when/how many. The Phase 1 prototype spawner is not present, so there is exactly
  one spawning system.
- **Intermission + completion** — a countdown between waves, auto-advance to the next wave,
  and a RunComplete summary after the final wave (waves completed + enemies defeated).
- **Death + restart** — player death stops the run, clears enemies and shows a death screen;
  the on-screen Restart button or `R` resets health, position, telemetry and counters
  **without reloading the scene**. `R` restarts only while dead/complete; otherwise it resets
  telemetry.
- **Imported characters** — one Quaternius **Warrior** (player) and one Quaternius **Orc**
  (enemy) with Idle/Walk/Run, attack and Death animations, driven by generated Animator
  Controllers with root motion disabled. Player visuals are rooted at `PlayerBody` (so
  first-person hiding still works); enemy visuals at `EnemyBody`.
- **Hand attachments** — the existing gun/sword pivots are parented to the Warrior's
  `Weapon.R` grip (with bone-scale compensation); the model's own sword is shown only while
  the sword is equipped. Weapon switching, detection, damage and telemetry are unchanged.
- **HUD** — Phase 1.5 style extended with wave/total, enemies remaining, announcements,
  intermission countdown, death panel and RunComplete stats/restart.
- **Verification** — new `Phase2Validator` (static) and `Phase2SmokeTest` (Play Mode);
  `CharacterAssetBuilder` generates the controllers/prefabs. `ArenaBuilder` preserves an
  Inspector-edited wave configuration across rebuilds and only initialises defaults when the
  array is missing/empty.

**Animation clips used:** Warrior `Idle`, `Walk`, `Run`, `Sword_Attack` (sword), `Punch`
(gun attack), `Death`; Orc `Idle`, `Walk`, `Run`, `Punch` (attack), `Death`.

---

## Project Layout

```
Assets/_Project/
  Scenes/Arena.unity              Generated, text-serialized arena scene
  Data/ArenaNavMesh.asset         Baked NavMesh (kept external so scene stays text)
  Data/EnvironmentKit.asset       Catalogue of generated environment wrappers
  Animations/Player/Player.controller
  Animations/Enemy/Enemy.controller
  Prefabs/
    Player/Player.prefab
    Enemies/BasicEnemy.prefab
    Characters/PlayerVisual.prefab, EnemyVisual.prefab
    Environment/                  559 generated CC0 wrappers (5 kit folders)
  Materials/                      Generated arena/character/weapon materials
  Scripts/
    Player/   PlayerMotor, ThirdPersonCamera, PlayerHealth, PlayerAnimationAdapter
    Combat/   IDamageable, WeaponBase, RangedWeapon, MeleeWeapon, WeaponSwitcher
    Enemies/  EnemyHealth, BasicEnemy, EnemySpawner, EnemyAnimationAdapter
    AI/       IEnemyState, EnemyStateMachine, PatrolState, ChaseState,
              AttackState, ReturnToPatrolState
    Environment/ PrototypeSideGateSpawner (historical reference, not used)
    UI/       HUDController
    Data/     PlayerTelemetry, EnvironmentKit, WaveDefinition
    Managers/ GameManager, WaveManager
  Editor/
    ArenaBuilder.cs               Rebuilds the scene/prefabs/materials/NavMesh + Phase 2 wiring
    CharacterAssetBuilder.cs      Builds character materials, controllers and visual prefabs
    EnvironmentAssetBuilder.cs    Rebuilds the 559 wrappers + EnvironmentKit catalog
    Phase1Validator.cs            Historical Phase 1 static validation (unchanged)
    PlayModeSmokeTest.cs          Historical Phase 1 smoke test (unchanged)
    Phase1_5Screenshot.cs         Captures the Phase 1.5 review screenshots
    Phase2Validator.cs            Phase 2 static validation gate
    Phase2SmokeTest.cs            Phase 2 Play Mode gate
    Phase2Screenshot.cs           Captures player/enemy review screenshots
Assets/ThirdParty/               Selected CC0 character files + imported environment kits
```

Layers used: `Player` (8), `Enemy` (9), `Environment` (10).

---

## Verifying the Build

### Editor menu tools

- **Adaptive Arena → Build Phase 1 Arena Scene** — regenerates the scene, prefabs,
  materials and baked NavMesh. *Warning: overwrites generated assets.*
- **Adaptive Arena -> Rebuild Environment Wrappers** - rebuilds the 559 wrapper prefabs and
  `EnvironmentKit.asset` from `Assets/ThirdParty/` (batch: `EnvironmentAssetBuilder.BuildBatch`).
- **Adaptive Arena → Build Phase 2 Character Assets** — reimports the selected Warrior/Orc
  files and rebuilds the Animator Controllers + visual prefabs (batch:
  `CharacterAssetBuilder.BuildBatch`).
- **Adaptive Arena → Validate Phase 2 Scene** — static checks for wave systems, references,
  HUD, character visuals and 3/4/5-wave configurations.
- **Adaptive Arena → Run Phase 2 Smoke Test** — enters play mode and runs a full
  3-wave loop (spawn/cap/intermission/RunComplete/restart), 4- and 5-wave configs, and player
  death/revival, failing on any runtime exception.

### Batch commands

```powershell
$unity = "C:\Program Files\Unity 2022.3.58f1\Editor\Unity.exe"
$project = "C:\Users\user\AdaptiveArena"

# Static validation (Phase 2 gate)
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase2Validator.ValidateBatch `
  -logFile .\validate.log

# Play Mode smoke test (Phase 2 gate)
& $unity -batchmode -nographics -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase2SmokeTest.RunBatch `
  -logFile .\smoke.log

# Rebuild character controllers/prefabs (optional)
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.CharacterAssetBuilder.BuildBatch `
  -logFile .\charbuild.log
```

Expected log markers: `PHASE2_VALIDATION_PASS` and `PHASE2_SMOKE_PASS`.
The Phase 1 `Phase1Validator`/`PlayModeSmokeTest` are kept unchanged as historical gates and
intentionally fail against Phase 2 (they assert the removed prototype spawner and exactly
2 enemies).

### Verified results (Phase 2, 2026-12-13)

- Compile: **0 errors**.
- Static validation: **63/63 checks pass** (`PHASE2_VALIDATION_PASS`).
- Play Mode smoke test: **34 PASS / 0 FAIL** (`PHASE2_SMOKE_PASS`) — 3-wave run with cap/intermission/
  RunComplete, restart with reset health/position/telemetry, 4- and 5-wave configs, player
  death cleanup, animation adapters with driven Animators, gun/sword equip; 0 runtime
  exceptions/errors.
- Evidence logs: `%TEMP%\opencode\unity_p2_validate2.log` and `unity_p2_smoke3.log`.
- Historical Phase 1 evidence (commit `1b62705`): 44/44 validator, 19/19 smoke.

### Manual play checklist

1. Move with WASD; sprint with Left Shift; the Warrior walk/run animations blend.
2. Equip gun (`1` or wheel) and fire (`LMB`); tracer appears and Ranged Shots increments.
3. Equip sword (`2` or wheel) and swing; the model sword appears with the equipped sword.
4. Press `V`; the camera switches to first person and back to third person on the next press.
5. Clear Wave 1; confirm the intermission countdown and announcement, then Wave 2 starts.
6. Watch Orc idle/walk/run/attack/death animations; confirm they navigate without snagging.
7. Finish all waves; confirm the RunComplete panel and restart from it.
8. Die intentionally; confirm the death screen and that `R`/Restart resets without a reload.

---

## Phase 2 Scope / Known Limitations

- No boss, adaptive AI, scoring, audio, save system or multiplayer.
- One enemy type (Orc melee) on the existing FSM; no ranged/fast variants yet.
- Telemetry is recorded but not consumed by any system.
- Characters are the approved CC0 Warrior/Orc; only those files are imported. The held
  gun/sword remain simple primitives attached to the hand.
- Character visuals/controllers and the scene/prefabs/materials/NavMesh are generated by
  editor builders; regenerate rather than hand-edit.
- Player death is handled in-place (no scene reload) by design.
- The Ultimate Monsters `License.txt` is mislabelled ("Ultimate Platformer Pack") but grants
  CC0; see [`THIRD_PARTY_ASSETS.md`](THIRD_PARTY_ASSETS.md).

## Suggested Next Phase

1. **Adaptive profile** — read `PlayerTelemetry` (accuracy, attack distance, movement,
   damage taken) into a smoothed playstyle signal.
2. **Adaptive composition** — bias `WaveDefinition` composition/spawn mix from the profile.
3. **Adaptive behaviour** — expose FSM tunables (aggression, preferred range) to the profile.
4. **Optional variety/boss** — ranged/fast variants and a boss round, still FSM-based.
5. **Feedback & polish** — audio, hit VFX, between-wave UI summaries.
