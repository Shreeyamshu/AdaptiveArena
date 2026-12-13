# Adaptive Arena — Phase 1 Viva Notes / Implementation Report

> Companion to `README.md`. Use this for a viva/demo: it explains **what was built,
> how it was built, where the assets came from, how the scripts are organised, and
> the reasoning behind the design decisions.**

---

## 1. One-paragraph summary

Phase 1 of *Adaptive Arena* is a playable Unity foundation for a wave-based survival
game. It contains a ruined 64 × 64 arena, a third-person player (with an optional
first-person `V` toggle) carrying a gun and a sword, a telemetry component that records
combat behaviour, one basic melee enemy driven by a finite-state machine
(Patrol → Chase → Attack → ReturnToPatrol), a prototype spawner that puts one enemy at each
recessed side alcove, and a HUD. The phase deliberately stops short of
waves, a boss and adaptive AI — it provides the verified base those later phases need.

---

## 2. Environment and versions

| Item | Value |
| --- | --- |
| Unity Editor | **2022.3.58f1** (LTS) |
| Render pipeline | Built-in Render Pipeline |
| Input system | Legacy Input Manager (`activeInputHandler = 0`) |
| Colour space | Linear |
| NavMesh | Unity `com.unity.ai.navigation` **1.1.5** (`NavMeshSurface`) |
| Scene serialization | Force Text (`m_SerializationMode = 2`) |
| Target / test platform | Windows Editor (batch mode + Play Mode smoke test) |

---

## 3. Asset provenance (where everything came from)

**Short answer: the gameplay layer uses no downloaded content; the Phase 1.5 environment
uses five CC0 art kits.** Player, enemy, weapons and the base arena are built-in primitives.
The environment props are imported Quaternius/Kenney CC0 FBX models, normalised into 559
generated wrapper prefabs by `EnvironmentAssetBuilder`.

| Asset type | Source / how it was made |
| --- | --- |
| Base geometry (walls, ground, cover, spawn alcoves, player body, enemy body, gun/sword meshes) | Unity **built-in primitives** (`Cube`, `Cylinder`, `Sphere`, `Capsule`) instantiated, scaled and positioned by `ArenaBuilder.cs` |
| Environment props (ruin facades, towers, arches, pillars, rocks, trees, bushes, grass, rubble, graveyard props) | **CC0** kits: Quaternius *Ultimate Modular Ruins* and *Ultimate Nature*; Kenney *Castle Kit*, *Nature Kit*, *Graveyard Kit*. Imported FBX (738 files, 1,514 files total, 33.4 MB) live in `Assets/ThirdParty/`; `EnvironmentAssetBuilder` generates 559 wrapper prefabs in `Assets/_Project/Prefabs/Environment/` and rebuilds `EnvironmentKit.asset` |
| Materials (16) | `ArenaBuilder.MakeMaterial()` uses the built-in **Standard** shader for 15 materials; `M_Sky_Twilight.mat` is a procedural `Skybox/Procedural` material. Environment wrappers use the kits' imported Standard materials |
| Textures | Four kit PNGs (one each for Castle, Graveyard and Ruins; none for the Nature kits); player/enemy materials are flat colours |
| Character models / rigs / animations | **None** - player and enemy are primitives; the sword has a small code-driven swing |
| Audio | **None** - `AudioSource`/clip fields exist but are unassigned (future work) |
| Font | Unity built-in **LegacyRuntime.ttf** (fallback Arial) |
| NavMesh | **Baked** at build time by `NavMeshSurface.BuildNavMesh()` and saved as `Assets/_Project/Data/ArenaNavMesh.asset` |
| Scene / prefabs | Generated and saved by `ArenaBuilder.cs` and `EnvironmentAssetBuilder.cs` |
| Package | `com.unity.ai.navigation` 1.1.5 from Unity's registry, resolved from the local package cache |

Every kit ships its own `License.txt` declaring CC0; see `THIRD_PARTY_ASSETS.md`. The
`.unity` / `.prefab` / `.mat` files are YAML because Unity stores text assets that way -
they are normal Unity assets, not files you need to process manually.

---

## 4. Settings that were changed (and why)

