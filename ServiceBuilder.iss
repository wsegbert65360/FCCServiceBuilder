#define MyAppVersion GetFileVersion("bin\Publish\win-x64\ServiceBuilder.exe")

[Setup]
MinVersion=10.0
AppName=FCC Service Builder
AppVersion={#MyAppVersion}
AppPublisher=Church Media Ministry
AppId={{6F3C1E52-8B47-4D0A-9A2E-C5D17B94E8A3}
DefaultDirName={autopf}\FCCServiceBuilder
DefaultGroupName=FCC Service Builder
AllowNoIcons=no
OutputDir=.\bin\Installer
OutputBaseFilename=FCCServiceBuilder-{#MyAppVersion}-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
; Per-user install: no administrator password needed. (It needs no firewall rules and
; registers no file types, so nothing requires admin rights.)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\ServiceBuilder.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "bin\Publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

[Icons]
Name: "{autoprograms}\FCC Service Builder"; Filename: "{app}\ServiceBuilder.exe"
Name: "{autodesktop}\FCC Service Builder"; Filename: "{app}\ServiceBuilder.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ServiceBuilder.exe"; Description: "{cm:LaunchProgram,FCC Service Builder}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
