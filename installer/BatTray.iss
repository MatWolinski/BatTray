; Per-user installer. Build:
;   ISCC.exe /DVersion=1.2.3 /DSourceDir=C:\path\to\publish installer\BatTray.iss
; Output: installer\Output\BatTray-v1.2.3-setup.exe

[Setup]
; Names the uninstall registry key "BatTray_is1", which InstalledCopy.cs reads. Do not change.
AppId=BatTray
AppName=BatTray
AppVersion={#Version}
AppPublisherURL=https://github.com/MatWolinski/BatTray
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\BatTray
DisableDirPage=yes
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
; The mutex the running program holds (Program.cs): setup and uninstall ask to close it first.
AppMutex=Local\BatTray
UninstallDisplayName=BatTray
UninstallDisplayIcon={app}\BatTray.Windows.exe
SetupIconFile=..\assets\logo.ico
OutputBaseFilename=BatTray-v{#Version}-setup
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\BatTray"; Filename: "{app}\BatTray.Windows.exe"

[Run]
Filename: "{app}\BatTray.Windows.exe"; Description: "{cm:LaunchProgram,BatTray}"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
; Left by the in-app update (SelfUpdate.cs).
Type: files; Name: "{app}\BatTray.Windows.exe.old"
Type: files; Name: "{app}\BatTray.Windows.exe.new"

[Code]
// "Start with Windows" is written by the program itself, so uninstall has to remove it.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BatTray');
end;
