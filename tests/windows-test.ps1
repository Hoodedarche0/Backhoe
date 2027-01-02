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
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'dist\version.dll'))
$appInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'dist\Backhoe.exe'))
$setupInfo = [Diagnostics.FileVersionInfo]::GetVersionInfo($setup)
foreach ($i in $info, $appInfo, $setupInfo) { Write-Host "ok: details: $($i.ProductName.Trim()) | $($i.ProductVersion.Trim()) | $($i.CompanyName.Trim())" }
Check 'the app and the loader have the new name' ($info.ProductName.Trim() -eq 'Backhoe Mod Manager' -and $appInfo.ProductName.Trim() -eq 'Backhoe Mod Manager')
Check 'setup keeps the name that versions up to 0.14.0 will update from' ($setupInfo.ProductName.Trim() -eq 'Backhoe Mod Loader')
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
Check 'it is in the Windows apps list' ($entry.DisplayName -eq 'Backhoe Mod Manager')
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
$loaderGroup = Join-Path ([Environment]::GetFolderPath('Programs')) 'Backhoe Mod Loader'
New-Item $loaderGroup -ItemType Directory -Force | Out-Null
Set-Content "$loaderGroup\Backhoe Mod Loader.lnk", "$desktop\Backhoe Mod Loader.lnk" 'from 0.14.0'
[IO.File]::WriteAllText("$game\version.dll", 'pretend loader. Mod Loader for Dirt Town 0.8.0')
Check 'installing again over the top succeeds' ((Run $setup $quiet) -eq 0)
Check 'the old Save Manager app and shortcut are replaced' (-not (Test-Path "$programs\DirtTownSaveManager.exe") -and -not (Test-Path "$desktop\Dirt Town Save Manager.lnk"))
Check 'and so are the ones from when it was called Mod Loader' (-not (Test-Path $oldGroup) -and -not (Test-Path "$desktop\Mod Loader for Dirt Town.lnk") -and -not (Test-Path "$programs\ModLoader.exe") -and (Test-Path "$desktop\Backhoe Mod Manager.lnk"))
Check 'and the ones from when it was called Backhoe Mod Loader' (-not (Test-Path $loaderGroup) -and -not (Test-Path "$desktop\Backhoe Mod Loader.lnk"))
Check 'and makes a second backup, keeping the first' (@(Get-ChildItem $backups).Count -eq 2 -and (Test-Path $copy[0].FullName))
Check 'the set-aside loader is still the original' ((Get-Content "$game\version.dll.before-mod-loader") -like 'pretend*')

# ---- The app
$app = "$env:LOCALAPPDATA\Programs\Mod Loader for Dirt Town\Backhoe.exe"
$live = "$data\1234"
function NoLeftovers { return -not (Test-Path "$data.restoring") -and -not (Test-Path "$data.replaced") }
function Names { return @(Get-ChildItem $backups -Directory | Sort-Object Name | ForEach-Object Name) }
Check 'the app is installed, with a desktop shortcut' ((Test-Path $app) -and (Test-Path "$([Environment]::GetFolderPath('Desktop'))\Backhoe Mod Manager.lnk"))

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

