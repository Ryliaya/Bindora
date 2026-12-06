; Bindora installer (Inno Setup)
#define AppName "Bindora"
#define AppVersion "1.7"
#define AppExe "Bindora.exe"

[Setup]
; same AppId as the old MacroForge installer, so this upgrades it in place
AppId={{8C4B2E71-5A3D-4F2B-9E6A-1D7C3B9F0A42}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Bindora
DefaultDirName={autopf}\{#AppName}
UsePreviousAppDir=no
DefaultGroupName={#AppName}
UsePreviousGroup=no
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
SetupIconFile=Bindora.ico
OutputDir={#GetEnv("USERPROFILE")}\Downloads
OutputBaseFilename=Bindora-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"
Name: "assoc"; Description: "Open .mfm macro files with Bindora"; GroupDescription: "File types:"

[InstallDelete]
; remove the old MacroForge install, shortcuts and file type
Type: filesandordirs; Name: "{autopf}\MacroForge"
Type: filesandordirs; Name: "{autoprograms}\MacroForge"
Type: files; Name: "{autodesktop}\MacroForge.lnk"

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "BindoraMacro.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.txt"; DestDir: "{app}"; Flags: ignoreversion isreadme

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\MacroForge.Macro"; Flags: deletekey
Root: HKA; Subkey: "Software\Classes\.mfm"; ValueType: string; ValueName: ""; ValueData: "Bindora.Macro"; Flags: uninsdeletevalue; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\Bindora.Macro"; ValueType: string; ValueName: ""; ValueData: "Bindora Macro"; Flags: uninsdeletekey; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\Bindora.Macro\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\BindoraMacro.ico"; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\Bindora.Macro\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: assoc

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent
