# Takes clean pictures of the app for a mod page, with the real mods in the list. Runs on a build machine only.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$game = Join-Path $env:TEMP 'Dirt Town'
$data = Join-Path $env:APPDATA 'Dirt Town'
if (Test-Path $data) { throw 'This PC has Dirt Town data. Run this on a clean machine.' }
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { Write-Host "resolution: $_" }
New-Item $game, "$data\1234\saves\Cedar Creek", "$data\1234\saves\Montana" -ItemType Directory -Force | Out-Null
foreach ($s in 'Cedar Creek', 'Montana') { $b = New-Object byte[] 9000000; (New-Object Random).NextBytes($b); [IO.File]::WriteAllBytes("$data\1234\saves\$s\world.save", $b) }
Copy-Item "$root\build\test\dirttown.exe" $game
$p = Start-Process "$root\dist\BackhoeSetup.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$game`"" -Wait -PassThru
if ($p.ExitCode) { throw 'setup failed' }
foreach ($m in @('big-crew', 'v0.1.3'), @('more-dynamite', 'v0.1.3'), @('drill-depth', 'v0.1.2')) {
    $zip = "$env:TEMP\$($m[0]).zip"
    Invoke-WebRequest "https://github.com/Hoodedarche0/$($m[0])/releases/download/$($m[1])/$($m[0]).zip" -OutFile $zip
    Expand-Archive $zip "$game\mods" -Force
    $ini = "$game\mods\$($m[0])\mod.ini"
    (Get-Content $ini) -replace '^game_build.*', 'game_build = 0123456789ab' | Set-Content $ini
}
$backups = Join-Path $env:APPDATA 'Dirt Town Save Backups'
$first = @(Get-ChildItem $backups)[0]
foreach ($ago in 1, 2, 4) { Copy-Item $first.FullName "$backups\$((Get-Date).AddDays(-$ago).AddMinutes(-37 * $ago).ToString('yyyy-MM-dd_HH-mm-ss'))" -Recurse }
$app = (Get-ChildItem "$env:LOCALAPPDATA" -Recurse -Filter Backhoe.exe -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
foreach ($tab in 'mods', 'saves', 'get', 'crew', 'presets', 'health') {
    $png = "$env:TEMP\$tab.png"
    $p = Start-Process $app "--screenshot `"$png`" $tab 1.5" -Wait -PassThru
    Write-Host "PICTURE $tab $([Convert]::ToBase64String([IO.File]::ReadAllBytes($png)))"
}
