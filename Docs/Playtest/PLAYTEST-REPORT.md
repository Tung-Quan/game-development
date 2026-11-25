# Helmet Hustle: playtest report

> **Status: template, no results yet.** No external playtest has been recorded. Run the session with [RUN-SHEET.md](RUN-SHEET.md), then fill in this file and keep the raw notes in `Docs/Playtest/sessions/`. Record what happened, including failures.

Rubric row 2.8 asks for a playtest, a report and the changes made because of it. Each change listed under "Changes made" needs a PR link.

## 1. Session plan

| Item | Plan |
|---|---|
| Date and place | _e.g. Tue 24 Nov, lab H6_ |
| Build | Windows build from commit `_______` (record the short hash) |
| Players | 4 testers who have not played before, plus 1 observer per pair of testers |
| Setup | 4 Windows machines on the same LAN. One match over LAN, then one over Relay with an online room code |
| Length | About 45 min: 5 min intro, 2 matches of at least 3 rounds, 10 min questionnaire and discussion |
| Observer rule | Do not explain the game after Đại Ca's intro. Note where testers get stuck and what they say out loud. |

## 2. What we want to learn

1. Do new players understand the goal (only deposited loot counts) from Đại Ca's intro, the briefing and the round-1 prompts alone?
2. Is 200 s long enough to fill the Easy list in round 1? Track how many players complete it.
3. Are guards fair? Track captures per round and how often an escape succeeds.
4. Is PvP Theft fun or frustrating? Track thefts per round and what the victim says.
5. Which character do players pick, and does any one dominate the wins?
6. Do the game and the network stay stable: disconnects, desyncs, FPS on the test machines?

## 3. Data to collect per round

Use one row per player per round.

| Match | Round | Player | Character | Full list? | Deposited value | Completion time | Captures | Thefts made | Thefts suffered | Rank |
|---|---|---|---|---|---|---|---|---|---|---|
| | | | | | | | | | | |

Per machine: average FPS during a round (Windows Game Bar performance widget, Win+G; the game has no FPS counter), and any crash, freeze or disconnect with the time it happened.

## 4. Questionnaire (1–5 scale and one free-text answer)

1. I understood what Đại Ca wanted me to do.
2. I knew where to go and what to press in my first round.
3. The guards felt fair.
4. Stealing from other players was fun.
5. I wanted to play another round.
6. Free text: the most confusing moment, and the funniest moment.

## 5. Results

_Summarise the numbers from sections 3 and 4 here, with medians rather than only averages._

| Question | Median score | Notes |
|---|---|---|
| | | |

### Bugs found

| # | Description | Severity | Repro steps | Owner | Fixed in |
|---|---|---|---|---|---|
| | | | | | |

## 6. Changes made

| Finding | Change | Owner | PR |
|---|---|---|---|
| | | | |

## 7. What we did not change and why

_List findings the team chose not to act on before submission, with the reason (scope, risk, time)._
