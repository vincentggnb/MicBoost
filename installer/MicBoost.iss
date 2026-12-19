; MicBoost installer script (Inno Setup 7)
; Build from project root: run tools/build.bat

#define MyAppName "MicBoost"
#define MyAppVersion "1.4.2"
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
begin
  // VB-CABLE registers this uninstall key; no path constants needed.
  Result := RegKeyExists(HKEY_LOCAL_MACHINE, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\VB:VBCABLE {87459874-1236-4469}');
end;

function NeedsVBCable(): Boolean;
begin
  Result := not IsVBCableInstalled();
end;

function WasVBCableInstalled(): Boolean;
begin
  Result := WizardIsTaskSelected('installvbcable') and NeedsVBCable;
end;

var
  WantRestart: Boolean;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if (CurStep = ssPostInstall) and WasVBCableInstalled then
  begin
    if MsgBox('MicBoost 及 VB-CABLE 虚拟音频驱动安装完成。' + #13#10 + #13#10 +
      'VB-CABLE 由 VB-Audio Software（V. Burel / JS-Loezic）开发，属于 donationware（捐赠软件）。' + #13#10 +
      '出处：www.vb-cable.com' + #13#10 +
      '如觉得有用，欢迎到 www.vb-audio.com 捐赠支持。' + #13#10 + #13#10 +
      'VB-CABLE 驱动需要重启电脑才能生效。' + #13#10 + #13#10 +
      '是否立即重启电脑？' + #13#10 +
      '选"是"立即重启；选"否"稍后手动重启（重启前 MicBoost 可能无法正常工作）。',
      mbConfirmation, MB_YESNO) = IDYES then
      WantRestart := True;
  end
  else if (CurStep = ssDone) and WantRestart then
  begin
    // 安装向导已完全结束，此时重启更安全
    Exec('shutdown.exe', '-r -t 5 /c "MicBoost 安装完成，正在重启"', '', SW_HIDE, ewNoWait, ResultCode);
  end;
end;
