# Agent Instructions

## Before changing anything
- Read `PROJECT_STATUS.md` in the project root (start with §0 Handoff snapshot). It is the
  authoritative summary of the current phase, architecture, constraints, verification
  evidence and next steps.
- Also read `README.md` for setup, controls and verification commands.
- Check `git status --short` and `git branch --show-current`. Phase 2 is complete on branch
  `Phase2-Wave-System`; Phase 3 (adaptive AI using telemetry) is the next phase.

## Project rules (do not violate)
- Keep the engine baseline: Unity **2022.3.58f1**, Built-in Render Pipeline, legacy Input
  Manager, Linear colour, Force Text serialization.
- `ArenaBuilder.cs` is the source of truth for the generated scene/prefabs/materials/NavMesh;
  `CharacterAssetBuilder.cs` for character controllers/materials/visual prefabs;
  `EnvironmentAssetBuilder.cs` for the 559 environment wrappers. Edit builders and run them
  instead of hand-editing generated assets (a rebuild overwrites them).
- Preserve namespaces/folder mapping, one public class per file matching the file name, and
  private `[SerializeField]` wiring set by the builders via `SerializedObject`.
- Keep gameplay collision on the player root `CharacterController` / enemy root
  `NavMeshAgent` + `CapsuleCollider`; keep character Animator root motion disabled and
  imported character colliders stripped.
- One spawning system only (`EnemySpawner` + `WaveManager`); `WaveManager` owns run state,
  `EnemySpawner` only spawns. Never add `PrototypeSideGateSpawner` back to the scene.
- `WaveDefinition` stays a serializable class in a `WaveDefinition[]` on `WaveManager`
  (3–5 waves); do not overwrite an Inspector-authored wave config on rebuild.
- `PlayerTelemetry` is record-only during Phase 2. Phase 3 adaptation must consume it
  through a new explicit read-side interface, not by writing to it or letting old enemies
  read it directly.
- `Phase1Validator.cs` and `PlayModeSmokeTest.cs` are historical gates kept unchanged; they
  fail on Phase 2 by design. Current gate: `Phase2Validator` + `Phase2SmokeTest`.

## Verification (Windows, sequential — never run two Unity instances at once)
Use the commands in `PROJECT_STATUS.md` §7 / `README.md`. Expected markers:
`ARENA_BUILD_SUCCESS`, `CHARACTER_BUILD_SUCCESS`, `PHASE2_VALIDATION_PASS` (63/63),
`PHASE2_SMOKE_PASS` (0 runtime exceptions). Play Mode commands must omit `-quit`; the test
exits itself.

## At the end of every development phase
- Re-run the current builder → validator → smoke test and record actual results/evidence.
- Update `PROJECT_STATUS.md` (status, files, decisions, verification evidence, next steps).
- Update `README.md`, `VIVA_NOTES.md` and `THIRD_PARTY_ASSETS.md` when affected.
- Commit with a clear message; push only when the user approves.
- Report what was actually verified; do not claim human playtesting that was not performed.
