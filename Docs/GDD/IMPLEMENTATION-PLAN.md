# Helmet Hustle: Campus Chaos — implementation plan (final GDD)

Source of truth: `Docs/GDD/Helmet_Hustle_Campus_Chaos_GDD_Final.docx`.
Owners follow the GDD's own role table (§1.7 Roles): **Trúc** (lead + network), **Nam** (gameplay + physics), **Quân** (AI + systems), **Huy** (level, UI, audio).

## 1. Where the repo stands today

The v3.3 rules are mostly in code already. The gaps are guard AI, round/lobby flow, disconnect rules, and almost all presentation (story, audio, menus, art).

| Area | Status in repo | Gap against final GDD |
|---|---|---|
| Loot tiers, values, trunk/mirror/raincoat counts, alarms (12 bikes, 3/cluster) | Done in `Gdd33RoundModel.cs` | Check mirror-per-bike split 29/48/19 |
| Hold-E trunk flow (7.5 s unlock, reveal, lock stays open) | Done in `HustleMatch.cs` | Verify in Play Mode |
| Shop, tools, ShopTime | Done | — |
| Deposit queue, slots, replacement, protection | Done | **Missing replacement warning + left-click confirm** (§1.6); verify "leave area = lose place" |
| Ranking (full list → value → time), rewards (recovery, progress, 5/8 bonus) | Done | Unit tests missing |
| Item List difficulty | **Random each round** | GDD: Easy → Medium → Medium+ → Hard by round number (§1.4 G) |
| PvP theft (1.2 m, 2.5 s, 0.4 s sight, 8/12/3 s cooldowns) | Done | — |
| Stamina, carry speed, characters | Done | — |
| Weather + slips | Done | Slip only while **sprinting**, once per entry into an area (§1.4 D) |
| Guard numbers | `HustleConfig`: chase 4 m/s, escape 4 s | GDD: **chase 3.6 m/s, escape 3 s**, **0.5 s "Đứng lại!" shout** before chase |
| Guard patrol | Fixed waypoint loop per guard | **Scored patrol network (~24 waypoints, 5 per cluster + 4 aisle)**, radio reports, debug overlay, 5 acceptance checks (§1.7 Guard Patrol AI) |
| Lobby | Host/join/solo, start button | **Ready toggles, start only with ≥2 ready**, character select screen with stat cards |
| Disconnect | Loot returned, removed from queue | Forfeit rules: deposits count for no one, round wins voided, **last player wins by forfeit**, "host left" message, chasing guard searches, 10 s timeout, no rejoin |
| Map | 55×80 m BK Parking scene | Gate, Shop/Deposit **outside the gate**, spawn there, B3 building, shelter (zone D), crosswalk, patrol waypoints placed |
| Story | None | Đại Ca intro, between-round briefing/results, match-end scenes; Vietnamese barks |
| Audio | Rain only | AudioManager, ~45 SFX, 8 music tracks, chase cross-fade, countdown ticks, ~15 voice clips |
| UI | Single UXML with menu/lobby/HUD/shop/results | Main Menu (Host/Join/Settings/Quit), Lobby, Character Select, Briefing, full HUD (§1.6 9 elements), Results with Đại Ca line, Match Victory podium, Settings, round-1 first-time prompts |
| Art | Low-poly campus, bikes | 12 tier loot meshes, readable mirror tiers at 10 m, 3 character models + guard, ~10 animations, sunny/rainy grade, VFX |
| Code layout | Logic concentrated in `HustleMatch.cs` (705 lines) | GDD names RoundManager, ShopManager, DepositManager, LootRegistry, InteractionSystem, PlayerController, GuardAI, AudioManager |
| Legacy | Removed: `MatchModel.cs`, `LockerDoor.cs`, `CampusBuilder.cs`, `MatchModelTests.cs` (v1.1). The enums live in `RoundEnums.cs` and the Windows build command in `WindowsBuild.cs` | — |
| Docs | `GDD33-IMPLEMENTATION.md`, v1.1 validation reports | README credits + AI declaration, `docs/adr/0001`, update status doc |

## 2. Two phases

### Schedule (deadline Wednesday 25 Nov 2026)

There are 18 days from Step 0 to submission, about a third of the GDD's week 4–15 schedule, so the phases overlap and the scope is cut (see "Scope cuts" below).

| Period | Dates | Days | Goal |
|---|---|---|---|
| **Phase 1**: rules + online | Sun 8 → Sun 15 Nov | 8 | Every GDD rule works in a 2–4 player online round, greybox visuals |
| **Phase 2**: content + playtest | Mon 16 → Sun 22 Nov | 7 | Audio, UI screens, art and animation. External playtest **Fri 20 Nov**; fixes from it on 21–22 Nov |
| **Freeze + ship** | Mon 23 → Wed 25 Nov | 3 | No new features. Windows build, README with credits, playtest report, two full rehearsals of the demo and oral defence |

