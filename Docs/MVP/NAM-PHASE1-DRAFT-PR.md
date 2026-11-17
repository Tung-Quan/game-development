# Nam Phase 1 — Draft PR package (updated 2026-11-10)

Authorized delivery follow-up: see the final section below. This document is finalized before the authorized commit/push/PR operations; their actual results are reported in the PR and execution response. Earlier no-execution statements describe the previous preparation. Synthetic host fixtures do not count as real-client assertions.

## Scope and evidence

Branch `feature/nam-phase1-gameplay-physics`, base `d845996`. Preserve the existing implementation. No commit, staging, push, PR creation or merge was performed.

- Current Unity 6000.6.6f1: compilation PASS; full unfiltered EditMode 38/38 PASS (0.20 s), full unfiltered PlayMode 20/20 PASS (266.03 s), no failures/skips. One PlayMode PASS diagnoses the unresolved dual-stamina issue. The previous 27/9 baseline remains historical in NAM-PHASE1-UNITY-RESULTS.json.
- Previous Windows Development QA build (historical baseline; see delivery rebuild below): succeeded, 0 errors, 5 warnings, 292.664487 seconds. Output is `%TEMP%/HelmetHustle-Nam-Multiplayer/HelmetHustle.exe`.
- Editor host plus separate Windows Player used existing UnityTransport at 127.0.0.1:7777. Fourteen scripted assertions passed across resumed scenarios. See NAM-PHASE1-MULTIPLAYER-RESULTS.json for snapshots and limits.
- This is same-machine loopback acceptance with scripted movement, input and setup. Two-device LAN, Relay, real WASD, client rendering and natural NPC chase/capture remain manual.
- Temporary QA scripts and build-generated PerformanceTest Resources were removed. The standalone QA binary retains its opt-in local file probe. Running without `--nam-qa-dir` leaves that probe inactive. It is a QA Development build.

## Configuration request — Quân

Please review these asset values against the final GDD, without bundling unrelated balance changes:

| Field | Current asset | GDD | Affected acceptance |
|---|---:|---:|---|
| stealRange | 1.5 m | 1.2 m | Start/range cancellation, boundary 1.19/1.21 m, facing and LOS |
| stealSeconds | 1.2 s | 2.5 s | Success timing, release cancellation, continuous 0.4 s observation, progress/heartbeat |
| guardViewRange | 12 m | 11 m | Guard sees suspicious Hold-E; compare visible at 10.9/11.1 m |
| guardChaseSpeed | 4 m/s | 3.6 m/s | Natural NPC chase and capture acceptance |
| escapeSeconds | 4 s | 3 s | Escape behavior around theft/interaction |

Source: `Assets/HelmetHustle/Settings/MvpRoundConfig.asset`, theft at lines 57-58 and guard values at 64/69/71. GDD source is `Docs/GDD/Helmet_Hustle_Campus_Chaos_GDD_Final.docx`, PvP theft and NPC parameter tables. The plan also records guard values in `Docs/GDD/IMPLEMENTATION-PLAN.md`, section 1.

The 0.4/8/12/3 s theft values already match the asset. No authoritative spawn-protection duration was located in the GDD, so the asset's 3 s is not classified as a mismatch. All gameplay config values remain unchanged. After an approved correction, rebuild the Player so both peers use matching config, then repeat PvP tests. PvP is not fully GDD compliant on the current binary.

## Scene request — Huy

`CampusLevel1.unity` has eight active root-level slippery areas. Each pair has identical unit scale, identity rotation, BoxCollider center (0,1,0), size (6,2,10), ID and location. They are exactly overlapping duplicate volumes.

| areaId | Position | Pair of GameObject fileIDs | World AABB |
|---|---|---|---|
| 0 | (0,0,-8) | 271643124 / 580349796 | x[-3,3], y[0,2], z[-13,-3] |
| 1 | (0,0,4) | 194093481 / 1577481863 | x[-3,3], y[0,2], z[-1,9] |
| 2 | (0,0,17) | 1000921435 / 2131963381 | x[-3,3], y[0,2], z[12,22] |
| 3 | (0,0,-24) | 446677315 / 574702477 | x[-3,3], y[0,2], z[-29,-19] |

Please retain one intended object from each pair, preserving the four IDs and bounds, and check references before removal. Recheck walking/sprinting and exit/re-entry after the scene change. `AgentScripts/BkParkingArt.cs` creates these roots on each ServiceStations pass outside the art subtree it removes; repeated authoring is a likely cause. Make this portion of authoring idempotent in Huy's scope. The current Nam logic collapses matching IDs. This PR does not edit the scene.

## Technical review

