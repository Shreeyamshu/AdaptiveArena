# Adaptive Arena — Phase 3 (Adaptive waves)

Fight three to five waves of Demons in a moonlit mountain fortress. The Rogue carries
a hand cannon and a dagger in the Sword slot. The shoulder camera switches to first person with `V`.
Phase 3 uses the last completed wave to choose the next Demon mix and spawn timing.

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
| `F3` | Toggle telemetry, profile and wave plan (hidden at startup) |
| `F5` twice | Start a recorded pair, Standard first |
| `F6` twice | Start a recorded pair, Adaptive first |
| `Esc` | Release cursor (click to re-lock) |
| `R` | Restart after death or completion, or reset telemetry during normal play |

The HUD shows player health, equipped weapon, crosshair, optional telemetry, the health of the
enemy under the crosshair, plus the wave counter/total, enemies remaining, wave/intermission
announcements, the intermission countdown, and the death/RunComplete panels.

---

## Standard vs Adaptive research

1. Use the same build and settings for every participant. Allow a practice run.
   Alternate F5 and F6 across participants to help balance practice and fatigue.
2. Press the chosen key twice within four seconds. The second press replaces
   the current run. Recording is local and only starts after confirmation.
3. Play until victory or death. Press R or click Restart for the other mode.
   R cannot clear statistics during recorded combat. Both trials start with
   full health, empty history, the gun selected and the same authored waves.
4. Compare both outcomes on the final screen. Press R again for normal play.
   Quitting early leaves only finished trials on disk. Use both rows for a pair.

On Windows open `%USERPROFILE%\AppData\LocalLow\DefaultCompany\AdaptiveArena\Research`.
Each random pair ID has its own folder under `Application.persistentDataPath/Research`.
Unity also logs the path. No personal identifiers or uploads are required.
Normal play writes no research files. Batch tests use a separate temporary folder.

- **runs.csv** has one row per finished trial. Use pair_id and trial to join
  the files. Check for one Standard and one Adaptive row before comparing.
  Run time includes the opening delay and intermissions. Damage is the raw
  incoming amount, including any excess on the killing hit.
- **waves.csv** has one row per cleared or fatal wave. Wave seconds exclude
  breaks. Death records elapsed time, not a completion time. Compare matching
  cleared waves and report survival separately. The planned roles cover the
  full wave. Spawned roles cover only the slots actually used.
- decision_style comes from the preceding wave. observed_style describes the
  current wave. Incomplete means the player died before classification.
  Missing hit distances and partial-wave confidence are blank. Pressure is
  -1 for relief, 0 for steady or baseline, and 1 for increased pressure.

## Phase 3 playstyle profile

Press `F3` and finish a wave. The first lines are live run totals. The last lines
report the **last completed wave**. A wave needs six shots or swings to qualify.
On the first qualifying wave, gun-only play gives Ranged, sword-only play gives
Melee, and comparable time using both weapons gives Balanced.

- Each attempt contributes that weapon's cooldown. The ranged share is gun time
  divided by total weapon time. With the current cooldowns, 11 shots and 5 swings
  each contribute 2.75 seconds, giving 50% ranged. This estimates use from attacks.
- After the first qualifying wave, the score retains 60% of its previous value and
  takes 40% from the new wave. A weapon becomes dominant at 70% and stays dominant
  down to 60%. Otherwise the style is Balanced.
- Confidence measures sample size. It reaches 50% at six attacks and 100% at twelve.
  A sparse wave reports insufficient data and leaves the last qualified score intact.
- Intermission activity and unfinished waves are excluded. Pressing `R` during a
  wave clears the history and discards the partial wave. A new run starts fresh.
- Edit `Assets/_Project/Data/PlaystyleSettings.asset` in the Inspector to tune
  minimum attacks, dominance, hysteresis and new-wave weight. Rebuilding the arena
  reuses this asset. No personal data is collected or transmitted.

## Adaptive waves

Play with **Adaptive** checked in `Assets/_Project/Data/AdaptiveStrategy.asset`.
Uncheck it before starting a run to play Standard mode. Both modes profile play.
Standard uses the original basic Demons and authored timing throughout.

Press **F3** to see the reason, counts and spawn interval. During intermission
the panel previews the next wave. The opening wave and waves without usable
evidence use the original settings. A reset discards the evidence before spawning.

- Ranged players face orange rushers with a 6.2 m/s chase speed.
- Melee players face blue casters that retreat inside 6 m when there is space.
  They fire straight bolts from up to 11 m away. Sidestep or use cover.
- Balanced play splits specialist slots between both roles, with odd slots going
  to rushers. The default budget is 40% rounded down, capped at four.
- Taking at least 25% of max health in damage or finishing at 35% health or less
  halves the specialist budget and lengthens the spawn interval by 10%.
  At 80% health or more with zero damage, the interval shortens by up to 10%
  without accelerating below 0.7 seconds. Recovery from relief passes through normal pace.

