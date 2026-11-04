# MVP validation — 2026-10-19

> **Historical evidence:** Results below are for the GDD v1.1/180-second prototype. The GDD v3.3 code compiles and its scene structure was inspected, but v3.3 has not been run in Play Mode or accepted in a 2–4 client session. See `README.md` and `GDD33-IMPLEMENTATION.md` for current scope.

Implementation project: `C:\Users\tungq\HelmetHustle`, Unity 6000.6.6f1.
This is the first playable Level 1 blockout. Evidence below distinguishes executed checks from remaining acceptance work.

## Rules and persistence

`editmode-tests.json`: **14 passed / 0 failed / 0 skipped** in Unity EditMode.

Coverage includes single-holder pickup, stale revisions, capacity, possession-only scoring, duplicate categories, transferred items, early completion continuing until the deadline, exact-deadline rejection and immutable results, client departure, capture penalty, equal-rank ties, uniquely solvable locker facts, replay-safe local reward receipts after restart, and preservation of corrupt reward files.

## Scene and Solo Play Mode

| Executed check | Evidence |
|---|---|
| Zero missing scripts; ten interaction stations; one guard; UI and baked NavMesh assigned | `authoring-check.json` |
| All six item destinations reachable after the physical locker opens | `unlocked-navigation.json` |
| Real RPC flow collects helmet, three facts, opens locker, collects raincoat and mirror | `solo-rpc-smoke-paced.json` |
| Full 300-point objective state remains Playing with approximately 20 seconds left | Same paced smoke, `gameplay-complete.png` |
| Journal remains local, Time.timeScale stays 1, frames advance | `perception-and-journal.json` |
| Guard perception sees a visible player and rejects the same player behind a wall | `perception-and-journal.json` |
| Actual natural timeout publishes Results, rank 1, score 300 and saved local reward 300 | `solo-natural-timeout.json`, `results.png` |
| Fresh Solo console had zero errors and warnings | `solo-console.json` |

Solo automation used a temporary 90-second runtime config and extended protection to isolate interactions. The authored config remains 180 seconds with normal protection. Initial unpaced scripted requests hit the intended request throttle; the paced interaction scenario passed. Screenshots were inspected at 1280×720.

## Windows build

`Builds/Windows/HelmetHustle.exe` is a Windows x64 Mono Development build, D3D11. The entry scene is CampusLevel1. The prototype has its own single-entry network prefab list; scene dependencies exclude Shooter and Platformer samples. New blockout/player materials use URP Simple Lit. Other template scenes and assets remain present in the project.

See `build-result.txt` for the latest actual build verdict and `build-dependencies.json` for dependency inspection. The initial full-template build succeeded after a long shader compilation; its CLI wait timed out while Unity continued. That history is retained separately in `initial-build-result.txt` and does not describe the latest slim build.

Latest build: **Succeeded, 0 errors, 1 warning**, 10.24 seconds using the warmed build cache (`latest-build-report.json`). The remaining warning is the template TMP shader's deprecated `enable_d3d11_debug_symbols` pragma. It was not resolved by editing package/template shaders.

## Two-process networking

The repeatable local acceptance procedure is `Run-LocalNetworkSmoke.ps1`: Editor host plus the actual Windows client over 127.0.0.1. **All 9 checks passed**, recorded in `network-smoke.json`:

1. Two players connect, share deadline/weather, and the remote client has no server Model.
2. Windows client picks up helmet; host confirms ownership while its own private inventory stays empty.
3. Held rear theft transfers helmet to host; victim progress is reversed.
4. Leaving range cancels an in-progress mirror theft.
5. Client shutdown returns its currently held mirror, preserves helmet already transferred to host, preserves deadline and keeps phase Playing.
6. Calling the capture adapter returns inventory and applies a penalty without ending the round.
7. Simulated exact-deadline validation resolves the Model outside Update and the final replicated phase still publishes. This check simulates the clock boundary; the earlier Solo timeout used real elapsed time.
8. Leaving reloads the clean menu with exactly one director and one NetworkManager.
9. A new Solo round starts after the previous match is left.