- Host serializes world pickup/theft/Deposit mutations. World location, current holder, victim inventory and capacity are checked at transfer. Scripted host and remote-client theft each moved one carried item without duplication in the observed scenarios.
- Lockpick is paid at unlock once per attempt. The persistent open lock is checked when resuming. Wrench availability and world item/capacity are checked before completion consumes a Wrench. Existing single-host regressions passed.
- Slip occupancy is recorded before eligibility/roll. Failed/ineligible entries cannot be rerolled by repeated requests. SlipRpc cannot request any evaluation. Actual remote speed sampling still requires real WASD/latency testing.
- Alarm/impact flags reset per round, clang state belongs to the item and survives return-to-world during the same round. The sound regressions passed in Unity; round-reset flags passed in the single-host fixture.
- Server-bound RPCs use SenderClientId. Range/LOS, phase, stun, queue protection, capacity and cooldown checks remain on the host. Owner-authoritative transforms are still an existing trust boundary.
- The historical loopback spotted retry had a facing constraint, and same-victim success retries were masked by immunity. New host fixtures independently prove each expiry guard before/at/after its boundary and timer creation at8/12/3 s. This does not prove the same behavior under human camera input/network jitter.
- No proven new ownership/duplicate-tool/RPC-authority defect was found in the inspected paths. Broad anti-cheat, fuzzing and multi-device race coverage are not established.

## Exact manual acceptance

1. Editor: open CampusLevel1, Play, choose Host local room (not Solo). Use a distinct host name. Start the separate QA EXE without automation flags and choose Join IP `127.0.0.1`. Both must register before the host starts the round. For a second device, copy the whole build folder and use the host's LAN IPv4 address with UDP port 7777 reachable.
2. Move each player with WASD and mouse separately. Observe the other peer; record both screens, positions and names. Check that each controls only its own player. This verifies input and rendering beyond scripted transform replication.
3. On the remote client, hold E on an outside coat for 8 s. Verify progress survives ACK, one item enters the private bag, the object disappears on both peers, and the host's own bag remains empty. Repeat early release, range/LOS loss, and trunk unlock/resume with tools from Shop.
4. After Quân's approved config change and a matching rebuild, use Runner for PvP. Confirm start succeeds from rear at <=1.2 m and fails from front or at 1.21 m. Record successful transfer at 2.5 s, with exactly one carried item changing owner. Deposited loot must be unavailable to theft.
5. During theft, victim faces thief for ~0.2 s then looks away: attempt should continue, provided range/LOS/thief-facing remain valid. Repeat with >=0.4 s continuous observation: cancel, no transfer. A short observation must not itself cancel under the GDD. Release E or break range/LOS in separate cases and verify cancellation.
6. Record success/spotted times. Check the same-victim spotted lock for 3 s, success thief cooldown for 8 s and victim immunity for 12 s. With only two players the 12 s immunity masks the same-pair 8 s check; inspect host cooldown timestamps with the debugger or use a third eligible target to isolate the thief cooldown. Do not claim that one rejection proves all three timers.
7. Queue a player with depositable loot, attempt theft/capture during the queue, then leave the marked radius. Protection and place must be lost on exit. Complete Deposit and compare secured score and inventory on both peers.
8. In a Rainy round, walk into an area, hold Shift while stationary, sprint inside after a walking entry, stay inside, leave and sprint back in. Walking/standing must not slip; each eligible entry gets at most one 10% roll. Record enough entries to observe a slip, then verify ~1.2 s movement interruption and one loud suspicious event. Repeat Sunny as a negative control. Failure to slip in a few entries is not evidence of a bug at 10% chance.
9. With natural guards enabled, perform suspicious Hold-E within perception range and continue in Danger Zone until capture. Verify carried loot/tools are confiscated on host/client, deposited loot survives, the player spends 4 s in the guard room and returns to spawn. The automation only called Capture directly.
10. Let an unmodified 200-second two-player round finish. Both peers must show the same Results. Start the next round and compare empty bags, tools, deposits, regenerated loot, event flags, queue/action state, stun/sprint state and theft cooldown behavior. Record stale state if found. The new two-process reset check used a live-memory accelerated deadline.
11. Repeat the essential scenarios on two devices over LAN and then Relay; include delay/jitter and disconnect during a hold. Current loopback evidence does not cover either environment.

## Recommended staging allowlist

Stage these exact feature paths after reviewing their diff. No staging has been performed:

