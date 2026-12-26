# A trial, not part of the normal tests: Backhoe and veilednet's loader in one stand-in game.
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This is only for the build machine.' }
$root = Split-Path (Split-Path $PSScriptRoot)
$game = Join-Path $env:TEMP 'Dirt Town Trial'
$bad = 0
function Check($what, $ok) { if ($ok) { Write-Host "ok: $what" } else { Write-Host "FAILED: $what"; $script:bad = 1 } }
function Play { $p = Start-Process "$game\dirttown.exe" '/x' -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(30000)) { $p.Kill(); return 'stuck' }; return $p.ExitCode }
function Show($f) { Write-Host "--- $f"; if (Test-Path "$game\mods\$f") { Get-Content "$game\mods\$f" | ForEach-Object { Write-Host "    $_" } } else { Write-Host '    not there' } }
New-Item "$game\mods\.other-loader" -ItemType Directory -Force | Out-Null
Copy-Item "$root\build\test\dirttown.exe", "$root\dist\version.dll" $game
Copy-Item "$root\build\test\mods\test-mod" "$game\mods" -Recurse
Check 'ours alone' ((Play) -eq 7)
$zip = "$env:TEMP\dtml.zip"
Invoke-WebRequest 'https://github.com/veilednet/DirtTownModLoader/releases/download/v4.1.5/DirtTownModLoader_4.1.5.zip' -OutFile $zip
Write-Host "official zip: $((Get-FileHash $zip).Hash)"
Expand-Archive $zip "$env:TEMP\dtml"
Get-ChildItem "$env:TEMP\dtml" -Recurse -File | ForEach-Object { Write-Host "    $($_.FullName.Substring($env:TEMP.Length)) $($_.Length)" }
$dll = (Get-ChildItem "$env:TEMP\dtml" -Recurse -Filter version.dll | Select-Object -First 1).FullName
Copy-Item $dll "$game\mods\.other-loader\dtml.dll"
Check 'both loaders, our mod still runs' ((Play) -eq 7)
Show 'mod-loader.log'; Show 'modloader.log'
New-Item "$game\mods\bridge-test", "$game\mods\their-files", "$game\mods\their-code" -ItemType Directory | Out-Null
Copy-Item "$root\bridge-test.dll" "$game\mods\bridge-test"
Copy-Item "$root\bridge-test.dll" "$game\mods\their-code\their-code.dll"
Set-Content "$game\mods\their-code\mod.toml" "name = `"Their code`"`nversion = `"1.0`"`nevents = [`"tick`"]"
Set-Content "$game\mods\their-files\mod.toml" "name = `"Their files`"`nversion = `"1.0`"`n[[site_edit]]`nfile = `"machines/dirtbike.toml`"`nfind = `"mass = 190`"`nreplace = `"mass = 180`""
foreach ($i in 1..5) { $r = Play; Check "start $i with mods for both, answer $r" ($r -eq 7) }
Show 'mod-loader.log'; Show 'modloader.log'
$ours = Get-Content "$game\mods\mod-loader.log" -Raw
Check 'their interface reaches a mod' ($ours -like '*interface 5, loader 4.1.5*')
Check 'their mods are left to them' ($ours -like '*their-code*left to the other loader*')
Check 'nothing is left behind' (-not (Test-Path "$game\mods\mod-loader.starting"))
exit $bad
