# Project Status — Adaptive Arena

> **Persistent project memory.** A new OpenCode session or another coding agent should
> read this file before making changes. It is the authoritative summary of the current
> state, architecture, constraints, verification evidence and next steps.
>
> **Update this file at the end of every development phase.**
>
> Last updated: **2026-12-13** - Phase 1 and Phase 1.5 complete and re-verified. Phase 2
> has not started.

---

## 1. Project overview, objectives and technology

**Adaptive Arena** is a Unity wave-based survival prototype. The long-term objective is a
game whose enemy AI adapts to how the player fights (weapon preference, accuracy,
engagement distance, damage taken, movement), and whose spawning/composition responds to
that play style.

Development is phased:

- **Phase 1 (done):** playable foundation — arena, third-person player, gun + sword,
  telemetry recording, one basic melee enemy with an FSM, prototype side-alcove spawner, HUD.
- **Phase 2 (not started):** waves/rounds, boss encounter, multi-enemy pressure, round flow.
- **Phase 3 (not started):** the adaptive layer that consumes telemetry to change enemy
  composition/behaviour.

Phase 1 intentionally does **not** include a boss, waves, or adaptive AI.

| Item | Value | Evidence |
| --- | --- | --- |
| Unity Editor | **2022.3.58f1** (revision `ed7f6eacb62e`) | `ProjectSettings/ProjectVersion.txt` |
| Render pipeline | Built-in RP | `ProjectSettings/GraphicsSettings.asset` / scene |
| Input | Legacy Input Manager (`activeInputHandler: 0`) | `ProjectSettings/ProjectSettings.asset` |
| Colour space | Linear (`m_ActiveColorSpace: 1`) | `ProjectSettings/ProjectSettings.asset` |
| Scene serialization | Force Text (`m_SerializationMode: 2`) | `ProjectSettings/EditorSettings.asset` |
| Navigation | `com.unity.ai.navigation` **1.1.5** | `Packages/manifest.json` |
| Platform tested | Windows Editor (batch mode + Play Mode smoke test) | verification logs |

Other packages in the manifest (pre-existing, not added by Phase 1): TextMeshPro 3.0.7,
UGUI 1.0.0, Timeline 1.7.6, Visual Scripting 1.9.4, Collab Proxy 2.12.4,
Feature.Development 1.0.1, plus built-in modules.

---

## 2. Current phase and completed phases

**Current phase: Phase 1.5 - COMPLETE (2026-12-13). Phase 2 not started.**

| Phase | Scope | Status |
| --- | --- | --- |
| Phase 1 | Arena, player movement/camera/health, gun + sword, telemetry, basic enemy FSM, side-alcove spawner, HUD, editor tooling, verification | **Completed and verified** |
| Phase 1.5 | Lighting/material pass, CC0 environment assets, prefab wrappers, NavMesh/verification, docs | **Completed and verified** |
| Phase 2 | Waves/rounds, boss, multi-enemy pressure, round flow/restart | Not started |
| Phase 3 | Adaptive AI / player-responsive composition using telemetry | Not started |

Phase 1 was delivered as generated content (scene/prefabs/materials/NavMesh produced by an
editor builder script) plus 20 runtime C# scripts and 3 editor scripts. Phase 1.5 added one
runtime script and two editor scripts (5 editor scripts total).

Post-Phase-1 refinements (still Phase 1 scope): mouse-wheel weapon switching, `V`
first/third-person camera toggle (third-person remains the default), arena expanded to
**64 x 64**, and the left/right spawn openings rebuilt as **recessed alcoves** rather than
gate-shaped entrances. Rebuilt and re-verified (see Section 7).

**Phase 1.5 Stage 1 (complete, 2026-12-12):** asset-independent lighting/material pass.
Directional moon is `(0.68,0.78,0.95)` at intensity `1.25`; trilight ambient is sky
`(0.30,0.38,0.52)`, equator `(0.20,0.24,0.30)`, ground `(0.10,0.10,0.09)` at intensity
`1.15`; exponential-squared fog density `0.005`; generated `M_Sky_Twilight.mat` procedural
skybox (no sun disk); camera background `(0.07,0.10,0.16)`; arena materials brightened;
north gate and alcove point lights strengthened.

