# Run after a release: installs older versions from GitHub, the real ones, and lets each update itself.
# Only for a throwaway build machine. It installs Backhoe for the current user.
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'This is only for the build machine.' }
$root = Split-Path $PSScriptRoot
$expect = [regex]::Match((Get-Content "$root\loader\loader.cpp" -Raw), 'Backhoe Mod Loader (\d+\.\d+\.\d+)').Groups[1].Value
python "$root\build.py" --test
if ($LASTEXITCODE) { throw 'The build failed.' }

$game = Join-Path $env:TEMP 'Dirt Town Test'
New-Item $game -ItemType Directory -Force | Out-Null
Copy-Item "$root\build\test\dirttown.exe" $game
$app = "$env:LOCALAPPDATA\Programs\Mod Loader for Dirt Town\Backhoe.exe"
$answer = Join-Path $env:TEMP 'answer.txt'
function Version($file) { return [Diagnostics.FileVersionInfo]::GetVersionInfo($file).ProductVersion }

# 0.9.1 was the first that could update itself. 0.14.0 was the last one called a mod loader.
foreach ($old in '0.9.1', '0.14.0') {
    $setup = Join-Path $env:TEMP "BackhoeSetup-$old.exe"
    Invoke-WebRequest "https://github.com/Hoodedarche0/Backhoe/releases/download/v$old/BackhoeSetup.exe" -OutFile $setup
    # Not -Wait: that would also wait for an app that setup opens.
    $p = Start-Process $setup "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$game`"" -PassThru
    $null = $p.Handle
    if (-not $p.WaitForExit(120000) -or $p.ExitCode) { throw "Version $old could not be installed." }
    if ((Version $app) -notlike "$old*") { throw "Expected $old, but got $(Version $app)." }

    Start-Process $app "--check-for-update `"$answer`"" -Wait
    Write-Host "GitHub offers ${old}: $(Get-Content $answer -Raw)"
    $p = Start-Process $app '--update' -PassThru
    $null = $p.Handle
    if (-not $p.WaitForExit(120000) -or $p.ExitCode) { throw "Version $old could not update itself." }
    for ($i = 0; $i -lt 120 -and -not (Get-Process Backhoe -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
    $running = Get-Process Backhoe -ErrorAction SilentlyContinue
    if (-not $running) { throw 'The updated app did not open.' }
    $running | Stop-Process
    Start-Sleep 3
    if ((Version $app) -notlike "$expect*" -or (Version "$game\version.dll") -notlike "$expect*") { throw "Expected $expect, but got app $(Version $app) and loader $(Version "$game\version.dll")." }
    Write-Host "ok: version $old found, downloaded and installed $expect from GitHub, and opened again"
}
