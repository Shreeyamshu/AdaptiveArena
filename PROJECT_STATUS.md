# Project Status — Adaptive Arena

> **Persistent project memory.** A new OpenCode session or another coding agent should
> read this file before making changes. It is the authoritative summary of the current
> state, architecture, constraints, verification evidence and next steps.
>
> **Update this file at the end of every development phase.**
>
> Last updated: **2026-12-18** - Phase 2 (wave survival + character visuals) implemented,
> verified, committed and handed off on branch `Phase2-Wave-System`. Phase 1 and Phase 1.5
> remain the historical baseline (their own tooling is preserved unchanged).

---

## 0. Handoff snapshot (read this first)

**Who this is for:** the next coding agent (ChatGPT / Codex or any other) taking over
development. Everything needed to continue is in this repository; nothing exists only in a
previous chat.

| Item | Value |
| --- | --- |
| Repository | `https://github.com/Shreeyamshu/AdaptiveArena.git` |
| Working branch | `Phase2-Wave-System` (based on `Phase1.5-Environment-Polish` @ `1b62705`) |
| Phase 2 feature commit | `c6ef223` — "Implement Phase 2 wave survival and character visuals" |
| Handoff docs commits | `c425990` (handoff snapshot + `AGENTS.md`) plus a follow-up push-status note; run `git log --oneline -3` |
| Remote | `origin/Phase2-Wave-System` — pushed 2026-12-18 (PR link: `.../pull/new/Phase2-Wave-System`) |
| Working tree at handoff | **clean** (`git status --short` prints nothing) |
| Phase 2 state | **COMPLETE and verified** |
| Next phase | **Phase 3 — adaptive AI using telemetry (not started)** |
| Unity editor | **2022.3.58f1** (Windows install path in §7; adjust for other machines) |

**First actions for the next agent**
1. Read this file (especially §3, §7, §9 and §10), then `AGENTS.md`.
2. Run `git status --short && git log --oneline -3` and confirm branch and clean state.
3. Before changing anything, read §9 (architectural constraints). Most of them are
   non-negotiable because generated assets and tests depend on them.
4. Run the existing gate once to confirm the machine works:
   `Phase2Validator.ValidateBatch` → `PHASE2_VALIDATION_PASS` (63/63),
   `Phase2SmokeTest.RunBatch` → `PHASE2_SMOKE_PASS` (34 checks, 0 FAIL).
5. Start Phase 3 using §10. Keep `PlayerTelemetry` read-only; route adaptation through an
   explicit new interface, and add a new `Phase3Validator`/smoke test rather than editing
   the Phase 1 historical tools.

**Do not break**
- `ArenaBuilder.cs` is the source of truth for the generated scene/prefabs/materials/NavMesh;
  `CharacterAssetBuilder.cs` for character controllers/materials/visual prefabs;
  `EnvironmentAssetBuilder.cs` for the 559 environment wrappers. Regenerate via the builders
  instead of hand-editing generated assets.
- One spawning system only: `EnemySpawner` + `WaveManager` (no `PrototypeSideGateSpawner` in
  the scene).
- One wave authority only: `WaveManager` owns run state; `EnemySpawner` only spawns.
- `WaveDefinition` is a serializable class in a `WaveDefinition[]` on `WaveManager`
  (3–5 waves; defaults 5); an Inspector-edited config must survive `ArenaBuilder` rebuilds.
- `Phase1Validator.cs` / `PlayModeSmokeTest.cs` stay unchanged as historical gates (they
  assert the old prototype spawner and exactly 2 enemies, so they fail on Phase 2 by design).
- Character visuals stay under `PlayerBody` / `EnemyBody`; root motion stays disabled;
  imported colliders stay stripped; gameplay collision stays on the root CharacterController
  / NavMeshAgent / CapsuleCollider.
