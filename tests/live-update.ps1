# Run after a release: builds the app as an old version and lets it update itself from GitHub.
# Only for a throwaway build machine. It installs Backhoe for the current user.
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This is only for the build machine.' }
$root = Split-Path $PSScriptRoot
$Expect = [regex]::Match((Get-Content "$root\loader\loader.cpp" -Raw), 'Backhoe Mod Loader (\d+\.\d+\.\d+)').Groups[1].Value
python "$root\build.py" --test
if ($LASTEXITCODE) { throw 'The build failed.' }

$source = "$root\app\Program.cs"
(Get-Content $source -Raw) -replace 'AssemblyVersion\("[0-9.]+"\)', 'AssemblyVersion("0.0.1.0")' | Set-Content $source
& "$root\app\build.ps1"

$game = Join-Path $env:TEMP 'Dirt Town Test'
New-Item $game -ItemType Directory -Force | Out-Null
Copy-Item "$root\build\test\dirttown.exe" $game
# What setup would have left behind.
$settings = 'HKCU:\Software\Mod Loader for Dirt Town'
New-Item $settings -Force | Out-Null
Set-ItemProperty $settings GameFolder $game
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6C1C6E0B-6D0F-4C7E-9B0E-5C0A7B5D2F41}_is1'
New-Item $uninstall -Force | Out-Null
Set-ItemProperty $uninstall 'Inno Setup: App Path' $game

$app = "$root\dist\Backhoe.exe"
$answer = Join-Path $env:TEMP 'answer.txt'
Start-Process $app "--check-for-update `"$answer`"" -Wait
Write-Host "GitHub offers: $(Get-Content $answer -Raw)"
# Not -Wait: that would also wait for the updated app, which stays open.
$p = Start-Process $app '--update' -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(120000) -or $p.ExitCode) { throw 'The old version could not update itself.' }

$new = "$env:LOCALAPPDATA\Programs\Mod Loader for Dirt Town\Backhoe.exe"
for ($i = 0; $i -lt 120 -and -not (Get-Process Backhoe -ErrorAction SilentlyContinue | Where-Object Path -eq $new); $i++) { Start-Sleep 1 }
$running = Get-Process Backhoe -ErrorAction SilentlyContinue | Where-Object Path -eq $new
if (-not $running) { throw 'The updated app did not open.' }
$got = [Diagnostics.FileVersionInfo]::GetVersionInfo($new).ProductVersion
$loader = [Diagnostics.FileVersionInfo]::GetVersionInfo("$game\version.dll").ProductVersion
$running | Stop-Process
if ($got -notlike "$Expect*" -or $loader -notlike "$Expect*") { throw "Expected $Expect, but got app $got and loader $loader." }
Write-Host "ok: version 0.0.1 found, downloaded and installed $Expect from GitHub, and opened again"