**Phase 1.5 Stages 2-3 (complete, 2026-12-12):** CC0 environment pipeline and integration.
Imported Quaternius Ultimate Modular Ruins, Quaternius Ultimate Nature, Kenney Castle Kit,
Kenney Nature Kit and Kenney Graveyard Kit. All imported FBX use the Standard shader.
`EnvironmentAssetBuilder` normalises each model inside an identity wrapper prefab, configures
importers, adds colliders/static flags/layers, generates **559** wrappers and regenerates
`EnvironmentKit.asset` (arches 9, brokenTowers 30, bushes 39, grass 7, pillars 19, props 64,
rocks 149, rubble 30, ruinWalls 80, trees 132). `ArenaBuilder` places modular perimeter ruin
facades, underbrush, rocks/trees, pillars, cover clusters, ruin stones, graveyard props and
side-alcove arches. The north gate is now a ruined stone arch; corner towers are stacked
stone tower pieces with a dark stone material (no blue roofs). Missing textures were copied
and reimported. `ARENA_BUILD_SUCCESS` (2026-12-12) and, after the closeout re-run
(2026-12-13), `VALIDATION_PASS` (44/44) and `SMOKE_PASS` (19/19) confirmed; five review
screenshots captured (overview, centre, gate, west, east).

---

## 3. Implemented gameplay systems and responsibilities

| System | Responsibility | Key scripts |
| --- | --- | --- |
| Player locomotion | CharacterController movement, camera-relative WASD, gravity, turning, movement-time reporting | `PlayerMotor` |
| Third-person camera | Mouse orbit, pitch clamp, SphereCast collision, cursor lock/release, `V` first/third-person toggle (third-person default) | `ThirdPersonCamera` |
| Player health | 100 HP, damage intake, damage-taken telemetry, disable motor/weapons on death, `OnDied` | `PlayerHealth` |
| Damage contract | Shared `IDamageable` used by weapons and enemies | `IDamageable` |
| Weapon framework | Shared damage/cooldown/hit-mask, equip/unequip, `TryUse()` rate limiting | `WeaponBase` |
| Ranged weapon | Hitscan ray from camera, damages first `IDamageable`, tracer, shot/hit telemetry | `RangedWeapon` |
| Melee weapon | OverlapSphere arc, per-swing dedupe, swing feedback, attack/hit telemetry | `MeleeWeapon` |
| Weapon switching | Weapon list, keys 1/2, mouse wheel cycling, LMB routing, `OnWeaponChanged` | `WeaponSwitcher` |
| Combat telemetry | Records all player combat/movement statistics; read-only API; resettable | `PlayerTelemetry` |
| Enemy health | 60 HP, `IDamageable`, `OnDied`, delayed destroy | `EnemyHealth` |
| Enemy controller | Shared enemy data/actions: detection, LOS raycast, move/stop/face, attack cooldown, owns FSM | `BasicEnemy` |
| Enemy FSM | Patrol → Chase → Attack → ReturnToPatrol | `EnemyStateMachine`, `IEnemyState`, state classes |
| Navigation | Baked NavMesh; agents move around arena obstacles | `NavMeshSurface` (package) + `ArenaNavMesh.asset` |
| Prototype spawning | One enemy at each recessed side alcove, snapped to NavMesh, shared patrol waypoints | `PrototypeSideGateSpawner` |
| HUD | Health bar, weapon label, crosshair, hints, live telemetry, enemy health, death text | `HUDController` |
| Game manager | `R` resets telemetry; hook for future round manager | `GameManager` |
| Arena generation | Builds the whole scene/prefabs/materials/NavMesh deterministically | `ArenaBuilder` (editor) |
| Verification | Static scene/config checks + automated Play Mode smoke test | `Phase1Validator`, `PlayModeSmokeTest` (editor) |

---

## 4. Important assets and paths

