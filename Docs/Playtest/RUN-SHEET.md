# Helmet Hustle: playtest run sheet

Use this sheet on the day. Record the results in [PLAYTEST-REPORT.md](PLAYTEST-REPORT.md) and keep the raw notes in `Docs/Playtest/sessions/<date>.md`.

**Organiser:** Trúc. **Helpers:** Nam, Quân, Huy (one observer per pair of testers, one person on the host machine).

## Before the session (the day before)

- [ ] Pick the commit to test from `main` and write its short hash in the report.
- [ ] Build it: **Helmet Hustle > Build Windows MVP** (or the batch command in the README). Check that `Docs/MVP/build-result.txt` says the build succeeded.
- [ ] Copy the whole `Builds/Windows/` folder (not only the `.exe`) to a USB stick or a shared drive. Leave out `HelmetHustle_BackUpThisFolder_ButDontShipItWithYourGame`.
- [ ] On one Windows machine: start Solo Practice, play one full round, and check:
  - Đại Ca's intro plays, and Space and Esc work.
  - The briefing shows, then the round-1 tips appear.
  - The round ends and Results shows.
- [ ] On two Windows machines on the same network:
  - Run **Host local** and **Join IP**, and allow the Windows Firewall prompt for `HelmetHustle.exe` (UDP port 7777).
  - Then try **Host PvP** and **Join PvP** with the room code over the internet.
- [ ] Book 4 testers who have not played before, and print 4 copies of the questionnaire (report section 4).
- [ ] Tell the team the time and place, and who observes which pair.

## On the day (about 45 minutes)

| Time | Step | Who |
|---|---|---|
| 0–5 min | Seat the testers. Say only: "This is a heist game, everything you need is in the game." | Trúc |
| 5–20 min | **Match 1 over LAN.** One tester hosts with **Host local**; the others use **Join IP**. Play at least 3 rounds. | Testers |
| 20–35 min | **Match 2 over Relay.** Host with **Host PvP**; the others use **Join PvP** with the room code. Play at least 3 rounds. | Testers |
| 35–45 min | Questionnaire, then a short open discussion. | Trúc |

Observer rules:

- Do not explain the game. If a tester is stuck for more than 30 s, write down where and what they said, then help.
- Fill one row per player per round in the report's section 3 table: character, full list, deposited value, completion time, captures, thefts and rank. The Results screen shows most of these.
- Note the exact time of any crash, freeze or disconnect, and what the player was doing.
- Read FPS once per round from the Windows Game Bar performance widget (Win+G). The game has no FPS counter of its own.

## After the session (same day)

1. Type the notes into `Docs/Playtest/sessions/<date>.md`.
2. Fill sections 3–5 of the report. Use medians for the questionnaire.
3. **Bug triage:** give every bug one row in the report, then assign it to the owner of that area:

   | Area | Owner |
   |---|---|
   | Network, lobby, round flow, disconnects, story scenes, prompts, build | Trúc |
   | Interaction, hold-E, slips, PvP Theft, balance numbers | Nam |
   | Guards, patrols, Shop, Deposit, characters, animation | Quân |
   | Level layout, UI screens, art, audio, fonts | Huy |

   Severity: **Blocker** (crash, soft-lock, wrong winner), **Major** (a rule works wrong or confuses most testers), **Minor** (everything else). Fix blockers first. Write each fix's PR link in section 6. For anything left unfixed, give the reason in section 7.
