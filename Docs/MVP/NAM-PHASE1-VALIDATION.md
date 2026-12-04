# Nam Phase 1 gameplay validation — 2026-11-09

> **Delivery follow-up 2026-11-10:** xem mục “Delivery audit, regression and merge gates” cuối file; mục đó cập nhật production fix và lần QA mới. Các mục trước giữ làm lịch sử.

> **2026-11-10 — bản cập nhật cuối:** xem mục “Final execution — 2026-11-10” cuối file. Các phần trước là lịch sử thực thi, không phải trạng thái hiện tại. Nguồn luật là `Docs/GDD/Helmet_Hustle_Campus_Chaos_GDD_Final.docx`.

> Current follow-up: Unity licensing is now valid. Unity compilation succeeded, 27/27 EditMode tests passed, and 9 distinct PlayMode tests passed across a 7-test suite plus two targeted runs. See the follow-up section below and `NAM-PHASE1-UNITY-RESULTS.json`. The earlier license-blocked attempts remain as history.


Branch: `feature/nam-phase1-gameplay-physics`. Base: `d845996e1c40d579816fefbdf1897f8dc1cfff4f` (origin/main at start).

## Executed checks

- Found Unity 6000.6.6f1 at `C:/Program Files/Unity 6000.6.6f1/Editor/Unity.exe`, matching ProjectVersion.txt.
- Initial project compilation attempt, Unity EditMode run and Unity PlayMode run all exited 198: `No valid Unity Editor license found. Please activate your license.` This happened before package resolution and C# compilation. No Unity test result XML was produced.
- Compiled the Domain source and all Editor NUnit test sources using the installed Unity Mono/Roslyn compiler and bundled NUnit framework. A temporary reflection runner invoked each `[Test]` method with its `[SetUp]`/`[TearDown]` methods: **27 passed, 0 failed**, including **12 new GameplayAttemptsTests**. This covers C# rule behavior outside Unity. It does not exercise Unity physics, RPC code generation, frame ordering, networking or Play Mode.
- Parsed all 29 HelmetHustle C# files with the installed Roslyn parser: 0 syntax errors. Full Unity assembly/API compilation remains blocked by licensing.
- `git diff --check` passed.

Temporary runner, executable and logs are in `%TEMP%/HelmetHustle-Nam-Phase1/`. Initial compilation log is `%TEMP%/HelmetHustle-initial-compile.log`.

## Implementation

1. Hold-E: input eligibility is independent of movement lock. Host ACK no longer cancels the pending hold. Heartbeats continue while E is held. Victim selection remains stable during theft. Host cancels world interactions when the actor joins Deposit protection, becomes stunned, loses reach/LOS, or stops sending heartbeats. Ownership/capacity are checked before completion consumes a Wrench.
2. Slip: host samples area occupancy from each network player's Update. Duplicate IDs collapse to one logical area. Entry is consumed even when weather, sprint or motion is ineligible. Measured horizontal speed must exceed the loaded walking speed, as well as ServerSprinting being true. Failed rolls cannot be repeated while inside. Legacy SlipRpc cannot evaluate any roll. Successful slip stops sprint/actions, applies configured stun and emits one loud event. Host transform sampling and latency behavior require real host/client validation.
3. Theft: rear position is required at initiation. Range, LOS, thief facing, phase, capacity, ownership, protections and cooldowns remain continuously checked. Victim-facing is checked through a continuous observation timer, reset when observation breaks. Success atomically transfers the selected carried item. Existing cooldown values are retained.
4. Events: preassigned randomness is retained. Alarm and impact have one-shot Domain claims. Impact is consumed at the unlock milestone, not when the attempt starts, allowing cancellation before the milestone without losing the assigned event. Mirror clang has a persistent per-item claim, emitted once at valid tamper start instead of at both start and completion. Flags reset with the next round. An attempt that triggers an alarm suppresses its normal impact/clang. No outside-raincoat sound was added. Guard Hear/Investigate and sound playback are unchanged.

## Review requests

### Quân — config

`Assets/HelmetHustle/Settings/MvpRoundConfig.asset` still stores `stealRange: 1.5` and `stealSeconds: 1.2`. Task/GDD require 1.2 m and 2.5 s. Please review and set these values before accepting Gate 3. Other theft values already store 0.4 / 8 / 12 / 3 seconds. Slip stores 10% and 1.2 seconds. This change does not edit the configuration asset.

### Huy — scene

The saved scene has two active objects for each slippery ID 0, 1, 2, 3. Please retain one intended volume per logical area, or assign distinct IDs to genuinely distinct regions. Retain intended bounds, rebake only if geometry changes, then verify entry detection. This implementation groups matching IDs and does not modify CampusLevel1.unity.

### Trúc — integration

