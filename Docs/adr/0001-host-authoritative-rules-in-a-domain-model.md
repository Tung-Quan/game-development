# ADR 0001: Host-authoritative rules in an engine-free domain model

- **Status:** Accepted
- **Date:** 2026-11-23. This records decisions made between 7 and 16 Nov 2026.
- **Owner:** Trúc (lead and network)
- **Reviewers:** Nam, Quân, Huy

## Context

Helmet Hustle is a 2–4 player competitive round game. Players fight over the same 96 trunks, 86 mirrors and 35 raincoats, steal from each other's backpacks and queue at one Deposit, and the winner is decided by the value deposited and the completion time. Two players must never both get the same item, and every client must agree on the result.

Constraints:

- **Team:** four students in four roles, about 18 days from the first refactor to submission (25 Nov 2026).
- **Engine:** Unity 6000.6.6f1, starting from the Multiplayer Third-person Gameplay template, which uses Netcode for GameObjects (NGO) with owner-authoritative movement.
- **Hosting:** no dedicated servers and no budget, so one player hosts. Online play goes through Unity Relay; LAN play uses a direct IP.
- **Grading:** the rubric rewards tests and a steady Git history from all four members, and the GDD fixes many exact numbers (7.5 s unlock, 2.5 s theft, 3.6 m/s chase, 200 s round).
- **Code layout:** at the start, all rules lived in one 705-line `HustleMatch.cs`, so four people would be editing the same file.

## Decision

1. **The host decides every rule.** Clients send requests as RPCs: start a hold-E interaction, cancel it, buy tools, join the Deposit queue, start a theft. The host checks range, line of sight, tools, capacity and cooldowns against the positions it sees, then applies the change. Clients only display the result.
2. **The rules live in a pure C# model with no Unity dependencies.** `Assets/HelmetHustle/Domain/Gdd33RoundModel.cs` owns loot, inventories, the Deposit, ranking, rewards, round progression and disconnects. The Netcode layer (`HustleMatch`) calls into it and copies the results into NetworkVariables. The engine-free model can be tested in EditMode without a scene or a network.
3. **State is split into shared and private state.** World availability (`NetworkList<WorldSlot>`), the round phase, the timer and the results are replicated to everyone. Each player's backpack, cash and tools go only to that player (`PrivateState`), so a client cannot read a rival's bag.
4. **Movement stays owner-authoritative**, as in the template. The host validates interactions against the transforms it receives but does not simulate movement.
5. **`HustleMatch` is a `partial class` with one file per GDD component** (Step 0, PR #1): `Round`, `Sync`, `Interaction`, `Theft`, `Movement`, `Shop`, `Deposit`, `Guards`. Each file has one owner. Shared helpers, the `Update` order and NetworkVariables stay in `HustleMatch.cs` and change only through the lead.
6. **The host's departure ends the match.** There is no host migration and no rejoin. A client that loses the host returns to the menu with a message after a 10 s timeout. When only one player remains, they win by forfeit (PRs #3 and #4).

## Options considered

### A. Host-authoritative with a domain model (chosen)

| Dimension | Assessment |
|---|---|
| Complexity | Medium: one RPC per action, and one model to keep consistent |
| Fairness | Item ownership, theft and the Deposit are decided in one place, so there are no duplicate items |
| Testability | High: the rules are tested in EditMode with no scene or network; the 116-test EditMode suite runs in under a second |
| Team fit | Rules can be worked on without opening the scene, and the per-component files cut merge conflicts |

**Cons:** every action waits one round trip before the client sees the result. This is hidden with local hold-E progress bars that the host confirms.

### B. Client-authoritative interactions, with the host only relaying

| Dimension | Assessment |
|---|---|
| Complexity | Low to start |
| Fairness | Poor: two clients can take the same trunk at the same moment, and thefts and deposits race |
| Testability | Low: the rules end up spread through MonoBehaviours |

Rejected because the core loop is contested loot.

### C. Fully server-authoritative, including movement

| Dimension | Assessment |
|---|---|
| Fairness | Best: no speed or teleport cheats |
| Cost | High: the template's character controller, prediction and reconciliation would have to be rewritten |

Rejected for the schedule. The game is a casual classroom prototype, not ranked play.

### D. Dedicated server

Rejected because there are no hosting budget or operations, and Relay already gives NAT traversal with a player as host.

## Consequences

- **Easier:** writing rule tests first, matching GDD numbers kept in `HustleConfig`, keeping clients consistent, and splitting work between four people.
- **Harder:** a modified client can still lie about its position (accepted trust boundary). A host with a poor connection affects everyone. Every new action needs an RPC, a host check and a replicated result.
- **Revisit if:** the game ever needs ranked play or long sessions. That would mean server-side movement validation, host migration and rejoin support.

## Follow-ups

- Run a match of at least 3 rounds on 4 machines over Relay and over LAN, and record the result (Phase 1 exit criterion).
- Keep moving `HustleMatch` parts into their own classes only when a component grows past its file; it is not needed for submission.
