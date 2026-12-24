#define AppName "DJTAVALOD"
#ifndef AppVersion
  #define AppVersion "0.2.1"
#endif
#define AppPublisher "DJTAVALOD"
#define AppExeName "DJTAVALOD.exe"

[Setup]
AppId={{B1A56D72-8D30-4D47-91D7-6A0D4F5C2E19}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\DJTAVALOD
DefaultGroupName=DJTAVALOD
DisableProgramGroupPage=yes
OutputDir=..\installer-output
OutputBaseFilename=DJTAVALOD-Setup
SetupIconFile=
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=DJTAVALOD
ArchitecturesInstallIn64BitMode=x64
; Installing a newer setup over the existing version preserves user settings in AppData.

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "ساخت میان‌بر روی میزکار"; GroupDescription: "میان‌برها:"; Flags: checkedonce

[Files]
Source: "..\publish\DJTAVALOD.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\DJTAVALOD"; Filename: "{app}\DJTAVALOD.exe"
Name: "{autodesktop}\DJTAVALOD"; Filename: "{app}\DJTAVALOD.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\DJTAVALOD.exe"; Description: "اجرای DJTAVALOD"; Flags: postinstall nowait skipifsilent