### Scenes / prefabs / data
| Asset | Path | Notes |
| --- | --- | --- |
| Arena scene | `Assets/_Project/Scenes/Arena.unity` | Text YAML; **462 GameObjects**, 24 MonoBehaviours; enabled in Build Settings |
| Baked NavMesh | `Assets/_Project/Data/ArenaNavMesh.asset` | GUID `1a5d7bc2ef1bd2c429974be21cb55582`; referenced by scene `NavMeshSurface` |
| Enemy prefab | `Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab` | NavMeshAgent + CapsuleCollider + EnemyHealth + BasicEnemy + visuals; layer 9 |
| Player prefab (copy) | `Assets/_Project/Prefabs/Player/Player.prefab` | Organisational build-time copy. Scene uses the scene instance; prefab camera refs are null |
| Environment kit | `Assets/_Project/Data/EnvironmentKit.asset` | 560 prefab references across 10 categories; rebuild input for `ArenaBuilder` (edit-time only) |
| Wrapper prefabs | `Assets/_Project/Prefabs/Environment/` | 559 identity-wrapper prefabs (2.4 MB) generated by `EnvironmentAssetBuilder`; required to rebuild, not referenced by the scene at runtime |
| CC0 source kits | `Assets/ThirdParty/Kenney/`, `Assets/ThirdParty/Quaternius/` | 1,514 files (33.4 MB); per-kit `License.txt`; not referenced at runtime |
| Source archives | `AdaptiveArenaAssets/` | Local downloads, excluded from Git; see `THIRD_PARTY_ASSETS.md` |

### Materials (16: 15 Standard + 1 procedural skybox)
`Assets/_Project/Materials/`:
`M_Arena_Gate.mat`, `M_Arena_GlowCool.mat`, `M_Arena_GlowWarm.mat`, `M_Arena_Ground.mat`,
`M_Arena_MossStone.mat`, `M_Arena_Stone.mat`, `M_Arena_Wall.mat`, `M_Enemy.mat`,
`M_Gun.mat`, `M_Player.mat`, `M_Rock.mat`, `M_RuinTower.mat`, `M_Sword.mat`,
`M_TreeBark.mat`, `M_TreeLeaves.mat`, `M_Sky_Twilight.mat`.

### Runtime scripts (21) — `Assets/_Project/Scripts/`
| Folder | Files |
| --- | --- |
| `Player/` | `PlayerMotor.cs`, `ThirdPersonCamera.cs`, `PlayerHealth.cs` |
| `Combat/` | `IDamageable.cs`, `WeaponBase.cs`, `RangedWeapon.cs`, `MeleeWeapon.cs`, `WeaponSwitcher.cs` |
| `Enemies/` | `EnemyHealth.cs`, `BasicEnemy.cs` |
| `AI/` | `IEnemyState.cs`, `EnemyStateMachine.cs`, `PatrolState.cs`, `ChaseState.cs`, `AttackState.cs`, `ReturnToPatrolState.cs` |
| `Environment/` | `PrototypeSideGateSpawner.cs` |
| `UI/` | `HUDController.cs` |
| `Data/` | `PlayerTelemetry.cs`, `EnvironmentKit.cs` |
| `Managers/` | `GameManager.cs` |

### Editor scripts (5) — `Assets/_Project/Editor/`
| File | Purpose |
| --- | --- |
| `ArenaBuilder.cs` | Generates scene, prefabs, materials and NavMesh. Menu + batch entry points |
| `Phase1Validator.cs` | Static validation of layers, objects, components, anchors, prefab, build settings, NavMesh coverage |
| `PlayModeSmokeTest.cs` | Automated Play Mode smoke test (spawns, NavMesh, FSM, weapons + wheel cycle, camera toggle, telemetry, damage, exceptions) |
| `EnvironmentAssetBuilder.cs` | Imports/normalises the CC0 kits, generates wrapper prefabs, rebuilds `EnvironmentKit.asset`; batch entry `BuildBatch` |
| `Phase1_5Screenshot.cs` | Captures the five review screenshots into the temp folder (overview, centre, gate, west, east) |

