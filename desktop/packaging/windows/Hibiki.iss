#ifndef AppVersion
  #error Supply AppVersion
#endif
#ifndef Prototype
  #error Supply Prototype
#endif

#ifndef SourceDir
  #error SourceDir must be supplied
#endif

[Setup]
; Permanent upgrade identity shared with the first single-install build.
AppId={{B9D2A681-7E43-4F12-9C85-6A0B1200E014}
AppName=WirePulse Hibiki
AppVersion={#AppVersion}
AppVerName=WirePulse Hibiki - Prototype {#Prototype}
AppPublisher=JLiveOf
AppPublisherURL=https://github.com/JLiveOf/wirepulse
AppSupportURL=https://github.com/JLiveOf/wirepulse/issues
AppUpdatesURL=https://github.com/JLiveOf/wirepulse/releases

DefaultDirName={localappdata}\Programs\WirePulse-Hibiki
UsePreviousAppDir=yes
UsePreviousTasks=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041

OutputBaseFilename=WirePulse-{#AppVersion}-win-x64-Setup

SetupIconFile=..\..\Assets\HibikiRounded.ico
UninstallDisplayIcon={app}\WirePulse.exe

Compression=lzma2/normal
SolidCompression=yes

; Hibiki visual identity
DisableWelcomePage=no
WizardStyle=modern dark polar
WizardBackColor=#1668FF
WizardBackImageFile=Hibiki-Installer-Background.png
WizardBackImageOpacity=255
WizardImageFile=
WizardSmallImageFile=

CloseApplications=yes
RestartApplications=no
ChangesAssociations=no
SetupMutex=WirePulseInstaller-Hibiki

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "Hibiki-Installer-Background.png"; Flags: dontcopy
Source: "Hibiki-Installer-Background-Side.png"; Flags: dontcopy
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "unins*,*.path,*.ffsd,*.glb,FFLResHigh.dat,settings.json,settings.json.bak,*.log,*.pfx,*.pem,*.key"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
Type: files; Name: "{autoprograms}\WirePulse Hibiki 014.lnk"
Type: files; Name: "{autoprograms}\WirePulse Hibiki 014 (modo compatible).lnk"
Type: files; Name: "{autodesktop}\WirePulse Hibiki 014.lnk"

[Icons]
Name: "{autoprograms}\WirePulse Hibiki"; Filename: "{app}\WirePulse.exe"; WorkingDir: "{app}"
Name: "{autoprograms}\WirePulse Hibiki (modo compatible)"; Filename: "{app}\WirePulse.exe"; Parameters: "--renderer ""CPU (compatibilidad)"""; WorkingDir: "{app}"
Name: "{autodesktop}\WirePulse Hibiki"; Filename: "{app}\WirePulse.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\WirePulse.exe"; Description: "{cm:LaunchProgram,WirePulse Hibiki}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
var
  LastBackground: String;

procedure CurPageChanged(CurPageID: Integer);
var
  BackgroundName: String;
  Images: TArrayOfGraphic;
begin
  if (CurPageID = wpWelcome) or (CurPageID = wpFinished) then
    BackgroundName := 'Hibiki-Installer-Background-Side.png'
  else
    BackgroundName := 'Hibiki-Installer-Background.png';

  if LastBackground = BackgroundName then
    Exit;

  if not FileExists(ExpandConstant('{tmp}\' + BackgroundName)) then
    ExtractTemporaryFile(BackgroundName);

  SetLength(Images, 1);
  Images[0] := TPngImage.Create;
  try
    Images[0].LoadFromFile(ExpandConstant('{tmp}\' + BackgroundName));
    WizardSetBackImage(Images, True, True, 255);
    LastBackground := BackgroundName;
  finally
    Images[0].Free;
  end;
end;