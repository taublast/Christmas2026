; Windows installer of the MAUI card: current user, no admin rights.
; Built by dev/installer.ps1, which passes the version and the published folder.
#ifndef Version
  #define Version "0.0"
#endif
#ifndef Short
  #define Short "00"
#endif
#ifndef Built
  #define Built "..\out\win"
#endif

[Setup]
AppId={{3F2A9C61-5D0B-4E7A-8B14-C2E6D7A90F26}
AppName=Christmas 2026
AppVersion={#Version}
AppVerName=Christmas 2026 {#Version}
AppPublisher=AppoMobi
AppPublisherURL=https://xmas2026.drawnui.net/
DefaultDirName={localappdata}\Programs\Christmas2026
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\out\installer
OutputBaseFilename=christmas2026-{#Short}-setup-winx64
SetupIconFile=..\Maui\appicon.ico
UninstallDisplayIcon={app}\ChristmasMaui.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#Built}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\Christmas 2026"; Filename: "{app}\ChristmasMaui.exe"
Name: "{userdesktop}\Christmas 2026"; Filename: "{app}\ChristmasMaui.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ChristmasMaui.exe"; Description: "{cm:LaunchProgram,Christmas 2026}"; Flags: nowait postinstall skipifsilent
