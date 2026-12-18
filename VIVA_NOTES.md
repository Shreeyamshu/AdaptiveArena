# Adaptive Arena — Phase 3 Viva Notes / Implementation Report

> Companion to `README.md`. Use this for a viva/demo: it explains **what was built,
> how it was built, where the assets came from, how the scripts are organised, and
> the reasoning behind the design decisions.**

---

## 1. One-paragraph summary

*Adaptive Arena* is a third-person survival game set in a moonlit fortress. The Rogue
uses a gun and sword against Demons across 3–5 waves. The central compass and stone lanes
help the player judge distance. Red standards and flames mark north, while cool light
identifies the spawn alcoves. A shoulder offset keeps the reticle clear of the Rogue.
Press `F3` to demonstrate live totals and the profile of the last completed wave.

`WaveManager` controls progression, intermissions and restart. `EnemySpawner` checks
the cap, NavMesh and player distance before spawning. Health events drive death tracking.
Phase 3 changes the next wave using the completed playstyle profile and health measurements.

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

**Short answer: Phase 1/1.5 built gameplay from Unity primitives and CC0 environment
props; Phase 2 replaces the player/enemy visuals with two approved CC0 Quaternius character
subsets.** The floor and gun use built-in geometry with custom detailing. The Rogue carries an imported dagger and the environment props are
imported Quaternius/Kenney CC0 FBX normalised into 559 wrapper prefabs.

| Asset type | Source / how it was made |
| --- | --- |
| Base geometry (walls, ground, cover, spawn alcoves, hand cannon) | Unity **built-in primitives** (`Cube`, `Cylinder`, `Sphere`, `Capsule`) instantiated and positioned by `ArenaBuilder.cs` |
| Environment props (ruin facades, towers, arches, pillars, rocks, trees, bushes, grass, rubble, graveyard props) | **CC0** kits: Quaternius *Ultimate Modular Ruins* and *Ultimate Nature*; Kenney *Castle Kit*, *Nature Kit*, *Graveyard Kit*. Imported FBX (738 files, 33.4 MB) live in `Assets/ThirdParty/`; `EnvironmentAssetBuilder` generates 559 wrapper prefabs and rebuilds `EnvironmentKit.asset` |
| Player character | Quaternius **RPG Characters** — `Rogue.fbx` (+ `Rogue_Texture.png`, `Rogue_Dagger_Texture.png`), enlarged to 1.9 m; clips `Idle`, `Walk`, `Run`, `Punch` (gun), `Dagger_Attack`, `RecieveHit`, `Death` |
| Enemy character | Quaternius **Ultimate Monsters** — `Demon.fbx` (+ `Atlas_Monsters.png`), 2.0 m; clips `Idle`, `Walk`, `Run`, `Weapon`, `HitReact`, `Death` |
| Character generation | `CharacterAssetBuilder.cs` sets Generic-rig imports, strips imported colliders, builds `Player.controller`/`Enemy.controller` (locomotion blend tree + attack triggers + death bool) and `PlayerVisual`/`EnemyVisual` prefabs, and creates `M_Rogue`/`M_RogueDagger`/`M_Demon` |
| Materials | Standard materials plus project shaders for the sky, paving, landscape and flames. Character materials wrap the imported textures |
| Textures | Kit PNGs plus `Rogue_Texture.png`, `Rogue_Dagger_Texture.png`, `Atlas_Monsters.png` |
| Animation | Imported clips (Generic rig, **root motion disabled**); gameplay movement stays on CharacterController/NavMeshAgent |
| Audio | Original synthesised effects for movement, combat and health changes, plus a wind loop |
| Font | Unity built-in **LegacyRuntime.ttf** (fallback Arial) |
| NavMesh | **Baked** at build time by `NavMeshSurface.BuildNavMesh()` and saved as `Assets/_Project/Data/ArenaNavMesh.asset` |
| Scene / prefabs | Generated and saved by `ArenaBuilder.cs`, `EnvironmentAssetBuilder.cs` and `CharacterAssetBuilder.cs` |
| Package | `com.unity.ai.navigation` 1.1.5 from Unity's registry, resolved from the local package cache |

Every pack ships its own `License.txt` declaring CC0; see `THIRD_PARTY_ASSETS.md`. Note that
the Ultimate Monsters `License.txt` is mislabelled "Ultimate Platformer Pack" upstream but
grants CC0. The `.unity` / `.prefab` / `.mat` files are YAML because Unity stores text assets
that way - they are normal Unity assets, not files you need to process manually.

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
2. Create/refresh the Standard materials.
3. Create an empty scene and configure lighting (moonlight, trilight
   ambient, exponential-squared fog).
4. Build the base arena from primitives (64×64 ground, walls with 3 openings, a north
   gate frame + glow, recessed side spawn alcoves, cover, pillars, rocks, trees, roots,
   light sources). Then place the CC0 environment props via `EnvironmentAssetBuilder`
   wrappers and `ArenaBuilder`.
5. Build the ground NavMesh with `NavMeshSurface` (`CollectObjects.All`,
   `PhysicsColliders`) and export `ArenaNavMesh.asset`.
6. Create spawn anchors and 8 patrol points.
7. Create camera + player rig (CharacterController, imported `PlayerBody` visual with
   `PlayerAnimationAdapter`, gun, sword, telemetry, motor, health, weapon switcher) and wire
   private serialized fields via `SerializedObject`. Weapons are parented to the Rogue's
   `Weapon.R` grip with bone-scale compensation.
8. Build the enemy as a prefab (NavMeshAgent + root collider + health + FSM controller +
   imported `EnemyBody` visual with `EnemyAnimationAdapter`).
9. Build the `EnemySpawner` (anchors/waypoints/prefab) and `WaveManager` (default 5-wave
   configuration, counters, intermission, restart). The Phase 1 prototype spawner is **not**
   created. An existing Inspector wave configuration is captured before the rebuild and
   restored afterwards.
10. Build the HUD canvas (health, weapon, hints, telemetry, crosshair, enemy health, wave
    counter, enemies remaining, announcements, countdown, death panel, RunComplete panel).
11. Add `GameManager`, save a copy of the player prefab, save the scene, update Build Settings.

`CharacterAssetBuilder` is a separate editor step (**Build Phase 2 Character Assets**) that
imports the two approved FBX with a Generic rig, strips their colliders, creates the
Animator Controllers and the visual prefabs consumed by `ArenaBuilder`.

Because everything is generated by these builders, the project can be rebuilt on any
machine without importing extra art.

---

## 6. Scene contents (quick facts)

- Scene: `Assets/_Project/Scenes/Arena.unity` - text YAML, generated by `ArenaBuilder`.
- Arena: **64 × 64** ground; walls at ±32.5 with a **north gate** and two **recessed side
  spawn alcoves** (the side spawns are deliberately not gate-shaped).
- Cover: 4 central blocks + 2 low ruin walls + 4 outer blocks; 6 pillars (1 fallen);
  7 rocks; 6 trees; 2 roots.
- Spawn anchors:
  - `PlayerSpawnPoint` **(0, 0, −26)**
  - `BossSpawnPoint` **(0, 0, 28)** — reserved, still unused
  - `MinionSpawnPoint_Left` **(−33, 0, 0)** — inside the left alcove
  - `MinionSpawnPoint_Right` **(33, 0, 0)** — inside the right alcove
- 8 patrol waypoints around the arena.
- One `EnemySpawner` + one `WaveManager`; **no** `PrototypeSideGateSpawner`.
- Lighting: moonlight, blue fog (density 0.0092), 22 warm braziers, two ruined graveyards and cool alcove lights.

---

## 7. Scripts — what each one does

All scripts are C# with one public class per file (file name = class name), grouped by
namespace matching their folder. Runtime scripts are under `Assets/_Project/Scripts`;
editor-only tooling is under `Assets/_Project/Editor`.

### Player (`Scripts/Player`)
| File | Responsibility |
| --- | --- |
| `CombatFeedback.cs` | Creates local audio and emits sparks and muzzle light from weapon events |
| `PlayerMotor.cs` | CharacterController movement, camera-relative WASD, gravity, facing; walk/run blend + Left Shift sprint; telemetry moving time; `TeleportTo` for restart |
| `ThirdPersonCamera.cs` | Orbit camera (mouse X/Y), pitch clamp, SphereCast collision, cursor lock (Esc releases, click relocks), `V` first/third-person toggle (third-person default), `ResetView` for restart |
| `PlayerHealth.cs` | 100 HP, `IDamageable`, records damage taken, disables motor/weapons on death, raises `OnDied`/`OnRevived` |
| `PlayerAnimationAdapter.cs` | Drives `Speed`/`GunAttack`/`SwordAttack`/`Hit`/`Dead` from motor/weapons/health; shows the model sword only while equipped |

### Combat (`Scripts/Combat`)
| File | Responsibility |
| --- | --- |
| `IDamageable.cs` | Shared damage contract (`TakeDamage`, `IsAlive`, `Transform`) so weapons and enemies are decoupled |
| `WeaponBase.cs` | Abstract base: damage/cooldown/hit mask, equip/unequip, `TryUse()` rate limiting, `AttackPerformed` event |
| `RangedWeapon.cs` | Hitscan gun: raycast from camera, damages first `IDamageable`, tracer line, records shots/hits + distance |
| `MeleeWeapon.cs` | Sword: `OverlapSphere` arc, per-swing `HashSet` dedupe, optional procedural swing (disabled for the imported model), records attacks/hits |
| `WeaponSwitcher.cs` | Holds weapon list, keys 1/2, mouse-wheel cycling, routes LMB to the equipped weapon, raises `OnWeaponChanged`, `Select()` API for tests |

### Enemies (`Scripts/Enemies`)
| File | Responsibility |
| --- | --- |
| `EnemyHealth.cs` | 60 HP, `IDamageable`, single-fire `OnDied` event, destroys the enemy after its death animation |
| `BasicEnemy.cs` | Shared enemy data/actions: detection, line-of-sight raycast, move/stop/face, attack with cooldown, owns the FSM, `StateChanged`/`AttackPerformed` events |
| `EnemySpawner.cs` | Spawns from alternating side anchors with interval + max-active cap, NavMesh sampling, death tracking, cleanup; no wave state |
| `EnemyAnimationAdapter.cs` | Drives `Speed`/`Attack`/`Dead` from the NavMeshAgent, enemy FSM and health |

### AI (`Scripts/AI`)
| File | Responsibility |
| --- | --- |
| `IEnemyState.cs` | State interface (`Name`, `Enter`, `Tick`, `Exit`) |
| `EnemyStateMachine.cs` | Minimal FSM: holds current state, swaps states, ticks it, raises `StateChanged` |
| `PatrolState.cs` | Walk waypoints with a wait at each; detect player (range + LOS) → Chase |
| `ChaseState.cs` | NavMesh follow player; in attack range + LOS → Attack; past disengage range → ReturnToPatrol |
| `AttackState.cs` | Stop, face player, damage on cooldown; out of range/LOS → Chase; escaped → ReturnToPatrol |
| `ReturnToPatrolState.cs` | Walk to nearest waypoint; re-acquire player if seen; then resume Patrol |

### Environment / UI / Data / Managers
| File | Responsibility |
| --- | --- |
| `Environment/PrototypeSideGateSpawner.cs` | **Historical reference only** - no longer instantiated (superseded by `EnemySpawner` + `WaveManager`) |
| `UI/HUDController.cs` | Health, weapon, hints, telemetry, crosshair, enemy health, wave/total, enemies remaining, announcements, intermission countdown, death/RunComplete panels + restart |
| `Data/PlayerTelemetry.cs` | Records cumulative combat statistics and exposes a read-only snapshot |
| `Data/IPlayerTelemetryReader.cs`, `Data/TelemetrySnapshot.cs` | Read-only contract and immutable copy of counters and health |
| `Data/PlaystyleProfiler.cs`, `Data/PlaystyleProfile.cs` | Subscribes to wave events and calculates the wave result |
| `Data/PlaystyleSettings.cs` | Designer tuning stored in a separate asset |
| `Data/WaveDefinition.cs` | Serializable wave config (enemy count, spawn interval, max active, intermission) + validated defaults |
| `Managers/WaveManager.cs` | Single owner of run state, wave index, counters, intermission, RunComplete, player death and restart |
| `Managers/GameManager.cs` | Contextual `R` (restart while dead/complete, else telemetry reset); forwards restart to `WaveManager` |

