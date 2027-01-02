# Builds dist\Backhoe.exe with the C# compiler that comes with Windows 10 and 11.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item "$root\dist" -ItemType Directory -Force | Out-Null
if (-not (Test-Path "$root\dist\version.dll")) { throw 'Run python build.py first. The app carries the loader inside.' }
& $csc /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$root\assets\logo.ico" "/resource:$root\assets\backdrop.png,backdrop.png" "/resource:$root\dist\version.dll,loader.dll" "/resource:$root\mods.json,mods.json" `
    "/out:$root\dist\Backhoe.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
    "$PSScriptRoot\Program.cs" "$PSScriptRoot\SaveStore.cs" "$PSScriptRoot\ModStore.cs" "$PSScriptRoot\Window.cs" "$PSScriptRoot\Ui.cs" "$PSScriptRoot\Updater.cs" "$PSScriptRoot\Launcher.cs" "$PSScriptRoot\ModZip.cs" "$PSScriptRoot\ModUpdates.cs" "$PSScriptRoot\ModSettings.cs" "$PSScriptRoot\Presets.cs" "$PSScriptRoot\Changes.cs" "$PSScriptRoot\Guest.cs" "$PSScriptRoot\ZipHelp.cs" "$PSScriptRoot\Catalog.cs" "$PSScriptRoot\GameMods.cs" "$PSScriptRoot\CrewCode.cs" "$PSScriptRoot\OtherMods.cs" "$PSScriptRoot\Report.cs" "$PSScriptRoot\Health.cs" "$PSScriptRoot\Dialogs.cs"
if ($LASTEXITCODE) { throw 'The app did not build.' }
Write-Host 'Built dist\Backhoe.exe'
