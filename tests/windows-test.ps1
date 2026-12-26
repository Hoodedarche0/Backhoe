# Installs, runs and uninstalls the loader on real Windows, using the stand-in game.
# Run "python build.py --test" and build the installer first.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$setup = Join-Path $root 'dist\BackhoeSetup.exe'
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
# Signing needs the same product name and version in every file.
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'dist\version.dll'))
$appInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'dist\Backhoe.exe'))
$setupInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($setup)
foreach ($i in $info, $appInfo, $setupInfo) { Write-Host "ok: details: $($i.ProductName.Trim()) | $($i.ProductVersion.Trim()) | $($i.CompanyName.Trim())" }
Check 'all three files name the same product' (@($info, $appInfo, $setupInfo | ForEach-Object { $_.ProductName.Trim() } | Select-Object -Unique).Count -eq 1)
Check 'all three files have the same version' (@($info, $appInfo, $setupInfo | ForEach-Object { ($_.ProductVersion.Trim() -replace '^(\d+\.\d+\.\d+).*', '$1') } | Select-Object -Unique).Count -eq 1)
Check 'all three files name the same maker' (@($info, $appInfo, $setupInfo | ForEach-Object { $_.CompanyName.Trim() } | Select-Object -Unique).Count -eq 1)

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
New-Item "$data\1234\dumps", "$data\1234\log" -ItemType Directory | Out-Null
Set-Content "$data\1234\dumps\mark.zip" 'dump'
Set-Content "$data\1234\log\log.txt" 'log'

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
Check 'so are debug dumps and logs' (-not (Test-Path "$($copy[0].FullName)\1234\dumps") -and -not (Test-Path "$($copy[0].FullName)\1234\log"))
$entry = Get-ItemProperty $uninstallKey
Check 'it is in the Windows apps list' ($entry.DisplayName -eq 'Backhoe Mod Loader')
Write-Host "    version $($entry.DisplayVersion), publisher $($entry.Publisher)"

Copy-Item (Join-Path $root 'build\test\mods\test-mod') "$game\mods" -Recurse
Check 'nothing was installed for all users' (-not (Test-Path ($uninstallKey -replace 'HKCU:', 'HKLM:')))
$seen = Play
Get-Content "$game\mods\mod-loader.log" | ForEach-Object { Write-Host "    $_" }
Check 'the loader ran the mod and the limit became 7' ($seen -eq 7)

New-Item "$game\mods\test-mod\disabled" -ItemType File | Out-Null
Check 'a disabled mod stays off' ((Play) -eq 4)
Remove-Item "$game\mods\test-mod\disabled"

Remove-Item "$game\mods\mod-loader.log"; Play | Out-Null
Check 'the log shows the mod version' ((Get-Content "$game\mods\mod-loader.log") -contains 'test-mod 1.2.3: active')
$programs = "$env:LOCALAPPDATA\Programs\Mod Loader for Dirt Town"
$desktop = [Environment]::GetFolderPath('Desktop')
Set-Content "$programs\DirtTownSaveManager.exe" 'from 0.4.0'
Set-Content "$desktop\Dirt Town Save Manager.lnk" 'from 0.4.0'
$oldGroup = Join-Path ([Environment]::GetFolderPath('Programs')) 'Mod Loader for Dirt Town'
New-Item $oldGroup -ItemType Directory -Force | Out-Null
Set-Content "$oldGroup\Mod Loader for Dirt Town.lnk", "$desktop\Mod Loader for Dirt Town.lnk", "$programs\ModLoader.exe" 'from 0.8.0'
[IO.File]::WriteAllText("$game\version.dll", 'pretend loader. Mod Loader for Dirt Town 0.8.0')
Check 'installing again over the top succeeds' ((Run $setup $quiet) -eq 0)
Check 'the old Save Manager app and shortcut are replaced' (-not (Test-Path "$programs\DirtTownSaveManager.exe") -and -not (Test-Path "$desktop\Dirt Town Save Manager.lnk"))
Check 'and so are the ones from when it was called Mod Loader' (-not (Test-Path $oldGroup) -and -not (Test-Path "$desktop\Mod Loader for Dirt Town.lnk") -and -not (Test-Path "$programs\ModLoader.exe") -and (Test-Path "$desktop\Backhoe Mod Loader.lnk"))
Check 'and makes a second backup, keeping the first' (@(Get-ChildItem $backups).Count -eq 2 -and (Test-Path $copy[0].FullName))
Check 'the set-aside loader is still the original' ((Get-Content "$game\version.dll.before-mod-loader") -like 'pretend*')