### Editor tools (`Assets/_Project/Editor`)
| File | Responsibility |
| --- | --- |
| `HighlandLandscape.cs` | Generates mountains and ground cover with a repeatable local seed |
| `ArenaReview.cs` | Captures six views and a staged encounter, tests navigation, cameras, animation, weapons and wave transitions |
| `ArenaPreview.cs` | Exports the footstep samples and an optional animation clip using the generated visual prefabs |
| `ArenaBuilder.cs` | Generates the scene/prefabs/materials/NavMesh and Phase 2 wiring; preserves Inspector wave config |
| `CharacterAssetBuilder.cs` | Imports the approved FBX, builds character materials, Animator Controllers and visual prefabs |
| `Phase1Validator.cs` | Historical Phase 1 static validation (unchanged; fails on Phase 2 by design) |
| `PlayModeSmokeTest.cs` | Historical Phase 1 smoke test (unchanged; expects the removed spawner) |
| `Phase2Validator.cs` | Phase 2 static gate: wave systems, references, HUD, character visuals, 3/4/5-wave configs |
| `Phase2SmokeTest.cs` | Phase 2 Play Mode gate: full run, intermission, RunComplete, restart, death, 4/5-wave configs |
| `Phase3Validator.cs`, `Phase3SmokeTest.cs` | Validate profiling rules and exercise the live telemetry pipeline |
| `Phase2Screenshot.cs` | Captures player/enemy review screenshots |

---

## 8. Telemetry and Phase 3 playstyle modelling

| Field | Meaning |
| --- | --- |
| `RangedShots`, `RangedHits` | Gun attempts and successful hits |
| `MeleeAttacks`, `MeleeHits` | Swing attempts and distinct target hits. `SuccessfulSwings` counts each connecting swing once for accuracy |
| `DamageTaken` | Total damage received |
| `AverageAttackDistance` (+ ranged/melee variants) | Average player-to-target distance on landed hits |
| `TimeSpentMoving`, `TimeAlive` | Movement time and survival time |
| `RangedAccuracy`, `MeleeAccuracy` | Derived hit ratios |

### From counters to a wave profile

`PlayerTelemetry` implements `IPlayerTelemetryReader` explicitly. The observer receives
a copy of the run totals at `WaveStarted` and `WaveCompleted` and subtracts the first
from the second. It divides the change in total hit distance by the change in valid
sample count. Subtracting cumulative averages would give a misleading distance.
Wave duration uses the game clock between these events. Defeats come from the
wave manager. The profile retains health, damage, accuracy and movement separately
so a preference for shooting carries no assumption about performance.

Let G be shots multiplied by gun cooldown and S be swings multiplied by sword cooldown.
The raw ranged share is G / (G + S) when there is evidence. This approximates attack
time and compensates for the gun's faster repeat rate. It cannot measure intent,
weapon selection time or time spent aiming. An attempt counts even when it misses.

The defaults require at least six attempts. The first qualifying wave establishes
the score. Later qualifying waves use 0.6 × previous score + 0.4 × new share.
A weapon enters dominance at 70% and retains it at 60%. Between these thresholds
the previous classification matters. All other qualifying cases are Balanced.
For example, an all-gun wave followed by three all-sword waves gives ranged shares
of 100%, 60%, 36% and 21.6%. The labels are Ranged, Ranged, Balanced and Melee.

Confidence is a sample coverage score capped at one, calculated as attempts divided
by twice the minimum. Below the minimum it is zero. It has no statistical calibration.
A sparse wave leaves the smoothing history intact and explicitly reports insufficient
data. A reset increments a version number. Mixed-version waves are discarded even
if later counts exceed the earlier totals. Restart clears all history. The profiler
observes wave events without polling every frame or changing enemy behaviour.

---

### Paired evaluation