### Settings touched by Phase 1
| File | Change |
| --- | --- |
| `Packages/manifest.json` | Added `com.unity.ai.navigation: 1.1.5` |
| `ProjectSettings/TagManager.asset` | Layers: **8 Player**, **9 Enemy**, **10 Environment** |
| `ProjectSettings/EditorSettings.asset` | `m_SerializationMode: 2` (ForceText) |
| `ProjectSettings/EditorBuildSettings.asset` | `Arena.unity` enabled |

### Documentation
- `README.md` — setup, controls, verification, scope.
- `VIVA_NOTES.md` — asset provenance, script inventory, design rationale, viva Q&A.
- `PROJECT_STATUS.md` — this file.

---

## 5. How the systems interact

### Input and player loop
```
Input (legacy)
 ├─ WASD ─────────────▶ PlayerMotor.Update (CharacterController.Move, gravity)
 │                         └─ PlayerTelemetry.AddMovingTime
  ├─ Mouse X/Y ────────▶ ThirdPersonCamera.Update (orbit) → LateUpdate (position + SphereCast)
  ├─ V ────────────────▶ ThirdPersonCamera.ToggleMode (first <-> third person)
  ├─ 1 / 2 ────────────▶ WeaponSwitcher.Select(index)
  ├─ Mouse Wheel ──────▶ WeaponSwitcher.Update → CycleWeapon (Gun <-> Sword)
  ├─ LMB ──────────────▶ WeaponSwitcher.Update → CurrentWeapon.TryUse(telemetry)
  ├─ Esc / LMB ────────▶ ThirdPersonCamera cursor lock
  └─ R ────────────────▶ GameManager.Update → PlayerTelemetry.ResetStats()
```

### Damage path
```
RangedWeapon.PerformAttack ── Physics.Raycast ─┐
MeleeWeapon.PerformAttack  ── Physics.OverlapSphere ─┤
                                                      ▼
                                          hit collider → GetComponentInParent<IDamageable>
                                                      │
                       ┌──────────────────────────────┴──────────────────────────────┐
                       ▼                                                             ▼
                 EnemyHealth.TakeDamage                                PlayerHealth.TakeDamage
                       │                                                             │
             OnHealthChanged / OnDied                                   AddDamageTaken + OnDied
             BasicEnemy.HandleDeath (stop, disable agent)               disable motor + weapons
             Destroy(gameObject, 1.5s)                                   HUD shows "YOU DIED"
```
Weapons record telemetry: `RecordRangedShot/Hit`, `RecordMeleeAttack/Hit` (+ hit distance).
`PlayerHealth` records `AddDamageTaken`.

### Enemy and NavMesh
```
PrototypeSideGateSpawner.Start
  ├─ Instantiate(BasicEnemy prefab) at Left/Right anchor
  ├─ NavMesh.SamplePosition + agent.Warp (guarantees on-mesh start)
  └─ BasicEnemy.SetPatrolWaypoints(shared 8 waypoints)

BasicEnemy.Start → FindPlayer (tag "Player") → new EnemyStateMachine → PatrolState
BasicEnemy.Update → FSM.Tick()

Patrol  : waypoint loop + wait;  player within 12 m AND LOS → Chase
Chase   : NavMeshAgent.SetDestination(player, 4.5 m/s);
          within 2 m AND LOS → Attack; > 18 m → ReturnToPatrol
Attack  : stop, face player, TryAttackPlayer (10 dmg, 1.2 s cooldown, LOS required);
          > attackRange*1.15 OR no LOS → Chase; > 18 m → ReturnToPatrol
Return  : move to nearest waypoint (2 m/s); player seen → Chase; reached → Patrol
```
LOS is a ray from the enemy eye to the player, masked to **Environment**, so walls block
aggro and attacks. The FSM is data-driven through `BasicEnemy` properties; states contain
no Inspector tuning.

