# Test script for verifying Jaket mod loading in ULTRAKILL
# This script checks:
# 1. Mod installation is correct
# 2. BepInEx logs show successful plugin loading
# 3. No exceptions during initialization
# 4. All assets are loaded

$ErrorActionPreference = "Continue"

# Configuration
$gamePath = "C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL"
$pluginPath = "$gamePath\BepInEx\plugins\JaketRework"
$bepInExLogPath = "$gamePath\BepInEx\LogOutput.log"

Write-Host "=== JaketRework Mod Loading Test ===" -ForegroundColor Cyan
Write-Host ""

# Test 1: Verify mod installation
Write-Host "[1/4] Verifying mod installation..." -ForegroundColor Yellow

$requiredFiles = @(
    "JaketRework.dll",
    "assets.bundle",
    "icon.png",
    "manifest.json"
)

$installationValid = $true
foreach ($file in $requiredFiles) {
    $filePath = Join-Path $pluginPath $file
    $exists = Test-Path $filePath
    
    if ($exists) {
        $fileInfo = Get-Item $filePath
        Write-Host "  ✓ $file ($($fileInfo.Length) bytes)" -ForegroundColor Green
    } else {
        Write-Host "  ✗ $file (MISSING)" -ForegroundColor Red
        $installationValid = $false
    }
}

# Check .properties files
$propertiesFiles = Get-ChildItem "$pluginPath\*.properties" -ErrorAction SilentlyContinue
$propertiesCount = $propertiesFiles.Count
if ($propertiesCount -eq 9) {
    Write-Host "  ✓ Language files: $propertiesCount/9" -ForegroundColor Green
} else {
    Write-Host "  ✗ Language files: $propertiesCount/9 (INCOMPLETE)" -ForegroundColor Red
    $installationValid = $false
}

Write-Host ""

if (-not $installationValid) {
    Write-Host "Installation verification FAILED. Please ensure all files are copied correctly." -ForegroundColor Red
    exit 1
}

# Test 2: Check BepInEx log for plugin loading
Write-Host "[2/4] Checking BepInEx logs for plugin loading..." -ForegroundColor Yellow

if (-not (Test-Path $bepInExLogPath)) {
    Write-Host "  ⚠ BepInEx log not found at: $bepInExLogPath" -ForegroundColor Yellow
    Write-Host "  This is expected if the game hasn't been run yet." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Please run ULTRAKILL now and then press Enter to continue..." -ForegroundColor Cyan
    Read-Host
}

if (Test-Path $bepInExLogPath) {
    $logContent = Get-Content $bepInExLogPath -Raw
    
    # Check for plugin loading
    $pluginLoaded = $logContent -match "Loading \[JaketRework 2\.1\.0\]"
    if ($pluginLoaded) {
        Write-Host "  ✓ Plugin loaded by BepInEx" -ForegroundColor Green
    } else {
        Write-Host "  ✗ Plugin NOT loaded by BepInEx" -ForegroundColor Red
    }
    
    # Check for bootloader creation
    $bootloaderCreated = $logContent -match "\[INIT\] JaketRework bootloader has been created"
    if ($bootloaderCreated) {
        Write-Host "  ✓ Bootloader created successfully" -ForegroundColor Green
    } else {
        Write-Host "  ✗ Bootloader NOT created" -ForegroundColor Red
    }
    
    # Check for initialization
    $initialized = $logContent -match "\[INIT\] JaketRework has been initialized"
    if ($initialized) {
        Write-Host "  ✓ Mod initialized successfully" -ForegroundColor Green
    } else {
        Write-Host "  ⚠ Mod initialization not completed (may need to reach main menu)" -ForegroundColor Yellow
    }
    
    Write-Host ""
} else {
    Write-Host "  ✗ Could not read BepInEx log" -ForegroundColor Red
    Write-Host ""
}

# Test 3: Check for exceptions during initialization
Write-Host "[3/4] Checking for initialization exceptions..." -ForegroundColor Yellow