F5 twice starts Standard then Adaptive. F6 twice reverses the order. Each player
can act as their own control. Alternate the order across players to reduce
practice effects. Both modes compute profiles. Only Adaptive changes the mix
and timing, so this comparison evaluates those two changes together.

ResearchPair writes runs.csv and waves.csv locally. Match rows by pair ID and
wave number across modes. For example, subtract Standard time from Adaptive
time only when both waves cleared. Report deaths and waves cleared separately
so early losses do not appear to be faster wins. Retain only complete pairs
for paired analysis and report exclusions. The automated trials use scripted
inputs and temporary settings. They verify the instrument, not player enjoyment.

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
| Player move speed | Walk 4 m/s, sprint 6 m/s (Left Shift, gravity −20) |
| Camera distance / pitch clamp | 5 m with 0.82 m shoulder offset / −30° to 70° |
| Gun | 25 damage, 0.25 s cooldown, 100 m range |
| Sword | 30 damage, 0.55 s cooldown, 2.2 m radius |
| Enemy health | 60 |
| Enemy detection / disengage / attack | 12 m / 18 m / 2 m |
| Enemy patrol / chase speed | 2 / 4.5 m/s |
| Enemy attack | 10 damage, 1.2 s cooldown |
| Layer masks | Gun = Environment\|Enemy; Sword = Enemy; LOS/Camera = Environment |
| Waves (default 5) | 3/1.4s/2/5s, 5/1.2s/3/5s, 7/1.0s/4/6s, 9/0.9s/5/6s, 12/0.8s/6/0s (count/interval/max active/intermission) |
| Wave range | 3-5 (validated before a run) |
| Character heights | Rogue 1.9 m, Demon 2.0 m; imported colliders stripped |
| Enemy death destroy delay | 1.5 s default (longer than the Demon Death clip, 0.77 s) |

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
| Telemetry-only in Phase 2 | Keeps the adaptive system out of scope but proves the data pipeline exists and is recorded correctly |
| Generated content | Reproducible, fast to iterate; `ArenaBuilder`/`CharacterAssetBuilder` regenerate scene, prefabs, materials, NavMesh and characters deterministically |
| External NavMesh asset | Keeps scene serialization in text form |
| `SerializedObject` wiring in builder | Lets fields stay `private [SerializeField]` while still being configured automatically |
| Layer masks | Prevents self-hits, lets walls block shots/LOS, keeps camera out of geometry; efficient and explicit |
| `WaveDefinition` as a serializable class | Inspector-editable arrays without extra asset files; validated at run start; builder preserves overrides |
| `WaveManager` owns state, `EnemySpawner` owns spawning | Single responsibility: no duplicated wave logic, no second spawner; death tracking has one path |
| Imported characters with Generic rig | Keeps gameplay movement on CharacterController/NavMeshAgent; animation is cosmetic and root motion stays off |
| Hand-bone weapon attachment | Weapons follow the real animation without changing the existing weapon/detection code; bone-scale compensation keeps authored size |
| In-place restart (no scene reload) | Faster, keeps generated scene state; resets health/position/telemetry/counters explicitly |
| No pooling yet | Wave sizes are small; add pooling only if profiling shows a need |

---

## 12. How the work was verified (say this in the viva)

On 2026-12-18 both builders passed, followed by 63/63 static checks, 34/34 smoke
checks with zero runtime errors and a graphics-enabled review. Ten routes reached
player spawn. A two-enemy sword test followed by gunfire exposed a defeated enemy
blocking shots. Its root capsule now disables on death, and the repeated test
counted all six shots through the final kill. Targets were positioned by the test.
The moonlight pass checked looping locomotion, live attack and hit events, recovery and eight footstep samples. Human sound, performance and balance evaluation are pending.

1. **Compile:** Unity batch compile — **0 errors**.
2. **Static validator** (`Phase2Validator`, `PHASE2_VALIDATION_PASS`): wave systems and
   references, HUD, character visuals/Animators (root motion off), 3/4/5-wave configs.
