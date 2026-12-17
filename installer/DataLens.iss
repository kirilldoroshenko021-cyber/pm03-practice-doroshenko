#define MyAppName "DataLens 1.0"
#ifndef MyAppVersion
  #define MyAppVersion "1.0.1"
#endif
#define MyAppVersionNumeric "1.0.1.0"
#define MyAppPublisher "DataLens"
#define MyAppExeName "DataLens.App.exe"
#define MyAppId "{{B5E7B8D1-6D0D-4A0B-9D2A-7A7C4E2E2F10}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion={#MyAppVersionNumeric}
VersionInfoDescription=DataLens - локальная аналитика табличных данных
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
DefaultDirName={localappdata}\Programs\DataLens
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=DataLens-Setup-{#MyAppVersion}
SetupIconFile=..\src\DataLens.App\Assets\datalens.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Dirs]
Name: "{localappdata}\DataLens"; Flags: uninsneveruninstall
Name: "{localappdata}\DataLens\data"; Flags: uninsneveruninstall
Name: "{localappdata}\DataLens\logs"; Flags: uninsneveruninstall
Name: "{localappdata}\DataLens\backups"; Flags: uninsneveruninstall

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Icons]
Name: "{group}\DataLens 1.0"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{userdesktop}\DataLens 1.0"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить DataLens 1.0"; Flags: nowait postinstall skipifsilent