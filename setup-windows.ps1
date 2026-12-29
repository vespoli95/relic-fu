[CmdletBinding()]
param(
    [switch]$Build,
    [switch]$Rebuild,
    [switch]$Run,
    [switch]$OpenEditor,
    [switch]$InstallHub,
    [switch]$CheckOnly,
    [string]$UnityPath
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$BuildsDir = Join-Path $ProjectRoot "Builds"
$WindowsBuildDir = Join-Path $BuildsDir "Windows"
$ExePath = Join-Path $WindowsBuildDir "RelicRumble.exe"
$BuildLogPath = Join-Path $BuildsDir "windows-build.log"
$ProjectVersionFile = Join-Path $ProjectRoot "ProjectSettings\ProjectVersion.txt"

if (-not $Build -and -not $Rebuild -and -not $Run -and -not $OpenEditor -and -not $CheckOnly) {
    $Run = $true
}

Write-Host "=== Relic Rumble Windows Local Setup ===" -ForegroundColor Cyan
Write-Host "Project Root: $ProjectRoot"

# Warn if running from a WSL UNC share, which causes slow Unity AssetDatabase imports.
if ($ProjectRoot -match '^\\\\wsl(\.localhost|\$)\\') {
    Write-Warning "Detected WSL UNC path ($ProjectRoot). Unity builds and AssetDatabase imports are much slower over \\wsl$ shares."
    Write-Warning "For best performance, clone or copy this repo to a native Windows folder such as C:\dev\relic-rumble."
}

# Read target Unity version from ProjectSettings\ProjectVersion.txt
$TargetVersion = "2022.3.40f1"
if (Test-Path $ProjectVersionFile) {
    $versionContent = Get-Content -Path $ProjectVersionFile -ErrorAction SilentlyContinue
    foreach ($line in $versionContent) {
        if ($line -match 'm_EditorVersion:\s*(\S+)') {
            $TargetVersion = $Matches[1]
            break
        }
    }
}
Write-Host "Target Unity Version: $TargetVersion"

function Find-UnityHub {
    $hubCandidates = @(
        "C:\Program Files\Unity Hub\Unity Hub.exe",
        "D:\Program Files\Unity Hub\Unity Hub.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Unity Hub\Unity Hub.exe")
    )
    foreach ($candidate in $hubCandidates) {
        if ($candidate -and (Test-Path $candidate)) {
            return $candidate
        }
    }
    return $null
}

function Find-UnityEditor {
    param([string]$ExplicitPath, [string]$PreferredVersion)

    $candidates = New-Object System.Collections.Generic.List[string]

    if ($ExplicitPath) {
        if (Test-Path $ExplicitPath -PathType Leaf) {
            $candidates.Add($ExplicitPath)
        } elseif (Test-Path (Join-Path $ExplicitPath "Unity.exe")) {
            $candidates.Add((Join-Path $ExplicitPath "Unity.exe"))
        } elseif (Test-Path (Join-Path $ExplicitPath "Editor\Unity.exe")) {
            $candidates.Add((Join-Path $ExplicitPath "Editor\Unity.exe"))
        } else {
            Write-Warning "Specified -UnityPath was not found: $ExplicitPath"
        }
    }

    if ($env:UNITY_EDITOR_PATH -and (Test-Path $env:UNITY_EDITOR_PATH)) {
        $candidates.Add($env:UNITY_EDITOR_PATH)
    }

    $globPatterns = @(
        "C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe",
        "D:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe",
        "C:\Unity\Hub\Editor\*\Editor\Unity.exe",
        "D:\Unity\Hub\Editor\*\Editor\Unity.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Unity\Hub\Editor\*\Editor\Unity.exe"),
        "C:\Program Files\Unity\Editor\Unity.exe",
        "D:\Program Files\Unity\Editor\Unity.exe"
    )

    foreach ($pattern in $globPatterns) {
        $matches = Get-ChildItem -Path $pattern -ErrorAction SilentlyContinue
        foreach ($m in $matches) {
            if (-not $candidates.Contains($m.FullName)) {
                $candidates.Add($m.FullName)
            }
        }
    }

    if ($candidates.Count -eq 0) {
        return $null
    }

    # Priority: explicit path > exact version > 2022.3.* > 6000.0.* > newest version
    if ($ExplicitPath -and $candidates.Count -gt 0) {
        return $candidates[0]
    }

    foreach ($c in $candidates) {
        if ($c -like "*\$PreferredVersion\*") { return $c }
    }
    $match2022 = $candidates | Where-Object { $_ -like "*\2022.3.*" } | Sort-Object -Descending | Select-Object -First 1
    if ($match2022) { return $match2022 }

    $match6000 = $candidates | Where-Object { $_ -like "*\6000.0.*" } | Sort-Object -Descending | Select-Object -First 1
    if ($match6000) { return $match6000 }

    return ($candidates | Sort-Object -Descending | Select-Object -First 1)
}