| File | Change | Reason |
| --- | --- | --- |
| `Packages/manifest.json` | Added `com.unity.ai.navigation: 1.1.5` | Provides `NavMeshSurface` used to bake and store the NavMesh |
| `ProjectSettings/TagManager.asset` | Added layers **8 Player**, **9 Enemy**, **10 Environment** | Layer masks control shooting, melee, line-of-sight and camera collision cleanly |
| `ProjectSettings/EditorSettings.asset` | `m_SerializationMode = 2` (Force Text) | Readable, diff-friendly YAML for version control |
| `ProjectSettings/EditorBuildSettings.asset` | Added `Arena.unity` (enabled) | Makes the scene the default playable build scene |
| `ProjectSettings/ProjectVersion.txt` | Left at 2022.3.58f1 | Matches the installed editor |

A notable detail: embedding baked NavMesh data inside the scene forced **binary** scene
serialization. Saving the bake as a separate `.asset` (`ArenaNavMesh.asset`) keeps the
scene in text form.

---

## 5. How the scene was generated (pipeline)

`Assets/_Project/Editor/ArenaBuilder.cs` is an editor utility with two entry points:

- Menu: **Adaptive Arena → Build Phase 1 Arena Scene** (`BuildArenaMenu`)
- Batch: `AdaptiveArena.EditorTools.ArenaBuilder.BuildArenaBatch`

It performs these steps:

1. Resolve layer indices/masks (`Player`, `Enemy`, `Environment`).
2. Create/refresh the 15 Standard materials.
3. Create an empty scene and configure lighting (moon directional light, trilight
   ambient, exponential-squared fog).
4. Build the base arena from primitives (64×64 ground, walls with 3 openings, a north
   gate frame + glow, recessed side spawn alcoves, cover, pillars, rocks, trees, roots,
   light sources). Then place the CC0 environment props via `EnvironmentAssetBuilder`
   wrappers and `ArenaBuilder`.
5. Build the ground NavMesh with `NavMeshSurface` (`CollectObjects.All`,
   `PhysicsColliders`) and export `ArenaNavMesh.asset`.
6. Create spawn anchors and 8 patrol points.
7. Create camera + player rig (CharacterController, body visuals, gun, sword, telemetry,
   motor, health, weapon switcher) and wire private serialized fields via
   `SerializedObject` (keeps runtime scripts encapsulated).
8. Build the enemy as a prefab (NavMeshAgent + collider + health + FSM controller + visuals).
9. Build the prototype spawner and assign anchors/waypoints/prefab.
10. Build the HUD canvas (health, weapon, hints, telemetry, crosshair, enemy health, death).
11. Add `GameManager`, save a copy of the player prefab, save the scene, update Build Settings.

Because everything is generated by this builder, the project can be rebuilt on any
machine without importing art.

---

## 6. Scene contents (quick facts)

- Scene: `Assets/_Project/Scenes/Arena.unity` - **462 GameObjects**, text YAML.
- Arena: **64 × 64** ground; walls at ±32.5 with a **north gate** and two **recessed side
  spawn alcoves** (the side spawns are deliberately not gate-shaped).
- Cover: 4 central blocks + 2 low ruin walls + 4 outer blocks; 6 pillars (1 fallen);
  7 rocks; 6 trees; 2 roots.
- Spawn anchors:
  - `PlayerSpawnPoint` **(0, 0, −26)**
  - `BossSpawnPoint` **(0, 0, 28)** — reserved, unused in Phase 1
  - `MinionSpawnPoint_Left` **(−33, 0, 0)** — inside the left alcove
  - `MinionSpawnPoint_Right` **(33, 0, 0)** — inside the right alcove
- 8 patrol waypoints around the arena.
- Lighting: cool moonlight, fog (density 0.005), warm north gate light, cool alcove lights.

---

## 7. Scripts — what each one does

All scripts are C# with one public class per file (file name = class name), grouped by
namespace matching their folder. Runtime scripts are under `Assets/_Project/Scripts`;
editor-only tooling is under `Assets/_Project/Editor`.

### Player (`Scripts/Player`)
| File | Responsibility |
| --- | --- |
| `PlayerMotor.cs` | CharacterController movement, camera-relative WASD, gravity, facing; forwards moving time to telemetry |
| `ThirdPersonCamera.cs` | Orbit camera (mouse X/Y), pitch clamp, SphereCast collision, cursor lock (Esc releases, click relocks), `V` first/third-person toggle (third-person default) |
| `PlayerHealth.cs` | 100 HP, `IDamageable`, records damage taken, disables motor/weapons on death, raises `OnDied` for HUD |

