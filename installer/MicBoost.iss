; MicBoost installer script (Inno Setup 7)
; Build from project root: run tools/build.bat

#define MyAppName "MicBoost"
#define MyAppVersion "1.4.0"
#define MyAppPublisher "vincentggnb & WorkBuddy"
#define MyAppExeName "MicBoost.exe"
#define VBCableSetup "VBCABLE_Setup_x64.exe"

[Setup]
AppId={{B8E1C4A2-9F3D-4E6B-8C15-2A7D0F6B4E91}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
OutputDir=..
OutputBaseFilename=MicBoost-Setup
SetupIconFile=..\src\MicBoost\Resources\MicBoost.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
RestartIfNeededByRun=no

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "installvbcable"; Description: "安装 VB-CABLE 虚拟音频驱动（MicBoost 必需）"; GroupDescription: "组件"

[Files]
Source: "..\output\publish\{#MyAppExeName}"; DestDir: "{app}"; DestName: "{#MyAppExeName}"; Flags: ignoreversion
Source: "..\vendor\vbcable\*"; DestDir: "{tmp}\vbcable"; Flags: ignoreversion recursesubdirs createallsubdirs; Tasks: installvbcable
Source: "..\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; DestName: "THIRD_PARTY_NOTICES.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\vbcable\{#VBCableSetup}"; Parameters: "-i -h"; Flags: runhidden waituntilterminated; Tasks: installvbcable; Check: NeedsVBCable; StatusMsg: "正在安装 VB-CABLE 虚拟音频驱动..."
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
function IsVBCableInstalled(): Boolean;
var
  Paths: array of string;
  I: Integer;
begin
  Result := False;
  SetArrayLength(Paths, 3);
  Paths[0] := ExpandConstant('{sys64}\drivers\vbaudio_cable64.sys');
  Paths[1] := ExpandConstant('{pf}\VB-CABLE\VBCABLE_ControlPanel.exe');
  Paths[2] := ExpandConstant('{pf64}\VB-CABLE\VBCABLE_ControlPanel.exe');
  for I := 0 to Length(Paths) - 1 do
  begin
    if FileExists(Paths[I]) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function NeedsVBCable(): Boolean;
begin
  Result := not IsVBCableInstalled();
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('installvbcable') and NeedsVBCable then
  begin
    MsgBox('MicBoost 已安装 VB-CABLE 虚拟音频驱动。' + #13#10 + #13#10 +
      'VB-CABLE 由 VB-Audio Software（V. Burel / JS-Loezic）开发，属于 donationware（捐赠软件）。' + #13#10 +
      '出处：www.vb-cable.com' + #13#10 + #13#10 +
      '驱动安装后需要重启电脑才能生效。请在方便时重启，然后运行 MicBoost。' + #13#10 + #13#10 +
      '如觉得 VB-CABLE 有用，欢迎到 www.vb-audio.com 捐赠支持。',
      mbInformation, MB_OK);
  end;
end;
