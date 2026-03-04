# Building JaketRework from Source

This guide provides detailed instructions for building the JaketRework multiplayer mod for ULTRAKILL from source code.

**Note:** This is a reworked version of the original Jaket mod, updated for compatibility with the latest ULTRAKILL version.

## Prerequisites

Before you begin, ensure you have the following installed:

### Required Software

1. **.NET SDK 8.0 or higher**
   - Download from: https://dotnet.microsoft.com/download
   - Verify installation: `dotnet --version`
   - Minimum version: 8.0

2. **Git**
   - Download from: https://git-scm.com/downloads
   - Verify installation: `git --version`

3. **ULTRAKILL**
   - Must be installed via Steam
   - Must be up to date (Unity 2022.3.29 or compatible)
   - Default path: `C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL`

4. **BepInEx 5.4.21 or higher**
   - Download from: https://github.com/BepInEx/BepInEx/releases
   - Must be installed in your ULTRAKILL directory
   - Installation guide: https://docs.bepinex.dev/articles/user_guide/installation/index.html

### Optional Tools

- **Visual Studio 2022** or **Visual Studio Code** for code editing
- **JetBrains Rider** as an alternative IDE

## Quick Start

```bash
# Clone the repository
git clone https://github.com/xzxADIxzx/Join-and-kill-em-together.git
cd Join-and-kill-em-together

# Configure the game path (edit Path.props)
# Set GamePath to your ULTRAKILL installation directory

# Build the project
dotnet build

# Or use the build script (Linux/macOS/Git Bash)
./build.sh -ri
```

## Detailed Build Instructions

### Step 1: Clone the Repository

```bash
git clone https://github.com/xzxADIxzx/Join-and-kill-em-together.git
cd Join-and-kill-em-together
```

### Step 2: Configure Path.props

Open the `Path.props` file in the root directory and set the `GamePath` to your ULTRAKILL installation:

```xml
<Project>
  <PropertyGroup>
    <!-- Windows (default Steam installation) -->
    <GamePath>C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL</GamePath>
    
    <!-- Linux example -->
    <!-- <GamePath>$(HOME)/.local/share/Steam/steamapps/common/ULTRAKILL</GamePath> -->
    
    <ManagedPath>$(GamePath)/ULTRAKILL_Data/Managed</ManagedPath>
    <BepInExCorePath>$(GamePath)/BepInEx/core</BepInExCorePath>
  </PropertyGroup>
</Project>
```

**Important Notes:**
- Use forward slashes (`/`) in paths, even on Windows
- The path should point to the ULTRAKILL root directory (not the executable)
- Verify that `ULTRAKILL_Data/Managed` and `BepInEx/core` exist in this directory

### Step 3: Verify Dependencies

The build process will automatically reference the following from your ULTRAKILL installation:

**Game Libraries** (from `ULTRAKILL_Data/Managed`):
- Assembly-CSharp.dll
- Facepunch.Steamworks.Win64.dll
- plog.dll
- Unity.Addressables.dll
- Unity.ResourceManager.dll
- Unity.TextMeshPro.dll
- UnityEngine.UI.dll
- UnityUIExtensions.dll
- Various UnityEngine module DLLs

**BepInEx Libraries** (from `BepInEx/core`):
- BepInEx.dll
- 0Harmony.dll

### Step 4: Build the Project

#### Option A: Using dotnet CLI (Recommended)

```bash
# Build in Debug mode
dotnet build

# Build in Release mode
dotnet build -c Release

# Clean and rebuild
dotnet clean
dotnet build
```

#### Option B: Using build.sh Script (Linux/macOS/Git Bash)

```bash
# Build only
./build.sh -ri

# Build and deploy to a specific path
./build.sh -rid /path/to/ULTRAKILL/BepInEx/plugins/Jaket
```

The build script will:
1. Compile the project
2. Copy `Jaket.dll` to the specified path
3. Copy `assets.bundle`, `icon.png`, and `*.properties` files
4. Copy `manifest.json`

#### Option C: Using Visual Studio or Rider

1. Open `Jaket.csproj` in your IDE
2. Build the solution (Ctrl+Shift+B in Visual Studio)
3. The output will be in `bin/Debug/netstandard2.1/` or `bin/Release/netstandard2.1/`

### Step 5: Locate Build Output

After a successful build, you'll find:

```
bin/Debug/netstandard2.1/
├── JaketRework.dll    # Main mod DLL
└── JaketRework.pdb    # Debug symbols (optional)
```

You also need these files from the repository:

```
assets/
├── assets.bundle      # Asset bundle
├── icon.png          # Mod icon
└── bundles/
    ├── english.properties
    ├── russian.properties
    └── ... (other language files)

manifest.json         # Mod manifest
```

### Step 6: Install the Mod

#### Manual Installation

1. Navigate to your ULTRAKILL BepInEx plugins folder:
   ```
   ULTRAKILL/BepInEx/plugins/
   ```

2. Create a `JaketRework` subfolder if it doesn't exist

3. Copy the following files into `ULTRAKILL/BepInEx/plugins/JaketRework/`:
   - `JaketRework.dll` (from `bin/Debug/netstandard2.1/`)
   - `assets.bundle` (from `assets/`)
   - `icon.png` (from `assets/`)
   - `*.properties` files (from `assets/bundles/`)
   - `manifest.json` (from root)