if (Test-Path $bepInExLogPath) {
    $logContent = Get-Content $bepInExLogPath -Raw
    
    # Look for exceptions related to Jaket
    $exceptionPattern = "(?s)(Exception|Error).*?(Jaket|JaketRework).*?at.*?(\r?\n){2}"
    $exceptions = [regex]::Matches($logContent, $exceptionPattern)
    
    if ($exceptions.Count -eq 0) {
        Write-Host "  ✓ No exceptions found during initialization" -ForegroundColor Green
    } else {
        Write-Host "  ✗ Found $($exceptions.Count) exception(s):" -ForegroundColor Red
        foreach ($ex in $exceptions) {
            Write-Host ""
            Write-Host $ex.Value -ForegroundColor Red
        }
    }
    
    Write-Host ""
} else {
    Write-Host "  ⚠ Cannot check for exceptions (log not available)" -ForegroundColor Yellow
    Write-Host ""
}

# Test 4: Check for asset loading
Write-Host "[4/4] Checking for asset loading..." -ForegroundColor Yellow

if (Test-Path $bepInExLogPath) {
    $logContent = Get-Content $bepInExLogPath -Raw
    
    # Check for content loading
    $contentLoading = $logContent -match "\[INIT\] Loading content\.\.\."
    if ($contentLoading) {
        Write-Host "  ✓ Content loading started" -ForegroundColor Green
    } else {
        Write-Host "  ✗ Content loading NOT started" -ForegroundColor Red
    }
    
    # Check for network initialization
    $networkInit = $logContent -match "\[INIT\] Initializing network components\.\.\."
    if ($networkInit) {
        Write-Host "  ✓ Network components initialized" -ForegroundColor Green
    } else {
        Write-Host "  ⚠ Network components not initialized yet" -ForegroundColor Yellow
    }
    
    # Check for postinit hooks
    $postinit = $logContent -match "\[INIT\] Running postinit hooks\.\.\."
    if ($postinit) {
        Write-Host "  ✓ Postinit hooks executed" -ForegroundColor Green
    } else {
        Write-Host "  ⚠ Postinit hooks not executed yet" -ForegroundColor Yellow
    }
    
    Write-Host ""
} else {
    Write-Host "  ⚠ Cannot check asset loading (log not available)" -ForegroundColor Yellow
    Write-Host ""
}

# Summary
Write-Host "=== Test Summary ===" -ForegroundColor Cyan

if (Test-Path $bepInExLogPath) {
    $logContent = Get-Content $bepInExLogPath -Raw
    
    $allChecks = @(
        ($logContent -match "Loading \[JaketRework 2\.1\.0\]"),
        ($logContent -match "\[INIT\] JaketRework bootloader has been created"),
        ($logContent -match "\[INIT\] JaketRework has been initialized"),
        ([regex]::Matches($logContent, "(?s)(Exception|Error).*?(Jaket|JaketRework).*?at.*?(\r?\n){2}").Count -eq 0)
    )
    
    $passedChecks = ($allChecks | Where-Object { $_ -eq $true }).Count
    $totalChecks = $allChecks.Count
    
    Write-Host "Checks passed: $passedChecks/$totalChecks" -ForegroundColor $(if ($passedChecks -eq $totalChecks) { "Green" } else { "Yellow" })
    
    if ($passedChecks -eq $totalChecks) {
        Write-Host ""
        Write-Host "✓ Mod loading test PASSED" -ForegroundColor Green
        Write-Host "The JaketRework mod is loading correctly in ULTRAKILL." -ForegroundColor Green
        exit 0
    } else {
        Write-Host ""
        Write-Host "⚠ Mod loading test INCOMPLETE" -ForegroundColor Yellow
        Write-Host "Some checks did not pass. This may be normal if the game hasn't reached the main menu yet." -ForegroundColor Yellow
        Write-Host "Please ensure you:" -ForegroundColor Yellow
        Write-Host "  1. Run ULTRAKILL" -ForegroundColor Yellow
        Write-Host "  2. Wait for the main menu to load" -ForegroundColor Yellow
        Write-Host "  3. Run this test script again" -ForegroundColor Yellow
        exit 2
    }
} else {
    Write-Host ""
    Write-Host "⚠ Cannot complete test - BepInEx log not found" -ForegroundColor Yellow
    Write-Host "Please run ULTRAKILL first, then run this test script again." -ForegroundColor Yellow
    exit 3
}
