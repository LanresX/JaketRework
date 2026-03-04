# Script to verify all DLL references exist
$managedPath = "C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\ULTRAKILL_Data\Managed"

$references = @(
    "Assembly-CSharp.dll",
    "Facepunch.Steamworks.Win64.dll",
    "plog.dll",
    "Unity.Addressables.dll",
    "Unity.ResourceManager.dll",
    "Unity.TextMeshPro.dll",
    "UnityEngine.UI.dll",
    "UnityUIExtensions.dll"
)

Write-Host "Verifying game library references..." -ForegroundColor Cyan
Write-Host ""

$allExist = $true
foreach ($ref in $references) {
    $path = Join-Path $managedPath $ref
    $exists = Test-Path $path
    
    if ($exists) {
        Write-Host "[OK] $ref" -ForegroundColor Green
    } else {
        Write-Host "[MISSING] $ref" -ForegroundColor Red
        $allExist = $false
    }
}

Write-Host ""
if ($allExist) {
    Write-Host "All references verified successfully!" -ForegroundColor Green
    exit 0
} else {
    Write-Host "Some references are missing!" -ForegroundColor Red
    exit 1
}