- Unity batch runs must be sequential — never start a second Unity instance on this project
  while one is running (it aborts with "Multiple Unity instances cannot open the same
  project").

**Where each kind of information lives**
| Need | File |
| --- | --- |
| Current state, architecture, constraints, evidence, next steps | `PROJECT_STATUS.md` (this file) |
| Setup, controls, verification commands, scope | `README.md` |
| Viva/demo script, script inventory, design rationale, Q&A | `VIVA_NOTES.md` |
| Licences and exact asset provenance | `THIRD_PARTY_ASSETS.md` |
| Agent rules | `AGENTS.md` |

---

## 1. Project overview, objectives and technology

**Adaptive Arena** is a Unity wave-based survival prototype. The long-term objective is a
game whose enemy AI adapts to how the player fights (weapon preference, accuracy,
engagement distance, damage taken, movement), and whose spawning/composition responds to
that play style.

Development is phased:

- **Phase 1 (done):** playable foundation — arena, third-person player, gun + sword,
  telemetry recording, one basic melee enemy with an FSM, prototype side-alcove spawner, HUD.
- **Phase 2 (done):** configurable 3-5 wave survival run, intermissions, run completion,
  death/restart, imported low-poly Warrior/Orc character visuals and animation adapters.
- **Phase 3 (not started):** the adaptive layer that consumes telemetry to change enemy
  composition/behaviour.

Phase 2 deliberately excludes boss encounters, adaptive AI, extra enemy varieties,
save/load, multiplayer and player character modelling.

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

**Current phase: Phase 2 - COMPLETE and committed (2026-12-18 handoff), on branch
`Phase2-Wave-System` at `c6ef223` (plus the handoff docs commit).**

| Phase | Scope | Status |
| --- | --- | --- |
| Phase 1 | Arena, player movement/camera/health, gun + sword, telemetry, basic enemy FSM, side-alcove spawner, HUD, editor tooling, verification | **Completed and verified** |
| Phase 1.5 | Lighting/material pass, CC0 environment assets, prefab wrappers, NavMesh/verification, docs | **Completed and verified** |
| Phase 2 | 3-5 wave survival, intermission/run completion, death/restart, imported Warrior/Orc visuals, animation adapters, Phase 2 tooling | **Completed and verified** |
| Phase 3 | Adaptive AI / player-responsive composition using telemetry | Not started |

Phase 1 was delivered as generated content (scene/prefabs/materials/NavMesh produced by an
editor builder script) plus 20 runtime C# scripts and 3 editor scripts. Phase 1.5 added one
runtime script and two editor scripts. Phase 2 adds five runtime scripts (wave definition,
wave manager, enemy spawner, player/enemy animation adapters) and four editor scripts
(`CharacterAssetBuilder`, `Phase2Validator`, `Phase2SmokeTest`, `Phase2Screenshot`).

**Phase 2 summary:** `WaveManager` is the single authority for run state (wave start,
intermission, completion, player death, restart, RunComplete). `EnemySpawner` owns spawning
mechanics only: alternating left/right alcove anchors, NavMesh sampling, spawn interval,
max-active cap, death tracking and safe cleanup. `WaveDefinition` is a serializable class
(no ScriptableObject assets) stored as `WaveDefinition[]` on `WaveManager`; defaults are
5 waves and the supported range is 3-5. `ArenaBuilder` captures an existing Inspector wave
configuration before regenerating the scene and restores it, initialising defaults only when
missing/empty. The Phase 1 `PrototypeSideGateSpawner` is no longer created (its script is
preserved unchanged as historical reference), so exactly one spawning system exists.
Wave 1 uses 3 enemies / 1.4 s / max 2 active / 5 s intermission, rising to Wave 5 with
12 enemies / 0.8 s / max 6 active.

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
| Wave spawning | Alternating side-alcove spawns, interval, max-active cap, death tracking, cleanup; no second spawner | `EnemySpawner` |
| Wave/run state | Wave definitions, start/intermission/completion/RunComplete, player death, restart, run summary, events | `WaveManager`, `WaveDefinition` |
| Character visuals | Imported Warrior player and Orc enemy, hand attachment, animation adapters, weapons hidden/shown per equip | `CharacterAssetBuilder`, `PlayerAnimationAdapter`, `EnemyAnimationAdapter` |
| HUD | Health, weapon, crosshair, telemetry, enemy health, wave counter, enemies remaining, announcements, intermission countdown, death screen, RunComplete stats, restart buttons | `HUDController` |
| Game manager | Contextual `R` (restart on death/RunComplete, otherwise telemetry reset); forwards to `WaveManager` | `GameManager` |
| Arena generation | Builds the whole scene/prefabs/materials/NavMesh/character wiring deterministically; preserves wave config across rebuilds | `ArenaBuilder` (editor) |
| Verification | Phase 2 static checks + automated Play Mode wave/restart test; Phase 1 tooling kept unchanged as historical gates | `Phase2Validator`, `Phase2SmokeTest` (editor) |

---

## 4. Important assets and paths

### Scenes / prefabs / data
| Asset | Path | Notes |
| --- | --- | --- |
| Arena scene | `Assets/_Project/Scenes/Arena.unity` | Text YAML; **474 GameObjects**, 40 MonoBehaviours; enabled in Build Settings |
| Baked NavMesh | `Assets/_Project/Data/ArenaNavMesh.asset` | GUID `1a5d7bc2ef1bd2c429974be21cb55582`; referenced by scene `NavMeshSurface` |
| Enemy prefab | `Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab` | NavMeshAgent + CapsuleCollider + EnemyHealth + BasicEnemy + EnemyAnimationAdapter + nested EnemyVisual; layer 9 |
| Player prefab (copy) | `Assets/_Project/Prefabs/Player/Player.prefab` | Organisational build-time copy. Scene uses the scene instance; prefab camera refs are null |
| Character visuals | `Assets/_Project/Prefabs/Characters/PlayerVisual.prefab`, `EnemyVisual.prefab` | Warrior and Orc visual roots (`PlayerBody`, `EnemyBody`) with Animator, normalised to 1.9 m / 2.0 m |
| Animator controllers | `Assets/_Project/Animations/Player/Player.controller`, `Animations/Enemy/Enemy.controller` | Locomotion blend tree + attack triggers + death bool; root motion disabled |
| Character source subset | `Assets/ThirdParty/Quaternius/RPGCharacters/`, `UltimateMonsters/` | Selected Warrior + Orc FBX/textures/Licence only (not the full packs) |
| Environment kit | `Assets/_Project/Data/EnvironmentKit.asset` | 560 prefab references across 10 categories; rebuild input for `ArenaBuilder` (edit-time only) |
| Wrapper prefabs | `Assets/_Project/Prefabs/Environment/` | 559 identity-wrapper prefabs (2.4 MB) generated by `EnvironmentAssetBuilder`; required to rebuild, not referenced by the scene at runtime |
| CC0 source kits | `Assets/ThirdParty/Kenney/`, `Assets/ThirdParty/Quaternius/` | 1,514 files (33.4 MB); per-kit `License.txt`; not referenced at runtime |
| Source archives | `AdaptiveArenaAssets/` | Local downloads, excluded from Git; see `THIRD_PARTY_ASSETS.md` |

### Materials (19: 18 Standard + 1 procedural skybox)
`Assets/_Project/Materials/`:
`M_Arena_Gate.mat`, `M_Arena_GlowCool.mat`, `M_Arena_GlowWarm.mat`, `M_Arena_Ground.mat`,
`M_Arena_MossStone.mat`, `M_Arena_Stone.mat`, `M_Arena_Wall.mat`, `M_Enemy.mat`,
`M_Gun.mat`, `M_Player.mat`, `M_Rock.mat`, `M_RuinTower.mat`, `M_Sword.mat`,
`M_TreeBark.mat`, `M_TreeLeaves.mat`, `M_Sky_Twilight.mat`,
`M_Warrior.mat`, `M_WarriorSword.mat`, `M_Orc.mat`.

### Runtime scripts (26) — `Assets/_Project/Scripts/`
| Folder | Files |
| --- | --- |
| `Player/` | `PlayerMotor.cs`, `ThirdPersonCamera.cs`, `PlayerHealth.cs`, `PlayerAnimationAdapter.cs` |
| `Combat/` | `IDamageable.cs`, `WeaponBase.cs`, `RangedWeapon.cs`, `MeleeWeapon.cs`, `WeaponSwitcher.cs` |
| `Enemies/` | `EnemyHealth.cs`, `BasicEnemy.cs`, `EnemySpawner.cs`, `EnemyAnimationAdapter.cs` |
| `AI/` | `IEnemyState.cs`, `EnemyStateMachine.cs`, `PatrolState.cs`, `ChaseState.cs`, `AttackState.cs`, `ReturnToPatrolState.cs` |
| `Environment/` | `PrototypeSideGateSpawner.cs` (preserved reference; no longer instantiated) |
| `UI/` | `HUDController.cs` |
| `Data/` | `PlayerTelemetry.cs`, `EnvironmentKit.cs`, `WaveDefinition.cs` |
| `Managers/` | `GameManager.cs`, `WaveManager.cs` |

### Editor scripts (9) — `Assets/_Project/Editor/`
| File | Purpose |
| --- | --- |
| `ArenaBuilder.cs` | Generates scene, prefabs, materials, NavMesh and Phase 2 wiring; preserves Inspector wave config; menu + batch entry points |
| `Phase1Validator.cs` | Phase 1 historical static validation (kept unchanged; run against the Phase 1.5 commit) |
| `PlayModeSmokeTest.cs` | Phase 1 historical smoke test (expects exactly 2 prototype enemies; kept unchanged) |
| `EnvironmentAssetBuilder.cs` | Imports/normalises the CC0 kits, generates wrapper prefabs, rebuilds `EnvironmentKit.asset`; batch entry `BuildBatch` |
| `Phase1_5Screenshot.cs` | Captures the five Phase 1.5 review screenshots |
| `CharacterAssetBuilder.cs` | Configures selected FBX imports, builds character materials, Animator Controllers and visual prefabs |
| `Phase2Validator.cs` | Static Phase 2 checks (wave systems, references, HUD, character visuals, 3/4/5-wave configs) |
| `Phase2SmokeTest.cs` | Play Mode Phase 2 run: spawn/cap/intermission/RunComplete/restart/death, 3/4/5 waves, exceptions |
| `Phase2Screenshot.cs` | Captures player/enemy review screenshots |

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
 │  Left Shift ───────▶ sprint (walk 4 / sprint 6 m/s)
 │                         └─ PlayerTelemetry.AddMovingTime
  ├─ Mouse X/Y ────────▶ ThirdPersonCamera.Update (orbit) → LateUpdate (position + SphereCast)
  ├─ V ────────────────▶ ThirdPersonCamera.ToggleMode (first <-> third person)
  ├─ 1 / 2 ────────────▶ WeaponSwitcher.Select(index)
  ├─ Mouse Wheel ──────▶ WeaponSwitcher.Update → CycleWeapon (Gun <-> Sword)
  ├─ LMB ──────────────▶ WeaponSwitcher.Update → CurrentWeapon.TryUse(telemetry)
  ├─ Esc / LMB ────────▶ ThirdPersonCamera cursor lock
  └─ R ────────────────▶ GameManager.Update → WaveManager.RestartRun() when dead/complete,
                         else PlayerTelemetry.ResetStats()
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
WaveManager.StartRun → ValidateWaves → StartWave(0)
  └─ EnemySpawner.BeginWave(wave): spawns enemyCount at interval (max-active cap),
       alternating Left/Right anchors, NavMesh.SamplePosition + agent.Warp,
       BasicEnemy.SetPatrolWaypoints(shared 8 waypoints), subscribes EnemyHealth.OnDied

BasicEnemy.Start → FindPlayer (tag "Player") → new EnemyStateMachine → PatrolState
BasicEnemy.Update → FSM.Tick()

Patrol  : waypoint loop + wait;  player within 12 m AND LOS → Chase
Chase   : NavMeshAgent.SetDestination(player, 4.5 m/s);
          within 2 m AND LOS → Attack; > 18 m → ReturnToPatrol
Attack  : stop, face player, TryAttackPlayer (10 dmg, 1.2 s cooldown, LOS required);
          > attackRange*1.15 OR no LOS → Chase; > 18 m → ReturnToPatrol
Return  : move to nearest waypoint (2 m/s); player seen → Chase; reached → Patrol
```

Wave completion: `WaveManager` waits until `spawner.PendingCount == 0` **and**
`spawner.ActiveCount == 0`; then non-final waves enter `Intermission` (auto next wave) and the
final wave enters `RunComplete`. Player death stops the run and clears active enemies.
`PrototypeSideGateSpawner.cs` remains in the repository unchanged but is not in the scene.
LOS is a ray from the enemy eye to the player, masked to **Environment**, so walls block
aggro and attacks. The FSM is data-driven through `BasicEnemy` properties; states contain
no Inspector tuning.

### Telemetry / HUD / manager
- `PlayerTelemetry` is written by `PlayerMotor` (moving time), both weapons (shots/hits,
  distance) and `PlayerHealth` (damage taken, health snapshot). It is **read-only** to
  other systems.
- `HUDController.Update` reads health, equipped weapon name and telemetry each frame, and
  raycasts from the camera to show the health of the enemy under the crosshair. It also
  renders the wave counter/total, enemies remaining, wave/intermission announcements, the
  intermission countdown, the death screen and the RunComplete panel (wave + defeated
  counts) with their restart buttons.
- `GameManager` exposes a contextual `R` action: while dead or after RunComplete it asks
  `WaveManager` to restart the run; otherwise it resets telemetry. It does not own wave
  state.
- `WaveManager` is the single owner of run state (`NotStarted`, `WaveInProgress`,
  `Intermission`, `RunComplete`, `PlayerDead`), wave index, intermission timing, run
  summary and restart. `EnemySpawner` only spawns/moves enemies and reports deaths via
  `EnemyHealth.OnDied`; it never starts or ends waves.

### Wave flow
- `WaveManager.StartRun()` validates the configured `WaveDefinition[]` (3-5 entries), resets
  counters, telemetry and player position/health, then starts Wave 1.
- A wave spawns its `enemyCount` through `EnemySpawner` (interval + max-active cap). The wave
  only completes once every enemy has been spawned **and** `EnemiesAlive == 0`; each death
  is registered exactly once through `EnemyHealth.OnDied`.
- A non-final wave enters `Intermission` for `intermissionSeconds`, shows a countdown, then
  auto-starts the next wave. The final wave ends in `RunComplete` with a summary panel.
- Player death stops the run, clears active enemies, shows the death screen and offers a
  restart. Restart resets health, position, telemetry, counters and weapons without a scene
  reload.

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

# Build the Phase 2 character visuals (imports, controllers, prefabs)
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.CharacterAssetBuilder.BuildBatch `
  -logFile "$logs\unity_characters.log"

# Static validation (Phase 2 gate)
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase2Validator.ValidateBatch `
  -logFile "$logs\unity_p2_validate.log"

# Play Mode smoke test (Phase 2 gate)
& $unity -batchmode -nographics -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase2SmokeTest.RunBatch `
  -logFile "$logs\unity_p2_smoke.log"
```
Editor menu equivalents: **Adaptive Arena → Build Phase 1 Arena Scene** (rebuilds the
scene, now with Phase 2 systems), **Adaptive Arena → Build Phase 2 Character Assets**,
**Adaptive Arena → Validate Phase 2 Scene**, **Adaptive Arena → Run Phase 2 Smoke
Test**. The Phase 1 `Phase1Validator`/`PlayModeSmokeTest` are preserved unchanged as
historical gates; they intentionally fail against Phase 2 (they assert the removed
`PrototypeSideGateSpawner` and "exactly 2 enemies").

### Actual results (Phase 2 closeout, 2026-12-13)
Evidence logs: `C:\Users\user\AppData\Local\Temp\opencode\unity_p2_validate2.log`,
`unity_p2_smoke3.log`, `unity_p2_build6.log`, `unity_p2_char6.log` and the review captures
in `phase2_shots\`.

| Check | Result |
| --- | --- |
| Compile during batch runs | **0 errors** (`error CS` = 0) |
| Static validator | **63/63 PASS**, marker `PHASE2_VALIDATION_PASS` (wave systems, references, HUD, 3/4/5-wave configs, character visuals) |
| Play Mode smoke test | **34 PASS / 0 FAIL**, marker `PHASE2_SMOKE_PASS`, **0 runtime exceptions/errors** |
| Scene build | marker `ARENA_BUILD_SUCCESS` (WaveManager + EnemySpawner present, no PrototypeSpawner) |
| Character build | marker `CHARACTER_BUILD_SUCCESS` (Player.controller, Enemy.controller, PlayerVisual/EnemyVisual prefabs) |

Smoke test confirmed: 3-wave run spawns within the max-active cap, HUD present, animation
adapters active with driven Animators, `Select(0)/(1)` equips Gun/Sword, intermission
occurs, RunComplete reports 3 waves / 3 defeated enemies with no enemies left; restart
returns to Wave 1 with full health, spawn position and reset telemetry; 4- and 5-wave
configurations run; player death stops the run, clears enemies and allows restart.
Phase 1 evidence remains at commit `1b62705`: validator 44/44, smoke 19/19.

> Note: the Play Mode smoke command must **omit** `-quit`; `-quit` terminates the editor
> before play mode ticks. The test exits itself via `EditorApplication.Exit` after assertions.

### Manual play check (recommended after changes)
1. Open `Arena.unity`, press Play; confirm the Warrior model is visible and Wave 1 starts.
2. WASD move, mouse orbit; Left Shift sprints and the run animation blends in.
3. `1` + LMB fires the gun (tracer, Ranged stats increase); the gun is held at the hand.
4. `2` + LMB swings the sword (Melee stats increase); the model sword appears with it.
5. Mouse wheel cycles Gun ↔ Sword and the held/attached weapons swap correctly.
6. Clear Waves 1-5; confirm intermission countdown, announcements and the RunComplete panel.
7. Die intentionally; confirm the death screen and that Restart/`R` resets without reload.
8. Watch enemy idle/walk/run/attack/death animations and confirm no imported colliders block
   movement.

> Scope of evidence: verification is automated/headless (batch compile, static checks,
> Play Mode smoke test) plus a documented manual checklist. Extended human playtesting of
> feel and balance has **not** been performed.

---

## 8. Known limitations / unresolved / not implemented

**Deliberately out of scope for Phase 2**
- No boss encounter or boss wave (`BossSpawnPoint` remains reserved but unused).
- No adaptive/player-responsive AI; telemetry is recorded but not consumed.
- No additional enemy varieties beyond the single Orc melee enemy.
- No scoring/persistence/save-load, no multiplayer, no player modelling beyond the approved
  Quaternius Warrior.

**Current implementation limitations**
- Character visuals use one approved CC0 Warrior (player) and one Orc (enemy). Only those
  files are imported; the packs are not fully imported. The hand-held gun/sword are still
  simple primitives attached to the `Weapon.R` grip (the model's own sword is shown only
  while the sword is equipped).
- The Ultimate Monsters `License.txt` is labelled "Ultimate Platformer Pack" but the grant
  is CC0; provenance is recorded in `THIRD_PARTY_ASSETS.md`.
- No audio: `AudioSource`/`fireClip` fields exist but are unassigned.
- Enemy is melee-only and uses the existing simple FSM; no ranged enemies, no crowd
  avoidance tuning beyond default NavMeshAgent behaviour, no object pooling (not needed at
  the current wave sizes; add only if profiling requires it).
- Wave config is Inspector-editable `WaveDefinition[]` with a supported 3-5 range; there is
  no authoring UI beyond Unity's inspector.
- NavMesh is static (baked); no dynamic obstacles/NavMesh links.
- `Player.prefab` is an organisational copy with null camera references; the playable
  player is the scene instance. Do not expect the prefab alone to run.
- Generated assets are overwritten by `ArenaBuilder`; manual edits to generated files are
  lost on rebuild unless the builder is updated. Character visuals are generated by
  `CharacterAssetBuilder` and can be regenerated the same way.
- Verification is headless smoke-level; no unit tests and no long-duration stress test.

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
10. **Keep one spawning system.** `EnemySpawner` spawns; `WaveManager` decides *when* and
    *how many*. `PrototypeSideGateSpawner.cs` is preserved unchanged as historical reference
    only and must **not** be re-added to the generated scene. Spawn logic stays data-driven
    from `WaveDefinition`.
11. **Keep scene wiring private + serialized.** Fields are `[SerializeField] private` and
    are wired by `ArenaBuilder` via `SerializedObject`; do not switch to public fields as a
    shortcut.
12. **Preserve namespaces/folder mapping** (`AdaptiveArena.Player`, `.Combat`, `.Enemies`,
    `.AI`, `.Environment`, `.UI`, `.Data`, `.Managers`, editor `AdaptiveArena.EditorTools`)
    and one public class per file matching the filename.
13. **Keep the Phase 2 gate working.** `Phase2Validator` + `Phase2SmokeTest` are the current
    acceptance gate; keep them describing the expected state and run both before declaring
    work complete. `Phase1Validator`/`PlayModeSmokeTest` stay unchanged as historical gates
    (they assert the removed prototype spawner and exactly 2 enemies, so they will fail on
    Phase 2 by design).
14. **`WaveDefinition` stays a serializable class** stored as `WaveDefinition[]` on
    `WaveManager` (not a ScriptableObject asset). Defaults apply only when the array is
    missing/empty; `ArenaBuilder` must never overwrite an Inspector-authored wave config.
15. **Keep root motion disabled** on both character Animators and keep gameplay movement on
    `CharacterController` (player) / `NavMeshAgent` (enemy). Animation adapters read state
    and drive parameters; they must not move the root.
16. **Do not add imported colliders to character visuals.** `CharacterAssetBuilder` strips
    them; damage/collision uses the existing root `CapsuleCollider`s on the gameplay layers.
17. **Do not claim gameplay verification you have not performed.** Batch/static/smoke
    results are not a substitute for human playtesting; state what was actually tested.

---

## 10. Next steps (Phase 3 - adaptive AI, not started)

Phase 2 is complete. Phase 3 is the point where telemetry may finally drive behaviour; the
Phase 2 code deliberately keeps telemetry read-only and the enemy FSM fixed.

### 3.1 Playstyle profile
- Add a `PlaystyleProfile`/aggregator that consumes `PlayerTelemetry` (weapon preference,
  accuracy, engagement distance, damage taken, movement) and produces stable, smoothed
  signals. Keep it a pure read-side component in `Scripts/Data` or a new `Adaptive` folder.
- Do not let Phase 2 `BasicEnemy`/states read telemetry directly; route adaptation through
  an explicit interface.

### 3.2 Adaptive composition
- Bias `WaveDefinition` composition (or spawn mix) from the profile: e.g., more melee when
  the player favours ranged, pressure/flankers when the player is passive.
- Keep `WaveManager` authoritative for run state; composition remains data-driven.

### 3.3 Adaptive enemy behaviour
- Add FSM parameters/thresholds influenced by the profile (aggression, preferred range,
  dodge/flank tendency) as new states or tunables, not by rewriting `BasicEnemy` into a
  monolith.

### 3.4 Enemy variety and boss (optional, still FSM-based)
- Add ranged/fast variants reusing `BasicEnemy`/`EnemyHealth`/FSM patterns.
- Optional boss at `BossSpawnPoint` with a dedicated controller/health bar, gated by
  `WaveManager`.

### 3.5 Feedback and performance
- Add hit VFX and audio hooks (fields already exist on `RangedWeapon`).
- Add object pooling only if profiling at the largest wave size shows it is needed.
- Consider dynamic NavMesh obstacles only if the design requires them.

### 3.6 Verification additions
- Add a `Phase3Validator`/smoke test (do not modify the Phase 1 tools): check profile
  signals change with behaviour, composition responds, and no telemetry write path leaks.
- Re-run builder → validator → smoke test and record evidence here.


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
- Phase 2 runs: **2026-12-13**, Unity 2022.3.58f1, batch mode, branch
  `Phase2-Wave-System`.
  - `unity_p2_build6.log`: marker `ARENA_BUILD_SUCCESS` (WaveManager + EnemySpawner, no
    PrototypeSpawner).
  - `unity_p2_char6.log`: marker `CHARACTER_BUILD_SUCCESS` (controllers + visual prefabs).
  - `unity_p2_validate2.log`: marker `PHASE2_VALIDATION_PASS`, `63` `[PASS]`, `0` `[FAIL]`.
  - `unity_p2_smoke3.log`: marker `PHASE2_SMOKE_PASS`, `34` `[PASS]`, `0` `[FAIL]`, `0` runtime
    exceptions/errors (3/4/5-wave runs, intermission, RunComplete, restart, player death).
- Phase 2 review captures: `C:\Users\user\AppData\Local\Temp\opencode\phase2_shots\`
  (`player_front.png`, `player_side.png`, `enemy_front.png`).
- Log directory: `C:\Users\user\AppData\Local\Temp\opencode\` (temporary; re-run the
  commands in §7 to regenerate if missing).
