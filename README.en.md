# STS2_Tomorin_Mod

[简体中文](README.md) · [Deck and boss guide](%E7%81%AFmod.en.md) · [v1.0.3 release](https://github.com/Asriter/STS2_Tomorin_Mod/releases/tag/v1.0.3)

“Will you climb the Spire with me for the rest of our lives?”

This *Slay the Spire 2* mod adds Tomori Takamatsu (Tomorin) as a playable character. Her **Compose** mechanic Exhausts cards of specific types from her hand to create song tokens or give existing tokens Replay. The mod also adds boss encounters and Stage, a hidden fourth act with three endings. It uses .NET 9, Godot 4.5.1, HarmonyLib, and BaseLib.

- `STS2_Tomorin_Mod` is both the mod ID and the namespace.
- Mod version `1.0.3` supports *Slay the Spire 2* `0.115.0`.
- The manifest requires game version `0.115.0` or later.
- The build uses BaseLib `3.4.8`.

## 1. Project layout

- `Scripts/` contains the C# gameplay code, including cards, characters, commands, dynamic variables, relics, and content pools. Most gameplay Harmony patches are under `Scripts/Patch/`.
- `STS2_Tomorin_Mod/` contains Godot assets, including images, scenes, animations, materials, and localization. Some of the character and visual integration patches are under `STS2_Tomorin_Mod/Scripts/Patch/`.
- Automated tests, fixtures, and pack verification are under [`tests/`](tests/README.md).

## 2. Installation

1. Close the game and download `STS2_Tomorin_Mod_v1.0.3.zip`. [GitHub release](https://github.com/Asriter/STS2_Tomorin_Mod/releases/tag/v1.0.3)
2. Extract `STS2_Tomorin_Mod`, `BaseLib`, and `BaseLibCompatibilityHelper` into the game's `mods` directory. The archive includes BaseLib 3.4.8 and its compatibility helper.
3. Start the game and enable the mod on the Mods management screen.

When updating, replace the corresponding mod files so you have one copy of Tomorin Mod. You can keep a newer compatible BaseLib installation.

## 3. Build and deployment

### Prerequisites

- Godot 4.5.1 with .NET support (Mono)
- .NET SDK 9.0
- A local *Slay the Spire 2* installation

### Project paths

Check the platform-specific settings in [STS2_Tomorin_Mod.csproj](STS2_Tomorin_Mod.csproj) if the build cannot find the game or Godot. On Windows, `AutoSteamPath` is a candidate path to a Steam library's `steamapps` directory. Set `SteamLibraryPath` to the `steamapps` directory for your installation if the default differs. The project derives `Sts2Path`, `Sts2DataDir`, and `ModsPath` from the platform settings. Set `GodotPath` to your Godot executable for the resource export.

### Build commands

Run `dotnet build` to deploy the DLL and manifest when you change C# code. Run `dotnet publish` to also export and deploy the Godot `.pck` when you add or change images, scenes, animations, materials, or localization.

```bash
dotnet build
dotnet publish
```

The build copies the mod DLL and manifest to `mods/STS2_Tomorin_Mod/`, BaseLib to `mods/BaseLib/`, and the compatibility helper to `mods/BaseLibCompatibilityHelper/`. The first build needs internet access to download the helper if it is missing from the cache. Publish also writes the `.pck` to `mods/STS2_Tomorin_Mod/`. If changed assets still look old in-game, check `GodotPath` and the timestamp of the deployed `.pck`.

## 4. Development plans

The Chinese README lists balance adjustments, more potions, relics and events, a custom Ancient event, and potential additions to animation, audio, visual effects, and encounters. The project tracker records the status of individual items. [Project TODO](docs/TODO.md)

## 5. Credits

- Alchyr maintains the framework this mod uses. [BaseLib](https://github.com/Alchyr/BaseLib-StS2)
