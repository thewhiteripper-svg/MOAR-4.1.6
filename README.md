# **[DewardianDevs's MOAR](https://hub.sp-tarkov.com/files/file/1059-moar-bagels-ultra-lite-spawn-mod/#overview) - The lite spawn mod**

Server mod for **SPT 5.0.x (Single Player Tushonka) / EFT 1.3.5**, ported from the
SPT 3.11 TypeScript mod. The old TypeScript sources are kept under
[`legacy/spt-3.11/`](legacy/spt-3.11) for reference; the 3.x mods cannot run on
the C# server.

MOAR replaces the vanilla wave system with its own:

- Scav / marksman / PMC waves scaled per map (`config/mapConfig.json`), spread
  across the raid with optional spawn smoothing.
- Boss chance adjustments and invasions (`config/bossConfig.json`), random
  raider/rogue groups, and optional zombie waves.
- Spawn-point classification and nearest-point culling per map, with a single
  randomly chosen player spawn.
- Raid presets (weighted random by default) re-rolled after every raid.

## Install

1. Copy `DewardianDev-MOAR` into `SPT_Runtime/user/mods/` (the folder must
   contain `MOAR.dll` and the `config/` folder).
2. Install the client plugin from the separate **MOAR-Client**
   project into `BepInEx/plugins/MOAR/` (BepInEx 6 / IL2CPP) — it provides the
   in-game settings menu (ConfigurationManager) and spawn-point editing hotkeys.
3. Optionally edit `config/config.json` (and friends) in the server mod folder.
4. Start the server, then the game.

There is no `order.json` in SPT; load order is handled by the server.

## Configuration

Server-side files live in `config/` inside the mod folder:

| File | Purpose |
| --- | --- |
| `config.json` | Main toggles/quantities (also editable in-game via the client) |
| `mapConfig.json` | Per-map wave counts, delays, culling distances, hot zones |
| `bossConfig.json` | Per-map boss spawn chances (0 = never) |
| `advancedConfig.json` | Spawn culling, marksman tweaks, boss performance fixes |
| `Presets.json` / `PresetWeightings.json` | Raid presets and their random weights |
| `Spawns/*.json` | Custom player/pmc/scav/sniper spawn coordinates (editable in-game with hotkeys) |

In-game settings are pushed to the server by the client plugin; the server
config file values are the defaults used when the client has not overridden them.

## Building the server mod

Requires the .NET 10 SDK and an SPT 5.0 install (the project references the
server assemblies in `SPT_Runtime/` directly).

```powershell
# from this folder; copies the mod into the game install automatically
dotnet build -c Release
```

- Default game path is `..\..` relative to this folder (i.e. the standard
  `<SPT>\projects\MOAR` layout). Override with `-p:SptGamePath="D:\SPT"`.
- Use `-p:CopyToGame=false` to only build into `bin/`.
- Release builds also produce `ReleaseZip/DewardianDev-MOAR-<version>.zip`
  with the `SPT_Runtime/user/mods/DewardianDev-MOAR/` layout.

## Building the client plugin

See the separate `MOAR-Client` solution (BepInEx 6 / IL2CPP, net10.0). Building
it copies `MOAR.dll` into `BepInEx/plugins/MOAR/`.
