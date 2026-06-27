[Setup]
AppId={{8C4EC6C7-2E9B-4CB0-A47C-8E05B1A6C41A}
AppName=PC Monitor
AppVersion=0.1.0
AppPublisher=PcMonitor
DefaultDirName={code:GetDefaultInstallDir}
DefaultGroupName=PC Monitor
DisableProgramGroupPage=yes
OutputDir=D:\project\pcmonitor\artifacts\installer
OutputBaseFilename=PCMonitor-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\PcMonitor.App.exe
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "chinesesimplified"; MessagesFile: ".\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "D:\project\pcmonitor\artifacts\publish\win-x64\PcMonitor.App.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\PC Monitor"; Filename: "{app}\PcMonitor.App.exe"
Name: "{group}\Uninstall PC Monitor"; Filename: "{uninstallexe}"
Name: "{autodesktop}\PC Monitor"; Filename: "{app}\PcMonitor.App.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PcMonitor.App.exe"; Description: "Launch PC Monitor"; Flags: nowait postinstall skipifsilent unchecked

[Code]
function GetDefaultInstallDir(Param: string): string;
begin
  if DirExists('D:\tools') then
    Result := 'D:\tools\PC Monitor'
  else
    Result := ExpandConstant('{localappdata}\Programs\PC Monitor');
end;
