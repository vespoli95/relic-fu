# Plays an online match with the built game and no screen, then checks that the host and guest saw the same result.
# both: two copies on this computer. host, finish-host, guest: one copy on each of two computers, over the internet.
param([Parameter(Mandatory)][ValidateSet('both', 'host', 'finish-host', 'guest')][string]$Role)
$ErrorActionPreference = 'Stop'
$folder = Join-Path $PWD 'online'
New-Item -ItemType Directory -Force $folder | Out-Null

function Start-Game($as) {
    $exe = Get-ChildItem game -Filter *.exe | Where-Object Name -ne 'UnityCrashHandler64.exe' | Select-Object -First 1
    $arguments = '-batchmode', '-nographics', '-onlineTest', $as, '-onlineFolder', "`"$folder`"", '-logFile', "`"$folder\$as.log`""
    if ($Role -eq 'both') { $arguments += '-onlineLocal' }
    $game = Start-Process $exe.FullName -ArgumentList $arguments -PassThru
    Set-Content "$folder\$as.pid" $game.Id
}

function Stop-Test($why) {
    foreach ($file in 'error.txt') { if (Test-Path "$folder\$file") { $why = "$why $(Get-Content "$folder\$file" -Raw)".Trim() } }
    Write-Host "::error title=Online match failed::$why"
    foreach ($log in Get-ChildItem $folder -Filter *.log) {
        Write-Host "::group::$($log.Name)"; Get-Content $log.FullName -Tail 80; Write-Host '::endgroup::'
    }
    exit 1
}

# Waits for the game to close by itself, with its result written down.
function Wait-Game($as) {
    $id = [int](Get-Content "$folder\$as.pid")
    Wait-Process -Id $id -Timeout 420 -ErrorAction SilentlyContinue
    if (Get-Process -Id $id -ErrorAction SilentlyContinue) { Stop-Process -Id $id -Force; Stop-Test "The $as never finished." }
    if (-not (Test-Path "$folder\$as.txt")) { Stop-Test "The $as has no result." }
}

function Wait-File($name, $seconds) {
    for ($end = (Get-Date).AddSeconds($seconds); -not (Test-Path "$folder\$name"); Start-Sleep 1) {
        if ((Test-Path "$folder\error.txt") -or (Get-Date) -gt $end) { Stop-Test "No $name." }
    }
}

function Test-HostFailed {
    $attempt = if ($env:GITHUB_RUN_ATTEMPT) { $env:GITHUB_RUN_ATTEMPT } else { '1' }
    $raw = gh api "repos/$env:GITHUB_REPOSITORY/actions/runs/$env:GITHUB_RUN_ID/attempts/$attempt/jobs?per_page=100" 2>$null
    if (-not $raw) { return $null }
    try {
        $jobs = ($raw | ConvertFrom-Json).jobs
        $hostJob = $jobs | Where-Object { $_.name -eq 'Internet match (host)' -or $_.name -like '*/ Internet match (host)' } | Select-Object -First 1
        if ([int]$attempt -gt 1) {
            if (-not $hostJob) {
                return "missing in attempt $attempt (re-run all jobs instead of only failed jobs)"
            }
            if ($hostJob.run_attempt -and [int]$hostJob.run_attempt -lt [int]$attempt -and $hostJob.status -eq 'completed') {
                return "did not re-run in attempt $attempt (re-run all jobs instead of only failed jobs)"
            }
        }
        if ($hostJob -and $hostJob.status -eq 'completed' -and $hostJob.conclusion -ne 'success') {
            return $hostJob.conclusion
        }
    } catch { }
    return $null
}

# The other computer shares its files through this run on GitHub.
function Get-Shared($artifact, $name, $seconds) {
    for ($end = (Get-Date).AddSeconds($seconds); -not (Test-Path "$folder\$name"); Start-Sleep 4) {
        if ((Get-Date) -gt $end) { Stop-Test "The host's computer never shared $name." }
        $from = Join-Path $env:RUNNER_TEMP ([guid]::NewGuid())
        gh run download $env:GITHUB_RUN_ID -R $env:GITHUB_REPOSITORY -n $artifact -D $from 2>$null
        if (Test-Path "$from\$name") {
            Copy-Item "$from\$name" $folder
            Remove-Item $from -Recurse -Force -ErrorAction SilentlyContinue
            return
        }
        elseif (Test-Path "$from\error.txt") {
            Copy-Item "$from\error.txt" $folder
            Remove-Item $from -Recurse -Force -ErrorAction SilentlyContinue
            Stop-Test 'The host failed.'
        }
        Remove-Item $from -Recurse -Force -ErrorAction SilentlyContinue

        $hostFailed = Test-HostFailed
        if ($hostFailed) {
            $hostLogs = Join-Path $env:RUNNER_TEMP ([guid]::NewGuid())
            gh run download $env:GITHUB_RUN_ID -R $env:GITHUB_REPOSITORY -n online-host -D $hostLogs 2>$null
            if (Test-Path "$hostLogs\error.txt") { Copy-Item "$hostLogs\error.txt" $folder }
            Remove-Item $hostLogs -Recurse -Force -ErrorAction SilentlyContinue
            Stop-Test "The host job ended ($hostFailed) without sharing $name."
        }
    }
}

function Compare-Results($where) {
    $ours = Get-Content "$folder\host.txt" -Raw; $theirs = Get-Content "$folder\guest.txt" -Raw
    Write-Host "Host:`n$ours`nGuest:`n$theirs"
    if ($ours -cne $theirs) { Stop-Test 'The host and guest saw different results.' }
    Write-Host "::notice title=Online match passed $where::Same result for host and guest. $((Get-Content "$folder\lag.txt" -Raw).Trim())"
}

switch ($Role) {
    'both' { Start-Game host; Start-Game guest; Wait-Game guest; Wait-Game host; Compare-Results 'on one computer' }
    'host' { Start-Game host; Wait-File 'code.txt' 90 }
    'finish-host' { Wait-Game host }
    'guest' {
        Get-Shared online-code code.txt 240
        Start-Game guest; Wait-Game guest
        Get-Shared online-host host.txt 120
        Compare-Results 'over the internet'
    }
}
exit 0