3. **Play Mode smoke test** (`Phase2SmokeTest`, `PHASE2_SMOKE_PASS`): 3-wave run with
   max-active cap, HUD, animation adapters, Gun/Sword equip, intermission, RunComplete
   (3 waves / 3 defeated), restart with full health/spawn/telemetry reset, 4- and 5-wave
   configs, player death cleanup and revival; **0 runtime exceptions/errors**.
4. **Historical Phase 1 evidence** at commit `1b62705`: validator **44/44**,
   smoke **19/19**. Those tools are unchanged and now fail by design (they assert the removed
   prototype spawner and exactly 2 enemies).
5. **Manual checklist** (see README) for human feel/playtesting.

Honest disclosure: verification was automated/headless (batch compile, static checks,
Play Mode smoke test) plus a manual checklist. It is not a substitute for extended
human playtesting of feel/balance; that remains recommended.

---

## 13. Anticipated viva questions (and short answers)

**Q: Why did you not use URP?**
A: The project was already on the Built-in pipeline and a prototype with Standard-shader
materials does not need URP; avoiding a pipeline migration reduced risk.

**Q: Why a finite-state machine instead of a behaviour tree / utility AI?**
A: The enemy is a readable melee FSM: small, deterministic and easy to explain and extend.
The state interface means a boss or utility system can be added later without rewriting the
controller.

**Q: Where does the "adaptive" part come in?**
WaveManager reads the completed profile, previews a decision during the break
and checks the evidence again when starting the wave. AdaptiveStrategy chooses
roles from the smoothed weapon share. It uses damage and remaining health separately
to control the spawn interval and reduce specialist numbers when the player struggles.
A five-enemy wave can replace two basic enemies with rushers against gun use,
casters against sword use or one of each against mixed use. EnemySpawner assigns
roles only after finding a safe spawn. The active limit and total stay fixed.

**Q: How can I demonstrate fairness?**

Compare Standard and Adaptive runs using the same wave settings. F3 shows the
active decision or upcoming preview. The first wave is identical. A player with low
health receives a longer interval and fewer specialists even when their preferred
weapon is clear. A caster fires a visible bolt with a fixed direction. Cover can
intercept it after launch. The decision history lasts for one run. A controlled
human comparison is still needed to evaluate difficulty and enjoyment.

**Q: How do waves work?**
A: `WaveManager` owns the run. It validates the `WaveDefinition[]` (3-5), asks `EnemySpawner`
to spawn each wave (interval + max active), listens for `EnemyHealth.OnDied`, waits until all
enemies are spawned and alive = 0, then runs an intermission or ends the run. `EnemySpawner`
never starts or ends a wave.

**Q: How do you avoid double-counting deaths or ending a wave early?**
A: `EnemyHealth.OnDied` fires once and the spawner unsubscribes after handling it. Wave
completion checks both `PendingCount == 0` and `EnemiesAlive == 0`, so a wave cannot end
while it is still spawning.

**Q: How does restart work without reloading the scene?**
A: `WaveManager.RestartRun` clears enemies, resets counters/telemetry, restores player
health, teleports to `PlayerSpawnPoint`, resets the camera view and starts Wave 1 again.
`GameManager` maps contextual `R` (and the on-screen buttons) to this path.

**Q: Why keep `PrototypeSideGateSpawner.cs` if it is unused?**
A: It is the Phase 1 historical gate and is preserved unchanged as a reference; it is not
added to the scene, so there is exactly one spawning system. The Phase 1 tools also remain
unchanged for historical evidence.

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
A: Reuse `EnemyHealth` (or a dedicated controller) with new FSM states/branching; spawn it
at `BossSpawnPoint` and gate it through `WaveManager`. The anchors and wave data model
already exist.

**Q: Why did the visuals change from primitives to imported characters?**
A: The CC0 Rogue and Demon have walk, run, attack, reaction and death clips.
The adapters translate changes in health and attacks into animation triggers.
Only locomotion clips loop. The generated controllers return from one-shot actions
to the locomotion blend tree. A death condition blocks further attacks until revival.
Root motion stays disabled so the CharacterController and NavMeshAgent own movement.

**Q: What changes the sound of each step?**
A: Grounded travel distance sets the timing. The path and compass dimensions select
a stone or grass sound. Each surface has four synthesised heel, toe and scuff variations.

