; Installeur de Témoin (Inno Setup 6), construit par la CI sur un runner Windows :
;   ISCC /DVersion=0.1.N /DExe=<dossier de Temoin.exe> installeur\Temoin.iss
; Installe pour l'utilisateur seul, sans droits administrateur, là où la mise à jour de l'app
; remplace ensuite l'exe : %LOCALAPPDATA%\Programs\Temoin\Temoin.exe.

#ifndef Version
  #define Version "0.0.0"
#endif
#ifndef Exe
  #define Exe "..\publi"
#endif

[Setup]
; Ne jamais changer : Windows reconnaît l'installation (et sa désinstallation) par cet identifiant.
AppId={{4202B831-6356-4F13-9025-CB3CFE4EE103}
AppName=Témoin
AppVersion={#Version}
AppVerName=Témoin
AppPublisher=Léo
AppPublisherURL=https://github.com/Epoustouflant/temoin
DefaultDirName={localappdata}\Programs\Temoin
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
; Un Témoin en marche est fermé avant d'écraser son exe, puis relancé par la dernière page.
CloseApplications=force
RestartApplications=no
UninstallDisplayName=Témoin
UninstallDisplayIcon={app}\Temoin.exe
; Logo dessiné par logo/dessiner.py ; Inno Setup prend l'image la plus proche de l'échelle de l'écran.
SetupIconFile=..\src\Temoin\Temoin.ico
WizardSmallImageFile=assistant-petit-100.bmp,assistant-petit-150.bmp,assistant-petit-200.bmp,assistant-petit-250.bmp
WizardImageFile=assistant-grand-100.bmp,assistant-grand-150.bmp,assistant-grand-200.bmp,assistant-grand-250.bmp
OutputDir={#Exe}
OutputBaseFilename=Temoin-installation
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Files]
Source: "{#Exe}\Temoin.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Témoin"; Filename: "{app}\Temoin.exe"
; Démarrage avec Windows : même nom que le raccourci posé à la main avant l'installeur, qu'il remplace.
Name: "{userstartup}\Témoin"; Filename: "{app}\Temoin.exe"

[Run]
Filename: "{app}\Temoin.exe"; Description: "Lancer Témoin"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Ferme le Témoin installé, et lui seul (pas une copie lancée d'ailleurs).
Filename: "powershell.exe"; Parameters: "-NoProfile -NonInteractive -Command ""Get-CimInstance Win32_Process -Filter \""Name='Temoin.exe'\"" | Where-Object ExecutablePath -eq '{app}\Temoin.exe' | ForEach-Object {{ Stop-Process -Id $_.ProcessId -Force }"""; Flags: runhidden waituntilterminated; RunOnceId: "FermerTemoin"

[UninstallDelete]
; Restes de la mise à jour depuis l'app.
Type: files; Name: "{app}\Temoin.exe.ancien"
Type: files; Name: "{app}\Temoin.exe.nouveau"
Type: files; Name: "{app}\Temoin.exe.nouveau.partiel"

[Code]
function RuntimeDesktop10Present: Boolean;
var
  Trouve: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), Trouve);
  if Result then
    FindClose(Trouve);
end;

function InitializeSetup: Boolean;
var
  Erreur: Integer;
  Ouverte: Boolean;
begin
  Result := True;
  if not RuntimeDesktop10Present then
    if MsgBox('Témoin a besoin du .NET Desktop Runtime 10, absent de ce PC.' + #13#10 +
              'Ouvrir sa page de téléchargement ? L''installation de Témoin continue ensuite.',
              mbConfirmation, MB_YESNO) = IDYES then
      Ouverte := ShellExecAsOriginalUser('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '',
                                         SW_SHOWNORMAL, ewNoWait, Erreur);
end;