### Combat (`Scripts/Combat`)
| File | Responsibility |
| --- | --- |
| `IDamageable.cs` | Shared damage contract (`TakeDamage`, `IsAlive`, `Transform`) so weapons and enemies are decoupled |
| `WeaponBase.cs` | Abstract base: damage/cooldown/hit mask, equip/unequip, `TryUse()` rate limiting |
| `RangedWeapon.cs` | Hitscan gun: raycast from camera, damages first `IDamageable`, tracer line, records shots/hits + distance |
| `MeleeWeapon.cs` | Sword: `OverlapSphere` arc, per-swing `HashSet` dedupe, local swing animation, records attacks/hits |
| `WeaponSwitcher.cs` | Holds weapon list, keys 1/2, mouse-wheel cycling, routes LMB to the equipped weapon, raises `OnWeaponChanged` |

### Enemies (`Scripts/Enemies`)
| File | Responsibility |
| --- | --- |
| `EnemyHealth.cs` | 60 HP, `IDamageable`, `OnDied` event, destroys the enemy 1.5 s after death |
| `BasicEnemy.cs` | Shared enemy data/actions: detection, line-of-sight raycast, move/stop/face, attack with cooldown, owns the FSM |

### AI (`Scripts/AI`)
| File | Responsibility |
| --- | --- |
| `IEnemyState.cs` | State interface (`Name`, `Enter`, `Tick`, `Exit`) |
| `EnemyStateMachine.cs` | Minimal FSM: holds current state, swaps states, ticks it |
| `PatrolState.cs` | Walk waypoints with a wait at each; detect player (range + LOS) → Chase |
| `ChaseState.cs` | NavMesh follow player; in attack range + LOS → Attack; past disengage range → ReturnToPatrol |
| `AttackState.cs` | Stop, face player, damage on cooldown; out of range/LOS → Chase; escaped → ReturnToPatrol |
| `ReturnToPatrolState.cs` | Walk to nearest waypoint; re-acquire player if seen; then resume Patrol |

### Environment / UI / Data / Managers
| File | Responsibility |
| --- | --- |
| `Environment/PrototypeSideGateSpawner.cs` | Instantiates exactly one enemy at each side anchor, snaps to NavMesh, assigns shared waypoints |
| `UI/HUDController.cs` | Health bar, weapon label, hints, live telemetry, crosshair, enemy-under-crosshair health, death text |
| `Data/PlayerTelemetry.cs` | Read-only combat statistics (see §8); resettable |
| `Managers/GameManager.cs` | `R` resets telemetry; hook for a future round manager |

### Editor tools (`Assets/_Project/Editor`)
| File | Responsibility |
| --- | --- |
| `ArenaBuilder.cs` | Generates the entire scene/prefabs/materials/NavMesh (menu + batch) |
| `Phase1Validator.cs` | Static validation of layers, objects, components, anchors, prefab, build settings, NavMesh coverage |
| `PlayModeSmokeTest.cs` | Automated Play Mode check: spawns, NavMesh, FSM, weapons + wheel cycle, camera toggle, telemetry, damage, exceptions |

---

## 8. Telemetry recorded (the basis for the future "adaptive" layer)

| Field | Meaning |
| --- | --- |
| `RangedShots`, `RangedHits` | Gun attempts and successful hits |
| `MeleeAttacks`, `MeleeHits` | Sword swings and successful hits |
| `DamageTaken` | Total damage received |
| `AverageAttackDistance` (+ ranged/melee variants) | Average player-to-target distance on landed hits |
| `TimeSpentMoving`, `TimeAlive` | Movement time and survival time |
| `RangedAccuracy`, `MeleeAccuracy` | Derived hit ratios |

Important scoping point: this component only **records**. No enemy reads it yet — that is
intentional Phase 1 scope. It is exposed via read-only properties so a later adaptive
system can consume it safely.

---

## 9. Enemy FSM (talking point)