- Assets/HelmetHustle/Domain/Gdd33RoundModel.cs
- Assets/HelmetHustle/Domain/GameplayAttempts.cs
- Assets/HelmetHustle/Domain/GameplayAttempts.cs.meta
- Assets/HelmetHustle/Runtime/HustlePlayer.cs
- Assets/HelmetHustle/Runtime/HustleMatch.Interaction.cs
- Assets/HelmetHustle/Runtime/HustleMatch.Movement.cs
- Assets/HelmetHustle/Runtime/HustleMatch.Theft.cs
- Assets/HelmetHustle/Tests/Editor/GameplayAttemptsTests.cs
- Assets/HelmetHustle/Tests/Editor/GameplayAttemptsTests.cs.meta
- Assets/HelmetHustle/Tests/Editor/LootInventoryTests.cs
- Assets/HelmetHustle/Tests/Editor/LootInventoryTests.cs.meta
- Assets/HelmetHustle/Tests/PlayMode.meta
- Assets/HelmetHustle/Tests/PlayMode/HeldInteractionTests.cs
- Assets/HelmetHustle/Tests/PlayMode/HeldInteractionTests.cs.meta
- Assets/HelmetHustle/Tests/PlayMode/HelmetHustle.PlayModeTests.asmdef
- Assets/HelmetHustle/Tests/PlayMode/HelmetHustle.PlayModeTests.asmdef.meta
- Docs/MVP/NAM-PHASE1-VALIDATION.md
- Docs/MVP/NAM-PHASE1-UNITY-RESULTS.json
- Docs/MVP/NAM-PHASE1-MULTIPLAYER-RESULTS.json
- Docs/MVP/NAM-PHASE1-DRAFT-PR.md
- Docs/MVP/NAM-PHASE1-FINAL-STATUS.md

Exclude `Assets/Core/Settings/UniversalRenderPipelineGlobalSettings.asset`: its existing +1/-20 diff predates Nam's changes. Exclude Library/, Logs/, UserSettings/, generated csproj/slnx, temporary probes, build outputs and generated PerformanceTest Resources. Do not use `git add .` for this working tree.

## Suggested commit

`fix(gameplay): complete Nam Phase 1 interaction and theft safeguards`

## Draft PR title

`Nam Phase 1: Hold-E, slip, theft and event timing`

## Draft PR description

Hold-E bị hủy ngay khi nhận ACK của host; PvP buộc victim luôn quay lưng nên không cho đủ cửa sổ quan sát 0.4 s. Thay đổi giữ input hold độc lập với khóa movement, kiểm tra phía sau lúc bắt đầu theft, tiếp tục kiểm tra distance/LOS/protection/capacity/ownership trên host.

Slip dùng host movement sampling và entry tracking để dedup volume, không reroll khi đứng bên trong hoặc spam RPC. Event claims giữ alarm/impact/clang một lần, đúng milestone, reset mỗi round. Giữ kiến trúc partial và các file team-owned.

Bổ sung test registry ownership hai chiều, capacity10/10/13, tool slots/speed, replacement/capture/reset; host theft geometry, random selection, hold gate2.5 s, transfer đúng một item, observation và độc lập các timer8/12/3; slip speed/re-entry và diagnostic hai stamina source. Theft tests dùng config clone1.2m/2.5s trong RAM; không thay asset. Validation: compilation PASS, EditMode38/38, PlayMode20/20, failed0/skipped0; xem FINAL-STATUS và UNITY-RESULTS; baseline hai process là14 assertions PASS được ghi từ lần trước, không chạy lại hoặc cộng test server giả lập vào multiplayer.

Known limits: config thật vẫn1.5m/1.2s, nên PvP shipped config chưa GDD-compliant. Core và HH đều gate/consume stamina; diagnostic đã tái hiện HH100 nhưng Core0 chặn sprint, cần Trúc thêm policy/opt-out. Cần human input, release trước ACK dưới latency, WASD slip, camera/cooldown hai peer, NPC chase tự nhiên, LAN/Relay và >=3 rounds trên4 máy. Probe pickup timeout cũ chưa kết luận nguyên nhân. Rear-position persistence và drop chance chưa đủ rõ trong GDD, giữ behavior hiện tại.

Không thay scene/config/URP/Core hoặc nâng dependency; QA probe/binary/cache bị loại. Step0 đã technical review nhưng chưa có bằng chứng Nam+Quân approve. PR để Draft cho đến khi các acceptance/dependency này được xử lý.

## Reviewer checklist

- [ ] Quân: approve theft 1.2 m / 2.5 s and matching client rebuild; review guard parameter mismatches separately.
- [ ] Quân: review Domain event flags and tool/inventory integration; repeat protection and cooldown boundary cases.
- [ ] Trúc: resolve Core/HH dual stamina through an explicit Core sprint-budget policy (see VALIDATION); preserve movement/camera/life-state/jump. Rerun sprint/slip and all regressions.
- [ ] Trúc: review RPC sender/authority checks, host slip sampling and legacy SlipRpc no-op; repeat remote-client tests with matching config.
- [ ] Trúc: run two-device LAN/Relay and disconnect/reset acceptance; verify no stale transient state between rounds.
- [ ] Huy: remove or justify the four exact-overlap slippery duplicates and repair their authoring lifecycle.
- [ ] Huy: verify remote world visuals, actual input, audio cues and natural NPC capture.
- [ ] Nam + Quân: record Step0 refactor review sign-off; resolve rear-persistence wording and unspecified slip drop probability without silently rewriting gameplay.
- [ ] Nam: execute human-input/latency checklist, keep old failing probes visible, attach evidence, exclude URP/cache/probe files.

