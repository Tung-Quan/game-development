# Helmet Hustle

Helmet Hustle is a 3D campus heist game built with Unity 6.6.6f1. Players search a 55 x 80 m campus, collect mission items, avoid campus security, and deposit their haul before each 200-second round ends. The first player to win three rounds takes the match.

## Open and play

1. Open this folder as a Unity project with Unity `6000.6.6f1`.
2. Open `Assets/HelmetHustle/Scenes/CampusLevel1.unity`.
3. Press Play and choose Solo Practice, or host a local/online room.

## Controls

- WASD: move
- Mouse: look
- Shift: sprint
- Hold E: search a trunk, take a raincoat, remove a mirror, or pickpocket from behind
- E at Shop: open the tool shop
- E at Deposit: join the protected deposit queue
- Tab: show the mission list
- Esc: open the local pause menu
- F8 as host in the Editor or a Development build: show the guards’ patrol scores in the game view

## Project notes

- Current GDD implementation: `Docs/MVP/GDD33-IMPLEMENTATION.md`
- Editable gameplay loop: `Docs/MVP/Core-Game-Loop-GDD-v3.3.drawio`
- Game code: `Assets/HelmetHustle/Domain/` and `Assets/HelmetHustle/Runtime/`
- Runtime UI: `Assets/HelmetHustle/UI/`
- Guard voices: Vietnamese synthesis rendered with [eSpeak NG](https://github.com/espeak-ng/espeak-ng) from the final GDD's dialogue. The game ships the generated WAV clips.
- Player and guard visuals: original low-poly rigs and procedural motion built with Unity primitives.

Generated Unity caches, editor data, and local builds are excluded from Git. Unity recreates the cache when the project is opened.

Unrelated Unity Shooter and Platformer sample art and demo scenes are also excluded. Their gameplay modules remain where the Unity template requires them; the Helmet Hustle scene has no dependencies on the omitted sample assets.
