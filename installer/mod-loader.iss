; Installer for Backhoe. Build with Inno Setup 6.3 or newer:  ISCC installer\mod-loader.iss
#define AppName "Backhoe Mod Manager"
; Its name from 0.9.0 to 0.14.0.
#define LoaderName "Backhoe Mod Loader"
; Its name until 0.8.0. The program folder and registry key keep it, so upgrades and uninstalling stay simple.
#define OldName "Mod Loader for Dirt Town"
#define AppVersion "0.16.10"

[Setup]
AppId={{6C1C6E0B-6D0F-4C7E-9B0E-5C0A7B5D2F41}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=StressfulGengar
VersionInfoVersion={#AppVersion}
; Do not change this one. Versions up to 0.14.0 refuse to update from an installer with another product name.
VersionInfoProductName={#LoaderName}
VersionInfoDescription={#AppName} Setup
UninstallDisplayName={#AppName}
UninstallDisplayIcon={localappdata}\Programs\{#OldName}\Backhoe.exe
SetupIconFile=..\assets\logo.ico
WizardSmallImageFile=..\assets\setup.bmp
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
UsePreviousGroup=no
; The uninstaller lives outside the game folder, so Steam's own clean-up cannot remove it.
UninstallFilesDir={localappdata}\Programs\{#OldName}
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=BackhoeSetup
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
Source: "..\dist\Backhoe.exe"; DestDir: "{localappdata}\Programs\{#OldName}"; Flags: ignoreversion

[Tasks]
Name: desktopicon; Description: "Put a Backhoe shortcut on the desktop"

[Dirs]
Name: "{app}\mods"; Flags: uninsneveruninstall
Name: "{userappdata}\Dirt Town Save Backups"; Flags: uninsneveruninstall

; Left by 0.4.0 and 0.5.0, when the app was called Save Manager.
[InstallDelete]
Type: files; Name: "{localappdata}\Programs\{#OldName}\DirtTownSaveManager.exe"
Type: files; Name: "{group}\Dirt Town Save Manager.lnk"
Type: files; Name: "{userdesktop}\Dirt Town Save Manager.lnk"
; Left by 0.6.0 to 0.8.0, under the old name.
Type: files; Name: "{localappdata}\Programs\{#OldName}\ModLoader.exe"
Type: files; Name: "{userdesktop}\{#OldName}.lnk"
Type: files; Name: "{userprograms}\{#OldName}\*.lnk"
Type: dirifempty; Name: "{userprograms}\{#OldName}"
; Left by 0.9.0 to 0.14.0.
Type: files; Name: "{userdesktop}\{#LoaderName}.lnk"
Type: files; Name: "{userprograms}\{#LoaderName}\*.lnk"
Type: dirifempty; Name: "{userprograms}\{#LoaderName}"

[Registry]
Root: HKCU; Subkey: "Software\{#OldName}"; ValueType: string; ValueName: "GameFolder"; ValueData: "{app}"; Flags: uninsdeletekey

[Icons]
Name: "{group}\{#AppName}"; Filename: "{localappdata}\Programs\{#OldName}\Backhoe.exe"
Name: "{userdesktop}\{#AppName}"; Filename: "{localappdata}\Programs\{#OldName}\Backhoe.exe"; Tasks: desktopicon
Name: "{group}\Dirt Town mods folder"; Filename: "{app}\mods"
Name: "{group}\Dirt Town save backups"; Filename: "{userappdata}\Dirt Town Save Backups"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\mods"; Description: "Open the mods folder"; Flags: postinstall shellexec skipifsilent unchecked nowait
; After an update that was started from the app, open it again.
Filename: "{localappdata}\Programs\{#OldName}\Backhoe.exe"; Flags: nowait; Check: IsUpdate

[UninstallDelete]
Type: files; Name: "{app}\mods\mod-loader.log"
Type: files; Name: "{app}\mods\mod-loader.starting"
Type: filesandordirs; Name: "{app}\mods\.other-loader"
Type: dirifempty; Name: "{app}\mods"

[Code]
const
  Backup = 'version.dll.before-mod-loader';
  Marker = '{#LoaderName}';
  OldMarker = '{#OldName}';

var
  BackupDir: String;       // where this run put the saves, empty if there were none
  BackupFiles: Integer;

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

function IsRunning(Exe: String): Boolean;
var
  Locator, Service, Found: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Found := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name = "' + Exe + '"');
    Result := Found.Count > 0;
  except
    Log('Could not check for ' + Exe + ': ' + GetExceptionMessage);
  end;
end;

// With the names it had in 0.6.0 to 0.8.0, and in 0.4.0 and 0.5.0.
function AppIsOpen: Boolean;
begin
  Result := IsRunning('Backhoe.exe') or IsRunning('ModLoader.exe') or IsRunning('DirtTownSaveManager.exe');
end;

// Started by the app itself, which closes as this begins.
function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

procedure WaitForAppToClose;
var
  I: Integer;
begin
  for I := 1 to 60 do begin
    if not AppIsOpen then exit;
    Sleep(250);
  end;
end;

function IsOurs(Path: String): Boolean;
var
  Text: AnsiString;
begin
  Result := LoadStringFromFile(Path, Text) and ((Pos(Marker, String(Text)) > 0) or (Pos(OldMarker, String(Text)) > 0));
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

// Folders inside an account that hold no saves.
function IsSkipped(Name: String): Boolean;
begin
  Name := Lowercase(Name);
  Result := (Name = 'dumps') or (Name = 'log') or (Name = 'movies') or (Name = 'photos') or (Name = 'remote-mods') or (Name = 'workshop-mods');
end;

// Level 0 is the folder of accounts, level 1 is one account. False on the first file that cannot be copied.
function CopyTree(Source, Target: String; Level: Integer): Boolean;
var
  Find: TFindRec;
  Copied: Int64;
  Size: Integer;
begin
  Result := ForceDirectories(Target);
  if not Result or not FindFirst(Source + '\*', Find) then exit;
  try
    repeat
      if (Find.Name = '.') or (Find.Name = '..') then continue;
      if Find.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then begin
        // Links ($400) are not followed: they could lead anywhere.
        if (Find.Attributes and $400 <> 0) or ((Level = 1) and IsSkipped(Find.Name)) then continue;
        Result := CopyTree(Source + '\' + Find.Name, Target + '\' + Find.Name, Level + 1);
      end else begin
        Result := FileCopy(Source + '\' + Find.Name, Target + '\' + Find.Name, True);
        if Result and (Find.SizeHigh = 0) then begin
          Copied := Find.SizeLow;
          Result := FileSize(Target + '\' + Find.Name, Size) and (Size = Copied);
        end;
        if Result then
          BackupFiles := BackupFiles + 1
        else
          Log('Could not back up ' + Source + '\' + Find.Name);
      end;
    until not Result or not FindNext(Find);
  finally
    FindClose(Find);
  end;
end;

// Copies the saves into a new dated folder. Earlier backups are never changed or removed.
function BackUpSaves: Boolean;
var
  Source, Target: String;
begin
  Result := True;
  BackupDir := '';
  BackupFiles := 0;
  Source := ExpandConstant('{userappdata}\Dirt Town');
  if not DirExists(Source) then begin
    Log('No saves to back up.');
    exit;
  end;
  Target := ExpandConstant('{userappdata}\Dirt Town Save Backups\') + GetDateTimeString('yyyy-mm-dd_hh-nn-ss', '-', '-');
  // It only gets its final name once every file is in, so a half-made copy never looks complete.
  Result := CopyTree(Source, Target + '.partial', 0) and RenameFile(Target + '.partial', Target);
  if Result then begin
    BackupDir := Target;
    Log(Format('Backed up %d save files to %s', [BackupFiles, Target]));
  end else
    DelTree(Target + '.partial', True, True, True);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and (BackupDir <> '') then
    WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + #13#10#13#10 +
      'Your saves were backed up to:' + #13#10 + BackupDir;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if IsUpdate then WaitForAppToClose;
  if not HasGame(ExpandConstant('{app}')) then
    Result := 'dirttown.exe was not found in the chosen folder.'
  else if IsRunning('dirttown.exe') then
    Result := 'Dirt Town is running. Close it, then try again.'
  else if AppIsOpen then
    Result := 'Backhoe is open. Close its window, then try again.'
  else if not BackUpSaves then
    if SuppressibleMsgBox('Your saves could not be backed up. Is there enough disk space?' + #13#10#13#10 +
      'Install anyway, without a backup?', mbError, MB_YESNO or MB_DEFBUTTON2, IDNO) <> IDYES then
      Result := 'Your saves could not be backed up, so nothing was installed.';
end;

function InitializeUninstall: Boolean;
begin
  Result := not IsRunning('dirttown.exe') and not AppIsOpen;
  if not Result then
    SuppressibleMsgBox('Close Dirt Town and Backhoe, then uninstall again.', mbError, MB_OK, IDOK);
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
