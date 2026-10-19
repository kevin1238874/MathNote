#define MyAppName "MathNote"
#ifndef MyAppVersion
  #define MyAppVersion "0.9.0"
#endif
#ifndef MyAppNumericVersion
  #define MyAppNumericVersion "0.9.0"
#endif
#define MyAppExeName "MathNote.exe"

[Setup]
AppId={{4DD22C57-C0BE-45CD-A34F-502E009DD214}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=MathNote
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=MathNote_Setup_{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\src\MathNote.Desktop\Assets\Icons\App\mathnote.ico
VersionInfoVersion={#MyAppNumericVersion}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0.17763
CloseApplications=force
RestartApplications=no
SetupLogging=yes
UsePreviousAppDir=yes

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