#### Using build.sh Script

```bash
./build.sh -rid "C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL/BepInEx/plugins/JaketRework"
```

This will automatically copy all required files to the specified directory.

## Troubleshooting

### Build Fails: "Cannot find Assembly-CSharp.dll"

**Problem:** The build cannot locate game dependencies.

**Solution:**
1. Verify `GamePath` in `Path.props` is correct
2. Check that `ULTRAKILL_Data/Managed/Assembly-CSharp.dll` exists
3. Ensure ULTRAKILL is installed and up to date

### Build Fails: "Cannot find BepInEx.dll"

**Problem:** BepInEx is not installed or path is incorrect.

**Solution:**
1. Install BepInEx 5.4.21+ in your ULTRAKILL directory
2. Verify `BepInEx/core/BepInEx.dll` exists
3. Run ULTRAKILL once to ensure BepInEx is properly installed

### Build Fails: Unity Module Errors

**Problem:** Unity version mismatch or missing modules.

**Solution:**
1. Update ULTRAKILL to the latest version
2. Verify Unity version is 2022.3.29 or compatible
3. Check that all Unity module DLLs exist in `ULTRAKILL_Data/Managed/`

### Build Succeeds but Mod Doesn't Load

**Problem:** Mod files not properly installed or BepInEx not running.

**Solution:**
1. Check BepInEx logs at `ULTRAKILL/BepInEx/LogOutput.log`
2. Verify all files are in `BepInEx/plugins/JaketRework/`
3. Ensure BepInEx is enabled (check for `winhttp.dll` or `doorstop_config.ini`)
4. Try running ULTRAKILL with `--doorstop-enable true --doorstop-target "BepInEx\core\BepInEx.Preloader.dll"`

### "LangVersion 14.0 not supported" Error

**Problem:** Outdated .NET SDK.

**Solution:**
1. Update to .NET SDK 8.0 or higher
2. The project uses C# 12.0, which requires .NET SDK 8.0+

## Build Configuration

### Debug vs Release

**Debug Build:**
- Includes debug symbols (.pdb files)
- No optimizations
- Easier to debug
- Slightly larger file size

```bash
dotnet build -c Debug
```

**Release Build:**
- Optimized code
- Smaller file size
- No debug symbols
- Better performance

```bash
dotnet build -c Release
```

### Target Framework

The project targets `netstandard2.1`, which is compatible with:
- Unity 2021.2 and later
- .NET Framework 4.7.2 and later
- .NET Core 3.0 and later

## Development Workflow

### Making Changes

1. Make your code changes
2. Build the project: `dotnet build`
3. Check for errors and warnings
4. Run tests: `dotnet test` (if available)
5. Deploy to game: `./build.sh -rid <path>`
6. Test in-game

### Running Tests

```bash
# Run all tests
dotnet test

# Run tests with detailed output
dotnet test --logger "console;verbosity=detailed"

# Run specific test
dotnet test --filter "FullyQualifiedName~CompilationTests"
```

### Code Style

The project follows standard C# conventions:
- Use PascalCase for public members
- Use camelCase for private fields
- Use meaningful variable names
- Add XML documentation comments for public APIs

## Advanced Topics

### Custom Build Targets

You can add custom MSBuild targets to `Jaket.csproj`:

```xml
<Target Name="CopyToGame" AfterTargets="Build">
  <Copy SourceFiles="$(OutputPath)JaketRework.dll" 
        DestinationFolder="$(GamePath)/BepInEx/plugins/JaketRework/" />
</Target>
```

### Conditional Compilation

Use preprocessor directives for platform-specific code:

```csharp
#if DEBUG
    Log.Debug("Debug information");
#endif
```

### Dependency Management

The project uses direct DLL references instead of NuGet packages for game dependencies. This provides:
- Better reliability (no network dependency)
- Exact version matching with game
- Faster builds

## Additional Resources

- **Project Repository:** https://github.com/xzxADIxzx/Join-and-kill-em-together
- **Discord Server:** https://discord.gg/USpt3hCBgn
- **BepInEx Documentation:** https://docs.bepinex.dev/
- **Unity Scripting Reference:** https://docs.unity3d.com/ScriptReference/
- **Thunderstore (Mod Distribution):** https://thunderstore.io/c/ultrakill/

## Getting Help

If you encounter issues:

1. Check this guide's troubleshooting section
2. Review the [README.md](README.md) for general information
3. Check [VERSION-INFO.md](VERSION-INFO.md) for compatibility details
4. Search existing [GitHub Issues](https://github.com/xzxADIxzx/Join-and-kill-em-together/issues)
5. Ask in the [Discord server](https://discord.gg/USpt3hCBgn)
6. Create a new GitHub issue with:
   - Your .NET SDK version (`dotnet --version`)
   - Your ULTRAKILL version
   - Your BepInEx version
   - Full build output/error messages

## Contributing

Contributions are welcome! Please:

1. Fork the repository
2. Create a feature branch
3. Make your changes
4. Test thoroughly
5. Submit a pull request

See the main [README.md](README.md) for more information about the project.
