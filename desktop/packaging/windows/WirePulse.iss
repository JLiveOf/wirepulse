#ifndef AppVersion
  #error AppVersion must be supplied by build-installer.ps1
#endif
#ifndef SourceDir
  #error SourceDir must point to the complete staged portable app
#endif

[Setup]
AppId={{E547F934-57DE-4EED-A32D-1A5E1563B944}
AppName=WirePulse
AppVersion={#AppVersion}
AppPublisher=JLiveOf
AppPublisherURL=https://github.com/JLiveOf/wirepulse
AppSupportURL=https://github.com/JLiveOf/wirepulse/issues
AppUpdatesURL=https://github.com/JLiveOf/wirepulse/releases/latest
DefaultDirName={localappdata}\Programs\WirePulse
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputBaseFilename=WirePulse-{#AppVersion}-win-x64-Setup
SetupIconFile=..\..\Assets\WirePulse.ico
UninstallDisplayIcon={app}\WirePulse.exe
Compression=lzma2/normal
SolidCompression=yes
#if Ver >= EncodeVer(6, 7, 0)
WizardStyle=modern dark polar
WizardBackColor=#101c2c
WizardBackImageFile=WizardBackground.png
WizardBackImageOpacity=168
WizardImageFile=
WizardSmallImageFile=
#else
WizardStyle=modern
#endif
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes
AppMutex={code:ApplicationMutex}
SetupMutex=WirePulseInstaller-E547F934-57DE-4EED-A32D-1A5E1563B944

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.EditDesktopMenu=Editar escritorio con WirePulse
english.EditDesktopMenu=Edit desktop with WirePulse
spanish.ModernDesktopMenu=Mostrar Editar escritorio en Extensiones de aplicaciones (Windows 11; requiere permiso de administrador)
english.ModernDesktopMenu=Show Edit desktop in App extensions (Windows 11; requires administrator approval)

[Registry]
Root: HKCU; Subkey: "Software\Classes\DesktopBackground\Shell\WirePulse.Edit"; ValueType: string; ValueName: "MUIVerb"; ValueData: "{cm:EditDesktopMenu}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\DesktopBackground\Shell\WirePulse.Edit"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\WirePulse.exe,0"
Root: HKCU; Subkey: "Software\Classes\DesktopBackground\Shell\WirePulse.Edit\command"; ValueType: string; ValueData: """{app}\WirePulse.exe"" --edit-desktop"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "modernmenu"; Description: "{cm:ModernDesktopMenu}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked; Check: IsWindows11

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\WirePulse"; Filename: "{app}\WirePulse.exe"; WorkingDir: "{app}"
Name: "{autoprograms}\WirePulse (modo compatible)"; Filename: "{app}\WirePulse.exe"; Parameters: "--renderer ""CPU (compatibilidad)"""; WorkingDir: "{app}"
Name: "{autodesktop}\WirePulse"; Filename: "{app}\WirePulse.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\WirePulse.exe"; Description: "{cm:LaunchProgram,WirePulse}"; Flags: nowait postinstall skipifsilent
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-shell.ps1"""; Flags: postinstall waituntilterminated skipifsilent; Tasks: modernmenu

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\install-shell.ps1"" -Uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveWirePulseShell"
Filename: "{app}\WirePulse.exe"; Parameters: "--cleanup-owned-autostart"; Flags: runhidden waituntilterminated; RunOnceId: "DisableWirePulseStartup"

[Code]
function ApplicationMutex(Param: String): String;
begin
  Result := 'Local\WirePulse-' + Uppercase(Copy(GetSHA256OfString(UTF8Encode(GetUserNameString)), 1, 12));
end;

function IsWindows11: Boolean;
var Version: TWindowsVersion;
begin
  GetWindowsVersionEx(Version);
  Result := Version.Build >= 26100;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command, InstalledExe: String;
begin
  if CurUninstallStep = usUninstall then begin
    InstalledExe := '"' + ExpandConstant('{app}\WirePulse.exe') + '"';
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'WirePulse', Command) then
      if Pos(Lowercase(InstalledExe), Lowercase(Command)) = 1 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'WirePulse');
  end;
end;
