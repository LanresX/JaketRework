# Script to remove old Jaket installation before using JaketRework

$oldJaketPath = "C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\BepInEx\plugins\Jaket"

Write-Host "=== Cleanup Old Jaket Installation ===" -ForegroundColor Cyan
Write-Host ""

if (Test-Path $oldJaketPath) {
    Write-Host "Found old Jaket installation at:" -ForegroundColor Yellow
    Write-Host $oldJaketPath
    Write-Host ""
    
    $files = Get-ChildItem $oldJaketPath
    Write-Host "Files to be removed:" -ForegroundColor Yellow
    foreach ($file in $files) {
        Write-Host "  - $($file.Name)" -ForegroundColor Gray
    }
    Write-Host ""
    
    $confirmation = Read-Host "Do you want to remove the old Jaket folder? (yes/no)"
    
    if ($confirmation -eq "yes" -or $confirmation -eq "y") {
        try {
            Remove-Item $oldJaketPath -Recurse -Force
            Write-Host ""
            Write-Host "✓ Old Jaket installation removed successfully" -ForegroundColor Green
            Write-Host ""
            Write-Host "You can now use JaketRework without conflicts." -ForegroundColor Green
        }
        catch {
            Write-Host ""
            Write-Host "✗ Failed to remove old installation: $_" -ForegroundColor Red
            Write-Host ""
            Write-Host "You may need to:" -ForegroundColor Yellow
            Write-Host "  1. Close ULTRAKILL if it's running" -ForegroundColor Yellow
            Write-Host "  2. Run this script as Administrator" -ForegroundColor Yellow
        }
    }
    else {
        Write-Host ""
        Write-Host "Cleanup cancelled. Old Jaket installation remains." -ForegroundColor Yellow
        Write-Host ""
        Write-Host "Warning: Having both Jaket and JaketRework installed may cause conflicts!" -ForegroundColor Red
    }
}
else {
    Write-Host "✓ No old Jaket installation found" -ForegroundColor Green
    Write-Host ""
    Write-Host "You're ready to use JaketRework!" -ForegroundColor Green
}

Write-Host ""
Write-Host "Press any key to exit..."
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")
