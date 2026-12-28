<p align="center">
  <a href="README.md"><img src="https://img.shields.io/badge/Language-English-blue?style=for-the-badge" alt="English"></a>
  <a href="README.ru.md"><img src="https://img.shields.io/badge/Язык-Русский-red?style=for-the-badge" alt="Русский"></a>
</p>

<p align="center">
  <a href="https://discord.gg/USpt3hCBgn"><img src="https://img.shields.io/badge/discord-server-5865F2?style=for-the-badge&logoColor=white&logo=discord" alt="Discord"></a>
  <a href="https://github.com/LanresX/JaketRework"><img src="https://img.shields.io/github/stars/LanresX/JaketRework?style=for-the-badge&color=FF77CC" alt="Stars"></a>
  <a href="https://github.com/LanresX/JaketRework/blob/main/LICENSE"><img src="https://img.shields.io/github/license/LanresX/JaketRework?style=for-the-badge" alt="License"></a>
  <a href="https://github.com/LanresX/JaketRework/releases"><img src="https://img.shields.io/badge/version-2.1.6-blue?style=for-the-badge" alt="Version"></a>
  <a href="https://boosty.to/lanres"><img src="https://img.shields.io/badge/support-boosty-orange?style=for-the-badge" alt="Boosty"></a>
</p>