# ---- Adding mods from a zip
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$answer = Join-Path $env:TEMP 'answer.txt'
$zip = Join-Path $env:TEMP 'mod.zip'
$source = Join-Path $root 'build\test\mods\test-mod'
# Entries are "name in the zip = file or text"
function Zip($entries) {
    if (Test-Path $zip) { Remove-Item $zip }
    $z = [IO.Compression.ZipFile]::Open($zip, 'Create')
    foreach ($name in $entries.Keys) {
        $s = $z.CreateEntry($name).Open()
        $v = $entries[$name]
        $b = if (Test-Path $v -PathType Leaf) { [IO.File]::ReadAllBytes($v) } else { [Text.Encoding]::UTF8.GetBytes($v) }
        $s.Write($b, 0, $b.Length); $s.Close()
    }
    $z.Dispose()
}
function Add { Run $app "--add-mod `"$zip`" `"$answer`"" | Out-Null; $a = Get-Content $answer -Raw; Write-Host "    $a"; return $a }
function ModsNow { return (Get-ChildItem "$game\mods" -Force | Sort-Object Name | ForEach-Object Name) -join ' ' }
$dll = "$source\test-mod.dll"
$ini = "[mod]`r`nname = Test Mod`r`nversion = 1.3.0`r`ngame_build = 0123456789ab"

Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 6"
$list = ModsNow
Zip @{ 'test-mod/test-mod.dll' = $dll; 'test-mod/mod.ini' = $ini; 'test-mod/config.ini' = "[settings]`r`nlimit = 2"; 'test-mod/extra/read me!.txt' = 'hello'; '__MACOSX/test-mod/._mod.ini' = 'x' }
Check 'a newer mod is added from its zip' ((Add) -like 'added test-mod 1.3.0*' -and (Get-Content "$game\mods\test-mod\mod.ini" -Raw) -like '*1.3.0*' -and (Test-Path "$game\mods\test-mod\extra\read me!.txt"))
Check 'its settings are kept' ((Get-Content "$game\mods\test-mod\config.ini" -Raw) -like '*limit = 6*' -and (Play) -eq 6)
Check 'and nothing is left over' ((ModsNow) -eq $list)
Set-Content "$game\mods\test-mod\disabled" ''
Check 'a mod that was off stays off' ((Add) -like 'added*' -and (Test-Path "$game\mods\test-mod\disabled"))
Remove-Item "$game\mods\test-mod" -Recurse
Zip @{ 'test-mod.dll' = $dll; 'mod.ini' = $ini; 'config.ini' = "[settings]`r`nlimit = 5" }
Check 'a zip without a folder works too' ((Add) -like 'added test-mod*' -and (Play) -eq 5)
Remove-Item "$game\mods\test-mod" -Recurse
Zip @{ 'download/test-mod/test-mod/test-mod.dll' = $dll; 'download/test-mod/test-mod/mod.ini' = $ini; 'download/test-mod/test-mod/config.ini' = "[settings]`r`nlimit = 3"; 'download/readme.md' = 'x' }
Check 'and one with folders in folders' ((Add) -like 'added test-mod*' -and (Test-Path "$game\mods\test-mod\test-mod.dll") -and (Play) -eq 3)

$list = ModsNow
$before = (Get-FileHash "$game\mods\test-mod\test-mod.dll").Hash
foreach ($bad in '../evil.txt', '..\..\evil.txt', '/evil.txt', 'C:/evil.txt', 'a/../../evil.txt', 'nul.txt', 'x/evil.txt:hidden', 'x/evil. /y.txt') {
    Zip @{ 'test-mod/test-mod.dll' = $dll; $bad = 'evil' }
    Check "a zip with $bad is refused" ((Add) -like 'refused:*not safe*')
}
Zip @{ 'other/other.dll' = "$env:WINDIR\System32\version.dll" }
Check 'a mod for another loader is refused' ((Add) -like 'refused:*another mod loader*')
Zip @{ 'truck/mod.toml' = 'format = 2' }
Check 'so is a mod for the game itself' ((Add) -like "refused:*game's own Mods page*")
Zip @{ 'notes.txt' = 'hello' }
Check 'so is a zip with no mod' ((Add) -like 'refused:*no Backhoe mod*')
# The list behind Discover.
function Mods2Get($words, $file) { Run $app "--catalog `"$answer`" `"$words`" $file" | Out-Null; $a = @(Get-Content $answer); $a | ForEach-Object { Write-Host "    $_" }; return $a }
$all = Mods2Get ''
Check 'the list has our mods to add, and links for the rest' (@($all -like '*|add|https://github.com/Hoodedarche0/*').Count + @($all -like '*|here|https://github.com/Hoodedarche0/*').Count -eq 3 -and @($all -like 'roadzilla|*|page|*').Count -eq 1)
Check 'a search finds by any word' (@(Mods2Get 'truck gravel').Count -eq 1 -and @(Mods2Get 'barsou').Count -eq 1 -and @(Mods2Get 'zzz').Count -eq 0)
$odd = Join-Path $env:TEMP 'odd.json'
Set-Content $odd '{"mods":[{"id":"a","name":"A","page":"https://evil.example/x"},{"id":"b","name":"B","page":"javascript:alert(1)"},{"id":"c","name":"C","page":"https://github.com/x/y"},{"id":"c","name":"C2","page":"https://github.com/x/z"},5,{"name":"D"}]}'
$o = @(Mods2Get '' "`"$odd`"")
Check 'strange links and copies are left out, and strangers cannot be added' ($o.Count -eq 1 -and $o[0] -like 'c|C||page|*')
$sha = 'a' * 64
Set-Content $odd ('{"mods":[' + (@(
    '{"id":"good","name":"Good","page":"https://github.com/x/y","file":"https://github.com/x/y/releases/download/v1/good.zip","sha256":"SHA","tags":["roads","Bad!",7,"two words"]}',
    '{"id":"nosha","name":"N","page":"https://github.com/x/y","file":"https://github.com/x/y/releases/download/v1/good.zip"}',
    '{"id":"elsewhere","name":"E","page":"https://github.com/x/y","file":"https://github.com/z/y/releases/download/v1/good.zip","sha256":"SHA"}',
    '{"id":"climbs","name":"C","page":"https://github.com/x/y","file":"https://github.com/x/y/../../z/y/releases/download/v1/good.zip","sha256":"SHA"}',
    '{"id":"program","name":"P","page":"https://github.com/x/y","file":"https://github.com/x/y/releases/download/v1/good.exe","sha256":"SHA"}',
    '{"id":"nexus","name":"X","page":"https://www.nexusmods.com/dirttown/mods/7","file":"https://www.nexusmods.com/dirttown/mods/7/releases/download/v1/good.zip","sha256":"SHA"}') -join ',').Replace('SHA', $sha) + ']}')
$f = @(Mods2Get '' "`"$odd`"")
Check 'a mod by someone else is added only from its own page, with a checksum' ($f.Count -eq 6 -and @($f -like '*|add|*').Count -eq 1 -and $f[0] -like 'good|*|add|*|roads,two words|*good.zip')
Check 'a search finds tags' (@(Mods2Get 'blasting').Count -eq 2)
$real = 'https://github.com/Hoodedarche0/big-crew'
$into = Join-Path $env:TEMP 'listed'; New-Item -ItemType Directory -Force $into | Out-Null
Set-Content $odd "{`"mods`":[{`"id`":`"wrong`",`"name`":`"Wrong`",`"page`":`"$real`",`"file`":`"$real/releases/download/v0.1.3/big-crew.zip`",`"sha256`":`"$sha`"}]}"
Run $app "--fetch-listed `"$odd`" wrong `"$into`" `"$answer`"" | Out-Null
Check 'a file that is not the one that was checked is refused' ((Get-Content $answer -Raw) -like 'refused:*not the one that was checked*')
$sum = (Get-FileHash (Join-Path $into 'big-crew.zip')).Hash.ToLower(); Remove-Item "$into\*"
Set-Content $odd "{`"mods`":[{`"id`":`"right`",`"name`":`"Right`",`"page`":`"$real`",`"file`":`"$real/releases/download/v0.1.3/big-crew.zip`",`"sha256`":`"$sum`"}]}"
Run $app "--fetch-listed `"$odd`" right `"$into`" `"$answer`"" | Out-Null
Check 'and the one that was checked is downloaded' ((Get-Content $answer -Raw) -like 'ok:*big-crew.zip')
Set-Content $odd '[{"assets":[{"name":"a.zip","download_count":5},{"name":"a.exe","download_count":100}]},{"assets":[{"name":"b.ZIP","download_count":7}]},{"assets":"x"},3]'
Run $app "--count-downloads `"$odd`" `"$answer`"" | Out-Null
Check 'downloads are counted over every version' ((Get-Content $answer -Raw).Trim() -eq '12')
# Why a zip will not work, in words that help.
foreach ($case in @(
    @(@{ 'loader/version.dll' = 'x'; 'README.txt' = 'x' }, 'a mod loader', '*mod loader, not a mod*'),
    @(@{ 'read me.txt' = 'x'; 'Cool Mod v2.zip' = 'x' }, 'a zip in a zip', '*Cool Mod v2.zip*Unzip this one first*'),
    @(@{ 'setup.exe' = 'x' }, 'only a program', '*only a program*'),
    @(@{ 'cool-main/src/main.cpp' = 'x'; 'cool-main/README.md' = 'x' }, 'source code', '*source code*Releases*'),
    @(@{ 'a/world.save' = 'x' }, 'a saved game', '*saved game*'),
    @(@{ 'x/other.dll' = 'x' }, 'a strange dll', '*another game*'),
    @(@{ 'x/x.mesh' = 'x' }, 'half a machine', '*mod.toml is missing*'),
    @(@{ 'a.png' = 'x'; 'b.txt' = 'x' }, 'pictures', '*only pictures and text*'))) {
    Zip $case[0]
    Check "it says when it is $($case[1])" ((Add) -like "refused:$($case[2])")
}
foreach ($case in @(@('Rar!..', '*.rar file*7-Zip*'), @("7z$([char]0xBC)$([char]0xAF)", '*.7z file*'), @('MZ..', '*program, not a zip*'), @("`r`n<!DOCTYPE html><html>", '*web page*sign in*'), @('PK....', '*half downloaded*'), @('', '*empty*'))) {
    [IO.File]::WriteAllBytes($zip, [Text.Encoding]::GetEncoding(28591).GetBytes($case[0]))
    Check "it says so for a file like $($case[1])" ((Add) -like "refused:$($case[1])")
}
function Trouble { Run $app "--zip-trouble `"$zip`" 8bc760ee0dcf `"$answer`"" | Out-Null; $a = @(Get-Content $answer); $a | ForEach-Object { Write-Host "    $_" }; return $a }
Zip @{ 'm/mod.toml' = "name = `"M`"`nloader = `"9.1`"`ngame = [`"d92831bb5c11`"]`nneeds = [`"m.dll`"]" }
$t = @(Trouble)
Check 'three reasons why another mod will not work' ($t.Count -eq 3 -and $t[0] -like 'M is for another version of the game*' -and $t[1] -like 'M needs version 9.1*' -and $t[2] -like 'M is missing its file m.dll*')
Zip @{ 'm/mod.toml' = "name = `"M`"`nloader = `"4.1.2`"`ngame = [`"d92831bb5c11`", `"8bc760ee0dcf`"]`nneeds = [`"m.dll`"]"; 'm/m.dll' = 'x' }
Check 'and none for one that is fine' (@(Trouble).Count -eq 0)
Set-Content $zip 'this is not a zip'
Check 'so is a file that is not a zip' ((Add) -like 'refused:*not a zip*')
$held = [IO.File]::Open("$game\mods\test-mod\test-mod.dll", 'Open', 'Read', 'Read')
Zip @{ 'another/another.dll' = $dll; 'test-mod/test-mod.dll' = $dll; 'test-mod/mod.ini' = $ini }
Check 'if one mod cannot be replaced, none are' ((Add) -like 'refused*')
$held.Close()
Check 'and none of that changed anything' ((ModsNow) -eq $list -and (Get-FileHash "$game\mods\test-mod\test-mod.dll").Hash -eq $before -and -not (Test-Path "$game\evil.txt") -and -not (Test-Path "$game\mods\evil.txt"))

# ---- Play. A stand-in for Steam writes down what it was asked to open.
$steam = 'HKCU:\Software\Classes\steam'
if (Test-Path 'Registry::HKEY_CLASSES_ROOT\steam') { throw 'Steam is on this PC. Run this test on a clean machine.' }
Check 'without Steam, Play says so' ((Run $app '--play') -eq 1)
$asked = Join-Path $env:TEMP 'asked.txt'
Remove-Item $asked -ErrorAction SilentlyContinue
New-Item "$steam\shell\open\command" -Force | Out-Null
Set-ItemProperty $steam 'URL Protocol' ''
Set-ItemProperty "$steam\shell\open\command" '(default)' "`"$env:WINDIR\System32\cmd.exe`" /c echo %1> `"$asked`""
Check 'Play asks Steam' ((Run $app '--play') -eq 0)
for ($i = 0; $i -lt 40 -and -not (Test-Path $asked); $i++) { Start-Sleep -Milliseconds 250 }
Start-Sleep 1
Check 'for Dirt Town' ((Get-Content $asked -Raw).Trim() -match '^steam://rungameid/5275590/?$')
Remove-Item $steam -Recurse

# ---- Health check
function Health($fix = '') { Run $app "--health `"$answer`" $fix" | Out-Null; $l = Get-Content $answer; $l | ForEach-Object { Write-Host "    $_" }; return $l }
Play | Out-Null
$l = Health
Check 'it finds the game, the loader and the game version' (@($l -like 'ok|*').Count -ge 3 -and @($l -like '*0123456789ab*').Count -eq 1)
Check 'it finds the folder that is too deep' (@($l -like 'problem|nested is one folder too deep*Fix it').Count -eq 1)
Check 'and the folder with no mod' (@($l -like 'problem|empty-one will not load*').Count -eq 1)
Check 'a working mod is not a problem' (@($l -like 'problem|Test Mod*').Count -eq 0)
Set-Content "$game\mods\nested\my notes.txt" 'keep'
$l = Health 'fix'
Check 'it can fix the folder' ((Test-Path "$game\mods\nested\nested.dll") -and -not (Test-Path "$game\mods\nested\nested") -and @($l -like 'problem|nested is one*').Count -eq 0)
Remove-Item "$game\mods\empty-one" -Recurse
Play | Out-Null
Check 'a damaged mod does not stop the game, and the health check says so' (@((Health) -like 'problem|nested did not start*damaged*Turn it off').Count -eq 1)
Remove-Item "$game\mods\nested" -Recurse
Play | Out-Null
$l = Health
Check 'it says when all is well' (@($l -like 'problem|*').Count -eq 0 -and @($l -like '*started fine*').Count -eq 1)
Set-Content "$game\mods\test-mod\mod.ini" ($ini -replace '0123456789ab', 'aaaaaaaaaaaa')
Check 'it warns about a mod for another game version' (@((Health) -like 'problem|Test Mod is for another version*Turn it off').Count -eq 1)
Set-Content "$game\mods\test-mod\mod.ini" $ini
Move-Item "$game\version.dll" "$game\version.away"
Check 'it warns when the loader is missing' (@((Health) -like 'problem|The loader is missing*').Count -eq 1)
Move-Item "$game\version.away" "$game\version.dll"

# ---- Settings
$config = "$game\mods\test-mod\config.ini"
$keep = [IO.File]::ReadAllBytes($config)
function Settings($set = '') {
    if ($set) { Run $app "--set test-mod $set `"$answer`"" | Out-Null } else { Run $app "--settings test-mod `"$answer`"" | Out-Null }
    $a = Get-Content $answer -Raw; Write-Host "    $a"; return $a
}
function Bytes($text) { [IO.File]::WriteAllBytes($config, [Text.Encoding]::GetEncoding(28591).GetBytes($text)) }
function Text { return [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($config)) }
$odd = [char]0xE9
Bytes "; Caf$odd. How many`r`n[other]`r`nlimit = 1`r`n[settings]`r`n; The limit`r`n  limit=  6`r`nname = crew one`r`n`r`n[more]`r`nx = 2`r`n"
$a = Settings
Check 'settings are found without a description' ($a -like 'limit|limit|Number|*|6|The limit*' -and $a -like '*name|name|Text|*|crew one|*')
Settings 'limit 5' | Out-Null
Check 'changing one leaves the rest of the file alone' ((Text) -ceq "; Caf$odd. How many`r`n[other]`r`nlimit = 1`r`n[settings]`r`n; The limit`r`n  limit=  5`r`nname = crew one`r`n`r`n[more]`r`nx = 2`r`n")
Check 'and the mod sees it' ((Play) -eq 5)
$before = Text
Check 'words are not taken for a number' ((Settings 'limit five') -like 'failed*not a whole number*')
Check 'nor a setting the mod does not have' ((Settings 'nothing 5') -like 'failed*not a setting*')
Check 'and then nothing changes' ((Text) -ceq $before -and -not (Test-Path "$config.new"))
Set-Content "$game\mods\test-mod\settings.ini" "[limit]`r`nlabel = The limit`r`nhelp = How many.`r`nmin = 2`r`nmax = 8`r`ndefault = 7`r`n[loud]`r`ntype = switch`r`nlabel = Loud`r`ndefault = 0`r`n[bad key!]`r`nlabel = no"
$a = Settings
Check 'a description gives names, ranges and defaults' ($a -like 'limit|The limit|Number|2|8|7|5|How many.*' -and $a -like '*loud|Loud|Switch|0|1|0|0|*' -and $a -notlike '*bad key*' -and $a -notlike '*name|*')
Check 'the range is kept' ((Settings 'limit 9') -like 'failed*2 to 8*' -and (Settings 'limit 1') -like 'failed*2 to 8*' -and (Text) -ceq $before)
Settings 'loud 1' | Out-Null
Check 'a setting that was not in the file is added to the right part' ((Text) -ceq "; Caf$odd. How many`r`n[other]`r`nlimit = 1`r`n[settings]`r`n; The limit`r`n  limit=  5`r`nname = crew one`r`nloud = 1`r`n`r`n[more]`r`nx = 2`r`n")
Remove-Item $config
Settings 'limit 7' | Out-Null
Check 'a missing file is made' ((Text) -ceq "[settings]`r`nlimit = 7`r`n" -and (Play) -eq 7)
Bytes "[settings]`nlimit = 3"
Settings 'loud 1' | Out-Null
Check 'a file with other line ends stays that way' ((Text) -ceq "[settings]`nlimit = 3`nloud = 1`n" -and (Play) -eq 3)
(Get-Item $config).IsReadOnly = $true
Settings 'limit 6' | Out-Null
Check 'a read-only file can be changed' ((Play) -eq 6)
Remove-Item "$game\mods\test-mod\settings.ini"
[IO.File]::WriteAllBytes($config, $keep)

