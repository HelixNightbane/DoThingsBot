
#ifndef AppVersion
  #error AppVersion must be supplied by BuildInstaller.ps1
#endif

#define PluginGuid "{96A085A9-7A75-4D36-9437-07DB39EF0BA0}"
#define PluginKey "Software\Decal\Plugins\{" + PluginGuid
#define FilterGuid "{87B8F70B-6DA3-43F0-A68B-BBA326075802}"
#define FilterKey "Software\Decal\NetworkFilters\{" + FilterGuid

[Setup]
AppId={{96A085A9-7A75-4D36-9437-07DB39EF0BA0}
AppName=DoThingsBot
AppVersion={#AppVersion}
DefaultDirName={code:InstallDirectory}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
OutputDir=Output
OutputBaseFilename=DoThingsBot-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\DoThingsBot.dll
DisableWelcomePage=no
DisableDirPage=no
UsePreviousAppDir=no

[Files]

; Main plugin and network filter
Source: "..\bin\net48\DoThingsBot.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\DoThingsBot.Filter\bin\Release\DoThingsBot.Filter.dll"; DestDir: "{app}"; Flags: ignoreversion

; Serialization
Source: "..\bin\net48\Newtonsoft.Json.dll"; DestDir: "{app}"; Flags: ignoreversion

; DAT access and navigation dependencies
Source: "..\bin\net48\DatReaderWriter.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\DotNet.Standard.Common.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\ZLibDotNet.dll"; DestDir: "{app}"; Flags: ignoreversion

; .NET compatibility dependencies
Source: "..\bin\net48\Microsoft.Bcl.HashCode.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Buffers.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Diagnostics.DiagnosticSource.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.IO.Pipelines.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Memory.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Numerics.Vectors.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Runtime.CompilerServices.Unsafe.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\bin\net48\System.Threading.Tasks.Extensions.dll"; DestDir: "{app}"; Flags: ignoreversion

; System resources - always update
Source: "..\bin\net48\Resources\buffitems.xml"; DestDir: "{app}\Resources"; Flags: ignoreversion
Source: "..\bin\net48\Resources\tools.xml"; DestDir: "{app}\Resources"; Flags: ignoreversion

; User-customizable resources - preserve existing
Source: "..\bin\net48\Resources\recipes.xml"; DestDir: "{app}\Resources"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "..\bin\net48\Resources\BotProfiles\*.xml"; DestDir: "{app}\Resources\BotProfiles"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "..\bin\net48\Resources\BuffProfiles\*.xml"; DestDir: "{app}\Resources\BuffProfiles"; Flags: onlyifdoesntexist uninsneveruninstall

[Registry]
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: string; ValueName: ""; ValueData: "DoThingsBot"; Flags: uninsdeletekey
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: dword; ValueName: "Enabled"; ValueData: "1"; Flags: createvalueifdoesntexist
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: string; ValueName: "Object"; ValueData: "DoThingsBot.PluginCore"
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: string; ValueName: "Assembly"; ValueData: "DoThingsBot.dll"
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: string; ValueName: "Path"; ValueData: "{app}"
Root: HKLM32; Subkey: "{#PluginKey}"; ValueType: string; ValueName: "Surrogate"; ValueData: "{{71A69713-6593-47EC-0002-0000000DECA1}"
; DoThingsBot Network Filter
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: string; ValueName: ""; ValueData: "DoThingsBot Filter"; Flags: uninsdeletekey
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: dword; ValueName: "Enabled"; ValueData: "1"; Flags: createvalueifdoesntexist
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: string; ValueName: "Object"; ValueData: "DoThingsBot.Filter.FilterCore"
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: string; ValueName: "Assembly"; ValueData: "DoThingsBot.Filter.dll"
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: string; ValueName: "Path"; ValueData: "{app}"
Root: HKLM32; Subkey: "{#FilterKey}"; ValueType: string; ValueName: "Surrogate"; ValueData: "{{71A69713-6593-47EC-0002-0000000DECA1}"

[Code]

const
  CRLF = #13#10;

var
  ExistingDirectory: String;
  InstalledVersion: String;
  InstallMode: String;

function DefaultInstallDirectory(): String;
begin
  Result := ExpandConstant(
    '{sd}\Games\Decal Plugins\DoThingsBot');
end;

procedure DetectExistingInstallation();
begin
  ExistingDirectory := '';
  InstalledVersion := '';
  InstallMode := 'Install';

  { Check Decal registration first }
  RegQueryStringValue(
    HKLM32,
    'Software\Decal\Plugins\{#PluginGuid}',
    'Path',
    ExistingDirectory);

  { Check legacy installer registration }
  if ExistingDirectory = '' then
    RegQueryStringValue(
      HKLM32,
      'Software\SunnujDecalPlugins\DoThingsBot',
      '',
      ExistingDirectory);

  { Fall back to the standard installation directory }
  if ExistingDirectory = '' then
    ExistingDirectory := DefaultInstallDirectory();

  { Detect existing DLL and its version }
  if FileExists(
    AddBackslash(ExistingDirectory) + 'DoThingsBot.dll') then
  begin
    InstallMode := 'Upgrade';

    GetVersionNumbersString(
      AddBackslash(ExistingDirectory) + 'DoThingsBot.dll',
      InstalledVersion);

    if InstalledVersion = '{#AppVersion}' then
      InstallMode := 'Repair';
  end
  else if RegKeyExists(
    HKLM32,
    'Software\Decal\Plugins\{#PluginGuid}') then
  begin
    InstallMode := 'Repair';
  end;
end;

function InstallDirectory(Param: String): String;
begin
  if ExistingDirectory <> '' then
    Result := ExistingDirectory
  else
    Result := DefaultInstallDirectory();
end;

function InitializeSetup(): Boolean;
begin
  Result := False;

  if not RegKeyExists(HKLM32, 'Software\Decal') then
  begin
    MsgBox(
      'Decal must be installed first.',
      mbError, MB_OK);
    Exit;
  end;

  if not FileExists(ExpandConstant(
    '{sd}\Games\VirindiPlugins\VirindiViewService\VirindiViewService.dll')) then
  begin
    if MsgBox(
      'Virindi View Service was not found in its default location. ' +
      'Continue only if it is installed elsewhere.',
      mbConfirmation, MB_YESNO) <> IDYES then
      Exit;
  end;

  DetectExistingInstallation();

  Result := MsgBox(
    'Close all Asheron''s Call clients and Decal Agent before continuing. ' +
    'Are they closed?',
    mbConfirmation, MB_YESNO) = IDYES;
end;

procedure InitializeWizard();
begin
  if InstallMode = 'Upgrade' then
  begin
    WizardForm.WelcomeLabel1.Caption :=
      'Upgrade DoThingsBot';

    WizardForm.WelcomeLabel2.Caption :=
      'An existing installation of DoThingsBot was detected.' +
      CRLF + CRLF +
      'Installed version: ' + InstalledVersion +
      CRLF +
      'Installer version: {#AppVersion}' +
      CRLF + CRLF +
      'Your existing settings, profiles and customer data ' +
      'will be preserved.';
  end
  else if InstallMode = 'Repair' then
  begin
    WizardForm.WelcomeLabel1.Caption :=
      'Repair DoThingsBot';

    WizardForm.WelcomeLabel2.Caption :=
      'Setup will repair or reinstall DoThingsBot.' +
      CRLF + CRLF +
      'Your existing settings and customer data ' +
      'will be preserved.';
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;

  { Existing installations do not need directory selection }
  if (PageID = wpSelectDir) and
     (InstallMode <> 'Install') then
    Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  OldVersion: Int64;
  NewVersion: Int64;
begin
  Result := '';

  if not StrToVersion('{#AppVersion}', NewVersion) then
  begin
    Result := 'Unable to determine installer version.';
    Exit;
  end;

  if GetPackedVersion(
    AddBackslash(WizardDirValue()) + 'DoThingsBot.dll',
    OldVersion) then
  begin
    if ComparePackedVersion(OldVersion, NewVersion) > 0 then
    begin
      if MsgBox(
        'A newer version of DoThingsBot is already installed.' +
        CRLF + CRLF +
        'Are you sure you want to downgrade?',
        mbConfirmation, MB_YESNO) <> IDYES then
      begin
        Result := 'Downgrade cancelled.';
        Exit;
      end;
    end;
  end;
end;