Review the host slip sampling call in HustlePlayer.Update and retention of the existing SlipRpc as a compatibility no-op. No shared HustleMatch core, NetworkVariables, sync, round or Update ordering file was edited. Domain one-shot event claims are shared with Quân's systems and need integration review.

## Unity automation after license activation

Use the installed Editor, with no package upgrades:

```powershell
$editor = 'C:/Program Files/Unity 6000.6.6f1/Editor/Unity.exe'
& $editor -batchmode -nographics -projectPath F:/game-development -runTests -testPlatform EditMode -testResults "$env:TEMP/HelmetHustle-Nam-Phase1/EditMode.xml" -logFile "$env:TEMP/HelmetHustle-Nam-Phase1/EditMode.log"
& $editor -batchmode -nographics -projectPath F:/game-development -runTests -testPlatform PlayMode -testResults "$env:TEMP/HelmetHustle-Nam-Phase1/PlayMode.xml" -logFile "$env:TEMP/HelmetHustle-Nam-Phase1/PlayMode.log"
```

The two new PlayMode tests load the real CampusLevel1 scene and start a host. They seed the selected target/held input to isolate ACK handling, then use the real RPC, player Update and heartbeat. Guards are paused in memory to isolate the regression. Tests cover an outside raincoat completing after ACK and an opened helmet trunk resuming without another Lockpick. These tests have not run due to the license failure.

## Manual acceptance still required

Use a local host room for role selection, then a second client. Repeat networking checks over LAN and Relay after config review. Do not save runtime test alterations to the scene/config.

| Gate | Procedure | Expected |
|---|---|---|
| Hold-E | Buy tools. Hold E on empty/coat/helmet trunks, outside coat and mirror | Base durations 7.5 / 8 / 11 / 8 / 11 seconds. Each completed loot item has exactly one owner |
| Cancel/resume | Release before 7.5 s; retry. Release after unlock before pickup; retry | Early release consumes no Lockpick. Unlock consumes exactly one. Open lock survives cancellation and resume uses no additional Lockpick |
| Technician | Select Technician before round. Repeat all timed interactions | All stages use x0.8, including 6 s unlock and 8.8 s total helmet interaction |
| Interruption | Leave range, introduce a LOS obstacle, open a modal, let a guard capture, or expire the round during a hold | Action ends safely, station becomes usable, no late transfer/tool double charge |
| Slip | In Rainy, walk/stand/hold Shift stationary in a volume; sprint into it repeatedly | Only actual sprint entries can roll 10%. Staying inside does not roll again; leaving/re-entering permits another evaluation. A successful slip interrupts for ~1.2 s and emits one loud event |
| Slip request abuse | Send repeated SlipRpc calls while inside and outside; test duplicated volume IDs | RPC spam produces no roll. Duplicate matching IDs produce at most one entry evaluation. Sunny never slips |
| Theft | Begin from rear within 1.2 m and hold 2.5 s; victim turns to face thief for <0.4 s, then for >0.4 s | Brief glance does not instantly cancel. Continuous observation cancels and applies 3 s pair cooldown. Successful theft transfers one carried item, with 8 s thief cooldown / 12 s victim immunity |
| Theft rejection | Release E, leave range, block LOS, fill thief bag, queue either player at Deposit, capture, or have two thieves target one item | Reject/cancel as applicable. Deposited loot cannot be stolen. No item is duplicated or lost |
| Events | Observe/breakpoint EmitSound at assigned alarm bikes, impact trunks and clang mirrors; cancel/resume and revisit after capture | Alarm is loud on first valid tamper only. Impact is normal at unlock only. Clang is normal once per mirror. No double normal event on an alarm-triggering attempt, no outside-coat event. Guard in hearing range enters Investigate rather than directly Chase |
| Integration | Buy tools, collect/deposit, capture, finish 200 s, advance round; repeat with two clients | Inventory/tools, queue protection, deposited score, timer, new-round event flags and owner synchronization remain consistent |

No Unity PlayMode, multiplayer, physics, audio playback or complete-round acceptance has been demonstrated for this change. Gate 3 also awaits the config review above.


## Follow-up — actual Unity execution after license activation

### Environment and compilation

- Used the already-open Unity 6000.6.6f1 Editor for this project through its installed Pipeline endpoint. Unity Personal entitlement was resolved successfully. No second Editor was opened against the locked project.
- Package resolution completed. Registered package versions remain NGO 2.13.3, Input System 1.20.0, URP 17.6.0, Multiplayer Services 2.3.3 and Test Framework 1.8.0.
- Final `recompile_status`: completed, failed=false, compilationFailed=false, errors=[]. Runtime and test assemblies compiled in Unity, including NGO-generated RPC code.
- Editor was left stopped and not compiling.

