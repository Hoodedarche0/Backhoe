# Builds dist\ModLoader.exe with the C# compiler that comes with Windows 10 and 11.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item "$root\dist" -ItemType Directory -Force | Out-Null
& $csc /nologo /target:winexe /platform:x64 /optimize+ /warnaserror+ "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$root\assets\logo.ico" "/resource:$root\assets\backdrop.png,backdrop.png" `
    "/out:$root\dist\ModLoader.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll `
    "$PSScriptRoot\Program.cs" "$PSScriptRoot\SaveStore.cs" "$PSScriptRoot\ModStore.cs" "$PSScriptRoot\Window.cs" "$PSScriptRoot\Ui.cs" "$PSScriptRoot\Updater.cs"
if ($LASTEXITCODE) { throw 'The app did not build.' }
Write-Host 'Built dist\ModLoader.exe'
