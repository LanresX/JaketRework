# JaketRework

**Updated Jaket multiplayer mod for latest ULTRAKILL version**

Maintained by [LanresX](https://github.com/LanresX) | Original by [xzxADIxzx](https://github.com/xzxADIxzx)

---

## What is this?

JaketRework is an updated version of the popular Jaket multiplayer mod, ported to work with the latest ULTRAKILL version (Unity 2022.3.29). All original features are preserved and working.

---

## Features

### Multiplayer
- **Steam Integration** - Create/join lobbies, invite friends
- **Up to 5 teams** - Co-op campaign or competitive versus
- **Multiple gamemodes** - Campaign, Versus, Arms Race, and more
- **Full synchronization** - Players, enemies, bosses, items, projectiles

### Communication
- **In-game chat** - Press Enter to chat
- **Emotes** - Express yourself
- **Pointers** - Guide teammates
- **Custom sprays** - Upload your own images
- **TTS support** - `/tts` command

### UI
- **F1** - Lobby tab
- **F2** - Player list
- **F3** - Settings
- **Lobby browser** - Find public games
- **Map indicators** - Locate other players

### Content
- **9 languages** - English, Russian, German, French, Italian, Polish, Portuguese, Spanish, Ukrainian
- **Custom plushies** - V2, V3, and developer plushies
- **Character customization** - Personalize your look

---

## What's New in 2.1.3

- Enabled host-authoritative Cyber Grind wave sync (pattern, enemies, wave IDs, buffs, and spectator exit on wave revive)
- Fixed duplicate/triple enemy spawns for fast-dying enemies (`Drone`, `Stalker`, `Virtue`, `Providence`) with `HasBeenBound` tracking and `OP_DEATH` tombstones
- Added HP rubberband guard after local hits and raised kill acceptance for `Idol`, `Stalker`, and `FleshPanopticon`
- Removed auto-ban on picking up campaign items (`type.IsItem()`) in `Subject.cs`
- Fixed `RemotePlayer.Punch` destroyed-`Animator` `NullReferenceException` and added missing Unity checks in `Create`/`HasAliveAgent`
- Added `com.eternalUnion.pluginConfigurator` and `dev.flazhik.handpaint` to compatible mod IDs

---

## Links

- **GitHub:** https://github.com/LanresX/JaketRework
- **Discord:** https://discord.gg/USpt3hCBgn
- **Support:** https://boosty.to/lanres

---

## Credits

**Maintainer:** LanresX  
**Original Author:** xzxADIxzx  
**Contributors:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas  
**Translators:** Poyozito, Fraku, Theoyeah, Doomguy, Fenicemaster, sSAR, Becon, NotPhobos, Repenkos, Sowler