The original counts, simultaneous caps, intermissions and spawn safety checks
apply to every mode. For example, a clean gun-only opening wave gives three basic
Demons and two rushers in Wave 2 at 1.08 seconds per spawn.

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
  **without reloading the scene**. During active research trials the telemetry reset
  shortcut is disabled to preserve measurements.
- **Imported characters** — one Quaternius **Rogue** (player) and one Quaternius **Demon**
  (enemy) with Idle/Walk/Run, attack and Death animations, driven by generated Animator
  Controllers with root motion disabled. Player visuals are rooted at `PlayerBody` (so
  first-person hiding still works); enemy visuals at `EnemyBody`.
- **Hand attachments** — the existing gun/sword pivots are parented to the Rogue's
  `Weapon.R` grip (with bone-scale compensation); the model's own dagger is shown only while
  the sword is equipped. Weapon switching, detection, damage and telemetry are unchanged.
- **HUD** — Phase 1.5 style extended with wave/total, enemies remaining, announcements,
  intermission countdown, death panel and RunComplete stats/restart.
- **Verification** — new `Phase2Validator` (static) and `Phase2SmokeTest` (Play Mode);
  `CharacterAssetBuilder` generates the controllers/prefabs. `ArenaBuilder` preserves an
  Inspector-edited wave configuration across rebuilds and only initialises defaults when the
  array is missing/empty.

The Rogue and Demon loop `Idle`, `Walk` and `Run`. The Rogue uses `Dagger_Attack`
for Sword, `Punch` for Gun and `RecieveHit` for damage (source spelling). The Demon
uses `Weapon` and `HitReact`. Both return to locomotion after these actions.
A lethal hit selects `Death` until the next life.

---

## Phase 2.5 additions

- The central compass marks the crossing of the two stone lanes. Red standards, a pair of
  braziers and the boarded gate mark north. The side alcoves retain their blue lights.
- `ArenaBuilder` assembles the gatehouse, arcades, groves, cover and distant forest.
  `HighlandLandscape` builds two decorative meshes for the ridges and ground cover.
  The terrain shader shades the original walkable slab in world space.
- The shoulder camera checks the full offset for obstructions. The Rogue uses the
  imported dagger and a brass-banded gun with muzzle flash. `CombatFeedback` supplies
  impact particles, wind, weapon and hit sounds. Footsteps alternate between four
  variations each on grass and paving, with a quicker cadence when sprinting.
- A starry sky, cool fog and 22 fire baskets light the routes. The northeast and
  northwest corners have broken abbey arches, dead trees and leaning graves.
- The spawner tries the other alcove if its first choice lacks nearby NavMesh or is
  within five metres of the player. A blocked pair retries after 0.25 seconds.
- Zero-duration breaks advance immediately. Hits register before the run summary.
  Melee accuracy counts swings that connected, while hit totals count distinct targets per swing.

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
    Player/   PlayerMotor, ThirdPersonCamera, PlayerHealth, PlayerAnimationAdapter, CombatFeedback
    Combat/   IDamageable, WeaponBase, RangedWeapon, MeleeWeapon, WeaponSwitcher
    Enemies/  EnemyHealth, BasicEnemy, EnemySpawner, EnemyAnimationAdapter, DemonBolt
    AI/       IEnemyState, EnemyStateMachine, PatrolState, ChaseState,
              AttackState, ReturnToPatrolState
    Environment/ PrototypeSideGateSpawner (historical reference, not used)
    UI/       HUDController
    Data/     PlayerTelemetry, EnvironmentKit, WaveDefinition, IPlayerTelemetryReader,
              TelemetrySnapshot, PlaystyleSettings, PlaystyleProfile, PlaystyleProfiler,
              AdaptiveStrategy, AdaptiveWavePlan, ResearchPair
    Managers/ GameManager, WaveManager
  Editor/
    ArenaReview.cs                Render arena views and test routes, cameras and combat
    HighlandLandscape.cs          Generate scenery meshes
    ArenaBuilder.cs               Rebuilds the scene/prefabs/materials/NavMesh and wires adaptive waves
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
- **Adaptive Arena → Build Phase 2 Character Assets** — reimports the selected Rogue/Demon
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

### Phase 3 verification

Use the same `$unity` and `$project` above. Run each process to completion before
starting another. Keep the Phase 2 checks as regression tests.

```powershell
& $unity -batchmode -nographics -quit -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase3Validator.ValidateBatch `
  -logFile .\profile-validate.log
& $unity -batchmode -nographics -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.Phase3SmokeTest.RunBatch `
  -logFile .\profile-play.log
```

