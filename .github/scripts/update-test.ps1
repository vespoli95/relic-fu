# Lets real copies of the built game update themselves, from a folder that is laid out like the releases on GitHub.
# The first has to come back as the new version. The second can't replace one of its files, so it has to come back as it was.
param([Parameter(Mandatory)][ValidateSet('staging', 'prod')][string]$Channel)
$ErrorActionPreference = 'Stop'
$logs = Join-Path $PWD 'update-logs'
$work = Join-Path $env:RUNNER_TEMP 'update test' # Players' folders have spaces too.
New-Item -ItemType Directory -Force $logs, $work | Out-Null

# Runs that only check have no channel, because their build must never update.
$channelFile = 'game\RelicRumble_Data\StreamingAssets\channel.txt'
if (-not (Test-Path $channelFile)) { Set-Content $channelFile $Channel }

# The "new version" is the same build with one more file. Its number only has to differ.
$marker = 'RelicRumble_Data\StreamingAssets\new.txt'
$fresh = "$work\fresh"
Copy-Item game $fresh -Recurse
Set-Content "$fresh\$marker" 'new'
$feed = "$work\feed"
New-Item -ItemType Directory -Force "$feed\download\test" | Out-Null
$zip = "$feed\download\test\game.zip"
Compress-Archive "$fresh\*" $zip -CompressionLevel Fastest
$folder = if ($Channel -eq 'prod') { "$feed\latest\download" } else { "$feed\download\$Channel" }
New-Item -ItemType Directory -Force $folder | Out-Null
@{ version = '999.0'; tag = 'test'; file = 'game.zip'; bytes = (Get-Item $zip).Length; sha256 = (Get-FileHash $zip).Hash.ToLower() } |
    ConvertTo-Json -Compress | Set-Content "$folder\latest.json"

function Get-Running($in) { Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith("$in\") } }

function Stop-Test($name, $in, $why) {
    Write-Host "::error title=Update test failed::$name`: $why"
    Get-Running $in | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep 2
    Copy-Item "$in\.update\install.log" "$logs\$name-install.log" -ErrorAction SilentlyContinue
    foreach ($log in Get-ChildItem $logs -Filter "$name*.log") { Write-Host "::group::$($log.Name)"; Get-Content $log.FullName -Tail 80; Write-Host '::endgroup::' }
    Get-ChildItem $in -Force | Out-String | Write-Host
    exit 1
}

function Get-Files($in) {
    Get-ChildItem $in -Recurse -File | Where-Object FullName -notlike '*\.update\*' |
        ForEach-Object { "$($_.FullName.Substring($in.Length)) $((Get-FileHash $_.FullName).Hash)" } | Sort-Object
}

function Test-Update($name, $ending, $locked) {
    $in = "$work\$name"
    Copy-Item game $in -Recurse
    Set-Content "$in\holiday photo.txt" 'not part of the game'
    $before = Get-Files $in
    # The game can still load this file, but nobody can move it.
    $hold = if ($locked) { [IO.File]::Open("$in\$locked", 'Open', 'Read', 'Read') }
    try {
        $log = "$logs\$name.log"
        Start-Process "$in\RelicRumble.exe" -ArgumentList '-batchmode', '-nographics', '-updateFrom', "`"$feed`"", '-logFile', "`"$log`""
        # It closes, the new version installs itself, and the game starts once more with the same log.
        for ($end = (Get-Date).AddSeconds(240); ; Start-Sleep 1) {
            if ((Get-Date) -gt $end) { Stop-Test $name $in "it never came back with '$ending'." }
            $text = Get-Content $log -Raw -ErrorAction SilentlyContinue
            if ($text -match 'Version \S+, (just updated|the update failed)') { break }
        }
        if ($text -notmatch "Version \S+, $ending") { Stop-Test $name $in "it came back with '$($Matches[1])', not '$ending'." }
        for ($end = (Get-Date).AddSeconds(60); Get-Running $in; Start-Sleep 1) { if ((Get-Date) -gt $end) { Stop-Test $name $in 'it never closed.' } }
    }
    finally { if ($hold) { $hold.Dispose() } }
    Copy-Item "$in\.update\install.log" "$logs\$name-install.log" -ErrorAction SilentlyContinue
    if (-not (Test-Path "$in\holiday photo.txt")) { Stop-Test $name $in "a file that isn't the game's is gone." }
    $changes = Compare-Object $before (Get-Files $in)
    if ($locked -and $changes) { Stop-Test $name $in "the old version changed: $($changes.InputObject -join ', ')" }
    if (-not $locked -and ($changes.Count -ne 1 -or -not (Test-Path "$in\$marker"))) { Stop-Test $name $in "the new version isn't there: $($changes.InputObject -join ', ')" }
    Write-Host "$name`: OK"
}

Test-Update 'works' 'just updated'
Test-Update 'breaks' 'the update failed' 'UnityPlayer.dll'