Key dates:
- **Every 2–3 days (Tue, Thu, Sun):** 4-player online smoke round.
- **Sun 15 Nov:** Phase 1 exit check.
- **Fri 20 Nov:** external playtest.
- **Sun 22 Nov:** feature freeze.
- **Tue 24 Nov:** final build and rehearsal.
- **Wed 25 Nov:** submit.

**Start Phase 2 work early:** whatever doesn't depend on code begins on day 1.
- **Huy:** sourcing free/CC0 SFX and music, loot meshes, and keeping the asset licence list.
- **Quân:** importing ready-made character animations (for example Mixamo).

**Scope cuts** compared with the GDD:
- About 4 music tracks instead of 8.
- About 5 voice lines instead of 15.
- Đại Ca story scenes as text and still images, not cutscenes.
- Ready-made animations instead of custom ones.
- One map.

### Phase 1 — Rules parity and playable online build
**Goal:** every GDD rule works in a 2–4 player online round, with greybox visuals and placeholder sound.
**Exit criteria:** a full match (≥3 rounds) played by 4 machines over Relay and over LAN; all GDD numbers match `HustleConfig`; domain tests pass; the 5 guard acceptance checks pass.
Dates: **8 → 15 Nov**.

**Step 0 (first 2–3 days, Trúc, everyone else waits on it):** split `HustleMatch.cs` into the GDD components so four people stop editing one file. Keep behaviour unchanged; Nam and Quân review.

Step 0 is done as a `partial class` split: the same `HustleMatch` component, now spread over one file per GDD component. The code was moved line for line, so behaviour, RPCs, NetworkVariables, the scene and prefabs are unchanged. Each part can later become its own class without touching the others.

| File (`Assets/HelmetHustle/Runtime/`) | GDD component | Owner |
|---|---|---|
| `HustleMatch.cs` | Core: NetworkVariables, spawn, host `Update` loop, shared helpers | Trúc |
| `HustleMatch.Sync.cs` | NetworkManager / state replication, client RPCs | Trúc |
| `HustleMatch.Round.cs` | RoundManager: join, character, round start, respawn, disconnect | Trúc |
| `HustleMatch.Interaction.cs` | InteractionSystem + LootRegistry hooks, alarms, impacts | Nam |
| `HustleMatch.Theft.cs` | PvP Theft | Nam |
| `HustleMatch.Movement.cs` | PlayerController host checks: sprint, slips | Nam |
| `HustleMatch.Shop.cs` | ShopManager | Quân |
| `HustleMatch.Deposit.cs` | DepositManager | Quân |
| `HustleMatch.Guards.cs` | GuardAI bridge: capture, sight, sound | Quân |

Rule: edit only your own files. A change to `HustleMatch.cs` (shared helpers, the `Update` order, NetworkVariables) goes through Trúc.

| Owner | Phase 1 tasks |
|---|---|
| **Trúc** — network + round | Step 0 refactor (RoundManager, NetworkManager wrapper). Round progression Easy→Medium→Medium+→Hard. Lobby ready toggles, ≥2-ready start. Full disconnect/forfeit table (§1.7), host-left message, 10 s timeout, reject rejoin and late commands. Delete v1.1 legacy code. 4-player Relay + LAN smoke test every Tue/Thu/Sun. Branch/PR rules for the team. |
| **Nam** — player + interaction | Own `PlayerController`, `InteractionSystem`, `LootRegistry`. Verify hold-E sequence (cancel <7.5 s, open lock kept, Technician ×0.8). Slip rule: sprint-only, once per area entry. PvP theft verification. Event timing (impact during interaction, alarm on tamper, no double sound). Unit tests for `Gdd33RoundModel` loot/inventory/theft. |
| **Quân** — guards + economy | Guard config fixes (3.6 m/s, 3 s escape, 0.5 s shout, capture needs line of sight). `PatrolNetwork` + `GuardPatrolSelector` with the 5 scoring factors and top-3 weighted pick. Debug score overlay. Run the 5 acceptance checks. Own `ShopManager`/`DepositManager`: replacement warning + left-click confirm, queue-area exit rule. Unit tests for ranking, rewards, deposit replacement. |
| **Huy** — level + UI skeleton | Rework map layout: gate, Shop/Deposit/spawn outside gate, guard room, zones A–D, B3, shelter. Place ~24 waypoints for Quân. Rebake NavMesh. Build all screens as functional greybox UXML: Main Menu, Lobby, Character Select, Briefing, HUD (all 9 elements), Results, Match Victory, Settings. Placeholder SFX hooks via an `AudioManager` stub so others can call `AudioManager.Play("trunk_open")` now. |

