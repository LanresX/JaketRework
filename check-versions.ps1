# Script to check ULTRAKILL Unity version and dependencies
# This script documents the current game version for mod compatibility

$GamePath = "C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL"
$ManagedPath = "$GamePath\ULTRAKILL_Data\Managed"
$BepInExPath = "$GamePath\BepInEx"
$BepInExCorePath = "$BepInExPath\core"

Write-Host "=== ULTRAKILL Version Check ===" -ForegroundColor Cyan
Write-Host ""

# Check if game exists
if (-not (Test-Path $GamePath)) {
    Write-Host "ERROR: Game not found at $GamePath" -ForegroundColor Red
    exit 1
}

Write-Host "Game Path: $GamePath" -ForegroundColor Green
Write-Host ""

# Check Unity version from globalgamemanagers
Write-Host "--- Unity Version ---" -ForegroundColor Yellow
$globalGameManagers = "$GamePath\ULTRAKILL_Data\globalgamemanagers"
if (Test-Path $globalGameManagers) {
    $content = Get-Content $globalGameManagers -Raw -Encoding Byte
    $text = [System.Text.Encoding]::ASCII.GetString($content)
    
    # Look for Unity version pattern (e.g., 2022.3.29f1)
    if ($text -match '(\d{4}\.\d+\.\d+f\d+)') {
        $unityVersion = $matches[1]
        Write-Host "Unity Version: $unityVersion" -ForegroundColor Green
    } else {
        Write-Host "Could not detect Unity version from globalgamemanagers" -ForegroundColor Yellow
    }
} else {
    Write-Host "globalgamemanagers file not found" -ForegroundColor Red
}
Write-Host ""

# Check BepInEx
Write-Host "--- BepInEx ---" -ForegroundColor Yellow
if (Test-Path $BepInExPath) {
    Write-Host "BepInEx Path: $BepInExPath" -ForegroundColor Green
    
    # Check for BepInEx version
    $bepInExDll = "$BepInExCorePath\BepInEx.dll"
    if (Test-Path $bepInExDll) {
        $versionInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($bepInExDll)
        Write-Host "BepInEx Version: $($versionInfo.FileVersion)" -ForegroundColor Green
    }
    
    # Check core path
    if (Test-Path $BepInExCorePath) {
        Write-Host "BepInEx Core Path: $BepInExCorePath" -ForegroundColor Green
    } else {
        Write-Host "BepInEx Core Path not found" -ForegroundColor Red
    }
} else {
    Write-Host "BepInEx not installed at $BepInExPath" -ForegroundColor Red
}
Write-Host ""

# Check required DLLs in Managed folder
Write-Host "--- Required Game Dependencies ---" -ForegroundColor Yellow
$requiredDlls = @(
    "Assembly-CSharp.dll",
    "Facepunch.Steamworks.Win64.dll",
    "plog.dll",
    "Unity.Addressables.dll",
    "Unity.ResourceManager.dll",
    "Unity.TextMeshPro.dll",
    "UnityEngine.UI.dll",
    "UnityUIExtensions.dll"
)

$allFound = $true
foreach ($dll in $requiredDlls) {
    $dllPath = "$ManagedPath\$dll"
    if (Test-Path $dllPath) {
        Write-Host "[OK] $dll" -ForegroundColor Green
    } else {
        Write-Host "[MISSING] $dll" -ForegroundColor Red
        $allFound = $false
    }
}
Write-Host ""

if ($allFound) {
    Write-Host "All required dependencies found!" -ForegroundColor Green
} else {
    Write-Host "Some dependencies are missing!" -ForegroundColor Red
}
Write-Host ""

# List all DLLs in Managed folder for reference
Write-Host "--- All Available DLLs in Managed Folder ---" -ForegroundColor Yellow
if (Test-Path $ManagedPath) {
    $allDlls = Get-ChildItem -Path $ManagedPath -Filter "*.dll" | Sort-Object Name
    Write-Host "Total DLLs found: $($allDlls.Count)" -ForegroundColor Cyan
    foreach ($dll in $allDlls) {
        Write-Host "  - $($dll.Name)"
    }
} else {
    Write-Host "Managed folder not found at $ManagedPath" -ForegroundColor Red
}
Write-Host ""

Write-Host "=== Version Check Complete ===" -ForegroundColor Cyan