$HubExe = Find-UnityHub
if (-not $HubExe -and $InstallHub) {
    Write-Host "Unity Hub not found. Attempting installation via winget..." -ForegroundColor Yellow
    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if ($winget) {
        & winget install --id Unity.UnityHub -e --accept-source-agreements --accept-package-agreements
        $HubExe = Find-UnityHub
    } else {
        Write-Warning "winget is not available on this system. Please install Unity Hub manually from https://unity.com/download"
    }
}

$UnityExe = Find-UnityEditor -ExplicitPath $UnityPath -PreferredVersion $TargetVersion

if ($HubExe) {
    Write-Host "Unity Hub: $HubExe" -ForegroundColor Green
} else {
    Write-Host "Unity Hub: Not found" -ForegroundColor Yellow
}

if ($UnityExe) {
    Write-Host "Unity Editor: $UnityExe" -ForegroundColor Green
    $EditorDir = Split-Path -Parent $UnityExe
    $WinSupportDir = Join-Path $EditorDir "Data\PlaybackEngines\windowsstandalonesupport"
    if (Test-Path $WinSupportDir) {
        Write-Host "Windows Build Support: Installed" -ForegroundColor Green
    } else {
        Write-Warning "Windows Build Support module was not found at: $WinSupportDir"
        Write-Warning "In Unity Hub -> Installs -> Add modules -> install 'Windows Build Support (Mono)' or '(IL2CPP)'."
    }
} else {
    Write-Host "Unity Editor: Not found" -ForegroundColor Red
}

function Show-MissingUnityInstructions {
    Write-Host ""
    Write-Host "Unity Editor is required to open or build Relic Rumble on Windows." -ForegroundColor Yellow
    Write-Host "Setup steps:"
    Write-Host "  1. Install Unity Hub (or run: .\setup-windows.ps1 -InstallHub -CheckOnly)"
    Write-Host "     Download: https://unity.com/download"
    Write-Host "  2. In Unity Hub -> Installs -> Install Editor -> pick Unity $TargetVersion (or Unity 2022.3 LTS / 6000.0 LTS)."
    Write-Host "  3. Ensure 'Windows Build Support' is checked during installation."
    Write-Host "  4. Re-run: .\run-windows.bat  (or .\setup-windows.ps1 -UnityPath 'C:\Path\To\Unity.exe')"
    Write-Host ""
}

if ($CheckOnly) {
    if (-not $UnityExe) {
        Show-MissingUnityInstructions
        exit 1
    }
    Write-Host "Check passed." -ForegroundColor Green
    exit 0
}

if ($OpenEditor) {
    if (-not $UnityExe) {
        Show-MissingUnityInstructions
        exit 1
    }
    Write-Host "Opening Relic Rumble in Unity Editor..." -ForegroundColor Cyan
    Start-Process -FilePath $UnityExe -ArgumentList @("-projectPath", "`"$ProjectRoot`"")
    exit 0
}

$NeedsBuild = $Build -or $Rebuild -or ($Run -and -not (Test-Path $ExePath))

if ($NeedsBuild) {
    if (-not $UnityExe) {
        Show-MissingUnityInstructions
        exit 1
    }

    if (-not (Test-Path $BuildsDir)) {
        New-Item -ItemType Directory -Path $BuildsDir -Force | Out-Null
    }

    Write-Host "Building RelicRumble.exe for Windows x64..." -ForegroundColor Cyan
    Write-Host "Build log: $BuildLogPath"

    $unityArgs = @(
        "-batchmode",
        "-quit",
        "-projectPath", "`"$ProjectRoot`"",
        "-buildTarget", "Win64",
        "-executeMethod", "RelicRumble.EditorTools.WindowsBuildTools.BuildWindowsFromCli",
        "-logFile", "`"$BuildLogPath`""
    )

    $proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0 -or -not (Test-Path $ExePath)) {
        Write-Host ""
        Write-Host "Windows build failed (exit code $($proc.ExitCode))." -ForegroundColor Red
        if (Test-Path $BuildLogPath) {
            Write-Host "--- Last 40 lines of $BuildLogPath ---" -ForegroundColor Yellow
            Get-Content -Path $BuildLogPath -Tail 40
        }
        exit 1
    }

    Write-Host "Build succeeded: $ExePath" -ForegroundColor Green
}

if ($Run) {
    if (-not (Test-Path $ExePath)) {
        Write-Host "Executable not found at $ExePath. Run .\setup-windows.ps1 -Build first." -ForegroundColor Red
        exit 1
    }

    Write-Host "Launching Relic Rumble ($ExePath)..." -ForegroundColor Cyan
    Start-Process -FilePath $ExePath -WorkingDirectory $WindowsBuildDir
}
