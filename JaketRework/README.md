# JaketRework - Multiplayer Mod for ULTRAKILL

**Version:** 2.1.0  
**Updated by:** LanresX  
**Original Author:** xzxADIxzx

## 🎮 Quick Installation

1. **Copy this entire folder** (`JaketRework`)
2. **Paste into:** `ULTRAKILL\BepInEx\plugins\`
3. **Launch ULTRAKILL** and enjoy multiplayer!

## 📋 Requirements

- **ULTRAKILL** (latest version)
- **BepInEx 5.4.21+** installed

### Don't have BepInEx?

1. Download from: https://github.com/BepInEx/BepInEx/releases
2. Extract to ULTRAKILL folder
3. Run the game once to initialize

## 📁 Folder Structure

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
            ├── README.md (this file)
            └── bundles\
                ├── english.properties
                ├── russian.properties
                └── ... (9 language files total)
```

## ✅ Verify Installation

After launching the game:

1. **Check BepInEx logs** at `ULTRAKILL\BepInEx\LogOutput.log`
   - Should see: `Loading [JaketRework 2.1.0]`
   - Should see: `[INIT] JaketRework has been initialized`

2. **In Main Menu:**
   - WARNING message about JaketRework should appear
   - Press **F1** to open lobby tab

3. **When loading a level:**
   - Welcome message from LanresX should appear

## 🎯 Features

- **Steam Integration** - Create/join lobbies, invite friends
- **Multiple Gamemodes** - Versus, Arms Race, and more
- **Full Synchronization** - Players, enemies, bosses, items
- **Chat & Emotes** - Communicate with other players
- **Customization** - Personalize your character
- **9 Languages** - English, Russian, German, French, and more

## 🎮 Controls

- **F1** - Open lobby tab
- **F2** - Player list
- **F3** - Settings
- **Enter** - Open chat
- **/** - Commands (type `/help` for list)

## ⚠️ Troubleshooting

### "OH NO" appears everywhere

**Problem:** Language files not loading  
**Solution:** Make sure the `bundles` folder with `.properties` files is inside the `JaketRework` folder

### Mod doesn't load

**Problem:** No messages in BepInEx logs  
**Solution:**
- Verify BepInEx is installed correctly
- Check that all files are in the right place
- Make sure you're using BepInEx 5.4.21 or higher

### Game crashes

**Problem:** Conflicts with other mods  
**Solution:**
- Remove old "Jaket" folder if it exists
- Try running with only JaketRework installed
- Check BepInEx logs for errors

## 🔗 Links

- **GitHub:** https://github.com/LanresX/JaketRework
- **Discord:** https://discord.gg/USpt3hCBgn
- **Original Jaket:** https://github.com/xzxADIxzx/Join-and-kill-em-together

## 👥 Credits

- **Original Author:** xzxADIxzx
- **Updated for latest ULTRAKILL:** LanresX
- **Contributors:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas
- **Translators:** Poyozito, Fraku, Theoyeah, Doomguy, Fenicemaster, sSAR, Becon, NotPhobos, Repenkos, Sowler

## 📝 Changelog

### [2.1.0] - 2026-03-05

- Updated for latest ULTRAKILL version (Unity 2022.3.29)
- Fixed all compilation errors and compatibility issues
- Added welcome message with LanresX credit
- Updated branding to JaketRework
- All deprecated APIs updated

---

**Enjoy the multiplayer experience!** 🚀

If you encounter any issues, check the BepInEx logs and visit our Discord for support.
