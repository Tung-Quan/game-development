# Helmet Hustle: Campus Chaos

Helmet Hustle is a 2–4 player online heist game built with Unity 6000.6.6f1. Each player is a thief in Đại Ca's crew. In a 200-second round you search a 55 × 80 m campus parking lot for helmets, raincoats and side mirrors on Đại Ca's Item List, dodge the campus guards, pickpocket your rivals and hand your loot in at the Deposit. Only deposited loot counts. The first thief to win three rounds takes the match.

The game design document is `Docs/GDD/Helmet_Hustle_Campus_Chaos_GDD_Final.docx`. The implementation plan and team roles are in `Docs/GDD/IMPLEMENTATION-PLAN.md`.

## Team

| Member | Role (GDD 1.7) |
|---|---|
| Trúc | Lead, network and round flow, story scenes, release |
| Nam | Gameplay and physics: interaction, slips, PvP Theft |
| Quân | AI and systems: guards, patrol network, shop and deposit, characters |
| Huy | Level, UI and audio |

## Play

### Windows build

Run `HelmetHustle.exe` from the build folder. To build it yourself, open the project and choose **Helmet Hustle > Build Windows MVP**, or run:

```bash
Unity -batchmode -quit -projectPath . -executeMethod HelmetHustle.Editor.WindowsBuild.BuildWindows
```

It writes a Development build to `Builds/Windows/` and the result to `Docs/MVP/build-result.txt`.

After a pull, choose **Helmet Hustle > Build and Play Windows** to rebuild and start the game in one step. From then on, double-click `Play.bat` in the repository root to start the last build. It warns you if the build is older than the latest commit.

### From the Unity Editor

1. Open this folder as a Unity project with Unity `6000.6.6f1`.
2. Open `Assets/HelmetHustle/Scenes/CampusLevel1.unity`.
3. Press Play, then choose **Solo practice**, **Host PvP** / **Join PvP** (online room code over Unity Relay), or **Host local** / **Join IP** (LAN, port 7777).

A match starts with Đại Ca's intro. Players then pick a character, press Ready, and the host starts the round when at least two players are ready.

## Controls

| Input | Action |
|---|---|
| WASD | Move |
| Mouse | Look |
| Shift | Sprint (uses Stamina) |
| Hold E | Open a trunk, take a raincoat, remove a mirror, or pickpocket a rival from behind |
| E | Open the Shop, or join the Deposit queue |
| Tab | Đại Ca's Item List |
| Esc | Settings (the round clock keeps running) |
| Space / Esc | Next frame or skip, during Đại Ca's intro |
| F8 (host, Editor or Development build) | Show the guards' patrol scores in the game view |

## Project layout

| Path | Contents |
|---|---|
| `Assets/HelmetHustle/Domain/` | Engine-free game rules (`Gdd33RoundModel`) with EditMode tests |
| `Assets/HelmetHustle/Runtime/` | Netcode for GameObjects layer, guards, UI, audio and story scenes |
| `Assets/HelmetHustle/UI/` | UI Toolkit layout (`Hustle.uxml`) and styles (`Hustle.uss`) |
| `Assets/HelmetHustle/Tests/` | EditMode, UI, level and PlayMode tests |
| `Assets/HelmetHustle/Editor/` | Windows build and story-still render commands |
| `Docs/` | GDD, plan, architecture decisions (`Docs/adr/`), playtest report (`Docs/Playtest/`) and validation records |

Run the tests from **Window > General > Test Runner**, or in batch mode:

```bash
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml
```

## Credits and licences

### Made by the team

- All game code under `Assets/HelmetHustle/`.
- The BK Parking campus: scene, meshes and materials in `Assets/HelmetHustle/Art/BKParking/`, built by `AgentScripts/BkParkingArt.cs`.
- Đại Ca's story stills in `Assets/HelmetHustle/Resources/Story/`. The café, crew and portrait images are drawn from shapes by `Docs/Art/Story/draw_story_stills.py`. The campus still is rendered from the game scene by `StoryStills.RenderCampus`.
- The rain sound, generated in code.
- Story text, Đại Ca's lines and guard barks, written for the GDD.
- Player and guard visuals: original low-poly rigs and procedural motion built with Unity primitives.
- Guard voices: Vietnamese synthesis rendered with [eSpeak NG](https://github.com/espeak-ng/espeak-ng) from the final GDD's dialogue. The game ships the generated WAV clips.

### Third-party

| Asset | Source | Licence | Where |
|---|---|---|---|
| Multiplayer Third-person Gameplay template: Core framework, gameplay Blocks, Shooter and Platformer modules and their art, VFX and audio | Unity Technologies, project template for Unity 6 | Unity Companion License (Unity Terms of Service) | `Assets/Core/`, `Assets/Blocks/`, `Assets/Shooter/`, `Assets/Platformer/` |
| Unity packages: Netcode for GameObjects, Unity Transport, Multiplayer Services (Relay), URP, Input System, AI Navigation, Cinemachine and others | Unity Technologies, `Packages/manifest.json` | Unity Companion License | Package cache |
| TextMesh Pro EmojiOne sprites | EmojiOne, bundled with TextMesh Pro | CC BY 4.0; see `Assets/Core/TextMesh Pro/Sprites/EmojiOne Attribution.txt` | `Assets/Core/TextMesh Pro/` |
| Arial font | Monotype, copied from an operating system | **Not cleared for redistribution.** Replace it with an open font such as Be Vietnam Pro or Noto Sans (SIL Open Font License) before shipping. | `Assets/HelmetHustle/Art/BKParking/Fonts/Arial.ttf` |

Add every new external sound, music track, model or font to this table with its source and licence in the same PR that adds the file.

## AI use declaration

The team used AI tools during development. AI-assisted changes went into `main` through pull requests, and the team member who opened each PR is responsible for it and can explain it.

| Tool | Used for |
|---|---|
| Claude (Anthropic), through Claude Code | Drafting and reviewing code, tests and documentation, including the round flow, disconnect and forfeit rules, Đại Ca's intro and the first-time prompts. Commits it helped write carry a `Co-Authored-By: Claude` trailer. |

Each member adds their own row for any other AI tool they used (for example code assistants, image or voice generators) before submission.

## Notes

- Generated Unity caches, editor data and local builds are excluded from Git. Unity recreates the cache when the project opens.
- Unrelated Shooter and Platformer sample scenes are excluded. Their gameplay modules stay where the Unity template needs them; the Helmet Hustle scene does not depend on the omitted samples.
