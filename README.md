[![Discord](https://img.shields.io/badge/discord-server-5865F2?style=for-the-badge&logoColor=white&logo=discord)](https://discord.gg/USpt3hCBgn)
[![Stars](https://img.shields.io/github/stars/LanresX/JaketRework?style=for-the-badge&color=FF77CC)](https://github.com/LanresX/JaketRework)
[![License](https://img.shields.io/github/license/LanresX/JaketRework?style=for-the-badge)](https://github.com/LanresX/JaketRework/blob/main/LICENSE)
[![Version](https://img.shields.io/badge/version-2.1.2-blue?style=for-the-badge)](https://github.com/LanresX/JaketRework/releases)
[![Boosty](https://img.shields.io/badge/support-boosty-orange?style=for-the-badge&logo=data:image/svg+xml;base64,PHN2ZyB3aWR0aD0iMjQiIGhlaWdodD0iMjQiIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgeG1sbnM9Imh0dHA6Ly93d3cudzMub3JnLzIwMDAvc3ZnIj4KPHBhdGggZD0iTTEyIDJMMiAyMkgyMkwxMiAyWiIgZmlsbD0id2hpdGUiLz4KPC9zdmc+)](https://boosty.to/lanres)

<div align="center">
  <img src="assets/icon.png" alt="JaketRework Logo" width="200"/>
  
  # JaketRework
  
  **Multiplayer mod for ULTRAKILL**
  
  *Updated and maintained by [LanresX](https://github.com/LanresX)*
  
  [Installation](#installation) • [Features](#features) • [Building](#building) • [Discord](https://discord.gg/USpt3hCBgn)
</div>

---

## 📖 About

**JaketRework** is an updated version of the original [Jaket](https://github.com/xzxADIxzx/Join-and-kill-em-together) multiplayer mod for ULTRAKILL, maintained and updated for compatibility with the latest game versions.

This mod brings full multiplayer functionality to ULTRAKILL, featuring cooperative campaign, competitive versus modes, and comprehensive synchronization of players, enemies, bosses, and game mechanics.

### What's New in JaketRework?

- ✅ **Updated for latest ULTRAKILL** (Unity 2022.3.29f1)
- ✅ **Fixed all compatibility issues** with modern game versions
- ✅ **Active maintenance** and bug fixes
- ✅ **All original Jaket features** preserved and working
- ✅ **Welcome messages** from the developer
- ✅ **Updated branding** and documentation

---

## ✨ Features

### 🎮 Steam Integration
- **Create lobbies** - Public, friends-only, or private
- **Invite friends** - Using Steam overlay or lobby codes
- **Rich presence** - See what your friends are playing
- **Lobby settings** - Customize rules and gameplay options

### 🖥️ User Interface
- **Lobby configuration** - Full control over multiplayer settings
- **Player list** - See who's in your game (Press **F2**)
- **Settings menu** - Customize your experience (Press **F3**)
- **Map indicators** - Find other players easily
- **Lobby browser** - Discover and join public games
- **In-game chat** - Communicate with other players (Press **Enter**)

### 👥 Player Interaction
- **Multiple teams** - Up to 5 teams for co-op or versus
- **Various gamemodes** - Cooperative campaign, versus, Arms Race, and more
- **Emote wheel** - Express yourself with emotes
- **Pointers** - Guide teammates in the right direction
- **Custom sprays** - Upload and display your own images
- **TTS support** - Sam TTS Engine via `/tts` command
- **Extended coin mechanics** - Enhanced coin interactions
- **Voting system** - Skip cutscenes or choose dialog options together

### 🔄 Full Synchronization
- **Players** - Weapons, colors, arms, hook, animations, particles, explosions, head rotation
- **Combat** - All hitscans from players and enemies
- **Projectiles** - Nails, sawblades, rockets, and more
- **Items** - Torches, skulls, plushies, and other objects
- **Mission events** - All actions and triggers during levels
- **Enemies** - Full enemy behavior and AI
- **Bosses** - Unique boss attacks and mechanics
- **Cyber Grind** - Complete wave synchronization
- **Fishing level** - Fishing mechanics and catches

### 🎨 Custom Content
- **New plushies** - V2, V3, and Jaket developer plushies
- **Custom artwork** - New art for special levels
- **Character customization** - Personalize your appearance

### 🌍 Multilingual Support
JaketRework is available in 9 languages:
- 🇵🇹 Portuguese (Poyozit)
- 🇬🇧 English (xzxADIxzx)
- 🇵🇭 Filipino (Fraku)
- 🇫🇷 French (Theoyeah)
- 🇩🇪 German (Doomguy)
- 🇮🇹 Italian (Fenicemaster & sSAR)
- 🇵🇱 Polish (Becon)
- 🇷🇺 Russian (xzxADIxzx)
- 🇪🇸 Spanish (NotPhobos)
- 🇺🇦 Ukrainian (Sowler)

---

## 🎯 Version Compatibility

| Component | Version | Notes |
|-----------|---------|-------|
| **JaketRework** | 2.1.2 | Current release |
| **ULTRAKILL** | Latest | Unity 2022.3.29f1 |
| **BepInEx** | 5.4.21+ | Tested with 5.4.23.4 |
| **Unity** | 2022.3.29 | Game engine version |

This version is actively maintained and updated for the latest ULTRAKILL releases. If you experience issues, ensure your game and BepInEx are up to date.

---

## 📥 Installation

### Download from GitHub

1. **Download the latest release**
   - Go to [Releases](https://github.com/LanresX/JaketRework/releases)
   - Download `JaketRework-2.1.0.zip`

2. **Extract the archive**
   - You'll get a `JaketRework` folder

3. **Install to ULTRAKILL**
   - Copy the entire `JaketRework` folder
   - Paste into: `ULTRAKILL\BepInEx\plugins\`
   - Final path: `ULTRAKILL\BepInEx\plugins\JaketRework\`

4. **Launch the game**
   - Press **F1** in main menu to open lobby tab
   - You're ready to play!

### Prerequisites

Before installing JaketRework, you need:

**BepInEx 5.4.21 or higher**
1. Download from [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases)
2. Extract to your ULTRAKILL folder
3. Run the game once to initialize BepInEx
4. Close the game

**Verify BepInEx Installation:**
- Check that `ULTRAKILL\BepInEx\` folder exists
- Check that `ULTRAKILL\BepInEx\LogOutput.log` was created after first launch

### Folder Structure

After installation, your folder should look like this:

```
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

### Verify Installation

After launching ULTRAKILL:

1. **Check BepInEx log** at `ULTRAKILL\BepInEx\LogOutput.log`
   - Should see: `Loading [JaketRework 2.1.0]`
   - Should see: `[INIT] JaketRework has been initialized`

2. **In main menu:**
   - WARNING message about JaketRework should appear
   - Press **F1** to open lobby tab

3. **Load any level:**
   - Welcome message from LanresX should appear in chat

### Troubleshooting

**"OH NO" appears everywhere**
- Language files not loading
- Solution: Ensure `bundles\` folder with `.properties` files exists inside `JaketRework\` folder

**Mod doesn't load**
- BepInEx not installed correctly
- Solution: Verify BepInEx installation, check `LogOutput.log` for errors

**Game crashes**
- Mod conflicts
- Solution: Remove old "Jaket" folder if it exists, try with only JaketRework installed

For more help, join the [Discord server](https://discord.gg/USpt3hCBgn).

---

## 🎮 Controls

| Key | Action |
|-----|--------|
| **F1** | Open lobby tab |
| **F2** | Open player list |
| **F3** | Open settings |
| **Enter** | Open chat |
| **/** | Commands (type `/help` for list) |

---

## 🔨 Building from Source

Want to compile JaketRework yourself? Here's how!

### Prerequisites

- **.NET SDK 8.0 or higher** - [Download](https://dotnet.microsoft.com/download)
- **Git** - For cloning the repository
- **ULTRAKILL** - Installed via Steam
- **BepInEx 5.4.21+** - Installed in your ULTRAKILL directory

**Note:** You only need this if you want to modify the mod or build from source. Regular users should use the [installation instructions](#installation) above.

### Quick Build

1. **Clone the repository**
   ```bash
   git clone https://github.com/LanresX/JaketRework.git
   cd JaketRework
   ```

2. **Configure game path**
   
   Edit `Path.props` and set your ULTRAKILL installation path:
   ```xml
   <PropertyGroup>
     <GamePath>C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL</GamePath>
   </PropertyGroup>
   ```
   **Important:** Use forward slashes `/` even on Windows!

3. **Build the project**
   ```bash
   dotnet build
   ```
   Or use the build script:
   ```bash
   ./build.sh -ri
   ```

4. **Locate the output files**
   - `JaketRework.dll` → `bin/Debug/netstandard2.1/`
   - `assets.bundle` → `assets/`
   - `icon.png` → `assets/`
   - `*.properties` → `assets/bundles/`
   - `manifest.json` → root folder

5. **Deploy to game**
   
   Copy all files to `ULTRAKILL/BepInEx/plugins/JaketRework/`
   
   Or use the build script:
   ```bash
   ./build.sh -rid "C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL/BepInEx/plugins/JaketRework"
   ```

### Build Configurations

- **Debug** - For development with debug symbols
- **Release** - Optimized build for distribution

```bash
dotnet build -c Release
```

### Troubleshooting Build Issues

For detailed build instructions and troubleshooting, see [BUILD.md](BUILD.md).

Common issues:
- **Missing references** - Ensure ULTRAKILL and BepInEx are installed
- **Wrong Unity version** - Check that game path in `Path.props` is correct
- **Build errors** - Check `build-errors.txt` for details

---

## 📝 Changelog

### [2.1.0] - 2026-03-05

**Updated by LanresX**

- ✅ Updated for latest ULTRAKILL version (Unity 2022.3.29f1)
- ✅ Fixed all compilation errors and compatibility issues
- ✅ Updated all deprecated APIs to modern equivalents
- ✅ Added welcome message with LanresX credit
- ✅ Updated branding to JaketRework
- ✅ Improved documentation and installation guides
- ✅ Fixed language file loading issues
- ✅ All features from original Jaket preserved and working

For full changelog history, see [CHANGELOG.md](CHANGELOG.md).

---

## 👥 Credits

### JaketRework
- **Maintainer & Updates:** [LanresX](https://github.com/LanresX)

### Original Jaket
- **Original Author:** [xzxADIxzx](https://github.com/xzxADIxzx)
- **Contributors:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas

### Translations
- **Portuguese:** Poyozito
- **Filipino:** Fraku
- **French:** Theoyeah
- **German:** Doomguy
- **Italian:** Fenicemaster, sSAR
- **Polish:** Becon
- **Russian:** xzxADIxzx
- **Spanish:** NotPhobos
- **Ukrainian:** Repenkos, Sowler

---

## 💖 Sponsor this Project

Support the development of JaketRework:

- **☕ Buy me a coffee:** [buymeacoffee.com/adithedev](https://buymeacoffee.com/adithedev) (Original Jaket)
- **💰 Support LanresX:** [boosty.to/lanres](https://boosty.to/lanres) (JaketRework maintainer)
- **💵 PayPal:** [paypal.com/donate](https://www.paypal.com/donate/?hosted_button_id=7CW4FQWVBHQVS) (Original Jaket)

---

## 🔗 Links

- **GitHub Repository:** https://github.com/LanresX/JaketRework
- **Discord Server:** https://discord.gg/USpt3hCBgn
- **Reworker's Discord:** @lanres
- **Original Jaket:** https://github.com/xzxADIxzx/Join-and-kill-em-together

---

## 📜 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

## 💬 Support

Need help? Have questions?

- **Discord:** Join our [Discord server](https://discord.gg/USpt3hCBgn)
- **Issues:** Report bugs on [GitHub Issues](https://github.com/LanresX/JaketRework/issues)
- **Discussions:** Ask questions in [GitHub Discussions](https://github.com/LanresX/JaketRework/discussions)

---

<div align="center">
  
  **Enjoy the multiplayer experience!** 🚀
  
  *If you like JaketRework, consider giving it a ⭐ on GitHub!*
  
  Made with ❤️ by the ULTRAKILL community
  
</div>