### Telemetry / HUD / manager
- `PlayerTelemetry` is written by `PlayerMotor` (moving time), both weapons (shots/hits,
  distance) and `PlayerHealth` (damage taken, health snapshot). It is **read-only** to
  other systems.
- `HUDController.Update` reads health, equipped weapon name and telemetry each frame, and
  raycasts from the camera to show the health of the enemy under the crosshair.
- `GameManager` holds a telemetry reference and resets it on `R`. It is the intended seam
  for a future round manager.

---

## 6. Arena layout and spawn positions

- Ground: **64 × 64** slab, top surface at `y = 0`.
- Perimeter walls at `x = ±32.5`, `z = ±32.5`, height 4, thickness 1, with **3 openings**:
  - **North** (future boss gate): gap centred on `z = +32.5`, flanked by the gate frame.
  - **West / Left** and **East / Right** minion spawns: **recessed alcoves** cut into the
    side walls at `z = 0` (floor extension to `x = ±34.5`, back wall, two side walls and a
    floor glow strip). Deliberately not gate-shaped: no pillars, lintel or large gate glow.
- Cover: four 3×2×3 blocks at `(±8, 1, ±8)`, two low ruin walls at `(±11, 0.75, 0)` and four
  outer 3×2×3 blocks at `(±20, 1, ±20)`.
- Obstacles: 6 pillars + 1 fallen pillar, 7 rocks, 6 trees, 2 roots (visual variety and
  NavMesh obstacles).
- Lighting: cool directional moonlight, trilight ambient, exponential-squared fog density
  `0.005`, warm north gate point light, cool alcove point lights. Lighting is configured by
  `ArenaBuilder.ConfigureLighting()` and stored in the scene's `RenderSettings`; no separate
  `LightingSettings` asset is used because the project has no baked lightmaps/GI and all
  values are runtime `RenderSettings` (a LightingSettings asset would only be needed to
  switch baked-lighting profiles).

| Anchor | Position | Use |
| --- | --- | --- |
| `PlayerSpawnPoint` | `(0, 0, −26)` | Player spawn |
| `MinionSpawnPoint_Left` | `(−33, 0, 0)` | Left enemy spawn (inside left alcove) |
| `MinionSpawnPoint_Right` | `(33, 0, 0)` | Right enemy spawn (inside right alcove) |
| `BossSpawnPoint` | `(0, 0, 28)` | Reserved — unused in Phase 1 |
| Patrol points | 8 points at `(±18,0,±18)`, `(0,0,±24)`, `(±24,0,0)` | Shared enemy patrol loop |

NavMesh surface settings (scene, verified): `CollectObjects = All (0)`,
`UseGeometry = PhysicsColliders (1)`, `DefaultArea = Walkable (0)`; baked data is the
external asset listed in §4. The alcove floors are included in the bake; the validator
confirms NavMesh coverage at both side anchors.

---

## 7. Build, validation and Play Mode testing

### Commands (Windows PowerShell)
```powershell
$unity   = "C:\Program Files\Unity 2022.3.58f1\Editor\Unity.exe"
$project = "C:\Users\user\AdaptiveArena"
$logs    = "C:\Users\user\AppData\Local\Temp\opencode"

# Rebuild generated scene/prefabs/materials/NavMesh (overwrites generated assets!)
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.ArenaBuilder.BuildArenaBatch `
  -logFile "$logs\unity_build.log"

# Static validation
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase1Validator.ValidateBatch `
  -logFile "$logs\unity_validate.log"

# Play Mode smoke test
& $unity -batchmode -nographics -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.PlayModeSmokeTest.RunBatch `
  -logFile "$logs\unity_smoke.log"
