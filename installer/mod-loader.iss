; Installer for Mod Loader. Build with Inno Setup 6.3 or newer:  ISCC installer\mod-loader.iss
#define AppName "Mod Loader for Dirt Town"
#define AppVersion "0.2.1"

[Setup]
AppId={{6C1C6E0B-6D0F-4C7E-9B0E-5C0A7B5D2F41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Corwin Pebblewick
VersionInfoVersion={#AppVersion}
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\dirttown.exe
; Windows 10 and 11, 64-bit. Installs for the current user, so there is no admin prompt.
; Installing for all users is not offered: an admin uninstaller must never sit in a user-writable folder.
MinVersion=10.0
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DefaultDirName={code:FindGame}
AppendDefaultDirName=no
DirExistsWarning=no
EnableDirDoesntExistWarning=yes
UsePreviousAppDir=yes
DisableDirPage=no
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
; The uninstaller lives outside the game folder, so Steam's own clean-up cannot remove it.
UninstallFilesDir={localappdata}\Programs\{#AppName}
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=ModLoaderSetup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Messages]
SelectDirDesc=Where is Dirt Town installed?
SelectDirLabel3=Setup will add [name] to your Dirt Town folder.
SelectDirBrowseLabel=This must be the folder that contains dirttown.exe. If it is not right, click Browse.

[Files]
Source: "..\dist\version.dll"; DestDir: "{app}"; Flags: ignoreversion; BeforeInstall: KeepOtherLoader

[Dirs]
Name: "{app}\mods"; Flags: uninsneveruninstall

[Icons]
Name: "{group}\Dirt Town mods folder"; Filename: "{app}\mods"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\mods"; Description: "Open the mods folder"; Flags: postinstall shellexec skipifsilent unchecked nowait

[UninstallDelete]
Type: files; Name: "{app}\mods\mod-loader.log"
Type: dirifempty; Name: "{app}\mods"

[Code]
const
  Backup = 'version.dll.before-mod-loader';
  Marker = 'Mod Loader for Dirt Town';

function HasGame(Dir: String): Boolean;
begin
  Result := (Dir <> '') and FileExists(AddBackslash(Dir) + 'dirttown.exe');
end;

// Looks through every Steam library on this PC.
function FindGame(Param: String): String;
var
  Steam, Line, Dir: String;
  Lines: TArrayOfString;
  I, P: Integer;
begin
  Result := '';
  if not RegQueryStringValue(HKCU, 'Software\Valve\Steam', 'SteamPath', Steam) then
    if not RegQueryStringValue(HKLM32, 'SOFTWARE\Valve\Steam', 'InstallPath', Steam) then
      Steam := ExpandConstant('{commonpf32}\Steam');
  StringChangeEx(Steam, '/', '\', True);
  Dir := Steam + '\steamapps\common\Dirt Town';
  if HasGame(Dir) then begin
    Result := Dir;
    exit;
  end;
  if LoadStringsFromFile(Steam + '\steamapps\libraryfolders.vdf', Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Line := Trim(Lines[I]);                      // "path"    "E:\\SteamLibrary"
      if Pos('"path"', Line) <> 1 then continue;
      Delete(Line, 1, 6);
      P := Pos('"', Line);
      if P = 0 then continue;
      Delete(Line, 1, P);
      P := Pos('"', Line);
      if P = 0 then continue;
      Dir := Copy(Line, 1, P - 1);
      StringChangeEx(Dir, '\\', '\', True);
      Dir := RemoveBackslash(Dir) + '\steamapps\common\Dirt Town';
      if HasGame(Dir) then begin
        Result := Dir;
        exit;
      end;
    end;
  Result := Steam + '\steamapps\common\Dirt Town';
end;

function GameIsRunning: Boolean;
var
  Locator, Service, Found: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Found := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = "dirttown.exe"');
    Result := Found.Count > 0;
  except
    Log('Could not check for a running game: ' + GetExceptionMessage);
  end;
end;

function IsOurs(Path: String): Boolean;
var
  Text: AnsiString;
begin
  Result := LoadStringFromFile(Path, Text) and (Pos(Marker, String(Text)) > 0);
end;

// Another mod loader's version.dll is set aside, and put back on uninstall.
procedure KeepOtherLoader;
var
  Current, Saved: String;
begin
  Current := ExpandConstant('{app}\version.dll');
  Saved := ExpandConstant('{app}\') + Backup;
  if not FileExists(Current) or IsOurs(Current) then exit;
  if FileExists(Saved) and not DeleteFile(Saved) then
    RaiseException('The older backup ' + Saved + ' could not be replaced.');
  if not RenameFile(Current, Saved) then
    RaiseException('Another version.dll is in the game folder and could not be set aside.');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectDir) and not HasGame(WizardDirValue) then begin
    SuppressibleMsgBox('dirttown.exe is not in this folder.' + #13#10#13#10 +
      'In Steam, right-click Dirt Town, then choose Manage > Browse local files to find it.', mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not HasGame(ExpandConstant('{app}')) then
    Result := 'dirttown.exe was not found in the chosen folder.'
  else if GameIsRunning then
    Result := 'Dirt Town is running. Close it, then try again.';
end;

function InitializeUninstall: Boolean;
begin
  Result := not GameIsRunning;
  if not Result then
    SuppressibleMsgBox('Dirt Town is running. Close it, then uninstall again.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Current, Saved: String;
begin
  if CurUninstallStep <> usPostUninstall then exit;
  Current := ExpandConstant('{app}\version.dll');
  Saved := ExpandConstant('{app}\') + Backup;
  if FileExists(Saved) and not FileExists(Current) then
    RenameFile(Saved, Current);
end;