# ---- Safe start
$record = "$game\mods\mod-loader.starting"
$mark = "$game\mods\test-mod\disabled"
New-Item 'HKCU:\Software\Microsoft\Windows\Windows Error Reporting' -Force | Out-Null
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\Windows Error Reporting' DontShowUI 1
function Limit($n, $crash = 0) { Set-Content $config "[settings]`r`nlimit = $n`r`ncrash = $crash" }
function Log { $l = Get-Content "$game\mods\mod-loader.log"; $l | ForEach-Object { Write-Host "    $_" }; return $l }
# With limit 4 the stand-in game keeps running for 5 seconds. Ending it by force looks like a crash.
function Crash {
    Limit 4
    $p = Start-Process "$game\dirttown.exe" -PassThru
    Start-Sleep 2
    $there = Test-Path $record
    Stop-Process -Id $p.Id -Force
    $p.WaitForExit()
    Limit 7
    return $there
}
Limit 7
Check 'a normal start leaves no record' ((Play) -eq 7 -and -not (Test-Path $record))
Limit 7 1
$seen = Play
Check "a mod that crashes takes the game with it, exit code $seen" ($seen -ne 7 -and $seen -ne 4 -and (Test-Path $record))
Limit 7
Check 'the next start turns that mod off' ((Play) -eq 4 -and (Get-Content $mark) -like 'crashed:*' -and (@((Log) -like '*was turned off: the game crashed*').Count -eq 1) -and -not (Test-Path $record))
Run $app "--list-mods `"$answer`"" | Out-Null
Check 'the app says why' (@((Get-Content $answer) -like 'test-mod|*crashed while it was starting').Count -eq 1)
Check 'so does the health check' (@((Health) -like 'problem|Test Mod crashed the game*Turn it on again').Count -eq 1)
Check 'it can be turned on again' ((Run $app '--mod-on test-mod') -eq 0 -and -not (Test-Path $mark) -and (Play) -eq 7)

Check 'after one crash with no mod to blame' (Crash)
Check 'the mods still run' ((Play) -eq 7 -and -not (Test-Path $record))
Check 'one crash, a good start and another crash' (Crash)
Check 'do not count as two in a row' ((Play) -eq 7 -and -not (Test-Path $record))
Check 'after two crashes in a row' ((Crash) -and (Crash))
Check 'the game starts without mods' ((Play) -eq 4 -and (@((Log) -like '*left off*').Count -eq 1) -and -not (Test-Path $mark))
Check 'and again, until someone asks' ((Play) -eq 4 -and (Test-Path $record))
Check 'the health check says so' (@((Health) -like 'problem|Mods are left off*Try the mods again').Count -eq 1)
Health 'fix' | Out-Null
Check 'and can put the mods back' (-not (Test-Path $record) -and (Play) -eq 7)

Limit 4
$first = Start-Process "$game\dirttown.exe" -PassThru
Start-Sleep 1
Check 'a second copy of the game leaves the first one alone' ((Play) -eq 60 -and -not (Test-Path $mark))
$first.WaitForExit()
Limit 7
Check 'and nothing is left over' (-not (Test-Path $record) -and (Play) -eq 7)
Set-Content $record 'BHS1 and then something else'
Check 'a damaged record is ignored' ((Play) -eq 7 -and -not (Test-Path $record) -and -not (Test-Path $mark))
[IO.File]::WriteAllBytes($config, $keep)

# ---- Crew codes
$code = Join-Path $env:TEMP 'code.txt'
function CompareCode { Run $app "--compare-code `"$code`" `"$answer`"" | Out-Null; $l = Get-Content $answer; $l | ForEach-Object { Write-Host "    $_" }; return $l }
Check 'a crew code can be made' ((Run $app "--crew-code `"$code`"") -eq 0 -and (Get-Content $code -Raw) -match '\ABACKHOE1-[A-Za-z0-9_-]+\z')
$text = Get-Content $code -Raw
Write-Host "    $text"
Check 'the same mods match' (@((CompareCode) -like 'ok|Test Mod 1.3.0|The same here.').Count -eq 1)
Set-Content $code ("  " + $text.Insert(20, "`r`n") + "`r`n")
Check 'a code broken over lines still works' (@((CompareCode) -like 'ok|Test Mod*').Count -eq 1)
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 4"
Check 'it shows a setting that is different' (@((CompareCode) -like 'ok|Test Mod*limit is 3 for them, 4 here*').Count -eq 1)
Set-Content "$game\mods\test-mod\mod.ini" ($ini -replace '1.3.0', '1.10.0')
Check 'it shows a version that is different' (@((CompareCode) -like 'different|Test Mod 1.3.0|You have 1.10.0, which is newer.*').Count -eq 1)
Set-Content "$game\mods\test-mod\disabled" ''
Check 'it shows a mod that is off here' (@((CompareCode) -like 'different|*turned off here*').Count -eq 1)
Move-Item "$game\mods\test-mod" "$game\test-mod-away"
Check 'it shows a mod that is missing here' (@((CompareCode) -like 'different|*do not have it*').Count -eq 1)
# Made by Backhoe 0.11, before codes said where a mod is from.
Set-Content $code 'BACKHOE1-z59JUsvlLEktLtHNzU_hDAEyFHyBDEM9Yz0DrmLOnMzczBJOYy4A'
Check 'a code from an older Backhoe still works' (@((CompareCode) -like 'different|Test Mod 1.3.0|You do not have it*').Count -eq 1)
Move-Item "$game\test-mod-away" "$game\mods\test-mod"
foreach ($broken in $text.Substring(0, $text.Length - 6), 'BACKHOE1-', 'BACKHOE1-!!!!', 'hello', '', ('BACKHOE1-' + ('A' * 20000))) {
    Set-Content $code $broken
    Check "a broken code of $($broken.Length) letters is refused" ((Run $app "--compare-code `"$code`" `"$answer`"") -eq 1)
}
Remove-Item "$game\mods\test-mod" -Recurse
Copy-Item $source "$game\mods" -Recurse
New-Item "$game\mods\nested\nested" -ItemType Directory | Out-Null
Set-Content "$game\mods\nested\nested\nested.dll" 'x'
Check 'the mod is back for the rest of the tests' ((Play) -eq 7)