```
        player seen (range + LOS)
Patrol ─────────────────────────▶ Chase
  ▲                                 │  in attack range + LOS
  │ reached nearest waypoint        ▼
ReturnToPatrol ◀────────────── Attack
        ▲  player escapes (> 18 m)   │  out of range / LOS
        └────────────────────────────┘
```

- Detection 12 m, disengage 18 m, attack range 2 m.
- Line-of-sight is a ray from the enemy eye to the player, masked to **Environment**, so
  walls block aggro and attacks.
- Attack cooldown 1.2 s; 10 damage per hit.
- `AttackState` uses a 1.15× hysteresis on the upper range to avoid state flicker.

---

## 10. Tuning values (defaults set by the builder)

| Thing | Value |
| --- | --- |
| Player health | 100 |
| Player move speed | 6 m/s (gravity −20) |
| Camera distance / pitch clamp | 5 m / −30° to 70° |
| Gun | 25 damage, 0.25 s cooldown, 100 m range |
| Sword | 30 damage, 0.55 s cooldown, 2.2 m radius |
| Enemy health | 60 |
| Enemy detection / disengage / attack | 12 m / 18 m / 2 m |
| Enemy patrol / chase speed | 2 / 4.5 m/s |
| Enemy attack | 10 damage, 1.2 s cooldown |
| Layer masks | Gun = Environment\|Enemy; Sword = Enemy; LOS/Camera = Environment |

Derived balance: gun kills in 3 hits, sword in 2; enemy kills the player in 10 hits.

---

## 11. Design decisions and justification

| Decision | Why |
| --- | --- |
| Built-in RP | Project was created with built-in; no URP assets needed for a prototype; Standard shader is enough |
| Legacy Input | Project is configured for the old Input Manager; avoids adding the Input System package and asset setup |
| `IDamageable` interface | Gun, sword and enemy all damage through one contract; adding new damage sources/targets is trivial |
| `WeaponBase` abstraction | Cooldown/equip logic is shared; a new weapon is just one subclass — the player and switcher don't change |
| FSM (one class per state) | Simple, readable, exam-friendly; states are isolated and easy to extend for the boss later |
| Telemetry-only in Phase 1 | Keeps the adaptive system out of scope now but proves the data pipeline exists and is recorded correctly |
| Generated primitives | Reproducible, no art dependency, fast to iterate; art can replace visuals later without touching logic |
| External NavMesh asset | Keeps scene serialization in text form |
| `SerializedObject` wiring in builder | Lets fields stay `private [SerializeField]` while still being configured automatically |
| Layer masks | Prevents self-hits, lets walls block shots/LOS, keeps camera out of geometry; efficient and explicit |

---

## 12. How the work was verified (say this in the viva)

1. **Compile:** Unity batch compile — **0 errors, 0 warnings**.
2. **Static validator** (`Phase1Validator`, `VALIDATION_PASS`): layers exist; Arena opens;
   Player/Camera/Spawner/HUD/GameManager present; player components + tag + layer;
   camera targets player; anchors at exact expected positions; enemy prefab has
   NavMeshAgent/Health/BasicEnemy/Collider and is on Enemy layer; scene in Build Settings;
   baked NavMesh asset exists; NavMesh covers centre, player spawn, both recessed side
   alcoves and the boss anchor. **44/44 checks pass** (closeout re-run 2026-12-13).
3. **Play Mode smoke test** (`SMOKE_PASS`): exactly **2 enemies spawned**, both **on the
   NavMesh**, FSM initialised in **Patrol**; Player and all components present; gun and
   sword switch, fire/swing and record telemetry; wheel `CycleWeapon` changes the weapon;
   `V` camera toggle changes view and toggles back; enemy health decreases when damaged;
   **0 runtime exceptions**. **19/19 checks pass** (closeout re-run 2026-12-13).
4. **Manual checklist** (see README) for human feel/playtesting.

Honest disclosure: verification was automated/headless (batch compile, static checks,
Play Mode smoke test) plus a manual checklist. It is not a substitute for extended
human playtesting of feel/balance; that remains recommended.

---

## 13. Anticipated viva questions (and short answers)

**Q: Why did you not use URP?**
A: The project was already on the Built-in pipeline and a prototype with Standard-shader
materials does not need URP; avoiding a pipeline migration reduced risk.