<div align="center">
  <img src="assets/icon.png" alt="JaketRework Logo" width="180"/>

  # JaketRework

  Multiplayer mod for ULTRAKILL.
  Maintained by [LanresX](https://github.com/LanresX). Based on [Jaket](https://github.com/xzxADIxzx/Join-and-kill-em-together) by xzxADIxzx.

  [Installation](#installation) · [Connecting](#connecting-to-a-lobby) · [Controls](#controls) · [Building](#building-from-source) · [Changelog](#changelog)
</div>

---

## About

JaketRework keeps the original Jaket multiplayer mod working on current ULTRAKILL builds (`Unity 2022.3.29f1`). It adds Steam lobbies, co-op campaign, versus modes, and synchronization for players, combat, items, enemies, doors, and altars.

Networking runs through Spacewar (so players on pirated copies can join). Steam must be running, and every player in the lobby should run the same version of the mod.

## Installation

### Option 1: Thunderstore Mod Manager / r2modman

1. Install **BepInExPack** in your ULTRAKILL profile.
2. Remove or disable any older copy of Jaket or JaketRework.
3. Download the latest archive from [Releases](https://github.com/LanresX/JaketRework/releases) (`JaketRework-2.1.6.zip`).
4. In the mod manager, go to **Settings → Profile → Import local mod** and select the archive.
5. Make sure Steam is running, then click **Start modded**.

### Option 2: Manual installation

1. Download **BepInEx 5 (x64, 5.4.21 or newer)** from [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases), extract it into your `ULTRAKILL` folder, run the game once, and close it.
2. Delete any old standalone `JaketRework.dll` left directly inside `BepInEx\plugins\`, as well as any old `Jaket` folder.
3. Create the directory `ULTRAKILL\BepInEx\plugins\JaketRework\`.
4. Extract all contents of the release archive into that directory so `assets.bundle` and `bundles\` sit next to `JaketRework.dll`:

```text
ULTRAKILL\
└── BepInEx\
    └── plugins\
        └── JaketRework\
            ├── JaketRework.dll
            ├── assets.bundle
            ├── icon.png
            ├── manifest.json
            ├── README.md
            └── bundles\
                ├── english.properties
                ├── russian.properties
                └── ... (9 language files)
```

5. Open Steam, then launch **`ULTRAKILL.exe` directly** instead of pressing Play in Steam.

### Verify installation

After launch, check `ULTRAKILL\BepInEx\LogOutput.log` for:

```text
Loading [JaketRework 2.1.6]
[INIT] JaketRework has been initialized
```

Press **F1** in the main menu to open the lobby tab. After loading a level, a welcome message appears in chat.

## Connecting to a lobby

1. Open Steam before launching ULTRAKILL on every PC.
2. **Host:**
   - Open the lobby tab (**F1**) and click **Create a Lobby**.
   - Set visibility to **Public** or **Friends Only**, or copy the lobby code / invite via Steam.
3. **Client:**
   - Join via **Browse Public Lobbies**, **Join by Code**, or a Steam invite.
   - The client automatically loads the host's current level.

## Troubleshooting

- **Steam shows ULTRAKILL instead of Spacewar:** Launch the game via `ULTRAKILL.exe` or your mod manager (**Start modded**), not Steam's Play button.
- **`OH NO` appears in UI text:** The `bundles\` folder with `.properties` files is missing next to `JaketRework.dll`.
- **Mod does not load:** Check that BepInEx 5 x64 is installed and review `ULTRAKILL\BepInEx\LogOutput.log` for errors.
- **Crashes on startup or join:** Remove old `Jaket` folders and verify all players run `2.1.6`.
- **Reporting network bugs:** Attach the latest log from `ULTRAKILL\BepInEx\plugins\JaketRework\logs\` (records `[LOBY]`, `[NET]`, `[SERVER]`, `[CLIENT]`, and `[STEAM-NET]` events).

## Controls

| Key | Action |
|-----|--------|
| **F1** | Open lobby tab |
| **F2** | Open player list |
| **F3** | Open settings |
| **Enter** | Open chat |
| `/` | Run chat command (type `/help` for the list) |

## Features

- **Steam lobbies & P2P:** Public, friends-only, and private lobbies, Steam invites, lobby codes, public lobby browser, and Rich Presence.
- **Modes & teams:** Up to 5 teams, co-op campaign, versus, Arena, Arms Race, Paint the World, Hide and Seek, Boss Rush, and Hardcore.
- **Player interaction:** Chat, emote wheel, map pings, player indicators, custom PNG/JPEG sprays (max 512 KB, dimension-checked), SAM TTS (`/tts`), and character cosmetics.
- **World & combat sync:** Player movement, weapons, colors, arms, hook, animations, hitscans, projectiles (nails, sawblades, rockets, cannonballs, screwdriver), coins, items (skulls, torches, fish, plushies), enemies, Cyber Grind waves, doors (`DoorSync`), altars (`AltarSync`), and optional AngryLevelLoader custom levels.
- **Languages:** 9 bundled `.properties` files (English, Russian, Ukrainian, Polish, Italian, German, French, Filipino, Brazilian Portuguese). Missing keys and Spanish fall back to English automatically.

## Compatibility

| Component | Version | Notes |
|-----------|---------|-------|
| JaketRework | `2.1.6` | Current release |
| ULTRAKILL | Latest | Unity `2022.3.29f1` |
| BepInEx | `5.4.21+` | Tested on `5.4.23.4` (x64) |
| Unity | `2022.3.29f1` | Game runtime |

## Building from source

Requires **.NET SDK 8.0+**, **Git**, **ULTRAKILL** (Steam), and **BepInEx 5.4.21+**.

1. Clone the repository:
   ```bash
   git clone https://github.com/LanresX/JaketRework.git
   cd JaketRework
   ```
2. Set your game directory in `Path.props` using forward slashes:
   ```xml
   <GamePath>C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL</GamePath>
   ```
3. Build Release:
   ```bash
   dotnet build Jaket.csproj -c Release
   ```
4. Copy `bin/Release/netstandard2.1/JaketRework.dll`, `assets/assets.bundle`, `assets/icon.png`, `manifest.json`, `README.md`, and `assets/bundles/` into `ULTRAKILL/BepInEx/plugins/JaketRework/`.

## Changelog

### 2.1.6 (2026-12-25)

#### Fixes
- Fixed Deathcatchers spawning without their protective case on clients in Cyber Grind.
- The protective case now opens in sync with the host and is removed right after the Deathcatcher is destroyed.
- Host now accepts client kills on open Deathcatchers instead of rejecting them and respawning the enemy.

### 2.1.5 (2026-12-23)

#### What's new
- Added Spawner Arm sync for host and clients: spawning enemies, props, tools, building blocks, water blocks, deletions, and loading already placed objects for players who join later.
- All players in the lobby need to update to 2.1.5 (new network packet added).

#### Fixes
- Fixed Gutterman and Guttertank spawning on clients and cleaned up leftover Deathcatcher containers after waves.
- Fixed Deathcatcher state and synced its revived enemies so they look like in the base game on clients.
- Stopped teleporting enemies (Power, Mindflayer) from spawning fake client-side teleport effects.

### 2.1.4 (2026-12-22)

#### Fixes
- Fixed leftover Cyber Grind enemies staying alive on the host while invisible and unkillable for clients.
- Missing or prematurely killed enemies now reappear on clients automatically when the host still has them alive.
- Wave transitions no longer delete or permanently hide enemies that are still alive on the host, and reset properly when restarting Cyber Grind.
- Clients now re-request the Cyber Grind arena if a new wave arrives before its number.
- Raised the per-wave Cyber Grind spawn cap.

### 2.1.3 (2026-12-21)

#### What's new
- Cyber Grind waves are synced from the host: same arena layout, same enemies, and same health/speed buffs.
- Respawning on a new Cyber Grind wave now properly exits spectator mode.
- All players in the lobby need to update to 2.1.3 (the network format changed).

#### Fixes
- Fixed duplicate and triple enemy spawns when an enemy dies or explodes early.
- Stopped enemy HP from snapping back up right after a client hits it.
- Client kills are no longer ignored for Idols, Stalkers, and low-HP Flesh Panopticons.
- Removed auto-ban for clients picking up level items (skulls, torches, etc.) — kept only the spam limit.
- Fixed a crash with another player's punch animation and added extra safety checks for players and respawning.
- Fixed a false incompatible-mod warning for PluginConfigurator and HandPaint.

### 2.1.2 (2026-12-20)
- Added `EnemySync`, `DoorSync`, `AltarSync`, `P2PConnection`, `SpacewarPatch`, and `AngryCompat`.
- Added bounds checking to packet `Reader`/`Writer`, fixed `Entity` hijack checks, capped spray allocations, and validated PNG/JPEG headers before decoding.
- Moved Addressables and Steam lobby async callbacks onto the Unity main thread and made `Events.Tasks` and `Log` thread-safe.
- Fixed projectile, player, coin, item, hitscan, melee PvP, and `Gameflow` / `World` bugs (including `DivideByZeroException` in `HealOnKill` and host handling in Arms Race).
- Fixed duplicate `gameconfig.briefs.No7` keys in Italian, Polish, and Ukrainian bundles, cleared broken German format strings, and added English fallback in `Bundle.Load()`.
- Fixed UI rebinding, privilege editing, lobby search, and SAM TTS bounds/audio cleanup.
- Pointed the update checker at `LanresX/JaketRework` and disabled `Version.DEBUG`.

### 2.1.1
- Fixed false positives in the incompatible-mods check (ignored BepInEx system plugins).
- Added null checks in `Server.Update` and `Client.Update`.

### 2.1.0 (2026-03-05)
- Updated Jaket for Unity `2022.3.29f1` and modern ULTRAKILL APIs.
- Rebranded the project as JaketRework under LanresX.

## Credits

- **JaketRework maintainer:** [LanresX](https://github.com/LanresX) (Discord: `@lanres2`)
- **Original Jaket author:** [xzxADIxzx](https://github.com/xzxADIxzx)
- **Original contributors:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas
- **Translators:** Poyozito (Portuguese), Fraku (Filipino), Theoyeah (French), Doomguy (German), Fenicemaster & sSAR (Italian), Becon (Polish), xzxADIxzx (Russian), NotPhobos (Spanish), Repenkos & Sowler (Ukrainian)

## Links & support

- **GitHub:** https://github.com/LanresX/JaketRework
- **Issues & Discussions:** [Issues](https://github.com/LanresX/JaketRework/issues) · [Discussions](https://github.com/LanresX/JaketRework/discussions)
- **Discord:** https://discord.gg/USpt3hCBgn
- **Support LanresX:** [Boosty](https://boosty.to/lanres)
- **Support original Jaket author:** [Buy Me a Coffee](https://buymeacoffee.com/adithedev) · [PayPal](https://www.paypal.com/donate/?hosted_button_id=7CW4FQWVBHQVS)
- **Original repository:** https://github.com/xzxADIxzx/Join-and-kill-em-together

## License

MIT License. See [LICENSE](LICENSE).
