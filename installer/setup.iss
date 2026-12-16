; Per-user installer (no admin). Build with tools\build-installer.ps1, which passes AppVersion and BinDir.
#define AppName "Taskbar Monitor Lite"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define RunName "taskbar-monitor-lite"
; Quotes stay doubled: every use is inside a quoted Inno value.
#define Launch '--headless ""{commonpf}\dotnet\dotnet.exe"" ""{app}\TaskbarMonitorLite.dll""'

[Setup]
AppId={{7C1E3B52-9D6A-4F0E-8B7C-2A5D4E9F1C36}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=denymen
AppPublisherURL=https://github.com/denymen/taskbar-monitor-lite
DefaultDirName={localappdata}\Programs\TaskbarMonitorLite
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
; A running copy locks the DLL: Setup and Uninstall ask to exit it first.
AppMutex=TaskbarMonitorLite,TaskbarMonitorLite.Settings
OutputBaseFilename=TaskbarMonitorLite-{#AppVersion}-setup
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\app.ico
SetupIconFile=..\assets\app.ico
WizardImageFile=..\assets\installer\wizard.bmp
WizardSmallImageFile=..\assets\installer\wizard-small.bmp
; The first page carries the logo; Inno Setup skips it by default.
DisableWelcomePage=no
WizardStyle=modern
SolidCompression=yes

[Tasks]
Name: autostart; Description: "Start with Windows"; Flags: checkedonce

[Files]
Source: "{#BinDir}\TaskbarMonitorLite.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\TaskbarMonitorLite.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"
Source: "..\assets\app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{sys}\conhost.exe"; Parameters: "{#Launch}"; IconFilename: "{app}\app.ico"

[Registry]
; Same value the "Start with Windows" setting writes.
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "{#RunName}"; ValueData: "conhost.exe {#Launch}"; Tasks: autostart

[Run]
Filename: "{sys}\conhost.exe"; Parameters: "{#Launch}"; Description: "Start {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
function HasRuntime: Boolean;
var
  Found: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Found);
  if Result then
    FindClose(Found);
end;

function InitializeSetup: Boolean;
var
  Code: Integer;
begin
  Result := HasRuntime;
  if not Result then
    if SuppressibleMsgBox('{#AppName} needs the .NET 10 Desktop Runtime (x64).' + #13#10#13#10 +
      'Open the download page? Run this setup again after installing it.', mbError, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

{ The setting may have been switched on inside the app, so remove it here too, but only if it points at this copy. }
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Value: String;
begin
  if (Step = usUninstall) and RegQueryStringValue(HKCU, '{#RunKey}', '{#RunName}', Value) then
    if Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Value)) > 0 then
      RegDeleteValue(HKCU, '{#RunKey}', '{#RunName}');
end;