**Q: Why a finite-state machine instead of a behaviour tree / utility AI?**
A: Phase 1 needs one readable enemy. An FSM is small, deterministic and easy to explain
and extend. The state interface means a boss or utility system can be added later without
rewriting the controller.

**Q: Where does the "adaptive" part come in?**
A: Not in Phase 1 by design. `PlayerTelemetry` already records accuracy, damage taken,
attack distance and movement time. A later layer will read those values to bias enemy
composition/behaviour (e.g., more melee if the player favours range). Keeping it
record-only now avoids building adaptation on unverified data.

**Q: How does damage work across gun, sword and enemy?**
A: Everything implements/passes through `IDamageable.TakeDamage(...)`. The gun raycasts,
the sword overlaps a sphere, and the enemy calls `PlayerHealth.TakeDamage`. This
decouples producers and consumers.

**Q: How do enemies avoid shooting/attacking through walls?**
A: A line-of-sight raycast from the enemy eye to the player, masked to the Environment
layer, gates both aggro and attacks.

**Q: How would you add a new weapon?**
A: Subclass `WeaponBase`, implement `PerformAttack`, add it to the `WeaponSwitcher`
array. No changes to the player controller are needed.

**Q: How would you add a boss?**
A: Reuse `EnemyHealth` + `BasicEnemy` (or a subclass) and add new FSM states/branching;
spawn it at `BossSpawnPoint`. The anchors and data model already exist.

**Q: Why are the visuals simple primitives?**
A: It is a functional prototype; primitives keep it reproducible and dependency-free.
Visuals are replaceable without touching gameplay code because logic lives in scripts
and materials are separate assets.

**Q: Why is the NavMesh a separate asset?**
A: Embedding it in the scene forced binary serialization; a separate `NavMeshData`
asset keeps the scene readable text and lets the bake be reused.

**Q: How is the scene reproducible?**
A: `ArenaBuilder` regenerates scene, prefabs, materials and NavMesh deterministically
from code. It runs from the menu or in batch mode.

**Q: What are the Phase 1 limitations?**
A: No waves, boss, adaptive AI, scoring, audio or save system; the environment props are
CC0 but the player and enemy are still primitives; player death does not reload the scene;
telemetry is recorded but not consumed.

**Q: What is next?**
A: Wave manager → boss → adaptive layer consuming telemetry → audio/VFX/UI polish.

---

## 14. Two-minute demo script

1. Open `Arena.unity`, press Play. Note two enemies patrolling out of the recessed side
   alcoves.
2. Move with WASD, look with the mouse; show camera collision near a wall.
3. Equip gun (`1`), shoot an enemy; point at the HUD telemetry (shots/hits increase) and
   the enemy health bar under the crosshair.
4. Equip sword (`2` or mouse wheel), approach and swing; show melee telemetry.
5. Press `V` to show first person, then `V` again to return to third person.
6. Step into an enemy's view; show Patrol → Chase → Attack and health dropping.
7. Press `R` to reset telemetry.
8. (Optional) Run the validator/smoke test to show automated verification.

---

## 15. File inventory (headline)

```
README.md                              Setup, controls, verification
VIVA_NOTES.md                          This document
Assets/_Project/Scenes/Arena.unity     Generated playable scene
Assets/_Project/Data/ArenaNavMesh.asset
Assets/_Project/Prefabs/Player/Player.prefab
Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab
Assets/_Project/Materials/*.mat        16 materials (15 Standard + procedural skybox)
Assets/_Project/Scripts/...            21 runtime scripts (Player, Combat, Enemies, AI, Environment, UI, Data, Managers)
Assets/_Project/Editor/ArenaBuilder.cs
Assets/_Project/Editor/EnvironmentAssetBuilder.cs
Assets/_Project/Editor/Phase1Validator.cs
Assets/_Project/Editor/PlayModeSmokeTest.cs
Assets/_Project/Editor/Phase1_5Screenshot.cs
Assets/_Project/Data/EnvironmentKit.asset
Assets/_Project/Prefabs/Environment/   559 generated wrapper prefabs
Assets/ThirdParty/                     Five CC0 kits (Quaternius, Kenney) + License.txt files
Packages/manifest.json                 ai.navigation 1.1.5
ProjectSettings/...                    layers, serialization, build settings
```
