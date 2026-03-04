# Changelog

All notable changes to the Jaket multiplayer mod for ULTRAKILL will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.1.0] - 2026-03-05

### Changed
- **Updated for ULTRAKILL Unity 2022.3.29 compatibility**
  - Updated all Unity API calls to match Unity 2022.3.29f1
  - Switched from NuGet package references to direct DLL references for improved reliability
  - Updated C# language version from 14.0 to 12.0 for .NET SDK 8.0 compatibility

### Fixed
- **Unity API Breaking Changes**
  - Fixed `Color32.rgba` field access (now private in Unity 2022.3.x) - replaced with component-wise serialization (r, g, b, a)
  - Fixed `AudioSource.PlayOneShotHelper` removal - replaced with `AudioSource.PlayOneShot` + pitch property
  - Added missing Unity module references (UIModule, AssetBundleModule, JSONSerializeModule, UnityWebRequestModule, ImageConversionModule)

- **C# Syntax Updates**
  - Converted C# 14.0 extension type syntax to traditional extension methods
  - Renamed `Friend.AccId` property to `GetAccId()` method to avoid naming conflicts

### Technical Details
- **Build Requirements:**
  - .NET SDK 8.0 or higher
  - Unity 2022.3.29 compatible ULTRAKILL installation
  - BepInEx 5.4.21 or higher (tested with 5.4.23.4)

- **Dependencies Updated:**
  - All game library references now point to Unity 2022.3.29 assemblies
  - Direct DLL references replace NuGet packages for BepInEx and Unity modules

### For Developers
If you're building from source, note these changes:
1. Update your `Path.props` file with the correct ULTRAKILL installation path
2. Ensure your ULTRAKILL installation is up to date (Unity 2022.3.29)
3. Verify BepInEx 5.4.21+ is installed in your ULTRAKILL directory
4. The project now uses direct DLL references instead of NuGet packages

### For Users
This update maintains full compatibility with existing save data and multiplayer sessions. No action is required beyond updating the mod through your mod manager or manually replacing the files.

---

## [2.0.x] - Previous Versions

Previous versions of Jaket were compatible with earlier ULTRAKILL releases. See the [GitHub releases](https://github.com/xzxADIxzx/Join-and-kill-em-together/releases) for historical changelog information.

---

## Version Compatibility Matrix

| Jaket Version | ULTRAKILL Unity Version | BepInEx Version | .NET SDK (for building) |
|---------------|-------------------------|-----------------|-------------------------|
| 2.1.0         | 2022.3.29f1            | 5.4.21+         | 8.0+                    |
| 2.0.x         | Earlier versions       | 5.4.21          | 8.0+                    |

---

## Breaking Changes for Developers

### Version 2.1.0

**API Changes:**
- `Color32.rgba` → Use `Color32.r`, `Color32.g`, `Color32.b`, `Color32.a` individually
- `AudioSource.PlayOneShotHelper(source, clip, pitch)` → Use `source.pitch = pitch; source.PlayOneShot(clip);`
- `Friend.AccId` property → Use `Friend.GetAccId()` method

**Build Configuration:**
- NuGet packages replaced with direct DLL references
- Additional Unity module references required in .csproj
- C# language version changed from 14.0 to 12.0

**No Breaking Changes for Users:**
- All changes are internal to the mod implementation
- Existing save data, settings, and multiplayer compatibility maintained
- No changes to user-facing features or commands

---

## Support

For issues, questions, or suggestions:
- Join our [Discord server](https://discord.gg/USpt3hCBgn)
- Report bugs on [GitHub Issues](https://github.com/xzxADIxzx/Join-and-kill-em-together/issues)
- Check the [README](README.md) for installation and building instructions