### Executed results

| Unity run | Total | Passed | Failed | Skipped | Duration |
|---|---:|---:|---:|---:|---:|
| EditMode — HelmetHustle.Tests | 27 | 27 | 0 | 0 | 0.58 s |
| PlayMode — main integration suite | 7 | 7 | 0 | 0 | 238.75 s |
| PlayMode — mirror clang targeted regression | 1 | 1 | 0 | 0 | 13.09 s |
| PlayMode — trunk impact targeted regression | 1 | 1 | 0 | 0 | 9.48 s |

Nine distinct PlayMode tests passed across those three runs. The final two methods were added after the seven-test suite and executed individually. Results and the first two failures are preserved in `NAM-PHASE1-UNITY-RESULTS.json`.

Verified in the single-host Unity test fixture:

- Host ACK preserves Hold-E and heartbeat until an outside raincoat is collected.
- Early release leaves a trunk locked and does not consume its Lockpick.
- Unlock followed by release/resume preserves the open lock and consumes no second Lockpick.
- Technician helmet duration is 8.8 s with unlock at 6 s, verified with timing windows.
- Host slip evaluation rejects Sunny and walking entry, applies the configured 1.2 s stun on a forced-success Rainy sprint sample, rejects repeated SlipRpc requests and does not reroll while remaining inside after stun. The test seeds Unity Random to select a successful sample without changing the configured 10% chance. Position changes are supplied by the fixture rather than human movement.
- Alarm tamper enters a nearby guard's Investigate state and does not replay on cancel/resume.
- Assigned mirror clang enters Investigate once, remains consumed across cancel/resume and is not emitted again at collection completion. Wrench consumption is checked.
- Assigned trunk impact is not consumed by early cancellation, waits for unlock and then enters a nearby guard's Investigate state.
- Natural-round integration (200.5697175 s test duration) executes Shop purchase, inventory setup, protected Deposit, rejection of Capture in queue, Deposit scoring, Capture outside queue, carried-loot/tool loss, preservation of deposited score, return to spawn, the real 200-second timeout, Results publication, and start/reset of round 2. Loot is directly seeded into inventory to isolate the Shop/Deposit/Capture integration; separate Hold-E tests exercise collection.
- EditMode covers observation timing/reset, competing transfers, Deposit protection, full thief inventory, one-shot event flags, exact 24 alarms/6 per cluster (raised from the GDD's 12/3 after playtesting) and new-round event reset.

### Failures investigated and fixed

1. The initial two PlayMode regressions failed with `E=False` and `Interaction cancelled`. Host Begin had accepted the action. Synthetic keyboard events were subject to Editor/Game View input routing. The fixture now supplies a dedicated virtual Keyboard, feeds held state each input update, and temporarily changes input routing in memory with restoration during teardown.
2. A cloned-InputSettings approach produced `MissingReferenceException` in the next test's SetUp. It was removed. The fixture now restores the original routing enum values without destroying the global InputSettings object.
3. Adding the Results assertion exposed CS0012 for FixedString4096Bytes. Added the required Unity.Collections reference to the PlayMode test asmdef. Final compilation succeeds.

This follow-up changes the PlayMode test source, its asmdef, this validation record and the results JSON. The previous Nam gameplay implementation is preserved.

### Asset preservation

- `Assets/Core/Settings/UniversalRenderPipelineGlobalSettings.asset` already had an uncommitted change when this follow-up began. It remains untouched and needs separate team review; it is outside Nam's proposed change.
- TMP dynamically populated `Assets/HelmetHustle/Art/BKParking/Fonts/BK Vietnamese.asset` during testing. It was clean at entry. Only that test-generated delta was restored to its entry content after tests finished.
- Test Runner temporary scene assets were cleaned by the runner. No team scene, gameplay config, package manifest or project setting has a new diff from this follow-up.

### Remaining acceptance and PR readiness

- Quân must review the existing config discrepancy: theft asset is 1.5 m / 1.2 s; GDD/task require 1.2 m / 2.5 s. The config asset has not been edited.
- Run two real processes/devices over LAN and Relay. Verify theft initiation from rear, victim turning with <0.4 s versus >=0.4 s continuous observation, 8 s thief cooldown, 12 s victim immunity, 3 s pair cooldown, release/range/LOS cancellation, protection, capacity, competing thieves and private inventory replication.
- Test real WASD sprint/standing/entry/re-entry under client transform latency. Host slip fixture tests do not establish remote movement fairness or probability calibration.
- Huy should review duplicate slippery IDs 0-3 in the scene. Host logic deduplicates them as logical areas; authored geometry is unchanged.
- Guards are paused in the fixture except for explicit sound-to-Investigate assertions. Natural chase/capture behavior needs a human/NPC playtest; Capture integration here invokes the adapter.
- The natural timeout check covers one round and reset into round 2, not a complete first-to-three multiplayer match.
- Draft PR is ready for team review of Nam's implementation and tests. Merge readiness awaits the theft config review and real host/client acceptance. Exclude the pre-existing URP asset change from Nam's PR.


## Multiplayer acceptance and Draft PR preparation — 2026-11-09

A temporary Windows Development Player was built outside the repository, then connected to one batchmode Unity Editor host using the existing direct UnityTransport path at 127.0.0.1:7777. Build result: Succeeded, 0 errors, 5 warnings, 292.664487 s. The source project was never opened by two Editors simultaneously.

Fourteen scripted assertions passed across resumed scenarios. Remote collection, host and remote theft, ownership, queue-protected capture rejection, remote Deposit score, capture-adapter aftermath and later-round reset have two-process evidence in `NAM-PHASE1-MULTIPLAYER-RESULTS.json`. The assertion snapshots and their limits are recorded there. The timer was modified only in live QA memory for an accelerated reset. Some inventory was seeded on the host to isolate later transactions. Guards were paused during transaction checks.

Probe attempts also exposed UTF-8/snapshot-read issues and cancelled first-attempt collection; collection passed on retry, while a later extra pickup timed out. Probe input order is suspected but not conclusively established as the cause. These attempts remain a limitation for real-keyboard acceptance. They do not replace the prior passing Unity input fixtures.

Same-machine loopback with synthetic input does not establish human input/visual acceptance, two-device LAN, Relay, real WASD slip under latency, natural guard chase/capture, or independently isolated 8/12/3 s cooldown boundaries. Theft still uses the unmodified 1.5 m / 1.2 s asset and is not fully GDD compliant.

Temporary runtime/editor probe source and build-generated PerformanceTest Resources were removed. Known build-generated changes to entry-clean assets/settings were restored, preserving the exact pre-existing URP change. A subsequent Unity batch compile after probe removal exited 0. No gameplay source changes were made in this acceptance pass; no commit, staging, push, PR creation or merge was performed.

See `NAM-PHASE1-DRAFT-PR.md` for the full manual protocol, precise Quân/Huy review requests, technical review, explicit 18-file staging allowlist, commit message, Draft PR title/body and reviewer checklist. Readiness remains Ready for Draft PR preparation/team review, pending user approval to create it and further acceptance before merge.


## Final execution — 2026-11-10

### Scope, nguồn luật và giới hạn bằng chứng

Branch đúng `feature/nam-phase1-gameplay-physics`, HEAD `d845996`. Giữ nguyên tất cả implementation cũ. Lần này chỉ thêm/sửa test và báo cáo; không sửa production, scene, config, package hay Core. Unity 6000.6.6f1 chạy một Editor batchmode, không mở hai Editor cùng project. Unity thực sự biên dịch các test mới; compilationFailed=false, errors=[]; recompile cuối báo up_to_date. Toàn bộ EditMode không filter: 38/38 PASS, failed=0, skipped=0 (0.19 s). Full PlayMode không filter: 20/20 PASS, failed=0, skipped=0 (264.45 s); NaturalRoundShopDepositCaptureAndReset thực thi 200.478629 s. Đây là một lần full regression sau khi hoàn tất test sources. Trong 20 test có 1 diagnostic tái hiện stamina conflict, không phải acceptance sprint PASS.

Nguồn ưu tiên: DOCX Final, §1.2 B/C/D, §1.3 C/D, §1.4 D/E. DOCX không có line number Markdown; các số dưới đây là **đoạn văn trong document.xml**, không giả làm số dòng: Hold-E 87–95, PvP 96–126, weather/slip 562–570, events 571–589. Câu đoạn 119 “The thief must keep position and distance for the whole interaction” chưa rõ cách hòa với đoạn 120 cho victim quay lại quan sát liên tục 0.4 s. Giữ rear-only-at-init như yêu cầu, chờ nhóm xác nhận. Đoạn 567 chỉ nói slip “may drop loot”; 20% trong Domain.Slip là hành vi có sẵn, không phải giá trị được GDD Final xác nhận. Không thêm/đổi drop rule.

Test host mới dùng player lookup tổng hợp trong fixture và production RPC/ValidSteal/TickSteals. Chúng **không mở thêm peer thật**. Config theft là bản sao tạm trong RAM với 1.2 m/2.5 s; asset thật và Windows QA binary cũ vẫn là 1.5 m/1.2 s. Test thời gian dịch timestamp của attempt rồi gọi production tick; chỉ test Hold-E/Technician và natural-round cũ chạy qua thời gian thật. Không dùng domain TrySteal để chứng minh range/observation/cooldown: các guard đó nằm ở adapter host.

### Coverage matrix — TASK 5 và acceptance bổ sung

Tên ngắn GI=GameplayAttemptsTests, LI=LootInventoryTests, HI=HeldInteractionTests. Tên đầy đủ và kết quả cuối lưu trong NAM-PHASE1-UNITY-RESULTS.json. Các kết quả PASS ở cột dưới là focused runs đã thực thi; full regression cuối được ghi riêng.

| Requirement | Existing Test | Result | Missing Case | Action |
|---|---|---|---|---|
| A1–4: unique IDs, exclusive ownership, pickup đúng một lần, request lặp | GI.CompetingThefts… chỉ kiểm tra theft | PASS | Registry hiện tại và pickup | Thêm LI.RegistryHasUniqueIdsAndRepeatedVehiclePickupHasOneWinner; 198 IDs; kiểm tra cả hai chiều registry/bag |
| A5–6: unlock/cancel/resume, Lockpick một lần | HI.EarlyRelease…; UnlockThenRelease… | Baseline PASS | Empty/premium coat và mốc unlock | Thêm HI.EmptyAndRaincoatTrunksRespectUnlockAndTotalDurations: 7.499/7.501 và 7.999/8.001 s; focused PASS |
| A7: Wrench một lần | HI.MirrorClang… | Baseline PASS | Retry sau completed pickup | Bổ sung mua Wrench mới rồi retry, phải giữ lại Wrench và chỉ một ID; full regression PASS |
| A8–9, B11: capture về origin, giữ secured loot | GI.FullThiefInventory…; HI.NaturalRound… | PASS | HomeStationId/BikeId, ToolPayer/Cost và score | LI.CaptureReturnsCarriedLootToExactOriginAndPreservesSecuredLoot PASS |
| A10, B6: replacement destroy và deposit frees slots | Chưa có Gdd33 replacement test | — | Destroyed không world/carried/deposited, đủ quota | LI.ReplacementDestroysOldDepositAndFreesOnlyAcceptedSlots PASS |
| A11, B12: reset ownership/bag/tools/stamina/locks/weather | GI.EventConsumedFlagsReset…; HI.NaturalRound… | PASS | Sunny/Rainy reset deterministic, registry toàn bộ | LI.RoundResetRegeneratesRegistryAndResetsInventoryToolsWeatherAndLocks PASS |
| B1–4, B7–8: capacity 10/10/13, mỗi tool/loot một slot, no partial mutation | GI.FullThiefInventory… | PASS | Từng role, full mixed tool+loot, failed purchase | LI.CapacityIncludesToolsAndRejectsPickupAndPurchaseAtomically (3 roles) PASS |
| B5, B9–10: consume frees slot, 2% loot slowdown, tool không slowdown | Chưa test model hiện tại | — | Empty/10 loot và từng tool | LI.ToolsFreeSlotsButOnlyLootReducesSpeed PASS |
| C1–5: random selection, owner trước/sau, đúng một item | GI.CompetingThefts… | PASS | Host random selection và completion timer creation | LI.TheftRequiresCurrentVictimOwnershipAndTransfersOnlySelectedItem; HI.HostTheftRandomSelectionReleaseAndFullHoldGate; HostTheftCompletionTransfersOneItemAndStartsSuccessTimers PASS |
| C6–8: out of range, invalid front, rear valid | Trước chỉ có loopback trường hợp hợp lệ | Giới hạn baseline | Host geometry và exact 1.2 m | HI.HostTheftGeometryProtectionAndCapacityUseProductionChecks PASS: 1.2/1.201 m, front/rear |
| C9: release | Loopback có release command | Giới hạn baseline | Cancel RPC không transfer | HI.HostTheftRandomSelectionReleaseAndFullHoldGate PASS |
| C10–12: continuous .4, short glance, reset | GI.TurningVictim…; InterruptedObservation… | PASS | Host tick khi victim quay lại | HI.HostTheftTurningVictimUsesContinuousObservationAndRangeRemainsRequired PASS; .399/.401 s; GI đổi thêm exact 10→10.4 s, full suite PASS |
| C13–16: 8/12/3 tạo đúng expiry, reject trước, allow tại/sau expiry | Loopback timer bị mask bởi timer khác | Không đủ chứng cứ trước đây | Từng dictionary riêng, điều kiện khác hợp lệ | HI.HostTheftCooldownBoundariesAreIndependent PASS; expiry−.001/expiry/expiry+.001 được kiểm tra qua so sánh Now với expiry độc lập; completion/observation tests kiểm tra tạo timer 8/12/3 |
| C17–18: Deposit protection/full thief không mutation | GI.QueueProtection…; FullThiefInventory… | PASS | Model invariant hai bag và host guard | LI.FailedFullBagTheftAndProtectedTransactionsLeaveBothBagsUnchanged; HI.HostTheftGeometryProtectionAndCapacityUseProductionChecks PASS |
| C19: capture/disconnect/reset stale attempt | HI.NaturalRound… chỉ integration một player | PASS | Running theft targeting victim | HI.HostTheftCapturedVictimInvalidatesStaleAttempt (Model.Capture + production tick); HostTheftDisconnectInvalidatesStaleAttempt (PlayerLeft); HostTheftRoundRestartInvalidatesStaleAttempt (StartRoundRpc), tất cả PASS |
| C20: hai yêu cầu lấy cùng item | GI.CompetingThefts… | PASS | Invariant registry mở rộng | LI.TheftRequiresCurrentVictimOwnershipAndTransfersOnlySelectedItem PASS; production Domain serial transfer, không giả nhận stress network race |
| TASK 2: host speed, no reroll, re-entry, overlapping volumes | GI entry tests; HI.SlipRejectsWalking… | PASS | Sprint flag true nhưng tốc độ thực thấp; hai volume đồng vị trí | HI.SlipSamplingRejectsWalkingSpeedDespiteSprintFlagAndAllowsReentry PASS: 1 m/s không roll, tăng tốc bên trong không roll, ra/vào roll đúng một lần, stun1.2 s, config sound14 m |
| TASK 4: alarm/impact/clang và NPC Investigate | HI.AlarmOnFirstTamper…; TrunkImpactWaits…; MirrorClang…; GI event flags | Baseline PASS | Giữ regression hiện tại | Full suite PASS; không thay audio hoặc patrol |
| Sprint integration Core/HH | Chưa có test tái hiện | — | Hai stamina source | HI.CoreStaminaCanRejectSprintWhileHelmetStaminaIsFullDiagnostic PASS tái hiện xung đột; **không phải PASS acceptance sprint** |

### Failure history của lần bổ sung test

- Focused LI: 11 passed / 0 failed / 0 skipped, 0.09 s.
- Focused host lần đầu: 6 passed / 1 failed / 0 skipped, 5.09 s. Fixture dùng timestamp âm trước server session khiến ContinuousObservation coi là chưa bắt đầu. Sửa fixture đợi server clock đủ 0.5 s; không sửa production.
- Khi thêm assertion success có CS1503 do NUnit Does.Not.Contain(int) chọn overload string. Đổi sang Has.No.Member(int). Run yêu cầu khi compilation chưa xong bị chặn trước PlayMode, được cancel; không tính là test gameplay đã chạy. Compilation cuối sạch.
- Focused host sau sửa: 8/8 PASS, 5.45 s; empty/coat 1/1 PASS 1.49 s; slip sampling 1/1 PASS 1.53 s; stamina diagnostic 1/1 PASS 1.47 s.
- Không phát hiện lỗi production mới thuộc Nam cần sửa trong lần này. Xung đột stamina được tái hiện và chuyển Trúc; không che bằng cách refill Core stat mỗi frame hay tắt CorePlayerManager.

### Handoff Trúc — xung đột stamina được tái hiện

File `Assets/Core/Scripts/Runtime/Components/CorePlayerManager.cs`: Update dòng162 gọi HandleSprintingStamina, HandleSprint dòng213–218 kiểm tra CoreStats, dòng422–427 tiêu Core stamina và có thể tắt sprint. `Assets/HelmetHustle/Runtime/HustlePlayer.cs`: dòng139 tự set sprint theo HH stamina; TickStamina dòng195–224 tiêu HH budget host. Cả CorePlayerManager và CoreStatsHandler đều enabled trong test; HH=100/unlocked nhưng Core=0 thì HandleSprint(true) vẫn cho IsSprinting=false. Đây là hai nguồn quyền quyết định cùng một motor; chưa đo tần suất giật trong human WASD.

Owner Trúc: thêm opt-out/policy có chủ đích cho **Core sprint stamina/gating**, mặc định giữ Core cho game khác; HH chọn host-owned budget của mình. Giữ Core movement, camera, life-state và jump hoạt động. Không chỉ đổi Script Execution Order vì hai budget vẫn lệch. Nam phối hợp binding addon sau khi API được review. Retest: một nguồn drain/regen duy nhất, empty-lock/unlock threshold, Shift đứng yên/đi bộ/sprint, stun/modal, remote ownership, Rainy/Sunny, latency và toàn bộ regressions. Chưa sửa Core/shared configuration.

### Step 0 review

`Docs/GDD/IMPLEMENTATION-PLAN.md`, “Phase 1 — Rules parity and playable online build”, dòng70 giao Trúc refactor, Nam+Quân review; dòng72 xác định partial split, dòng76–87 phân file, dòng91 giao Nam năm đầu việc. Phase1 8→15 Nov và exit check 15 Nov nằm dòng65–68 và lịch phía trên. Không tạo deadline con mới.

Git PR #1 merged 2026-11-07T09:35:26Z; đọc lại GitHub bằng gh pr view: reviews=[], comments=[]. Merge không chứng minh Nam hay Quân đã approve. Technical review lần này xác nhận Nam giữ partial/host adapter, dùng sender RPC, không đổi shared Update/sync/Round/config/scene; ownership mutations vẫn serial và được test. **Team sign-off Nam+Quân: awaiting review**, không tự ghi approval thay họ. Core stamina là finding cần Trúc quyết định; không refactor sang component mới trong PR này.

### Acceptance chưa thể kết luận

Giữ nguyên 14 assertions hai process localhost đã lưu, không chạy lại/rebuild binary vì production không đổi. Không cộng các test host tổng hợp vào số multiplayer assertions. Baseline còn các probe pickup timeout/cancel chưa kết luận nguyên nhân. Cần Nam test bằng hai người/keyboard: remote pickup ổn định; release trước host ACK dưới delay; all tool stages/Technician; WASD slip/Shift đứng yên/re-entry với jitter; camera .2 s/.4 s, release/LOS/range; capture tự nhiên và 200 s reset hai peer. Sau config/Core fix cần build đồng bộ; LAN/Relay/4 máy và ≥3 rounds là exit criteria của nhóm, không phải bằng chứng đã có.

Quân: asset hiện vẫn stealRange1.5, stealSeconds1.2, guardViewRange12, guardChaseSpeed4, escapeSeconds4 (dòng57/58/64/69/71); yêu cầu1.2/2.5/11/3.6/3; không sửa asset. Huy: giữ yêu cầu bốn pair ID0–3 đồng vị trí/bounds trong DRAFT-PR; dedup hiện tại chống reroll nhưng không thay việc sửa authoring. Trúc: Core policy ở trên, review host transform sampling và LAN/Relay/disconnect. Quân/Nam xác nhận wording rear persistence và drop probability chưa được chỉ định; không tự chốt thông số.


### Final closeout

- Full regression cuối: EditMode 38 passed / 0 failed / 0 skipped (0.19 s); PlayMode 20 passed / 0 failed / 0 skipped (264.45 s). Không cộng focused runs thành số test duy nhất. 27→38 EditMode và 9→20 PlayMode là 11+11 cases mới, bao gồm 1 diagnostic.
- Không còn test failure hay compiler error. Core/HH stamina conflict vẫn là vấn đề integration đã tái hiện, không bị che bởi con số PASS. Các lỗi fixture/compile ban đầu được giữ trong failure history và JSON.
- Không chạy lại multiplayer hoặc build: production không đổi lần này; 14 assertions loopback là bằng chứng lịch sử với giới hạn cũ.
- Editor batch được đóng sau test. Bốn asset/settings so với snapshot đầu phiên giữ đúng từng byte, bao gồm URP diff có sẵn; không ghi đè thay đổi team. TestRunner dọn scene tạm; không có QA probe/build trong allowlist.
- Final status/counter: TASK4+5 COMPLETE; TASK1 IMPLEMENTED/MANUAL QA PENDING; TASK2+3 BLOCKED BY TEAM (code đã có và tests pass; Core policy/config là chặn ngoài Nam). Không double-count manual work của hai task blocked. Ready for Draft PR, chưa normal/merge. Danh sách 21 files và lệnh stage/commit/push chuẩn bị ở DRAFT-PR; chưa thực thi Git mutation nào.


## Delivery audit, regression and merge gates — 2026-11-10

User đã cho phép stage/commit/push/tạo PR và merge **chỉ khi mọi safety gate đạt**. Bản ghi này được chốt trước Git delivery; kết quả Git/URL cuối được báo trong PR và phản hồi thực thi.

### Baseline và defect được xác nhận

Fetch origin/main trước review: d845996e1c40d579816fefbdf1897f8dc1cfff4f, bằng HEAD ban đầu; không có teammate commit mới hay divergence. CorePlayerManager và nguyên hàm HH TickStamina đều giống main; lịch sử có từ0a03d8c (2026-11-04). Vì vậy hai stamina budget **predate feature**. So sánh dùng Git source objects, không giả nhận đã chạy Unity trên một clean-main worktree.

Tuy nhiên feature thêm `CoreMovement.SetSprintState(wantsSprint)` mỗi frame, có thể ghi đè Core vừa reject khi Core stamina0/HH100. Mở rộng diagnostic hiện có, không xóa/suppress: gọi production HH.Update với virtual W+Shift. Trước sửa:1 failed/0 passed (1.73 s), IsSprinting=true thay vìfalse. Sửa tối thiểu HustlePlayer.cs: wantsSprint còn yêu cầu CoreStats tồn tại và stamina>=1, cùng threshold Core đang dùng. Sau sửa:1/1 PASS (1.47 s), đồng thời kiểm tra ServerSprinting=false khi Core hết; cả hai budget cho phép thì held Shift sprint được; HH lock vẫn chặn khi Core còn. Diagnostic vẫn chứng minh hai budget riêng chưa thống nhất; không coi bug shared architecture đã fixed.

Không sửa Core/networking/config/scene. Fix này ngăn phần feature làm nặng thêm xung đột, không thay Core authority policy hay rates. Host sampling phụ thuộc motion thực đo được; human WASD/jitter, drain/regen/round-boundary behavior vẫn cần Trúc review trước automatic merge.

### Current configuration và scene review

Asset hiện vẫn stealRange1.5, stealSeconds1.2, guardViewRange12, guardChaseSpeed4, escapeSeconds4 tại dòng57/58/64/69/71. GDD Final DOCX đã đọc lại: theft1.2m/2.5s, guard11m/3.6m/s/escape3s. Đây là mismatch có sẵn trên main, không do Nam thêm; Quân sửa, Nam retest matching peers. Không chỉnh asset.

Đọc lại YAML scene: đúng8 active root objects, ID0–3 mỗi ID2 volume, cùng position/identity rotation/unit scale, Box center(0,1,0)/size(6,2,10). Exact IDs và bounds ở DRAFT-PR không đổi. Đây là authoring có sẵn, Nam dedup cùng logical ID. Huy review; không chỉnh scene.

### New execution evidence

QA Windows Development build mới sau production fix: Succeeded,0 errors/4 warnings,41.4921479 s, ở %TEMP%/HelmetHustle-Nam-Delivery/Build. Temporary probe opt-in chỉ trong QA binary; đã gỡ scripts/metas khỏi source trước final regression. Helper tạm ban đầu dùng uint cho BuildSummary counters int, gây CS0266; sửa helper rồi build thành công. Đây là lỗi harness tạm, không phải production feature. Pipeline evaluator cũng cần reflection để gọi helper assembly.

Editor host + Windows client mới: **7 assertions PASS/0 FAIL**, ghi deliveryFocused20261110 trong MULTIPLAYER-RESULTS. Có kết nối2 peer, remote Core0 không bị HH100 ghi đè, cả hai budget cho phép sprint, movement riêng và replicated, HH lock chặn Core còn, remote Hold-E one-item/private bag, host world unavailable. Client dùng virtual W/Shift, freeze CoreStats regen để cô lập gate; host set HH budget/lock và Sunny trong RAM; guards paused. Không phải human WASD hoặc Rainy/jitter acceptance.

Probe pickup cần retry1 lần sau initial cancel; đã giữ bằng chứng, không coi remote input đã nghiệm thu hoàn toàn. Một lần harness mất HTTP khi Unity domain reload trước khi launch client, đã sửa retry; không tính là gameplay failure. **14 assertions trước không rerun**, không cộng lẫn với7 mới.

Full final regression sau khi gỡ probe: EditMode38/38 PASS (0.20s); PlayMode20/20 PASS (266.03s), failed0/skipped0, natural-round200.5359822s. Package registration: NGO2.13.3, Input1.20.0, URP17.6.0, MultiplayerServices2.3.3, TestFramework1.8.0. Unity6000.6.6f1 actual compilation: completed, failed=false, compilationFailed=false, errors=[]. Không upgrade package/Editor.

Editor đã đóng sau test. Unity build/test cleanup đưa URP có sẵn về HEAD; đã xác nhận nội dung đó rồi phục hồi chính xác byte đầu phiên từ snapshot để không mất thay đổi ngoài Nam. Bốn asset/settings và scene/config/package files được kiểm tra hash so với entry; không có delta mới cần commit. URP vẫn bị loại khỏi allowlist.

### Merge safety assessment

Không có required protection/rulesets trên main tại lúc đọc API (protected=false, rulesets=[]); repo cho phép merge/squash/rebase, lịch sử dùng normal PR merge commits. Không có .github workflows trong tree. Điều đó không tự chứng minh gameplay safe hoặc review đã đủ.

Dự kiến giữ PR **Draft / NOT MERGED** nếu chưa chứng minh host sprint/slip dưới human input/latency an toàn với dual budgets và chưa có review tích hợp Trúc/Nam/Quân. Config hiện không GDD-compliant; manual acceptance và project Step0 sign-off vẫn mở. Real conflict preflight/CI/reviews/target SHA được kiểm tra lại sau push; không force, bypass hoặc tự approve.