## Readiness

Ready for Draft PR preparation and team review. Opening the PR requires the user's explicit approval. Normal acceptance/merge remain blocked by config compliance and the manual/network cases above.

## Authorized delivery commands — exact 21-file scope

Run from F:/game-development. Review the 21-file allowlist above; do not use git add . .

```powershell
git add -- Assets/HelmetHustle/Domain/Gdd33RoundModel.cs Assets/HelmetHustle/Domain/GameplayAttempts.cs Assets/HelmetHustle/Domain/GameplayAttempts.cs.meta Assets/HelmetHustle/Runtime/HustlePlayer.cs Assets/HelmetHustle/Runtime/HustleMatch.Interaction.cs Assets/HelmetHustle/Runtime/HustleMatch.Movement.cs Assets/HelmetHustle/Runtime/HustleMatch.Theft.cs Assets/HelmetHustle/Tests/Editor/GameplayAttemptsTests.cs Assets/HelmetHustle/Tests/Editor/GameplayAttemptsTests.cs.meta Assets/HelmetHustle/Tests/Editor/LootInventoryTests.cs Assets/HelmetHustle/Tests/Editor/LootInventoryTests.cs.meta Assets/HelmetHustle/Tests/PlayMode.meta Assets/HelmetHustle/Tests/PlayMode/HeldInteractionTests.cs Assets/HelmetHustle/Tests/PlayMode/HeldInteractionTests.cs.meta Assets/HelmetHustle/Tests/PlayMode/HelmetHustle.PlayModeTests.asmdef Assets/HelmetHustle/Tests/PlayMode/HelmetHustle.PlayModeTests.asmdef.meta Docs/MVP/NAM-PHASE1-VALIDATION.md Docs/MVP/NAM-PHASE1-UNITY-RESULTS.json Docs/MVP/NAM-PHASE1-MULTIPLAYER-RESULTS.json Docs/MVP/NAM-PHASE1-DRAFT-PR.md Docs/MVP/NAM-PHASE1-FINAL-STATUS.md
git diff --cached --check
git diff --cached --stat
git commit -m "fix(gameplay): complete Nam Phase 1 interaction and theft safeguards"
git push -u origin feature/nam-phase1-gameplay-physics
```

Draft PR title/body/reviewer checklist are prepared above. No PR creation command was executed. The unrelated URP +1/-20 change remains outside this scope. Ignored outputs inspected: Library/, Temp/, Logs/, UserSettings/, .vscode/, generated csproj and game-development.slnx. Do not force-add them or include the external Windows build.

## Authorized delivery audit — current PR addendum

The final user task authorizes commit/push/PR and conditional merge. The earlier PR body remains useful background; include this addendum in the submitted body. Verified base is origin/main d845996 with no teammate divergence. The 21-file allowlist is unchanged.

Confirmed feature defect: HH.Update could re-enable motor sprint after Core rejected it with Core stamina0/HH100. The extended existing diagnostic failed before the fix. Minimal Nam-owned fix requires CoreStats stamina>=1 before requesting/setting sprint. Held Shift still works when both budgets permit it; HH lock remains effective. CorePlayerManager and HH TickStamina are otherwise identical to main and predate this feature. The shared two-budget bug remains OPEN; the diagnostic was neither deleted nor weakened.

New Windows Development QA build: Succeeded,0 errors/4 warnings,41.4921479 s. Editor host + separate Windows client executed7 new assertions PASS: connection, remote Core-zero rejection, both budgets permitting sprint, independent replicated movement, HH-lock rejection, remote one-item pickup and host world availability. Previous14 assertions were NOT rerun. Headless localhost uses virtual input and controlled stat setup; pickup required one probe retry. No human/jitter/Rainy slip acceptance is claimed. Temporary probe source/metas were removed before final full regression; build/cache files are excluded.

Final full regression results are recorded in UNITY-RESULTS.deliveryAudit20261110; new multiplayer evidence is MULTIPLAYER-RESULTS.deliveryFocused20261110. The diagnostic still reproduces the unresolved separate budgets. Quân's5 serialized config mismatches and Huy's4 exact-overlap volume pairs remain unchanged. See VALIDATION for the baseline comparison, pre-fix failure, minimum fix and owner handoffs.

Keep the PR Draft unless all merge gates can be established. Green tests/no conflicts do not prove human sprint/slip safety under latency. Trúc must review the shared stamina policy/host sampling; Nam must complete real-input acceptance; Quân/Huy review their assets. No protection bypass or automatic merge while these gates remain unresolved. GitHub protection/CI/review/target status is checked after push and reported separately.