**Q: Why does the model's sword hide when the gun is equipped?**
A: The Rogue FBX includes a dagger mesh for the Sword slot. Showing it only while the Sword weapon is
equipped keeps the gun pose readable without editing the imported mesh.

**Q: Why is the NavMesh a separate asset?**
A: Embedding it in the scene forced binary serialization; a separate `NavMeshData`
asset keeps the scene readable text and lets the bake be reused.

**Q: How is the scene reproducible?**
A: `ArenaBuilder` regenerates scene, prefabs, materials and NavMesh deterministically from
code; `CharacterAssetBuilder` regenerates controllers and character prefabs. Both run from
the menu or in batch mode.

**Q: What are the current limitations?**
The three roles share one animation rig. Gunfire still uses Punch. Pressure thresholds need human balance testing.
Automated tests cover scripted scenarios. Human balance evaluation is pending.

**Q: What is next?**
A: Phase 3 will evaluate adaptive composition and tactics against standard waves with equivalent conditions.

---

## 14. Two-minute demo script

1. Open `Arena.unity`, press Play. Wave 1 starts; Demons spawn from the recessed side alcoves.
2. Move with WASD, sprint with Left Shift; show the Rogue walk/run animation and camera
   collision near a wall.
3. Press `F3`. Equip gun (`1`), shoot an enemy; point at the HUD telemetry (shots/hits increase), the
   enemy health bar under the crosshair and the wave counter/enemies remaining.
4. Equip sword (`2` or mouse wheel), approach and swing; show the model sword appearing and
   melee telemetry.
5. Press `V` to show first person (body hidden), then `V` again to return to third person.
6. Clear the wave; show the intermission countdown and announcement, then Wave 2 starting.
7. Let the player die; show the death screen, then restart with `R`/Restart — health,
   position and telemetry reset without a reload.
8. Clear all waves to show the RunComplete panel and restart from it.
9. (Optional) Run the Phase 2 validator/smoke test to show automated verification.

---

## 15. File inventory (headline)

```
README.md                              Setup, controls, verification
VIVA_NOTES.md                          This document
PROJECT_STATUS.md                      Authoritative status / handoff
THIRD_PARTY_ASSETS.md                  Licences and provenance
Assets/_Project/Scenes/Arena.unity     Generated playable scene
Assets/_Project/Data/ArenaNavMesh.asset
Assets/_Project/Data/EnvironmentKit.asset
Assets/_Project/Data/PlaystyleSettings.asset
Assets/_Project/Data/AdaptiveStrategy.asset
Assets/_Project/Prefabs/Player/Player.prefab
Assets/_Project/Prefabs/Enemies/BasicEnemy.prefab
Assets/_Project/Prefabs/Characters/PlayerVisual.prefab, EnemyVisual.prefab
Assets/_Project/Animations/Player/Player.controller, Animations/Enemy/Enemy.controller
Assets/_Project/Materials/*.mat        28 materials including seven project shaders
Assets/_Project/Scripts/...            36 runtime scripts (Player, Combat, Enemies, AI, Environment, UI, Data, Managers)
Assets/_Project/Editor/ArenaBuilder.cs
Assets/_Project/Editor/CharacterAssetBuilder.cs
Assets/_Project/Editor/EnvironmentAssetBuilder.cs
Assets/_Project/Editor/Phase1Validator.cs
Assets/_Project/Editor/PlayModeSmokeTest.cs
Assets/_Project/Editor/Phase1_5Screenshot.cs
Assets/_Project/Editor/Phase2Validator.cs
Assets/_Project/Editor/Phase2SmokeTest.cs
Assets/_Project/Editor/Phase2Screenshot.cs
Assets/_Project/Editor/Phase3Validator.cs
Assets/_Project/Editor/Phase3SmokeTest.cs
Assets/_Project/Prefabs/Environment/   559 generated wrapper prefabs
Assets/ThirdParty/                     Five CC0 kits + selected Quaternius Rogue/Demon subsets + License.txt files
Packages/manifest.json                 ai.navigation 1.1.5
ProjectSettings/...                    layers, serialization, build settings
```