# ---- The app
$app = "$env:LOCALAPPDATA\Programs\Mod Loader for Dirt Town\Backhoe.exe"
$live = "$data\1234"
function NoLeftovers { return -not (Test-Path "$data.restoring") -and -not (Test-Path "$data.replaced") }
function Names { return @(Get-ChildItem $backups -Directory | Sort-Object Name | ForEach-Object Name) }
Check 'the app is installed, with a desktop shortcut' ((Test-Path $app) -and (Test-Path "$([Environment]::GetFolderPath('Desktop'))\Backhoe Mod Loader.lnk"))

$before = Names
Check 'its backup works' ((Run $app '--backup') -eq 0)
$mine = @(Names | Where-Object { $before -notcontains $_ })
Check 'and adds exactly one' ($mine.Count -eq 1)

Set-Content "$live\owned.toml" 'dozer = 0   # ruined'
Remove-Item "$live\saves\site one" -Recurse
Set-Content "$live\saves\newer.save" 'made after the backup'
New-Item "$data\5678" -ItemType Directory | Out-Null
Set-Content "$data\5678\owned.toml" 'another account'
$before = Names
Check 'its restore works' ((Run $app "--restore $($mine[0])") -eq 0)
Check 'the old saves are back' ((Get-Content "$live\owned.toml") -eq 'dozer = 1' -and (Get-Item "$live\saves\site one\deep\world.save").Length -gt 200000 -and (Test-Path "$live\saves\empty.save"))
Check 'newer saves are gone from the game' (-not (Test-Path "$live\saves\newer.save"))
Check 'photos and downloaded mods are still there' ((Get-Content "$live\photos\big.png") -eq 'photo' -and (Test-Path "$live\workshop-mods\mod.bin"))
Check 'and so are dumps and logs' ((Test-Path "$live\dumps\mark.zip") -and (Test-Path "$live\log\log.txt"))
Check 'an account the backup does not have is kept' ((Get-Content "$data\5678\owned.toml") -eq 'another account')
Check 'nothing is left over' ((NoLeftovers))

$undo = @(Names | Where-Object { $before -notcontains $_ })
Check 'the replaced saves were backed up first' ($undo.Count -eq 1 -and $undo[0] -like '*_before-restore')
Check 'restoring that undoes it' ((Run $app "--restore $($undo[0])") -eq 0 -and (Get-Content "$live\saves\newer.save") -eq 'made after the backup' -and -not (Test-Path "$live\saves\site one"))

$locked = [IO.File]::Open("$live\saves\newer.save", 'Open', 'Read', 'Read')
Check 'a save in use stops a restore' ((Run $app "--restore $($mine[0])") -eq 1)
$locked.Close()
Check 'and leaves the saves as they were' ((Get-Content "$live\saves\newer.save") -eq 'made after the backup' -and (NoLeftovers))

New-Item "$game\mods\test-mod\disabled" -ItemType File | Out-Null   # the stand-in game then runs for 5 seconds
$playing = Start-Process "$game\dirttown.exe" -PassThru
$count = (Names).Count
Check 'it refuses to back up or restore while the game runs' ((Run $app '--backup') -eq 1 -and (Run $app "--restore $($mine[0])") -eq 1 -and (Names).Count -eq $count)
$playing.WaitForExit()
Remove-Item "$game\mods\test-mod\disabled"

