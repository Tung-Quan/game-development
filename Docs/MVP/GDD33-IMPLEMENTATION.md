# GDD v3.3 — implementation status

This is the current implementation reference for the assignment GDD supplied with the project. It replaces the old MVP v1.1 summary as the description of the active game.

Editable core-loop diagram: `Core-Game-Loop-GDD-v3.3.drawio`.

## What is in the current scene

- Playable asphalt is **55×80 m** with boundaries at x=−27.5…27.5 m and z=−40…40 m. The larger ground visible around it is decorative campus context, outside the playable boundary.
- Four vehicle clusters contain 24 bikes each. The authored scene has 96 bikes, four canopies, three guards, and a baked NavMesh.
- There are 96 trunk stations, 86 mirror stations, 35 outdoor raincoat stations, one Shop, and one Deposit station: 219 interaction stations total.
- Shop/Deposit are toward one end of the field; the guard room is at the opposite end.

## Gameplay code scope

The GDD v3.3 implementation is in these files:

- `Assets/HelmetHustle/Domain/Gdd33RoundModel.cs` — round setup, randomized trunk contents and weather, item values/tiers, inventories, shop tools, mission lists, Deposit queue, item replacement, scoring and round wins.
- `Assets/HelmetHustle/Runtime/HustleMatch.cs` — host-side validation and network state updates for actions, theft, item collection, shop, Deposit, guards, capture and scoring.
- `Assets/HelmetHustle/Runtime/HustlePlayer.cs` — first-person controls, character selection, movement/stamina, interaction holds and pickpocket attempt.
- `Assets/HelmetHustle/Runtime/CampusGuard.cs` — patrol, sound investigation, vision, chase, search, capture and queue protection.
- `Assets/HelmetHustle/Runtime/CampusSlipperyArea.cs` — rain slip zones.
- `Assets/HelmetHustle/Runtime/HustleUI.cs` and `Assets/HelmetHustle/UI/` — lobby/briefing, HUD, Shop, mission list, local pause and results.
- `Assets/HelmetHustle/Runtime/HustleConfig.cs` — authored timing, movement, inventory, guard, shop and map defaults.

The authored configuration includes a 200-second round, three guard patrols, character perks/capacity, one-use Lockpick/Wrench tools, item interaction durations, theft timing, stamina, rain slips, and cash/Deposit values from the GDD. Round loot is assigned from the same 96-bike layout: 48 helmet trunks, 29 premium-coat trunks, 19 empty trunks; 86 mirrors; and 35 common raincoats outside trunks.

## Verification performed

- Unity Editor recompiled the changed gameplay scripts without compiler diagnostics.
- `BkParkingArt.Build` completed and saved `CampusLevel1.unity` with 96 bikes, 219 interaction stations and a rebuilt NavMesh.
- `BkParkingArt.FinalizeArt` reported a saved, non-Playing scene with zero missing scripts and zero transient meshes.
- Read-only scene inspection found three guards. Geometry inspection found a 55×80 m playable surface and matching boundary dimensions.
- Scene preview images were exported from the saved scene.

## Not verified yet

No Play Mode session, solo gameplay acceptance, 2–4 player session, Windows build, target-device performance measurement, or balance playtest has been run for GDD v3.3 in this update. The old `Docs/MVP/VALIDATION.md` and dated reports are historical evidence for the superseded MVP v1.1 version and must not be used as proof for the current game.
