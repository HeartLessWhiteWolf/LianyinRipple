; 涟音 Ripple · Windows x64 安装包脚本（Inno Setup 6）
#define MyAppName "涟音 Ripple"
#define MyAppVersion "1.3.0"
#define MyAppPublisher "HeartLessWhiteWolf"
#define MyAppExeName "Ripple.exe"
#define MyPortableDir "..\dist\Ripple-1.3-portable"

[Setup]
AppId={{E2931862-DEC3-452D-905E-97C874931558}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL=https://github.com/HeartLessWhiteWolf/LianyinRipple
AppSupportURL=https://github.com/HeartLessWhiteWolf/LianyinRipple/issues
AppUpdatesURL=https://github.com/HeartLessWhiteWolf/LianyinRipple/releases
AppCopyright=Copyright (C) 2026 HeartLessWhiteWolf
VersionInfoVersion=1.3.0.0
VersionInfoCompany=HeartLessWhiteWolf
VersionInfoDescription=涟音 Ripple 安装程序
VersionInfoCopyright=Copyright (C) 2026 HeartLessWhiteWolf
LicenseFile=..\LICENSE
DefaultDirName={autopf}\Ripple
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\dist
OutputBaseFilename=Ripple-1.3.0-setup-x64
SetupIconFile=..\assets\Ripple.ico
UninstallDisplayIcon={app}\Ripple.exe
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AppMutex=Ripple.Single
SetupLogging=yes

[Languages]
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式(&D)"; GroupDescription: "附加图标:"; Flags: checkedonce

[Files]
Source: "{#MyPortableDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "MicUninstall.ps1"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Ripple.ico"; Comment: "本地音效库与应用混音"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\Ripple.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    if FileExists(ExpandConstant('{commonpf}\RippleMic\installation.json')) then
      if SuppressibleMsgBox('检测到 RippleMic 麦克风扩展已安装。' + #13#10 +
        '是否在卸载主程序时一并移除扩展？' + #13#10 +
        '（会重启 Windows 音频服务，请先结束通话）',
        mbConfirmation, MB_YESNO, IDNO) = IDYES then
      begin
        Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
          '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\MicUninstall.ps1') + '"',
          ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ResultCode);
        if ResultCode <> 0 then
          SuppressibleMsgBox('RippleMic 扩展的卸载脚本返回了错误代码 ' + IntToStr(ResultCode) + '。' + #13#10 +
            '可在卸载后手动运行程序目录中的 MicUninstall.ps1，或重新安装后在应用内卸载扩展。',
            mbError, MB_OK, IDOK);
      end;
    if DirExists(ExpandConstant('{localappdata}\Ripple')) then
      if SuppressibleMsgBox('是否同时删除本机的音效库、录音、封面和设置？' + #13#10 +
        '选择「否」会保留这些数据，以后重新安装仍可直接使用。',
        mbConfirmation, MB_YESNO, IDNO) = IDYES then
        DelTree(ExpandConstant('{localappdata}\Ripple'), True, True, True);
  end;
end;