**Shared hotspots:** the scene file (`CampusLevel1.unity`) — only Huy edits it; others use prefabs. `HustleConfig.asset` — Quân owns values. UXML — Huy owns layout, others add bindings only.

### Phase 2 — Content, presentation, playtest, ship
**Goal:** the game looks, sounds and reads like the GDD, is balanced by playtests, and ships as a Windows build.
**Exit criteria:** external playtest done and balance fixes applied; 60 FPS on a student laptop; Windows build; README with credits and AI declaration; oral-defence demo script.
Dates: **16 → 22 Nov**, then freeze and ship **23 → 25 Nov**.

| Owner | Phase 2 tasks |
|---|---|
| **Trúc** — story + release | Đại Ca story scenes as text + still images (intro, between-round, match end) wired to RoundManager. Round-1 first-time prompts (§1.4 G). Build pipeline and final Windows build. README (credits, licences, AI declaration), `docs/adr/0001`. Playtest organisation and bug triage. |
| **Nam** — feel + balance | Interaction feedback (camera, progress bar polish). Footstep dry/wet, slip VFX. Balance pass from playtest data: Technician ×0.8 vs ×0.85, prices, rewards, escape odds (§1.3 C table). Performance profiling to 60 FPS on a student laptop. |
| **Quân** — characters + AI polish | Networked characters and animation: rig Runner/Technician/Carrier and the guard; ~10 ready-made animations, e.g. Mixamo (walk, sprint, interact, trunk open, capture); first-person view for the local player, full body for everyone else; sync animation state over NGO with no desync on capture, slip or theft. Guard barks and Investigate/Chase eye icon. Tune patrol weights; host profiling <0.1 ms per patrol choice. |
| **Huy** — art, UI, audio | Art pass: 12 tier loot meshes, mirror tier readability at 10 m, sunny/rainy grading, rain/puddle/alarm VFX, Vietnamese signage. Final UI art (palette §1.6, Vietnamese-capable fonts, ~40 icons). Full audio: ~25+ SFX (aim for the GDD's ~45), ~4 music tracks, chase cross-fade, countdown ticks, ~5 voice lines recorded with the team. Start sourcing in Phase 1. Asset licence list. |

## 3. Rubric check (7 Nov 2026)

Where the project stands against the grading rubric, rows 2.2–2.8. Row 2.1 has not been checked yet.

| Row | Points | Now | Why | To reach the top column | Owner |
|---|---|---|---|---|---|
| 2.2 Gameplay & game feel | 20 | Middle | Core loop plays; a solo round runs without errors. Feedback is thin: no SFX, screen shake, animation or guard alert icon. | SFX for every action, shake/flash on capture and alarm, guard eye icon, animated characters | Nam, Huy, Quân |
| 2.3 Levels & balance | 10 | Middle–low | Item List difficulty is random, no first-round prompts, no balance data. | Easy→Hard by round, round-1 prompts, tuning from playtest numbers | Trúc, Nam |
| 2.4 Art, audio & UI | 10 | Middle | The only audio is generated rain. Missing screens: character select, briefing, match victory, settings. | ~25+ SFX, music, the missing screens, consistent art style | Huy |
| 2.5 Code & Git | 15 | Middle, risk of bottom | v1.1 legacy code is still in the project. Tests mostly cover legacy code (2 cover current rules). Git history is 13 commits on one day plus 4 on another, none from Nam or Huy. That matches "commits dumped at the end". | Small daily commits from all four through PRs; delete legacy code; tests for `Gdd33RoundModel` | Everyone |
| 2.6 Stability & performance | 10 | Unknown | Online over Relay, disconnects (host leaving can soft-lock) and FPS are untested. | Forfeit/disconnect rules, regular online tests, measured 60 FPS | Trúc, Nam |
| 2.7 Build & documentation | 5 | Bottom | No build; README has setup and controls but no credits or licences. | Windows build; credits and licence list for all external assets | Trúc, Huy |
| 2.8 Playtest, demo & defence | 10 | Bottom | No playtest yet. | External playtest 20 Nov, report with the changes made, each member can explain their own code | Trúc, everyone |

Priorities:
1. Daily commits from everyone, starting now.
2. Playtest report and Windows build with credits: cheap points.
3. Audio and feedback, the biggest gain on rows 2.2 and 2.4.

## 4. Working rules

- **Commit every working day** from your own branch, in small commits with clear messages. The rubric grades a steady Git history.
- One feature branch per task, PR into `main`, one reviewer from another role. Trúc merges.
- Every GDD number lives in `HustleConfig`, never hard-coded.
- Rule changes go into `Gdd33RoundModel` with a unit test first; the network layer only calls it.
- Every Tue, Thu and Sun: 4-player online smoke round; record what broke in `Docs/MVP/`.
- After Phase 1, replace `GDD33-IMPLEMENTATION.md` with a status doc against the final GDD.