Look for `PHASE3_VALIDATION_PASS` and `PHASE3_SMOKE_PASS`. The validator checks
scene wiring, the reader interface, enemy isolation and synthetic wave measurements.
The Play Mode test uses the generated scene, temporary default profile tuning,
five short waves and stationary targets. Real weapons and health events drive the
counters. The test also restarts and combines four gunshots with two sword swings
to check a Balanced result. Live trials check pursuit, retreat, bolt impacts and cover.
Neither test saves changes to designer tuning or the scene.
To capture the mixed profile, omit `-nographics` from the Phase 3 smoke command and
add `-reviewDir "$env:TEMP\ArenaPhase3"`. Unity writes `profile.png` and `comparison.png` there.

### Phase 2.5 visual and combat review

Run Unity commands sequentially with the editor closed. For a full rebuild, run the
character builder first, then `AdaptiveArena.EditorTools.ArenaBuilder.BuildArenaBatch`
with the same batch flags and a separate log. Follow with the two checks above.
For the graphics review, use a graphics device and allow Play Mode to exit itself.

```powershell
& $unity -batchmode -projectPath $project `
  -executeMethod AdaptiveArena.EditorTools.ArenaReview.CaptureBatch `
  -duelPreview -reviewDir "$env:TEMP\ArenaReview" -logFile "$env:TEMP\ArenaReview.log"
```

Look for `ARENA_REVIEW_PASS`. The review renders the startup HUD on the game camera,
then five environment views. It checks navigation, stages a two-Demon encounter
and captures the exchange. It also exercises movement clips, attacks, hit reactions
and recovery before checking the rest of the temporary combat scenario.
The scene on disk retains its regular wave definitions. The review exports a WAV of
four stone steps followed by four grass steps. The optional `-duelPreview` flag adds
a silent 4.5-second MP4 staged with the two visual prefabs and their controllers.
That clip demonstrates their poses and uses scripted timing. The combat checks
above use the gameplay components.

### Paired comparison results, 2026-12-18

Both builders passed. Phase 3 passed 41 validation checks and 49 Play Mode
checks with graphics and again headless. Phase 2 passed 63 validation and
34 Play Mode checks. Scripted tests covered both trial orders, victories,
early deaths, CSV contents and restoration of normal play.

### Adaptive wave results, 2026-12-18

Both builders passed. Unity passed 40 Phase 3 validation checks and 34 Play Mode
checks with graphics enabled. The Phase 2 regression suite passed 63 validation
and 34 Play Mode checks. All 20 saved wave fields matched commit `dec97e5`.

### Earlier Phase 3 profiling results, 2026-12-18

Unity passed 31 profile validation checks and 22 Play Mode checks with graphics
and again headlessly. The existing Phase 2 checks passed 63/63 and 34/34, with zero
runtime errors reported. Both builders and the graphics review passed. See
`PROJECT_STATUS.md` §7 for the log names and §10 for the data flow.

### Phase 2.5 fortress results, 2026-12-18

The character and arena builders succeeded. Static validation passed 63/63 and the
Play Mode smoke test passed 34/34 with zero runtime errors. The graphics review passed
ten navigation routes, both camera modes, audio wiring, spawn fallback, weapon impacts,
zero-second intermissions, summary, restart and survival-clock checks. See
`PROJECT_STATUS.md` §7 for evidence and limits.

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

1. Move with WASD; sprint with Left Shift; the Rogue walk/run animations blend.
2. Equip gun (`1` or wheel) and fire (`LMB`); tracer appears and Ranged Shots increments.
3. Equip sword (`2` or wheel) and swing; the model sword appears with the equipped sword.
4. Press `V`; the camera switches to first person and back to third person on the next press.
5. Clear Wave 1; confirm the intermission countdown and announcement, then Wave 2 starts.
6. Watch Demon idle/walk/run/attack/death animations; confirm they navigate without snagging.
7. Finish all waves; confirm the RunComplete panel and restart from it.
8. Die intentionally; confirm the death screen and that `R`/Restart resets without a reload.

---

## Current scope and limitations

- Three roles share the Demon rig. Human balance evaluation remains pending.
- The HUD and summary report telemetry. Pressing `R` during combat resets those statistics.
- Wind and gameplay effects use synthesised audio. The gun still uses the Rogue's Punch clip.
- Character visuals/controllers and the scene/prefabs/materials/NavMesh are generated by
  editor builders; regenerate rather than hand-edit.
- Player death is handled in-place (no scene reload) by design.
- The Ultimate Monsters `License.txt` is mislabelled ("Ultimate Platformer Pack") but grants
  CC0; see [`THIRD_PARTY_ASSETS.md`](THIRD_PARTY_ASSETS.md).

## Next steps

Compare matched Standard and Adaptive runs on the five authored waves.
Review specialist visibility, damage and pacing with players. Use paired CSVs
to compare survival, damage and clear times.