```
Editor menu equivalents: **Adaptive Arena → Build Phase 1 Arena Scene**,
**Adaptive Arena → Validate Phase 1 Scene**, **Adaptive Arena → Run Play Mode Smoke Test**.

### Actual results (closeout re-run 2026-12-13, exit code 0)
Evidence logs: `C:\Users\user\AppData\Local\Temp\opencode\unity_phase15_closeout_validate.log`
and `unity_phase15_closeout_smoke.log`. The last arena regeneration is recorded in
`unity_phase15_final_envbuild.log` and `unity_phase15_final_build.log` (2026-12-12).

| Check | Result |
| --- | --- |
| Compile during batch runs | **0 errors, 0 warnings** (`error CS` = 0, `warning CS` = 0) |
| Static validator | **44/44 PASS, 0 FAIL**, marker `VALIDATION_PASS`, `RESULT: PASS` |
| Play Mode smoke test | **19/19 PASS, 0 FAIL**, marker `SMOKE_PASS`, `RESULT: PASS` |
| Scene build (last builder run) | marker `ARENA_BUILD_SUCCESS` (2026-12-12 16:56) |

> A 2026-12-12 17:08 smoke attempt produced no assertions: Unity aborted with
> `Multiple Unity instances cannot open the same project`. That run is not evidence; the
> valid result is the 2026-12-13 closeout run above.

Validator covered: layer existence; scene opens; Player/Camera/Spawner/HUD/GameManager
present; player components (CharacterController, PlayerMotor, PlayerHealth,
PlayerTelemetry, WeaponSwitcher), tag and layer; camera target; spawner/HUD/manager
components; anchor positions exact (including the new `(0,0,−26)`, `(0,0,28)`,
`(±33,0,0)`); enemy prefab (NavMeshAgent, EnemyHealth, BasicEnemy, Collider, Enemy layer);
scene in Build Settings; NavMesh asset present; NavMesh coverage at centre, player spawn,
both recessed alcoves and boss anchor.

Smoke test confirmed: exactly **2 enemies** spawn and are **on the NavMesh**; FSM
initialised in **Patrol**; Player and telemetry present; gun and sword equip, attack and
record telemetry; `V` camera toggle changes view and toggles back; `CycleWeapon` changes
the equipped weapon (mouse-wheel path); enemy health decreases when damaged; **0 runtime
exceptions/errors**.

> Note: the Play Mode smoke command must **omit** `-quit`; `-quit` terminates the editor
> before play mode ticks. The test exits itself via `EditorApplication.Exit` after assertions.

### Manual play check (recommended after changes)
1. Open `Arena.unity`, press Play; confirm two enemies patrolling.
2. WASD move, mouse orbit; camera should not clip through walls.
3. `1` + LMB fires the gun (tracer, Ranged stats increase).
4. `2` + LMB swings the sword (Melee stats increase; hits within ~2.2 m).
5. Mouse wheel cycles Gun ↔ Sword.
6. `V` toggles first/third person; confirm third-person is the default and toggling back
   restores the player body.
7. Enter enemy detection; observe Patrol → Chase → Attack and health loss.
8. `R` resets telemetry; verify death state by letting the player die.

> Scope of evidence: verification is automated/headless (batch compile, static checks,
> Play Mode smoke test) plus a documented manual checklist. Extended human playtesting of
> feel and balance has **not** been performed.

---

## 8. Known limitations / unresolved / not implemented

**Deliberately out of scope for Phase 1**
- No wave/round manager, no wave progression, no spawning budget.
- No boss (the `BossSpawnPoint` anchor is reserved but unused).
- No adaptive/player-responsive AI; telemetry is recorded but not consumed.
- No scoring, no save/progression system.

**Current implementation limitations**
- Environment visuals: CC0 props from Quaternius/Kenney are imported and placed via 559
  wrapper prefabs; the player, enemy, gun and sword are still built-in primitives with flat
  Standard materials. No character rigs, animations or audio.
- No audio: `AudioSource`/`fireClip` fields exist but are unassigned.
- Player death disables movement/weapons but does **not** restart or reload the scene.
- Enemy is melee-only and uses a simple FSM; no ranged enemies, no crowd avoidance
  tuning beyond default NavMeshAgent behaviour, no object pooling.
- NavMesh is static (baked); no dynamic obstacles/NavMesh links.
- `Player.prefab` is an organisational copy with null camera references; the playable
  player is the scene instance. Do not expect the prefab alone to run.
- Generated assets are overwritten by `ArenaBuilder`; manual edits to generated files are
  lost on rebuild unless the builder is updated.
- Verification is headless smoke-level; no unit tests and no long-duration stress test.
- Git repository is initialised on branch `Phase1.5-Environment-Polish`; `Library/`,
  `Temp/`, `Logs/`, `UserSettings/` and local source archives are ignored.

---

## 9. Architectural decisions and constraints future agents must preserve

1. **Do not change the engine baseline** without strong reason: Unity **2022.3.58f1**,
   **Built-in Render Pipeline**, **legacy Input Manager**, **Linear** colour. Migrating
   pipeline or input system would invalidate the generated assets and all controls.
2. **`ArenaBuilder` is the source of truth for generated content.** To change the arena,
   spawn anchors, HUD layout, prefabs, materials or NavMesh, edit `ArenaBuilder.cs` and
   rebuild. Do not hand-edit `Arena.unity`/prefabs/materials for structural changes that a
   rebuild would overwrite.
3. **Keep the NavMesh as an external asset** (`Data/ArenaNavMesh.asset`). Embedding it in
   the scene forces binary serialization; the project requires ForceText.
4. **Preserve serialization mode 2 (ForceText)** in `EditorSettings.asset`.
5. **Keep layer indices stable**: 8 `Player`, 9 `Enemy`, 10 `Environment`. Masks depend on
   them: gun = Environment|Enemy, sword = Enemy, enemy LOS/camera = Environment.
6. **Keep the damage abstraction.** New damage sources/targets must go through
   `IDamageable`; do not special-case weapons against concrete health classes.
7. **Keep the weapon abstraction.** New weapons subclass `WeaponBase` and implement
   `PerformAttack`; register them in `WeaponSwitcher`; do not add weapon logic to the
   player controller.
8. **Keep the FSM shape.** States live in `Scripts/AI` (one class per state) and read
   tunables from `BasicEnemy`. Add boss/new enemy behaviour as new states or a new
   controller rather than bloating `BasicEnemy` with decision logic.
9. **Preserve the Phase 1 telemetry boundary.** Only `PlayerMotor`, weapons and
   `PlayerHealth` write telemetry; everything else treats it as read-only. Do **not** make
   Phase 1 enemies consume telemetry — adaptive consumption belongs to Phase 3 and should
   be introduced deliberately.
10. **Keep spawners explicit and data-driven.** Phase 1 spawner intentionally spawns one
    enemy per recessed side alcove and leaves the north/boss anchor unused. Preserve that
    separation when adding waves.
11. **Keep scene wiring private + serialized.** Fields are `[SerializeField] private` and
    are wired by `ArenaBuilder` via `SerializedObject`; do not switch to public fields as a
    shortcut.
12. **Preserve namespaces/folder mapping** (`AdaptiveArena.Player`, `.Combat`, `.Enemies`,
    `.AI`, `.Environment`, `.UI`, `.Data`, `.Managers`, editor `AdaptiveArena.EditorTools`)
    and one public class per file matching the filename.
13. **Keep the verification tools working.** After changes, update `Phase1Validator`
    and `PlayModeSmokeTest` so the batch checks still describe the expected state, and run
    them before declaring a phase complete.
14. **Do not claim gameplay verification you have not performed.** Batch/static/smoke
    results are not a substitute for human playtesting; state what was actually tested.

---

## 10. Detailed next steps for Phase 2 (proposed, per README roadmap)

Phase 2 should turn the foundation into a round-based encounter while keeping the adaptive
layer for Phase 3.

### 2.1 Wave / round manager
- Add `WaveManager` (new `Scripts/Managers/WaveManager.cs`) owning round state:
  `Preparation → Spawning → Combat → Cleared → NextRound`.
- Define rounds as data (e.g., `ScriptableObject` `WaveDefinition` with enemy count,
  composition, spawn interval, side(s)).
- Spawn from `MinionSpawnPoint_Left/Right`; keep `BossSpawnPoint` for the boss round.
- Track alive enemies via `EnemyHealth.OnDied`; start the next round when the count hits 0.
- Add an intermission timer and HUD wave/round counter.

### 2.2 Enemy variety (still FSM-based)
- Add at least one ranged enemy and one fast/aggressive enemy, reusing `BasicEnemy` /
  `EnemyHealth` / FSM patterns. Prefer prefab + data variants over new controllers.
- Introduce `ScriptableObject` enemy definitions for health/speed/damage ranges.
- Ensure every variant is baked into the NavMesh-valid spawn anchors and has a prefab.

### 2.3 Boss encounter
- Implement a boss prefab at `BossSpawnPoint` with a phase-based FSM (e.g., approach →
  slam → summon minions → enrage) and a dedicated boss health bar in the HUD.
- Keep boss logic separate from `BasicEnemy`; reuse `IDamageable`/`EnemyHealth`.
- Gate the boss round behind the wave manager.

### 2.4 Round flow and restart
- On player death: show round summary and restart the round (reload state, not necessarily
  the scene). `PlayerHealth.ResetHealth()` already exists.
- Clear spawned enemies between rounds (pool or destroy).
- Reset telemetry at round start; keep telemetry recording for Phase 3.

### 2.5 Performance and feedback
- Add object pooling for enemy spawns.
- Add hit VFX and audio hooks (fields already exist on `RangedWeapon`).
- Consider dynamic NavMesh obstacles only if the design requires them; currently static.

### 2.6 Verification additions
- Extend `Phase1Validator` (or add `Phase2Validator`) to check WaveManager, boss prefab,
  anchors, and Build Settings.
- Extend `PlayModeSmokeTest` (or add a Phase 2 test) to simulate a round: spawn wave,
  kill all enemies, advance round, verify boss spawn, verify restart on player death.
- Re-run builder → validator → smoke test and record results here.

### 2.7 Phase 3 preparation (do not implement yet)
- Keep `PlayerTelemetry` recording and read-only.
- Design the telemetry → adaptation interface (e.g., a future `PlaystyleProfile`) but do
  not let Phase 2 enemies read it; adaptive consumption is a Phase 3 decision.

---

## Appendix: verification evidence

- Refinement runs: **2026-12-05**, Unity 2022.3.58f1, batch mode.
  - `unity_build_64.log`: marker `ARENA_BUILD_SUCCESS` (regenerated 64×64 scene + NavMesh).
  - `unity_validate_64.log`: `44` × `[PASS]`, `0` × `[FAIL]`, `VALIDATION_PASS`.
  - `unity_smoke_64b.log`: `19` × `[PASS]`, `0` × `[FAIL]`, `SMOKE_PASS`.
  - All logs: `0` `error CS`, `0` `warning CS`; `0` runtime exceptions/errors in smoke.
- Earlier Phase 1 runs: `unity_validate_fresh.log` (44/44), `unity_smoke_fresh.log`
  (15/15), `ARENA_BUILD_SUCCESS`.
- Phase 1.5 runs: **2026-12-12**, Unity 2022.3.58f1, batch mode.
  - `unity_phase15_final_envbuild.log`: `Created 559 wrappers ...`.
  - `unity_phase15_final_build.log`: marker `ARENA_BUILD_SUCCESS`.
  - `unity_phase15_final_validate.log`: `44` PASS, `0` FAIL, `VALIDATION_PASS`.
  - `unity_phase15_final_smoke.log`: **invalid** - Unity aborted with "Multiple Unity
    instances cannot open the same project"; no assertions ran.
- Phase 1.5 closeout re-run: **2026-12-13**, Unity 2022.3.58f1, batch mode.
  - `unity_phase15_closeout_validate.log`: `44` PASS, `0` FAIL, `VALIDATION_PASS` (09:07).
  - `unity_phase15_closeout_smoke.log`: `19` PASS, `0` FAIL, `SMOKE_PASS` (09:08).
- Log directory: `C:\Users\user\AppData\Local\Temp\opencode\` (temporary; re-run the
  commands in §7 to regenerate if missing).
