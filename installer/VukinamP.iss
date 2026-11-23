; Instaler VukinamP-a (Inno Setup 6). Ne pokreće se ručno: publish.ps1 ga prevodi sa ISCC.exe i daje mu
;   /DAppVersion=1.1.0  /DSourceDir=<folder izdanja>  /DOutputDir=<artifacts\release>  /DIconFile=<VukinamP.ico>
; Rezultat: VukinamP-<verzija>-Setup.exe (čarobnjak, Start meni, desktop, "Uninstall" u Windows podešavanjima).
; AppMutex i --unregister su dogovor sa programom (VukinamP.UI\Shell\InstallerIntegration.cs); menjaju se zajedno.

#ifndef AppVersion
  #error AppVersion nije zadat (/DAppVersion=...)
#endif
#ifndef SourceDir
  #error SourceDir nije zadat (/DSourceDir=...)
#endif
#ifndef OutputDir
  #error OutputDir nije zadat (/DOutputDir=...)
#endif
#ifndef IconFile
  #error IconFile nije zadat (/DIconFile=...)
#endif

#define AppName "VukinamP"
#define AppExe "VukinamP.exe"

[Setup]
; AppId se nikad ne menja: po njemu nova verzija prepoznaje staru i instalira se preko nje (podešavanja ostaju).
AppId={{6F0C2B7E-4A1D-4C8B-9E3F-2D5A7B1C9E40}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
AppComments=Winamp-style music and video player
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
; Podrazumevano samo za trenutnog korisnika (%LOCALAPPDATA%\Programs\VukinamP, bez administratorskih prava);
; prvi ekran nudi i instalaciju za sve korisnike (Program Files, uz potvrdu administratora).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
; Program se ranije zvao VuknamP: nadogradnja ne nastavlja u starom folderu (VuknamP), nego ide u novi, a stari
; folder i stare prečice briše [InstallDelete].
UsePreviousAppDir=no
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 1809 i noviji (kao i program, zbog Windows medijskih kontrola).
MinVersion=10.0.17763
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-Setup
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
; Pokrenut VukinamP: instaler i deinstaler traže da se zatvori (mutex drži prva instanca dok radi). Drugo ime je
; mutex stare verzije, iz vremena kad se program zvao VuknamP.
AppMutex=VukinamP.Running,VuknamP.Running
CloseApplications=yes
RestartApplications=no
; Deinstalacija briše "Open with" upise, pa Explorer treba da osveži povezivanja.
ChangesAssociations=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Ostaci instalacije pod starim imenom (VuknamP): program (samo ako je to bila instalacija, tj. ima deinstaler) i prečice.
Type: filesandordirs; Name: "{autopf}\VuknamP"; Check: IsLegacyInstallDir
Type: files; Name: "{autoprograms}\VuknamP.lnk"
Type: files; Name: "{autodesktop}\VuknamP.lnk"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Winamp-style music and video player"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Comment: "Winamp-style music and video player"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Briše VukinamP iz "Open with" (podešavanje "Associate audio and video files"), za korisnika koji deinstalira.
Filename: "{app}\{#AppExe}"; Parameters: "--unregister"; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterOpenWith"

[Code]
// Stari folder programa (VuknamP) se briše samo ako je u njemu deinstaler Inno Setup-a, tj. ako je to bila instalacija.
function IsLegacyInstallDir: Boolean;
begin
  Result := FileExists(ExpandConstant('{autopf}\VuknamP\unins000.exe'));
end;

// Podešavanja, plejliste i keš su u %LOCALAPPDATA%\VukinamP (ili u starom %LOCALAPPDATA%\VuknamP, ako nova verzija
// nijednom nije pokrenuta); deinstaler pita da li da se obrišu (podrazumevano ne, pa ponovna instalacija nastavlja
// gde je stalo).
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\{#AppName}');
    if not DirExists(DataDir) then
    begin
      DataDir := ExpandConstant('{localappdata}\VuknamP');
    end;
    if DirExists(DataDir) and not UninstallSilent then
    begin
      if MsgBox('Also delete your VukinamP settings, playlists and cache?' + #13#10#13#10 + DataDir,
        mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;
