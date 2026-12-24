# Relic Fu factory check: validate the project, then build it.
# Run from Windows PowerShell with the project closed in the Unity Editor:
#   .\factory\check.ps1                 validate, then rebuild RelicFu.exe
#   .\factory\check.ps1 -ValidateOnly   validate only (faster while iterating)
[CmdletBinding()]
param(
    [switch]$ValidateOnly,
    [string]$UnityPath
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$LogDir = Join-Path $ProjectRoot "Builds"
$ValidateLog = Join-Path $LogDir "factory-validate.log"

function Stop-Check([string]$Message) {
    Write-Host "FACTORY CHECK FAILED: $Message" -ForegroundColor Red
    exit 1
}

# Unity cannot open a project twice. The Editor holds this file open while it runs.
$LockFile = Join-Path (Join-Path $ProjectRoot "Temp") "UnityLockfile"
if (Test-Path $LockFile) {
    try {
        $stream = [System.IO.File]::Open($LockFile, "Open", "ReadWrite", "None")
        $stream.Close()
    } catch {
        Stop-Check "the project is open in Unity. Close the Editor and try again."
    }
}

# Use exactly the pinned Unity version. A different one could upgrade project files.
if (-not $UnityPath) {
    $versionFile = Join-Path (Join-Path $ProjectRoot "ProjectSettings") "ProjectVersion.txt"
    $match = Select-String -Path $versionFile -Pattern '^m_EditorVersion:\s*(\S+)' | Select-Object -First 1
    if (-not $match) { Stop-Check "could not read the Unity version from $versionFile" }
    $version = $match.Matches[0].Groups[1].Value
    $UnityPath = @(
        "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe",
        "D:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $UnityPath) { Stop-Check "Unity $version not found. Pass -UnityPath 'C:\...\Unity.exe'." }
}
if (-not (Test-Path $UnityPath)) { Stop-Check "Unity not found at $UnityPath" }

New-Item -ItemType Directory -Path $LogDir -Force | Out-Null

Write-Host "[1/2] Validating fighters, arenas, audio, shaders and scoring..." -ForegroundColor Cyan
$unityArgs = @(
    "-batchmode", "-quit",
    "-projectPath", "`"$ProjectRoot`"",
    "-executeMethod", "RelicFu.EditorTools.PortChecks.Validate",
    "-logFile", "`"$ValidateLog`""
)
$proc = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -Wait -PassThru
if ($proc.ExitCode -ne 0) {
    if (Test-Path $ValidateLog) {
        Select-String -Path $ValidateLog -Pattern 'error CS\d+|validation failed for' |
            Select-Object -ExpandProperty Line -Unique | ForEach-Object { Write-Host "  $_" }
    }
    Stop-Check "validation exited with $($proc.ExitCode). Full log: $ValidateLog"
}
Write-Host "Validation passed." -ForegroundColor Green

if ($ValidateOnly) {
    Write-Host "Build skipped (-ValidateOnly). Run the full check before pushing." -ForegroundColor Yellow
    exit 0
}

Write-Host "[2/2] Building RelicFu.exe..." -ForegroundColor Cyan
$global:LASTEXITCODE = 0
& (Join-Path $ProjectRoot "setup-windows.ps1") -Rebuild -UnityPath $UnityPath
if ($LASTEXITCODE -ne 0) { Stop-Check "the Windows build failed." }

Write-Host "FACTORY CHECK PASSED." -ForegroundColor Green
exit 0
