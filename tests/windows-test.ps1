# Installs, runs and uninstalls the loader on real Windows, using the stand-in game.
# Run "python build.py --test" and build the installer first.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$setup = Join-Path $root 'dist\ModLoaderSetup.exe'
$game = Join-Path $env:TEMP 'Dirt Town Test'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6C1C6E0B-6D0F-4C7E-9B0E-5C0A7B5D2F41}_is1'

function Check($what, $ok) {
    if (-not $ok) { throw "FAILED: $what" }
    Write-Host "ok: $what"
}
function Run($file, $arguments) {
    $p = Start-Process $file -ArgumentList $arguments -Wait -PassThru
    return $p.ExitCode
}
function Play { return Run (Join-Path $game 'dirttown.exe') '/x' }

if (Test-Path $game) { Remove-Item $game -Recurse -Force }
New-Item $game -ItemType Directory | Out-Null
# /ALLUSERS must be ignored: this installer is per user only.
$quiet = "/ALLUSERS /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$game`""

Check 'setup refuses a folder without the game' ((Run $setup $quiet) -ne 0)
Check 'and adds nothing to it' (-not (Test-Path "$game\version.dll"))

Copy-Item (Join-Path $root 'build\test\dirttown.exe') $game
Check 'the stand-in game sees a limit of 4 on its own' ((Play) -eq 4)

# Pretend saves. Stops rather than touch real ones if this is run on a PC that has the game.
$data = Join-Path $env:APPDATA 'Dirt Town'
$backups = Join-Path $env:APPDATA 'Dirt Town Save Backups'
if ((Test-Path $data) -or (Test-Path $backups)) { throw 'This PC has Dirt Town data. Run this test on a clean machine.' }
New-Item "$data\1234\saves\site one\deep", "$data\1234\photos", "$data\1234\workshop-mods" -ItemType Directory -Force | Out-Null
Set-Content "$data\1234\saves\site one\deep\world.save" ('x' * 200000)
Set-Content "$data\1234\saves\empty.save" '' -NoNewline
Set-Content "$data\1234\owned.toml" 'dozer = 1'
Set-Content "$data\1234\photos\big.png" 'photo'
Set-Content "$data\1234\workshop-mods\mod.bin" 'mod'

$locked = [IO.File]::Open("$data\1234\owned.toml", 'Open', 'ReadWrite', 'None')
Check 'setup stops if a save cannot be backed up' ((Run $setup $quiet) -ne 0)
$locked.Close()
Check 'and then installs nothing' (-not (Test-Path "$game\version.dll"))
Check 'and leaves no half-made backup' (@(Get-ChildItem $backups -ErrorAction SilentlyContinue).Count -eq 0)

Set-Content "$game\version.dll" 'pretend this is another mod loader'
Check 'setup succeeds' ((Run $setup $quiet) -eq 0)
Check 'the other loader was set aside' (Test-Path "$game\version.dll.before-mod-loader")
$copy = @(Get-ChildItem $backups)
Check 'one dated backup was made' ($copy.Count -eq 1 -and $copy[0].Name -match '^\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d$')
foreach ($f in 'saves\site one\deep\world.save', 'saves\empty.save', 'owned.toml') {
    Check "backup of $f is identical" ((Get-FileHash "$data\1234\$f").Hash -eq (Get-FileHash "$($copy[0].FullName)\1234\$f").Hash)
}
Check 'photos and downloaded mods are left out' (-not (Test-Path "$($copy[0].FullName)\1234\photos") -and -not (Test-Path "$($copy[0].FullName)\1234\workshop-mods"))
$entry = Get-ItemProperty $uninstallKey
Check 'it is in the Windows apps list' ($entry.DisplayName -eq 'Mod Loader for Dirt Town')
Write-Host "    version $($entry.DisplayVersion), publisher $($entry.Publisher)"

Copy-Item (Join-Path $root 'build\test\mods\test-mod') "$game\mods" -Recurse
Check 'nothing was installed for all users' (-not (Test-Path ($uninstallKey -replace 'HKCU:', 'HKLM:')))
$seen = Play
Get-Content "$game\mods\mod-loader.log" | ForEach-Object { Write-Host "    $_" }
Check 'the loader ran the mod and the limit became 7' ($seen -eq 7)

New-Item "$game\mods\test-mod\disabled" -ItemType File | Out-Null
Check 'a disabled mod stays off' ((Play) -eq 4)
Remove-Item "$game\mods\test-mod\disabled"

Check 'installing again over the top succeeds' ((Run $setup $quiet) -eq 0)
Check 'and makes a second backup, keeping the first' (@(Get-ChildItem $backups).Count -eq 2 -and (Test-Path $copy[0].FullName))
Check 'the set-aside loader is still the original' ((Get-Content "$game\version.dll.before-mod-loader") -like 'pretend*')

$uninstaller = $entry.UninstallString.Trim('"')
Run $uninstaller '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' | Out-Null
for ($i = 0; $i -lt 40 -and (Test-Path $uninstallKey); $i++) { Start-Sleep -Milliseconds 250 }
Check 'it left the Windows apps list' (-not (Test-Path $uninstallKey))
Check 'the other loader was put back' ((Get-Content "$game\version.dll") -like 'pretend*')
Check 'mods are kept' (Test-Path "$game\mods\test-mod\test-mod.dll")
Check 'saves and backups are kept' ((Test-Path "$data\1234\owned.toml") -and @(Get-ChildItem $backups).Count -eq 2)
Check 'the log was removed' (-not (Test-Path "$game\mods\mod-loader.log"))
Check 'the game file is untouched' ((Get-FileHash "$game\dirttown.exe").Hash -eq (Get-FileHash (Join-Path $root 'build\test\dirttown.exe')).Hash)
Remove-Item $game, $data, $backups -Recurse -Force
Write-Host 'All Windows tests passed.'
