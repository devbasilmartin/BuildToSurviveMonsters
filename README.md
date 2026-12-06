# BuildToSurviveMonsters

[![CI](https://github.com/devbasilmartin/BuildToSurviveMonsters/actions/workflows/ci.yml/badge.svg)](https://github.com/devbasilmartin/BuildToSurviveMonsters/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/devbasilmartin/BuildToSurviveMonsters?label=download)](https://github.com/devbasilmartin/BuildToSurviveMonsters/releases/latest)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

A 3D voxel zombie-survival base-builder I'm making with my nephew. Gather and build by day, then hold out against bigger, stranger waves of undead every night.

It's written in **C# on .NET 8** with [Raylib-cs](https://github.com/ChrisDill/Raylib-cs), a thin binding over the raylib C library. There's no game engine: the world storage, raycasting, AI, crafting and UI are all hand-written.

| Day: gather and build | Night: the wave arrives |
| --- | --- |
| ![Daytime: a voxel world with trees, a pond, and the hotbar and survival meters](docs/media/day.png) | ![Night 1: a zombie closes in while the HUD shows the night timer and zombie count](docs/media/night.png) |

![The in-game help screen listing how to play and all the controls](docs/media/help.png)

<!-- GIF: add docs/media/gameplay.gif here (issue #2) -->

## Play it

**Windows, no install:** download the latest `.zip` from [Releases](https://github.com/devbasilmartin/BuildToSurviveMonsters/releases/latest), unzip it, and run `BuildToSurviveMonsters.exe`.

**From source** (needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)):

```
git clone https://github.com/devbasilmartin/BuildToSurviveMonsters.git
cd BuildToSurviveMonsters
dotnet run --project src/BuildToSurviveMonsters
```

Run the tests with `dotnet test`.

## What's in it

- A procedurally generated 192 × 192 voxel world with trees, stone, iron veins, ponds, ruins, ore caves and loot crates
- A day/night cycle: 35-second days to gather and build, 2-minute nights to survive
- 10 zombie types: shamblers, runners, armoured, crawlers, poison, ghosts (immune to bullets), exploding boomers, healing shamans, bosses from night 5 and giants from night 8
- Event nights: fog, blackout, berserk, double waves and cursed nights
- Base building: plank, stone and iron walls, auto-firing turrets, spike traps, torches, campfires and storage chests
- 22 crafting recipes, armour tiers, hunger and thirst, XP levels with prestige, achievements and a minimap

## Controls

| Key | Action |
| --- | --- |
| WASD / arrows | Move |
| Mouse | Look |
| Space | Jump |
| Shift (hold) | Sprint (uses stamina) |
| Left click | Shoot / mine / swing |
| Right click | Place the selected block |
| 1–9 / mouse wheel | Select hotbar slot |
| Q | Throw explosive |
| E | Open a crate, chest or crafting table |
| F | Eat |
| H | Help screen |
| Esc | Pause / close menu |

## How it's built

```mermaid
flowchart LR
    Program["Program.cs<br/>window + main loop"] --> Game
    Game["Game<br/>input, combat, crafting, HUD"] --> Player
    Game --> World["VoxelWorld<br/>block storage + raycast"]
    Game --> DNC["DayNightCycle<br/>phase timer + events"]
    Game --> Spawner["WaveSpawner<br/>wave composition"]
    Gen["WorldGenerator<br/>seeded terrain + features"] --> World
    DNC -- "OnNightStart / OnDayStart" --> Spawner
    Spawner --> Zombie["Zombie<br/>10 behaviour types"]
    Zombie --> World
    Player --> World
    Blocks["Blocks<br/>block definitions"] -.-> World
```

| Piece | What it does |
| --- | --- |
| `VoxelWorld` | Stores the world as one flat `byte[]` (one byte per block, indexed `x + y·W + z·W·H`), so a 192 × 32 × 192 world is about 1.2 MB. Picks which block the player is aiming at with a DDA voxel raycast (the Amanatides & Woo grid-walking algorithm), which also returns the face that was hit so new blocks go on the right side. |
| `WorldGenerator` | Builds terrain from layered sine noise, then places trees, boulders, ore, ponds, ruins, caves and crates from one seeded `Random`. The same seed always gives the same world, which the tests check. |
| `DayNightCycle` | A small state machine (Day → Warning → Night) that raises C# events when the phase changes. |
| `WaveSpawner` | Listens for those events: it spawns each night's wave from a formula that adds zombie types as the nights go on, and clears them at dawn. Neither class knows about rendering. |
| `Zombie`, `Player` | Movement, collision against the voxel grid, and per-type stats that scale with the night number. |
| `Inventory`, `Crafting`, `ChestStorage` | Item counts, the 22 recipes and their rules, and chest contents. Plain C#, unit-tested. |
| `ChunkMesher`, `ChunkRenderer` | Turn each 16×16×16 chunk into one GPU mesh with only the visible faces, and rebuild a chunk only when one of its blocks changes. |
| `Game` | Ties it together: input, combat and the main loop, with its drawing split across `Game.Hud.cs`, `Game.Menus.cs` and `Game.WorldEffects.cs`. |

### Tests

`tests/BuildToSurviveMonsters.Tests` has 63 xUnit tests for the logic that doesn't need a window: voxel storage and bounds, raycast hits and face normals, chunk meshing, seeded world generation, inventory, crafting and chests, the day/night state machine, and the wave formula (for example, night 6 must spawn exactly 30 zombies with 3 armoured, 3 crawlers, 2 poison, 2 boomers, a boss and a shaman). GitHub Actions builds with warnings treated as errors and runs the tests on Linux and Windows for every push and pull request.

### What I'd do next

See the [roadmap issues](https://github.com/devbasilmartin/BuildToSurviveMonsters/issues?q=is%3Aopen+label%3Aroadmap). The next step in code quality is moving combat (bullets, melee, explosives, turrets) out of `Game` so it can be tested like crafting and the wave logic.

## Development

The project was built in short sprints with my nephew; [DEVLOG.md](DEVLOG.md) has the notes for each one. I used Claude Code as an AI pair-programmer along the way.

## License

[MIT](LICENSE)
