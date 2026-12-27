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
// "Start with Windows" is written by the program itself. If the user has it on, installing moves it to the
// installed copy, even from a copy of the same version. It is never turned on here.
procedure CurStepChanged(CurStep: TSetupStep);
var
  Command: String;
begin
  if (CurStep = ssPostInstall)
    and RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BatTray', Command)
    and (Copy(Command, 1, 1) = '"') then
    RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BatTray',
      ExpandConstant('"{app}\BatTray.Windows.exe"'));
end;

// Uninstall has to remove it too.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'BatTray');
end;