# As if the power went out half way through a restore, at each point.
Rename-Item $data 'Dirt Town.replaced'
New-Item "$env:APPDATA\Dirt Town.restoring\1234" -ItemType Directory | Out-Null
Check 'a restore cut off mid-swap is undone' ((Run $app '--backup') -eq 0 -and (Get-Content "$live\saves\newer.save") -eq 'made after the backup')
New-Item "$env:APPDATA\Dirt Town.replaced\1234\movies" -ItemType Directory | Out-Null
Set-Content "$env:APPDATA\Dirt Town.replaced\1234\movies\clip.bin" 'clip'
Check 'a restore cut off after the swap is finished' ((Run $app '--backup') -eq 0 -and (Get-Content "$live\movies\clip.bin") -eq 'clip')
Check 'nothing is left over after either' ((NoLeftovers))
New-Item "$backups\2020-01-01_00-00-00.partial\1234" -ItemType Directory | Out-Null
Set-Content "$backups\2020-01-01_00-00-00.partial\1234\x" 'x'
Check 'an unfinished backup cannot be restored' ((Run $app '--restore 2020-01-01_00-00-00.partial') -eq 1)
Remove-Item "$backups\2020-01-01_00-00-00.partial" -Recurse

# Deleting
$victim = $undo[0]
$before = Names
$liveHash = (Get-FileHash "$live\saves\newer.save").Hash
Check 'deleting a backup works' ((Run $app "--delete $victim") -eq 0)
Check 'and removes only that one' (-not (Test-Path "$backups\$victim") -and (Names).Count -eq $before.Count - 1)
Check 'and leaves the live saves alone' ((Get-FileHash "$live\saves\newer.save").Hash -eq $liveHash)
$bin = (New-Object -ComObject Shell.Application).NameSpace(10)
Check 'the deleted backup is in the Recycle Bin' (@($bin.Items() | Where-Object { $_.Name -eq $victim }).Count -eq 1)
$count = (Names).Count
Check 'a backup cannot be deleted twice' ((Run $app "--delete $victim") -eq 1)
Check 'nothing outside the backup list can be deleted' ((Run $app '--delete ..') -eq 1 -and (Run $app '--delete "..\Dirt Town"') -eq 1 -and (Test-Path $live) -and (Names).Count -eq $count)