# ---- Settings from a friend, and presets
$config = "$game\mods\test-mod\config.ini"
Set-Content $config "[settings]`r`nlimit = 5"
Set-Content "$game\mods\test-mod\settings.ini" "[limit]`r`nlabel = The limit`r`nmin = 2`r`nmax = 8`r`ndefault = 7"
Run $app "--crew-code `"$code`"" | Out-Null
Set-Content $config "[settings]`r`nlimit = 6"
Check 'a different setting is shown by its name' (@((CompareCode) -like 'ok|Test Mod*The limit is 5 for them, 6 here*').Count -eq 1)
Check 'and can be copied from the friend' ((Run $app "--match-code `"$code`"") -eq 0 -and (Play) -eq 5)
Set-Content "$game\mods\test-mod\settings.ini" "[limit]`r`nlabel = The limit`r`nmin = 6`r`nmax = 8`r`ndefault = 7"
Set-Content $config "[settings]`r`nlimit = 6"
Run $app "--match-code `"$code`"" | Out-Null
Check 'but never one outside the range of the mod' ((Play) -eq 6)
Remove-Item "$game\mods\test-mod\settings.ini"

$presets = "$env:APPDATA\Dirt Town Mod Presets"
function Presets { Run $app "--presets `"$answer`"" | Out-Null; $l = Get-Content $answer; $l | ForEach-Object { Write-Host "    $_" }; return $l }
Set-Content $config "; mine`r`n[settings]`r`nlimit = 7"
Check 'a preset can be saved' ((Run $app '--preset-save "Crew night"') -eq 0 -and (Test-Path "$presets\Crew night.txt"))
Check 'it is the one in use' ((Presets) -like 'Crew night|test-mod|')
Set-Content $config "; mine`r`n[settings]`r`nlimit = 5"
Run $app '--mod-off test-mod' | Out-Null
Run $app '--preset-save Solo' | Out-Null
$l = Presets
Check 'each says what it would change' (@($l -like 'Crew night|test-mod|Turn on: Test Mod; Test Mod: limit 7 (now 5)').Count -eq 1 -and $l -contains 'Solo||')
Check 'using one turns the mod on, with its settings' ((Run $app "--preset-use `"Crew night`" `"$answer`"") -eq 0 -and (Play) -eq 7 -and (Get-Content $config -Raw) -like '; mine*')
Check 'using the other turns it off' ((Run $app "--preset-use Solo `"$answer`"") -eq 0 -and (Play) -eq 4)
$locked = [IO.File]::Open($config, 'Open', 'Read', 'Read')
Set-Content "$presets\Other.txt" (Get-Content "$presets\Crew night.txt")
$locked.Close()
Set-Content $config "; mine`r`n[settings]`r`nlimit = 5"
$locked = [IO.File]::Open($config, 'Open', 'Read', 'Read')
Check 'a file in use stops it' ((Run $app "--preset-use Other `"$answer`"") -eq 1)
$locked.Close()
Check 'and then nothing changes' ((Test-Path "$game\mods\test-mod\disabled") -and (Get-Content $config -Raw) -like '*limit = 5*' -and -not (Test-Path "$config.new"))
Move-Item "$game\mods\test-mod" "$game\test-mod-away"
Check 'a mod that is gone is named, not an error' (@((Presets) -like 'Crew night|*Not installed here*Test Mod').Count -eq 1 -and (Run $app "--preset-use `"Crew night`" `"$answer`"") -eq 0)
Move-Item "$game\test-mod-away" "$game\mods\test-mod"
foreach ($name in '..\up', 'a:b', 'CON', '.hidden', 'end.', ('x' * 41)) { Check "a preset cannot be called $name" ((Run $app "--preset-save `"$name`"") -eq 1) }
Check 'and none of those made a file' (@(Get-ChildItem $presets).Count -eq 3 -and -not (Test-Path "$env:APPDATA\up.txt"))
Set-Content "$presets\Broken.txt" 'hello'
Check 'a broken preset is left out' (@((Presets) -like 'Broken*').Count -eq 0)
Remove-Item "$presets\Broken.txt"
Check 'a preset can be deleted' ((Run $app '--preset-delete Other') -eq 0 -and -not (Test-Path "$presets\Other.txt"))
Run $app "--preset-use `"Crew night`" `"$answer`"" | Out-Null
Check 'the mod is on for the rest of the tests' ((Play) -eq 7)

# ---- Playing, removing a mod, and what is new
function BeforePlay { Run $app "--before-play `"$answer`"" | Out-Null; $a = Get-Content $answer -Raw; Write-Host "    $a"; return $a }
function Playing { return @(Names | Where-Object { $_ -like '*_before-playing' }) }
$others = @(Names).Count
Set-Content "$live\owned.toml" 'dozer = 100'
Check 'playing backs up new saves' ((BeforePlay) -like '*_before-playing|' -and (Playing).Count -eq 1)
Check 'but not the same saves twice' ((BeforePlay) -eq 'no backup|' -and (Playing).Count -eq 1)
foreach ($i in 1..11) { Set-Content "$live\owned.toml" "dozer = $('9' * $i)"; Run $app "--before-play `"$answer`"" | Out-Null }
$newest = (Playing)[-1]
Check 'it keeps the newest ten' ((Playing).Count -eq 10 -and (Get-Content "$backups\$newest\1234\owned.toml") -eq "dozer = $('9' * 11)")
Check 'and every other backup' (@(Names).Count -eq $others + 10)
Check 'one of them can be restored' ((Run $app "--restore $((Playing)[0])") -eq 0 -and (Get-Content "$live\owned.toml") -ne "dozer = $('9' * 11)")

$details = "$game\mods\test-mod\mod.ini"
$was = [IO.File]::ReadAllBytes($details)
Set-Content $details "[mod]`r`nname = Test Mod`r`nversion = 1.2.3`r`ngame_build = ffffffffffff"
Check 'it warns about a mod for another version of the game' ((BeforePlay) -like '*Dirt Town was updated*- Test Mod*')
[IO.File]::WriteAllBytes($details, $was)
$steam = [IO.Path]::GetFullPath("$game\..\..\appmanifest_5275590.acf")
Set-Content $steam "`"AppState`"`r`n{`r`n`t`"appid`"`t`t`"5275590`"`r`n`t`"StateFlags`"`t`t`"6`"`r`n}"
Check 'it warns when Steam has an update waiting' ((BeforePlay) -like '*Steam has an update*')
Set-Content $steam "`"AppState`"`r`n{`r`n`t`"StateFlags`"`t`t`"4`"`r`n}"
Check 'but not when the game is up to date' ((BeforePlay) -notlike '*Steam*')
Remove-Item $steam

Copy-Item "$game\mods\test-mod" "$game\mods\goner" -Recurse
Rename-Item "$game\mods\goner\test-mod.dll" 'goner.dll'
Check 'a mod can be removed' ((Run $app '--remove-mod goner') -eq 0 -and -not (Test-Path "$game\mods\goner"))
Check 'only a folder that is in the list' ((Run $app '--remove-mod goner') -eq 1 -and (Run $app '--remove-mod ..') -eq 1 -and (Run $app '--remove-mod ..\mods') -eq 1 -and (Test-Path "$game\dirttown.exe"))
Check 'and the others stay' ((Play) -eq 7)

$json = Join-Path $env:TEMP 'notes.json'
Set-Content $json '[{"tag_name":"v0.3.0","body":"- **Third:** see [this](https://example.com) `x`\r\n\r\n**Already have it?** Click."},{"tag_name":"v0.10.0","body":"tenth"},{"tag_name":"v0.2.0","body":"second"},{"tag_name":"v0.4.0","draft":true,"body":"secret"},{"tag_name":"v0.1.0","body":"first"},{"tag_name":"odd","body":"odd"},{"tag_name":"v0.11.0","body":"eleventh"}]'
Run $app "--read-notes `"$json`" 0.1.0 0.10.0 `"$answer`"" | Out-Null
$notes = Get-Content $answer -Raw
Write-Host "    $notes"
Check 'the notes cover every version in between, newest first' ($notes -ceq "Version 0.10.0`r`n`r`ntenth`r`n`r`nVersion 0.3.0`r`n`r`n- Third: see this x`r`n`r`nVersion 0.2.0`r`n`r`nsecond")

# ---- Putting the loader back
Remove-Item "$game\version.dll"
Check 'without the loader the mods do nothing' ((Play) -eq 4)
Check 'the health check offers to put it back' (@((Health) -like 'problem|The loader is missing*Put Backhoe back').Count -eq 1)
Check 'and it can' ((Run $app '--repair') -eq 0 -and (Play) -eq 7 -and (Get-FileHash "$game\version.dll").Hash -eq (Get-FileHash "$root\dist\version.dll").Hash)
$kept = [IO.File]::ReadAllBytes("$game\version.dll.before-mod-loader")
Set-Content "$game\version.dll" 'pretend this is a third mod loader'
Check 'it notices another loader' (@((Health) -like 'problem|Another mod loader*Put Backhoe back').Count -eq 1)
Check 'sets that one aside, and works again' ((Run $app '--repair') -eq 0 -and (Get-Content "$game\version.dll.before-mod-loader") -like '*third*' -and (Play) -eq 7 -and -not (Test-Path "$game\version.dll.new"))
[IO.File]::WriteAllBytes("$game\version.dll.before-mod-loader", $kept)
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 4"
$playing = Start-Process "$game\dirttown.exe" -PassThru
Start-Sleep 1
Check 'not while the game runs' ((Run $app '--repair') -eq 1)
$playing.WaitForExit()
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 7"
Check 'and that broke nothing' ((Play) -eq 7)

# ---- Refresh
$seen = Join-Path $env:TEMP 'seen.txt'
function Refresh($what) { Run $app "--changes $what `"$seen`" `"$answer`"" | Out-Null; $a = Get-Content $answer -Raw; Write-Host "    $a"; return $a }
Refresh 'mods' | Out-Null
Check 'refresh says when no mod changed' ((Refresh 'mods') -eq 'Nothing has changed.')
Copy-Item "$game\mods\test-mod" "$game\mods\extra" -Recurse
Rename-Item "$game\mods\extra\test-mod.dll" 'extra.dll'
Check 'it names a new mod' ((Refresh 'mods') -like 'New: *')
Remove-Item "$game\mods\extra" -Recurse -Force
Check 'and one that is gone' ((Refresh 'mods') -like 'Gone: *')
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 6"
Check 'and one with another setting' ((Refresh 'mods') -eq 'Changed: Test Mod.')
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 7"
Remove-Item $seen
Refresh 'saves' | Out-Null
Run $app '--backup' | Out-Null
Check 'refresh sees a new backup' ((Refresh 'saves') -eq '1 new backup. The newest has your latest saves.')
Set-Content "$live\owned.toml" 'dozer = 12345'
Check 'and saves that are newer than it' ((Refresh 'saves') -eq 'No change in your backups. Your saves are newer than all of them.')
Remove-Item $seen

# ---- The list for people, and mods for other loaders
New-Item "$game\mods\roadroller" -ItemType Directory | Out-Null
Copy-Item "$env:WINDIR\System32\version.dll" "$game\mods\roadroller\roadroller.dll"
New-Item "$game\mods\more-dynamite" -ItemType Directory | Out-Null
Copy-Item $dll "$game\mods\more-dynamite\more-dynamite.dll"
Set-Content "$game\mods\more-dynamite\mod.ini" "[mod]`r`nname = More Dynamite`r`nversion = 0.0.1"
Run $app "--mod-list `"$answer`"" | Out-Null
$l = Get-Content $answer
$l | ForEach-Object { Write-Host "    $_" }
Check 'the list has names and versions' ($l -contains '- Test Mod 1.2.3' -and $l -contains '- More Dynamite 0.0.1')
Check 'and where to get them' ($l -contains '  https://github.com/Hoodedarche0/more-dynamite/releases')
Check 'but not a mod for another loader, or one that is off' (@($l -like '*roadroller*').Count -eq 0 -and @($l -like '*turned-off*').Count -eq 0)
Check 'the health check explains the one for another loader' (@((Health) -like 'problem|roadroller was made for another mod loader*Turn that on').Count -eq 1)
Remove-Item "$game\mods\roadroller" -Recurse
# A copy of the test mod, so the two would want the same place in the game. Out of the way for now.
Move-Item "$game\mods\more-dynamite" "$env:TEMP\more-dynamite aside"
if (Test-Path "$game\mods\nested") { Remove-Item "$game\mods\nested" -Recurse }

# ---- The other loader as a part of Backhoe. This downloads the real one.
$guest = "$game\mods\.other-loader"
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 7"
New-Item "$game\mods\their-mod" -ItemType Directory | Out-Null
Set-Content "$game\mods\their-mod\mod.toml" "name = `"Their mod`"`nversion = `"1.5`"`n[[site_edit]]`nfile = `"machines/dirtbike.toml`"`nfind = `"mass = 190`"`nreplace = `"mass = 180`""
function ListMods { Run $app "--list-mods `"$answer`"" | Out-Null; $l = Get-Content $answer; $l | ForEach-Object { Write-Host "    $_" }; return $l }
Check 'without it, its mod is explained' ((ListMods) -like 'their-mod|Their mod|1.5|Will not load*' -and (Play) -eq 7)
Check 'it can be turned on' ((Run $app '--other-loader on') -eq 0 -and (Test-Path "$guest\dtml.dll") -and (Get-Content "$guest\LICENSES.txt" -Raw) -like '*MIT License*')
Check 'with its machine menu off' ((Get-Content "$game\mod_configs\mod_loader.ini" -Raw) -like '*spawner = false*')
foreach ($i in 1..4) { $r = Play; Check "both loaders run, start $i, answer $r" ($r -eq 7) }
$ours = Log
$theirs = Get-Content "$game\mods\modloader.log"
$theirs | ForEach-Object { Write-Host "    $_" }
Check 'ours says so' (@($ours -like 'The other loader is started*').Count -eq 1 -and @($ours -like 'test-mod*: active').Count -eq 1)
Check 'theirs is told to leave our mod alone' (@($theirs -like '*test-mod*enabled = false*').Count -eq 1 -and @($theirs -like 'ready test-mod').Count -eq 0)
Check 'and finds its own' (@($theirs -like '*their-mod*').Count -ge 1)
Check 'it is still off in its menu' (@($theirs -like '*spawner off*').Count -ge 1 -or @($theirs -like '*spawner false*').Count -ge 1)
Check 'nothing is left behind' (-not (Test-Path $record))
Check 'its mod is on in the list' (@((ListMods) -like 'their-mod|Their mod|1.5|On, through*').Count -eq 1)
Check 'and can be turned off' ((Run $app '--mod-off their-mod') -eq 0 -and (Test-Path "$game\mods\_their-mod") -and @((ListMods) -like '_their-mod|Their mod|1.5|Off').Count -eq 1)
Check 'and on again' ((Run $app '--mod-on _their-mod') -eq 0 -and (Test-Path "$game\mods\their-mod"))
Run $app "--crew-code `"$code`"" | Out-Null
Check 'a crew code holds our mods only' (@((CompareCode) -like '*Their mod*Only you have it on*').Count -eq 1)
$make = Join-Path $env:TEMP 'their zip'
New-Item $make -ItemType Directory -Force | Out-Null
Set-Content "$make\mod.toml" "name = `"Zipped`"`nversion = `"2.0`""
Compress-Archive "$make\*" "$env:TEMP\Their Zip (1).zip" -Force
Check 'its zips can be added' ((Run $app "--add-other `"$env:TEMP\Their Zip (1).zip`"") -eq 0 -and @((ListMods) -like 'Their Zip 1.zip|Zipped|2.0|On, through*').Count -eq 1)
Check 'turned off' ((Run $app '--mod-off "Their Zip 1.zip"') -eq 0 -and (Test-Path "$game\mods\_Their Zip 1.zip"))
Check 'and removed' ((Run $app '--remove-mod "_Their Zip 1.zip"') -eq 0 -and -not (Test-Path "$game\mods\_Their Zip 1.zip"))
# A zip with an installer script, as ROADZILLA comes: two folders of one name, for two places.
Zip @{ 'Big-1.0/install.ps1' = 'throw 1'; 'Big-1.0/files/game/mods/bigone/mod.toml' = "name = `"Big one`"`nversion = `"1.0`""; 'Big-1.0/files/game/mods/bigone/docs/a.txt' = 'a'; 'Big-1.0/files/appdata/bigone/mod.toml' = 'format = 2'; 'Big-1.0/files/appdata/bigone/bigone.mesh' = 'mesh' }
Check 'a zip with an installer is taken apart' ((Run $app "--add-other `"$zip`"") -eq 0 -and (Test-Path "$game\mods\bigone\docs\a.txt") -and (Test-Path "$game\mods\bigone_machine\official\bigone\bigone.mesh") -and (Test-Path "$game\mods\bigone_machine\mod.toml"))
Check 'and its script is left out' (@(Get-ChildItem "$game\mods" -Recurse -Filter install.ps1).Count -eq 0 -and @(Get-ChildItem "$game\mods" -Filter *.zip).Count -eq 0)
Check 'both parts are listed' (@((ListMods) -like 'bigone|Big one|1.0|On, through*').Count -eq 1 -and @((ListMods) -like 'bigone_machine|bigone, the machine||On, through*').Count -eq 1)
$runs = "$data\1234\log"
New-Item $runs -ItemType Directory -Force | Out-Null
Set-Content "$runs\run.1.log" "mod: loaded 'bigone' 1 from here`nmain menu: mod 'bigone' switched off"
Check 'a machine that is off in the game is pointed out' (@((ListMods) -like 'bigone_machine|*MODS page').Count -eq 1 -and @((Health) -like 'problem|bigone, the machine is switched off in the game*').Count -eq 1)
Add-Content "$runs\run.1.log" "main menu: mod 'bigone' switched on"
Set-Content "$runs\run.1.log" "mod: refused C:\x\84/mods\bigone: big.toml: unknown key 'brake': an item reads name, [scripts], [tune]$(', [model]' * 300)"
Check 'one the game refuses is explained in its own words' (@((ListMods) -like 'bigone_machine|*refused it*').Count -eq 1 -and @((Health) -like "problem|The game would not load bigone*unknown key 'brake'. It is probably made for a newer version*").Count -eq 1)
Set-Content "$runs\run.1.log" "mod: 'bigone' switched off`nmain menu: mod 'bigone' switched on"
Check 'and no longer once it is on' (@((ListMods) -like 'bigone_machine|*On, through*').Count -eq 1 -and @((Health) -like '*switched off in the game*').Count -eq 0)
Remove-Item $runs -Recurse
Expand-Archive $zip "$game\mods\Big-1.0"
Check 'one unzipped by hand is explained' (@((ListMods) -like 'Big-1.0|*unzipped by hand*').Count -eq 1 -and @((Health) -like 'problem|Big-1.0 was unzipped by hand*Remove it').Count -eq 1)
Health 'fix' | Out-Null
Check 'and can be removed' (-not (Test-Path "$game\mods\Big-1.0"))
Check 'adding it again replaces it' ((Run $app "--add-other `"$zip`"") -eq 0 -and (Play) -eq 7 -and @(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*Big one 1.0*' }).Count -ge 1)
Remove-Item "$game\mods\bigone", "$game\mods\bigone_machine" -Recurse
# Its settings, and a mod that says it needs one.
$ini = "$game\mod_configs\mod_loader.ini"
Check 'a mod that does not need extended Luau is left in peace' (@((Health) -like '*extended Luau*').Count -eq 0)
Add-Content "$game\mods\their-mod\mod.toml" "`n# Needs extended luau = true"
Check 'one that needs it is pointed out' (@((Health) -like 'problem|Their mod needs extended Luau, which is off*Turn it on').Count -eq 1)
Health 'fix' | Out-Null
Check 'and it can be turned on' (@((Get-Content $ini) -match '^extended luau = true$').Count -eq 1 -and @((Health) -like '*extended Luau*').Count -eq 0 -and @((Get-Content $ini) -match '^spawner = false$').Count -eq 1)
# Our F10 menu and theirs.
New-Item "$game\mods\machine-menu" -ItemType Directory -Force | Out-Null
Copy-Item $dll "$game\mods\machine-menu\machine-menu.dll"
Set-Content "$game\mods\machine-menu\mod.ini" "[mod]`nname = Machine Menu`nversion = 0.1.0"
Check 'our F10 menu alone is fine' (@((Health) -like '*F10 menu is on*').Count -eq 0)
Run $app '--other-loader menu-on' | Out-Null
Check 'two F10 menus are pointed out' (@((Health) -like "problem|Machine Menu stays off: the other loader's F10 menu is on*Use Machine Menu").Count -eq 1)
Health 'fix' | Out-Null
Check 'and one click picks ours' (@((Health) -like '*F10 menu is on*').Count -eq 0 -and @((Get-Content $ini) -match '^spawner = false$').Count -eq 1)
Remove-Item "$game\mods\machine-menu" -Recurse
Check 'the other loader agrees' ((Play) -eq 7 -and @(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*spawner false*extended luau true*' }).Count -eq 1)
Set-Content $ini "# Enable the optional machine menu. Restart after changing this.`r`nSpawner=false`r`n# mine`r`nextended_luau = true"
Check 'its menu can be turned on' ((Run $app '--other-loader menu-on') -eq 0 -and (Play) -eq 7 -and @(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*spawner true*extended luau true*' }).Count -eq 1)
Check 'and off, and stays off' ((Run $app '--other-loader menu-off') -eq 0 -and (Play) -eq 7 -and @(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*spawner false*' }).Count -eq 1)
Check 'other lines stay' (@((Get-Content $ini) -like '# mine').Count -eq 1)
# A mod that needs another one.
function OtherSettings($arguments) { Run $app "$arguments `"$answer`"" | Out-Null; $l = Get-Content $answer; $l | ForEach-Object { Write-Host "    $_" }; return $l }
New-Item "$game\mods\top-mod" -ItemType Directory | Out-Null
Set-Content "$game\mods\top-mod\mod.toml" "name = `"Top mod`"`nversion = `"1.0`"`nrequires = [`"Base_Mod`"]`n`n[[setting]]`nname = `"Minutes to dry`"`ndefault = `"10`"`nhelp = `"How long it takes.`"`n`n[[setting]]`nname = `"dark color`"`ndefault = `"yes`"`n`n[[setting]]`nname = `"lift key`"`ndefault = `"PageUp`"`nhelp = `"Raises it.`""
Check 'a missing one is pointed out' (@((Health) -like 'problem|Top mod needs Base_Mod, which is not here.*').Count -eq 1)
Play | Out-Null
Check 'the other loader agrees' (@(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*top-mod*base_mod*' }).Count -ge 1)
Set-Content "$game\mods\top-mod\mod.toml" ((Get-Content "$game\mods\top-mod\mod.toml" -Raw).Replace('Base_Mod', 'dirttown_hand_tools'))
Check 'a known one has a page to go to' (@((Health) -like 'problem|Top mod needs Hand Tools, which is not here.*Open its page').Count -eq 1)
# It comes in a zip with two parts, as the real one does.
Zip @{ 'dirttown_hand_tools/mod.toml' = "name = `"Hand Tools`"`nversion = `"0.5.0`""; 'hand_tools_items/mod.toml' = "name = `"Items`"" }
Copy-Item $zip "$game\mods\_HandTools.zip"
Check 'one that is off too' (@((Health) -like 'problem|Top mod needs *, which is off.*Turn it on').Count -eq 1)
Health 'fix' | Out-Null
Check 'and it can be turned on' ((Test-Path "$game\mods\HandTools.zip") -and @((Health) -like '*Top mod needs*').Count -eq 0)
Play | Out-Null
Check 'then the other loader is content' (@(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*skip top-mod*' }).Count -eq 0)
New-Item "$game\mods\dirttown_hand_tools" -ItemType Directory | Out-Null
Set-Content "$game\mods\dirttown_hand_tools\mod.toml" "name = `"Hand Tools`"`nversion = `"0.4.0`""
Check 'one that is here twice is pointed out, and the older one goes' (@((Health) -like 'problem|Hand Tools is here twice.*Turn off dirttown_hand_tools').Count -eq 1)
Health 'fix' | Out-Null
Check 'with one click' ((Test-Path "$game\mods\_dirttown_hand_tools") -and @((Health) -like '*here twice*').Count -eq 0)
Remove-Item "$game\mods\_dirttown_hand_tools" -Recurse
# Two that do not go together, and two that change the same file.
foreach ($m in @('concrete', 'Concrete', 'a'), @('paving', 'Paving: native asphalt edition', 'b')) {
    New-Item "$game\mods\$($m[0])\override\machines" -ItemType Directory -Force | Out-Null
    Set-Content "$game\mods\$($m[0])\mod.toml" "name = `"$($m[1])`"`nversion = `"1`""
    Set-Content "$game\mods\$($m[0])\override\machines\x.toml" $m[2]
}
Play | Out-Null
$l = Health
Check 'two that clash are pointed out' (@($l -like 'problem|Concrete and Paving: native asphalt edition do not go together.*Turn off Paving*').Count -eq 1)
Check 'and two that change the same file are mentioned' (@($l -like 'ok|Paving: native asphalt edition and Concrete change the same file of the game.*').Count -eq 1)
Health 'fix' | Out-Null
Check 'one click turns one off' ((Test-Path "$game\mods\_paving") -and @((Health) -like '*do not go together*').Count -eq 0)
Remove-Item "$game\mods\_paving", "$game\mods\concrete" -Recurse
# Its settings. The other loader wrote the file when the game started.
$its = "$game\mod_configs\top-mod.ini"
Get-Content $its | ForEach-Object { Write-Host "    $_" }
Check 'the other loader wrote its settings file' (@((Get-Content $its) -match '^\s*minutes to dry\s*=\s*10').Count -eq 1)
$l = OtherSettings '--other-settings top-mod'
Check 'Backhoe shows them' ($l[0] -eq 'Minutes to dry|Text|10|10|How long it takes.' -and $l[1] -eq 'dark color|Switch|1|1|' -and $l[2] -eq 'lift key|Text|PageUp|PageUp|Raises it.')
$rows = @(Get-Content $its).Count
OtherSettings '--other-set top-mod "Minutes to dry" 25' | Out-Null
OtherSettings '--other-set top-mod "dark color" 0' | Out-Null
Check 'and changes only those lines' (@(Get-Content $its).Count -eq $rows -and @((Get-Content $its) -match '^Minutes to dry = 25').Count -eq 1 -and @((Get-Content $its) -match '^dark color = no').Count -eq 1)
Play | Out-Null
$l = OtherSettings '--other-settings top-mod'
Check 'the other loader keeps them' ($l[0] -like '*|10|25|*' -and $l[1] -like '*|1|0|*')
Check 'an empty or strange value is refused' ((OtherSettings '--other-set top-mod "lift key" ""') -like 'failed*' -and (OtherSettings '--other-set top-mod "lift key" "a # b"') -like 'failed*' -and (OtherSettings '--other-set top-mod "other" 1') -like 'failed*')
Remove-Item $its
OtherSettings '--other-set top-mod "lift key" F7' | Out-Null
Play | Out-Null
$l = OtherSettings '--other-settings top-mod'
Check 'it also works before the file is there' ($l[0] -like '*|10|10|*' -and $l[2] -like '*|PageUp|F7|*')
$picture = Join-Path $env:TEMP "window.png"
Check 'their settings window opens' ((Run $app "--screenshot `"$picture`" other-mod") -eq 0)
Write-Host "PICTURE $([Convert]::ToBase64String([IO.File]::ReadAllBytes($picture)))"

# ---- All mods off, and the same ones on again.
Run $app '--mod-off top-mod' | Out-Null
$was = (ListMods) -join "`n"
Check 'all mods can be turned off' ((Run $app '--all-mods off') -eq 0 -and (Play) -eq 4 -and @((ListMods) -like '*|On*').Count -eq 0)
Check 'and back to how they were' ((Run $app '--all-mods on') -eq 0 -and (Play) -eq 7 -and ((ListMods) -join "`n") -eq $was)
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 4"      # it stays open longer with this
$playing = Start-Process "$game\dirttown.exe" -PassThru
Start-Sleep 1
Check 'not while the game runs' ((Run $app '--all-mods off') -eq 1 -and ((ListMods) -join "`n") -eq $was)
$playing.WaitForExit()
Set-Content "$game\mods\test-mod\config.ini" "[settings]`r`nlimit = 7"

# ---- A report to send along with a question.
$report = Join-Path $env:TEMP 'report.zip'
Remove-Item $report -ErrorAction SilentlyContinue
Add-Content "$game\mods\modloader.log" "opened C:\Users\Some Person\AppData\Roaming\Dirt Town\84216643\mods for 76561198000000001 on $env:COMPUTERNAME by $env:USERNAME"
Check 'a report can be made' ((Run $app "--report `"$report`"") -eq 0)
Expand-Archive $report "$env:TEMP\report" -Force
$text = (Get-ChildItem "$env:TEMP\report" | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
(Get-Content "$env:TEMP\report\report.txt") | ForEach-Object { Write-Host "    $_" }
Check 'with the versions, the mods, the health check and both logs' ($text -like '*Backhoe*0123456789ab*MODS*Their mod*HEALTH CHECK*' -and (Test-Path "$env:TEMP\report\mod-loader.log") -and (Test-Path "$env:TEMP\report\modloader.log"))
Check 'and without names and numbers of people' ($text -like '*Users\someone\AppData\Roaming\Dirt Town\account\mods for steam-id on someone by someone*' -and $text -notmatch "Some Person|84216643|7656119|$([regex]::Escape($env:COMPUTERNAME))")
Remove-Item $report, "$env:TEMP\report", "$game\mods\top-mod", "$game\mods\_top-mod", "$game\mods\HandTools.zip" -Recurse -ErrorAction SilentlyContinue
# A machine packed for the game's own mods folder.
$toml = "format = 2`nid = `"layer`"`nname = `"Layer 5`"`nversion = 18`n`n[[item]]`nid = `"layer`"`nfile = `"layer.toml`""
Zip @{ 'README.txt' = 'r'; 'layer/mod.toml' = $toml; 'layer/layer.mesh' = 'mesh' }
Check 'a machine for the game gets the folder it needs' ((Run $app "--add-other `"$zip`"") -eq 0 -and (Test-Path "$game\mods\layer_machine\official\layer\layer.mesh") -and @((ListMods) -like 'layer_machine|Layer 5||On, through*').Count -eq 1 -and @(Get-ChildItem "$game\mods" -Filter *.zip).Count -eq 0)
Check 'and the other loader has nothing to say against it' ((Play) -eq 7 -and @(Get-Content "$game\mods\modloader.log" | Where-Object { $_ -like '*belongs in the folder*' }).Count -eq 0)
Remove-Item "$game\mods\layer_machine" -Recurse
Copy-Item $zip "$game\mods\Layer 1.zip"
Check 'one put there whole is noticed' (@((ListMods) -like 'Layer 1.zip|*has to be moved*').Count -eq 1 -and @((Health) -like 'problem|*not where the game looks*Fix it').Count -eq 1)
Health 'fix' | Out-Null
Check 'and put right' ((Test-Path "$game\mods\layer_machine\official\layer\mod.toml") -and -not (Test-Path "$game\mods\Layer 1.zip") -and @((Health) -like '*not where the game looks*').Count -eq 0)
Remove-Item "$game\mods\layer_machine" -Recurse
Expand-Archive $zip "$env:TEMP\layer out" -Force
Copy-Item "$env:TEMP\layer out\layer" "$game\mods\layer" -Recurse
Health 'fix' | Out-Null
Check 'also as a folder' ((Test-Path "$game\mods\layer_machine\official\layer\layer.mesh") -and -not (Test-Path "$game\mods\layer"))
Remove-Item "$game\mods\layer_machine" -Recurse
# A zip that has the right folders already stays as it is.
Zip @{ 'mods/dry/mod.toml' = "name = `"Dry`""; 'mods/dry/official/dry/mod.toml' = $toml.Replace('layer', 'dry') }
Check 'a wrapped one stays a zip' ((Run $app "--add-other `"$zip`"") -eq 0 -and @(Get-ChildItem "$game\mods" -Filter *.zip).Count -eq 1 -and @((ListMods) -like '*.zip|Dry||On, through*').Count -eq 1)
Remove-Item "$game\mods\*.zip"
Check 'our own zips are not taken for theirs' ((Run $app "--add-other `"$json`"") -eq 1)

# A crash while it starts, as the loader would find it the next time.
$b = New-Object byte[] 536
[Text.Encoding]::Unicode.GetBytes('BHS10G').CopyTo($b, 0)
[IO.File]::WriteAllBytes($record, $b)
Check 'if it crashes the game, it is off the next time' ((Play) -eq 7 -and (Get-Content "$guest\disabled") -like 'crashed:*' -and @((Log) -like 'The other loader is turned off.').Count -eq 1)
Check 'and the health check says so' (@((Health) -like 'problem|The other loader crashed*Turn it on again').Count -eq 1)
Health 'fix' | Out-Null
Check 'and can turn it on again' (-not (Test-Path "$guest\disabled") -and (Play) -eq 7 -and @((Log) -like 'The other loader is started*').Count -eq 1)
[IO.File]::WriteAllText("$guest\dtml.dll", 'not a program')
Check 'a damaged one does not stop the game' ((Play) -eq 7 -and @((Log) -like 'The other loader could not be started*').Count -eq 1)
Check 'the health check sees it is the wrong file' (@((Health) -like 'problem|The other loader is not the version*').Count -eq 1)
Health 'fix' | Out-Null
Check 'and gets the right one' ((Get-Item "$guest\dtml.dll").Length -gt 1000000 -and (Play) -eq 7)
Check 'it can be turned off' ((Run $app '--other-loader off') -eq 0 -and (Play) -eq 7 -and @((Log) -like 'The other loader is turned off.').Count -eq 1)
Remove-Item "$game\mods\their-mod" -Recurse
Move-Item "$env:TEMP\more-dynamite aside" "$game\mods\more-dynamite"
New-Item "$game\mods\nested\nested" -ItemType Directory | Out-Null
Set-Content "$game\mods\nested\nested\nested.dll" 'x'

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

function ModRelease($version, $repo, $url, $digest = "sha256:$hash", $name = 'big-crew.zip') {
    Set-Content $json "{`"tag_name`":`"v2.0.0`",`"assets`":[{`"name`":`"$name`",`"browser_download_url`":`"$url`",`"digest`":`"$digest`"}]}"
    Run $app "--read-mod-release `"$json`" big-crew $version $repo `"$answer`"" | Out-Null
    return Get-Content $answer -Raw
}
$good = 'https://github.com/someone/big-crew/releases/download/v2.0.0/big-crew.zip'
Check 'a newer mod is found' ((ModRelease '1.9.9' 'someone/big-crew' $good) -eq "2.0.0|$good")
Check 'but not the same one' ((ModRelease '2.0.0' 'someone/big-crew' $good) -eq 'newest')
Check 'nor one from another page' ((ModRelease '1.0.0' 'other/big-crew' $good) -like 'failed*')
Check 'nor one without a checksum' ((ModRelease '1.0.0' 'someone/big-crew' $good '') -like 'failed*')
Check 'nor another file' ((ModRelease '1.0.0' 'someone/big-crew' $good "sha256:$hash" 'other.zip') -like 'failed*')

# For real, from GitHub. Build machines share an address, so GitHub sometimes says no: that is not our fault.
function Real($folder, $what, $ok) {
    Run $app "--update-mods `"$answer`" $folder" | Out-Null
    $said = Get-Content $answer -Raw
    Write-Host "    $said"
    if ($said -like '*(403)*' -or $said -like '*(429)*') { Write-Host "ok: SKIPPED, GitHub is busy: $what" } else { Check $what (& $ok $said) }
}
$mine = "$game\mods\more-dynamite"
$before = (Get-FileHash "$mine\more-dynamite.dll").Hash
Real '' 'a mod for another version of the game does not replace the one you have' { param($a) $a -like '*for another version of the game*' -and (Get-FileHash "$mine\more-dynamite.dll").Hash -eq $before }
# Give the stand-in game the version the real mods are for.
$exe = [IO.File]::ReadAllBytes("$game\dirttown.exe")
$at = [Text.Encoding]::GetEncoding(28591).GetString($exe).IndexOf('0123456789ab')
$real = $exe.Clone(); [Text.Encoding]::ASCII.GetBytes('8bc760ee0dcf').CopyTo($real, $at)
[IO.File]::WriteAllBytes("$game\dirttown.exe", $real)
Set-Content "$mine\config.ini" "[settings]`r`nmax_charges = 24"
Real '' 'an old mod is updated from its own page' { param($a) $a -like '*updated more-dynamite to*' -and (Get-FileHash "$mine\more-dynamite.dll").Hash -ne $before -and (Get-Content "$mine\config.ini" -Raw) -like '*max_charges = 24*' }
Real 'big-crew' 'a missing mod can be fetched' { param($a) $a -like '*updated big-crew to*' -and (Test-Path "$game\mods\big-crew\big-crew.dll") }
[IO.File]::WriteAllBytes("$game\dirttown.exe", $exe)
# The other loader's own folders are meant to be there: ours for it, and the three it makes itself.
$left = @(Get-ChildItem "$game\mods" -Force | Where-Object { $_.Name -like '.*' } | ForEach-Object { $_.Name })
Write-Host "    folders with a dot: $left"
Check 'and nothing is left over' (@($left | Where-Object { $_ -notin '.other-loader', '.cache', '.data', '.unpacked' }).Count -eq 0 -and @(Get-ChildItem $env:TEMP -Directory -Filter 'BackhoeUpdate-*').Count -eq 0)
foreach ($m in 'more-dynamite', 'big-crew') { if (Test-Path "$game\mods\$m") { Remove-Item "$game\mods\$m" -Recurse } }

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

# The game's own mods, from Steam and by hand.
$own = "$data\1234"
$before = @(Get-ChildItem $data -Recurse -Force | Select-Object -ExpandProperty FullName)
function Put($path, $text) { New-Item (Split-Path "$own\$path") -ItemType Directory -Force | Out-Null; [IO.File]::WriteAllText("$own\$path", $text) }
function GameMods { Run $app "--game-mods `"$answer`"" | Out-Null; $a = @(Get-Content $answer); $a | ForEach-Object { Write-Host "    $_" }; return $a }
Check 'no game mods, no trouble' (@(GameMods).Count -eq 0)
Put 'workshop-mods\3861332694\mod.toml' "# a pack`nformat = 2`nid = `"bobcat_pack`"`nname = `"Bobcat Pack`"`nauthor = `"Matth`"`nversion = 3`n`n[[item]]`nname = `"not this`""
Put 'workshop-mods\3859409466\mod.toml' "needs_build = 20263610013`nid = `"crusher`"`nname = `"Jaw Crusher`"`nversion = 33"
Put 'workshop-mods\3859409467\mod.toml' "id = `"quiet`"`nname = `"Quiet One`""
Put 'workshop\3860570052\blue_creek.toml' "name = `"blue_creek`""
Put 'workshop\3860570052\workshop.toml' "author = `"robin`""
Put 'mods\tm300\mod.toml' "id = `"tm300`"`nname = `"TM 300`"`nversion = 1"
Put 'mods\tm300\.modloader' 'x'
Put 'mods\mine\mod.toml' "id = `"mine`"`nname = `"My Truck`""
New-Item "$own\workshop\5", "$own\mods\empty" -ItemType Directory -Force | Out-Null
Put 'log\run.1.log' "mod: loaded 'bobcat_pack' 3 from C:\x/workshop-mods\3861332694`nmod: loaded 'quiet' 1 from x`nmod: 'quiet' switched off`nmod: inactive C:\x\84216643/workshop-mods\3859409466: needs a newer game: made for build 2, this game is build 1`nworkshop item 3860570052: the author's update waits, a save stands on C:\x`nmod: refused C:\x\84216643/mods\mine: truck.toml: unknown key 'brake': an item reads name"
$g = @(GameMods)
Check 'every game mod is listed once' ($g.Count -eq 6)
Check 'a Steam mod, with its maker and number' ($g -contains 'Bobcat Pack|3861332694|on|Steam mod, version 3, by Matth')
Check 'one that waits for a newer game' ($g -contains 'Jaw Crusher|3859409466|off|Waiting: it needs a newer version of the game')
Check 'one that is off' ($g -contains 'Quiet One|3859409467|off|Steam mod. Switched off in the game')
Check 'a Steam map' ($g -contains 'Blue creek|3860570052|on|Steam map, by robin. An update waits, because a save uses it')
Check 'one from the other loader, and one by hand that was refused' ($g -contains 'TM 300||on|From the other loader, version 1' -and @($g -like "My Truck||off|The game says: truck.toml: unknown key 'brake'*").Count -eq 1)

foreach ($tab in 'steam', 'saves', 'mods', 'mod-updates', 'settings', 'presets', 'news', 'refresh', 'no-loader', 'busy', 'starting', 'update', 'health', 'crew', 'other', 'get', 'get 1.5', 'mods 1', 'mods 1.5', 'crew 1.5', 'settings 1.5', 'presets 1.5', 'mod-updates 1.5') {
    $picture = Join-Path $env:TEMP "window.png"
    Check "the window opens $tab" ((Run $app "--screenshot `"$picture`" $tab") -eq 0)
    Write-Host "PICTURE $([Convert]::ToBase64String([IO.File]::ReadAllBytes($picture)))"
}

Get-ChildItem $data -Recurse -Force | Where-Object { $before -notcontains $_.FullName } | Sort-Object { $_.FullName.Length } -Descending | Remove-Item -Recurse -Force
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
Remove-Item $game, $data, $backups, $presets -Recurse -Force
Write-Host 'All Windows tests passed.'
