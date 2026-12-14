; ============================================================================
; TurzxDisplayView Installer
; ============================================================================
; Installs:
;   - DisplayViewPatch.dll + DisplayView.Core.dll -> TURZX\patches
;   - TurzxDisplayView.exe -> Program Files\TurzxDisplayView
;
; TurzxPatcher remains the required plugin host. This installer does not replace
; or modify TurzxPatcher.exe.
; ============================================================================

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif

[Setup]
AppName=TurzxDisplayView
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=breacasu
AppPublisherURL=https://github.com/breacasu
AppSupportURL=https://github.com/breacasu/TurzxDisplayView/issues
AppUpdatesURL=https://github.com/breacasu/TurzxDisplayView/releases
LicenseFile=..\LICENSE
SetupIconFile=..\src\TurzxDisplayView\icon.ico
DefaultDirName={commonpf}\TurzxDisplayView
DefaultGroupName=TurzxDisplayView
OutputDir=output
OutputBaseFilename=TurzxDisplayViewSetup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
DisableProgramGroupPage=no
UninstallDisplayIcon={app}\TurzxDisplayView.exe

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut for TurzxDisplayView"; GroupDescription: "Additional shortcuts:"

[Files]
; Plugin files are installed next to TURZX.exe.
Source: "build\patches\DisplayViewPatch.dll"; DestDir: "{code:GetTurzxDir}\patches"; Flags: ignoreversion
Source: "build\patches\DisplayView.Core.dll"; DestDir: "{code:GetTurzxDir}\patches"; Flags: ignoreversion

; Standalone viewer and documentation.
Source: "build\TurzxDisplayView.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\TurzxDisplayView.exe.config"; DestDir: "{app}"; Flags: ignoreversion onlyifdoesntexist
Source: "build\DisplayView.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\TECHNICAL.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "build\assets\screenshots\turzx-display-view.png"; DestDir: "{app}\assets\screenshots"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\TurzxDisplayView"; Filename: "{app}\TurzxDisplayView.exe"
Name: "{group}\Uninstall TurzxDisplayView"; Filename: "{uninstallexe}"
Name: "{commondesktop}\TurzxDisplayView"; Filename: "{app}\TurzxDisplayView.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TurzxDisplayView.exe"; Description: "Launch TurzxDisplayView now"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
Type: files; Name: "{code:GetTurzxDir}\patches\DisplayViewPatch.dll"
Type: files; Name: "{code:GetTurzxDir}\patches\DisplayView.Core.dll"
Type: filesandordirs; Name: "{app}"

[Code]
var
  TurzxDirPage: TInputDirWizardPage;

function IsDotNet48Installed: Boolean;
var
  ReleaseKey: Cardinal;
begin
  Result := False;
  if RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseKey) then
    Result := ReleaseKey >= 528040;
end;

function FindTurzxDir: String;
var
  RegPath: String;
begin
  Result := '';

  if RegQueryStringValue(HKLM, 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\TURZX', 'InstallLocation', RegPath) then
    if FileExists(AddBackslash(RegPath) + 'TURZX.exe') then
    begin
      Result := RegPath;
      Exit;
    end;

  if RegQueryStringValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\TURZX', 'InstallLocation', RegPath) then
    if FileExists(AddBackslash(RegPath) + 'TURZX.exe') then
    begin
      Result := RegPath;
      Exit;
    end;

  if FileExists('C:\Program Files\TURZX\TURZX.exe') then
    Result := 'C:\Program Files\TURZX'
  else if FileExists('C:\Program Files (x86)\TURZX\TURZX.exe') then
    Result := 'C:\Program Files (x86)\TURZX'
  else if FileExists('C:\TURZX\TURZX.exe') then
    Result := 'C:\TURZX';
end;

function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;
  if not IsDotNet48Installed() then
  begin
    if MsgBox('.NET Framework 4.8 is not installed.' #13#10 #13#10
              'TurzxDisplayView requires .NET Framework 4.8.' #13#10
              'Do you want to open the download page now?',
              mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework/net48', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
    Result := False;
  end;
end;

procedure InitializeWizard;
var
  DetectedDir: String;
begin
  DetectedDir := FindTurzxDir();
  if DetectedDir = '' then
    DetectedDir := 'C:\Program Files\TURZX';

  TurzxDirPage := CreateInputDirPage(wpSelectDir,
    'Select TURZX Installation Directory',
    'The DisplayView plugin must be placed in the TURZX patches directory.',
    'TURZX installation directory:',
    False,
    '');
  TurzxDirPage.Add('');
  TurzxDirPage.Values[0] := DetectedDir;
end;

function NextButtonClick(PageID: Integer): Boolean;
begin
  Result := True;
  if Assigned(TurzxDirPage) and (PageID = TurzxDirPage.ID) then
  begin
    if not FileExists(AddBackslash(TurzxDirPage.Values[0]) + 'TURZX.exe') then
    begin
      MsgBox('TURZX.exe was not found in the selected directory.' #13#10 #13#10
             'Select the directory that contains TURZX.exe.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function GetTurzxDir(Param: String): String;
begin
  if Assigned(TurzxDirPage) then
    Result := TurzxDirPage.Values[0]
  else
    Result := 'C:\Program Files\TURZX';
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := PageID = wpSelectDir;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo,
  MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoTypeInfo + MemoComponentsInfo + NewLine +
    'TURZX directory:' + Space + GetTurzxDir('') + NewLine + NewLine +
    MemoGroupInfo + MemoTasksInfo;
end;
