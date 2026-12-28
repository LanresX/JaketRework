param(
    [string]$GamePath = "",
    [string]$CsprojPath = "",
    [string]$OutputZip = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($CsprojPath)) {
    $CsprojPath = Join-Path $repoRoot "Jaket.csproj"
}
if ([string]::IsNullOrWhiteSpace($OutputZip)) {
    $OutputZip = Join-Path $repoRoot "ultrakill-refs.zip"
}
if ([string]::IsNullOrWhiteSpace($GamePath)) {
    $pathProps = Join-Path $repoRoot "Path.props"
    if (Test-Path $pathProps) {
        [xml]$propsXml = Get-Content $pathProps -Raw
        $GamePath = ($propsXml.Project.PropertyGroup.GamePath | Select-Object -First 1)
    }
}
if ([string]::IsNullOrWhiteSpace($GamePath)) {
    throw "GamePath not found. Pass -GamePath 'C:/path/to/ULTRAKILL'."
}

$managedDir = Join-Path $GamePath "ULTRAKILL_Data\Managed"
$bepInExDir = Join-Path $GamePath "BepInEx\core"
if (-not (Test-Path $managedDir)) { throw "Managed folder not found: $managedDir" }
if (-not (Test-Path $bepInExDir)) { throw "BepInEx core folder not found: $bepInExDir" }

$csproj = Get-Content $CsprojPath -Raw
$matches = [regex]::Matches($csproj, '<Reference Include="\$\((BepInExCorePath|ManagedPath)\)/([^"]+)"')
if ($matches.Count -eq 0) {
    throw ('No $(BepInExCorePath)/$(ManagedPath) references found in ' + $CsprojPath)
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$outDir = Split-Path -Parent $OutputZip
if (-not [string]::IsNullOrWhiteSpace($outDir) -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}
if (Test-Path $OutputZip) { Remove-Item $OutputZip -Force }

$fs = [System.IO.File]::Open($OutputZip, [System.IO.FileMode]::CreateNew)
$za = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)
$added = New-Object 'System.Collections.Generic.HashSet[string]'
$rawBytes = 0L

try {
    foreach ($m in $matches) {
        $kind = $m.Groups[1].Value
        $file = $m.Groups[2].Value
        $srcDir = if ($kind -eq "BepInExCorePath") { $bepInExDir } else { $managedDir }
        $zipFolder = if ($kind -eq "BepInExCorePath") { "BepInExCore" } else { "Managed" }
        $entryName = "$zipFolder/$file"
        if (-not $added.Add($entryName)) { continue }

        $srcPath = Join-Path $srcDir $file
        if (-not (Test-Path $srcPath)) {
            throw "Missing referenced DLL: $srcPath"
        }

        $rawBytes += (Get-Item $srcPath).Length
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $srcPath, $entryName, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $za.Dispose()
    $fs.Dispose()
}

$zipBytes = (Get-Item $OutputZip).Length
Write-Host ("Packed {0} DLLs into {1} ({2:N2} MB raw -> {3:N2} MB zip)" -f $added.Count, $OutputZip, ($rawBytes / 1MB), ($zipBytes / 1MB))