The guard was temporarily disabled/moved only in the running test session to isolate the theft scenarios. The remote process was headless: this verifies standalone networking and rules, not standalone rendering or input on a second device. No test scene mutations were saved.

`network-console.json` records zero Editor errors and one current CoreStats initialization warning. The buffered warning occurred while the template stats list was initially empty; it did not prevent these acceptance checks. The final Windows client log has no Exception, Error or failed-agent entries; Unity's unrelated remote configuration endpoint was unreachable. No internet multiplayer success is claimed.

The script uses a Development-only Pipeline inspector bound to loopback to drive the standalone client. It reads the local connection descriptor internally and does not print its authentication token. The current QA executable includes that inspector. The project setting was turned off again after QA for future builds, and local descriptors were excluded in `ignore.conf`. Distribution requires a separate build without runtime inspection.

The first standalone attempts found a template/NGO compatibility conflict: GameNetworkManager hides the base private Awake, so NGO's contextual logger is never initialized in the Player. Editor OnValidate had masked this during Solo tests. The new scene now uses the standard NetworkManager; original template code remains unchanged. Its transport was explicitly rebound after the component replacement. The guard agent is authored disabled to avoid attempting NavMesh initialization before scene surfaces are registered; network spawn enables it on the server only. Test-harness setup also required waiting through domain reload, selecting the runtime directory rather than its descriptor file, and including custom asmdef references in runtime eval.

## Final guard and rainy presentation check

`guard-capture-and-rain.json` and `gameplay-rain.png`: in Solo with normal authored settings, the live guard was warped near a visible player in the restricted area. Its actual perception/FSM triggered capture without directly calling Capture from the test. The player returned within 0.08m of spawn, a penalty timestamp was set, and phase remained Playing. The guard agent was on the baked NavMesh. Rain was explicitly selected for this presentation check: 1170 live particles, fog, playing ambience and a valid generated rain clip were observed; the screenshot was visually inspected. Random host selection and two-process weather replication were checked separately.

`final-editor-state.json`: Editor stopped, CampusLevel1 open and clean, player name restored to Player. Runtime inspection is off in project settings. Temporary screenshot assets were removed through AssetDatabase after verifying their copies under Docs/MVP.

## Limits of these results

- Local processes on one machine do not establish internet connectivity, four-device load, latency tolerance or ranked fairness. Online create/join by code still needs configured Unity service access and a separate internet test.
- NavMesh reachability and line-of-sight checks do not establish balanced patrol/chase/search behavior. Human playtests and tuning remain necessary.
- The template retains owner-authoritative movement. Host-validated interactions are not a movement anti-cheat guarantee.
- Rewards are local prototype receipts, not a trusted account economy. Host migration, mid-round reconnect, full crouch, free-text/LLM dialogue, final art/audio and target-device performance acceptance remain outside this slice.

## Preservation

`baseline.json` hashes pre-existing project files; `baseline-diff.json` lists changed originals. There are no intentional edits to original template C# files, scenes or prefabs. Unity has serialized its default network registry, render settings, TMP font data, build/player/service/version-control settings and package lock/configuration while setting up and building the project. Existing GUIDs are preserved. Original matching TMP font copies are retained under `template-reference`; they are not blindly restored over Unity upgrades.

Final hash audit (`preservation-check.json`): 2187 baseline files, 0 missing, 12 changed configuration/asset files, 0 changed original C#/scene/prefab files and 0 changed original .meta files. `ignore.conf` additionally excludes local QA descriptors. `final-authoring-check.json` confirms the saved scene has 0 missing scripts, all network references assigned, the authored 180-second round, and runtime inspection disabled. Final guard/rain Play Mode console has 0 errors and 0 warnings (`final-play-console.json`).