# The mods list, with the mistakes people make
New-Item "$game\mods\nested\nested", "$game\mods\empty-one", "$game\mods\turned-off" -ItemType Directory | Out-Null
Set-Content "$game\mods\nested\nested\nested.dll" 'x'
Set-Content "$game\mods\turned-off\turned-off.dll" 'x'
Set-Content "$game\mods\turned-off\disabled" ''
$listFile = Join-Path $env:TEMP 'mods.txt'
Check 'the mods list can be read' ((Run $app "--list-mods `"$listFile`"") -eq 0)
$lines = Get-Content $listFile
$lines | ForEach-Object { Write-Host "    $_" }
Check 'it shows the name, version and state' ($lines -contains 'test-mod|Test Mod|1.2.3|On')
Check 'it shows a mod that is off' ($lines -contains 'turned-off|turned-off||Off')
Check 'it explains a folder unzipped one level too deep' (@($lines -like 'nested|*move the inner nested folder up*').Count -eq 1)
Check 'it explains a folder with no mod in it' (@($lines -like 'empty-one|*no empty-one.dll*').Count -eq 1)

Check 'a mod can be turned off' ((Run $app '--mod-off test-mod') -eq 0 -and (Test-Path "$game\mods\test-mod\disabled") -and (Play) -eq 4)
Check 'and on again' ((Run $app '--mod-on test-mod') -eq 0 -and -not (Test-Path "$game\mods\test-mod\disabled") -and (Play) -eq 7)
Check 'turning on what is on changes nothing' ((Run $app '--mod-on test-mod') -eq 0 -and (Play) -eq 7)
(Get-Item "$game\mods\turned-off\disabled").IsReadOnly = $true
Check 'a read-only mark can be removed too' ((Run $app '--mod-on turned-off') -eq 0 -and -not (Test-Path "$game\mods\turned-off\disabled"))
Check 'a broken mod or another folder cannot be switched' ((Run $app '--mod-off nested') -eq 1 -and (Run $app '--mod-off ..') -eq 1 -and -not (Test-Path "$game\disabled") -and -not (Test-Path "$game\mods\nested\disabled"))
Set-Content "$game\mods\turned-off\disabled" ''

# ---- Updates
$json = Join-Path $env:TEMP 'release.json'
$answer = Join-Path $env:TEMP 'answer.txt'
$page = 'https://github.com/Hoodedarche0/Backhoe/releases/download'
$hash = 'a' * 64
function Release($tag, $url, $digest, $name = 'BackhoeSetup.exe', $extra = '') {
    Set-Content $json "{`"tag_name`":`"$tag`",`"draft`":false$extra,`"assets`":[{`"name`":`"notes.txt`"},{`"name`":`"$name`",`"browser_download_url`":`"$url`",`"digest`":`"$digest`"}]}"
    Run $app "--read-release `"$json`" `"$answer`"" | Out-Null
    return Get-Content $answer -Raw
}
$own = $appInfo.ProductVersion.Trim() -replace '^(\d+\.\d+\.\d+).*', '$1'
Check 'a newer release is offered' ((Release 'v9.8.7' "$page/v9.8.7/BackhoeSetup.exe" "sha256:$hash") -eq "9.8.7|$page/v9.8.7/BackhoeSetup.exe|$hash")
Check 'the same version is not' ((Release "v$own" "$page/v$own/BackhoeSetup.exe" "sha256:$hash") -eq 'newest')
Check 'nor an older one' ((Release 'v0.1.0' "$page/v0.1.0/BackhoeSetup.exe" "sha256:$hash") -eq 'newest')
Check 'nor a test release' ((Release 'v9.8.7' "$page/v9.8.7/BackhoeSetup.exe" "sha256:$hash" 'BackhoeSetup.exe' ',"prerelease":true') -eq 'newest')
Check 'a download from elsewhere is refused' ((Release 'v9.8.7' 'https://example.com/BackhoeSetup.exe' "sha256:$hash") -like 'failed*')
Check 'so is one from another project' ((Release 'v9.8.7' 'https://github.com/other/mod-loader/releases/download/v9.8.7/BackhoeSetup.exe' "sha256:$hash") -like 'failed*')
Check 'so is one with no checksum' ((Release 'v9.8.7' "$page/v9.8.7/BackhoeSetup.exe" '') -like 'failed*')
Check 'so is a release with no installer' ((Release 'v9.8.7' "$page/v9.8.7/other.exe" "sha256:$hash" 'other.exe') -like 'failed*')
Check 'so is a strange version' ((Release '../v9.8.7' "$page/v9.8.7/BackhoeSetup.exe" "sha256:$hash") -like 'failed*')
Check 'asking GitHub never breaks the app' ((Run $app "--check-for-update `"$answer`"") -eq 0)
Write-Host "ok: GitHub says: $(Get-Content $answer -Raw)"

$sample = Join-Path $env:TEMP 'BackhoeSetup-sample.exe'
function Verify($version = $own) { return Run $app "--verify-setup `"$sample`" $((Get-FileHash $sample).Hash.ToLower()) $version" }
Copy-Item $setup $sample -Force
Check 'an unsigned installer is accepted while releases are not signed' ((Verify) -eq 0)
Check 'but not as another version' ((Verify '9.8.7') -eq 1)
Check 'nor with the wrong checksum' ((Run $app "--verify-setup `"$sample`" $hash $own") -eq 1)
Copy-Item "$env:WINDIR\System32\where.exe" $sample -Force
Check 'nor another program' ((Verify) -eq 1)
if ($env:GITHUB_ACTIONS) {
    # Pretend certificates, trusted only on this throwaway build machine.
    function Sign($name) {
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=$name" -CertStoreLocation Cert:\CurrentUser\My
        $public = Join-Path $env:TEMP 'pretend.cer'
        Export-Certificate -Cert $cert -FilePath $public | Out-Null
        Copy-Item $setup $sample -Force
        Set-AuthenticodeSignature $sample $cert -HashAlgorithm SHA256 | Out-Null
        return $public
    }
    $public = Sign 'SignPath Foundation'
    Check 'the right name on a certificate Windows does not trust is refused' ((Verify) -eq 1)
    $root1 = Import-Certificate $public -CertStoreLocation Cert:\LocalMachine\Root
    Check 'a signed installer is accepted' ((Verify) -eq 0)
    $bytes = [IO.File]::ReadAllBytes($sample); $bytes[5000] = $bytes[5000] -bxor 1; [IO.File]::WriteAllBytes($sample, $bytes)
    Check 'but not after one byte was changed' ((Verify) -eq 1)
    $root2 = Import-Certificate (Sign 'Someone Else') -CertStoreLocation Cert:\LocalMachine\Root
    Check 'a valid signature by someone else is refused' ((Verify) -eq 1)
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq 'CN=SignPath Foundation' | Select-Object -First 1
    Copy-Item "$env:WINDIR\System32\where.exe" $sample -Force
    Set-AuthenticodeSignature $sample $cert -HashAlgorithm SHA256 | Out-Null
    Check 'so is another program with the right signature' ((Verify) -eq 1)
    $root1, $root2 | ForEach-Object { Remove-Item "Cert:\LocalMachine\Root\$($_.Thumbprint)" }
}

# The update itself: the app is open when setup starts, closes, and is opened again.
Remove-Item "$game\version.dll"
$open = Start-Process $app -PassThru
Start-Sleep 3
$update = Start-Process $setup '/SILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1' -PassThru
Start-Sleep 4
Check 'an update waits for the app to close' (-not $update.HasExited -and -not (Test-Path "$game\version.dll"))
Stop-Process -Id $open.Id
Check 'then installs' ($update.WaitForExit(60000) -and $update.ExitCode -eq 0 -and (Test-Path "$game\version.dll"))
Start-Sleep 3
$again = @(Get-Process Backhoe -ErrorAction SilentlyContinue)
Check 'and opens the app again' ($again.Count -eq 1 -and $again[0].Id -ne $open.Id)
$again | Stop-Process
Start-Sleep 1

foreach ($tab in 'saves', 'mods', 'busy', 'update', 'mods 1.5') {
    $picture = Join-Path $env:TEMP "window.png"
    Check "the window opens $tab" ((Run $app "--screenshot `"$picture`" $tab") -eq 0)
    Write-Host "PICTURE $([Convert]::ToBase64String([IO.File]::ReadAllBytes($picture)))"
}

$count = (Names).Count
$uninstaller = $entry.UninstallString.Trim('"')
Run $uninstaller '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' | Out-Null
for ($i = 0; $i -lt 40 -and (Test-Path $uninstallKey); $i++) { Start-Sleep -Milliseconds 250 }
Check 'it left the Windows apps list' (-not (Test-Path $uninstallKey))
Check 'the other loader was put back' ((Get-Content "$game\version.dll") -like 'pretend*')
Check 'mods are kept' (Test-Path "$game\mods\test-mod\test-mod.dll")
Check 'saves and backups are kept' ((Test-Path "$data\1234\owned.toml") -and (Names).Count -eq $count)
Check 'its settings are gone' (-not (Test-Path 'HKCU:\Software\Mod Loader for Dirt Town'))
Check 'the app is gone' (-not (Test-Path $app))
Check 'the log was removed' (-not (Test-Path "$game\mods\mod-loader.log"))
Check 'the game file is untouched' ((Get-FileHash "$game\dirttown.exe").Hash -eq (Get-FileHash (Join-Path $root 'build\test\dirttown.exe')).Hash)
Remove-Item $game, $data, $backups -Recurse -Force
Write-Host 'All Windows tests passed.'
