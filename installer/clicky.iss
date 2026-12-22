; Clicky-Setup.exe (Inno Setup 6). Construit par .github/workflows/tests.yml :
;   ISCC /DAppVersion=0.2.0 installer\clicky.iss, avec l'agent publié dans installer\app.
; Installe pour l'utilisateur courant, sans droits administrateur ; seul le pare-feu les demande, une fois.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

[Setup]
AppId={{6E1B7C54-3C0B-4E0E-9B53-7A3E6C1D9F20}
AppName=Clicky
AppVersion={#AppVersion}
AppPublisher=OwenLB
AppPublisherURL=https://github.com/OwenLB/Clicky
AppSupportURL=https://github.com/OwenLB/Clicky/issues
DefaultDirName={localappdata}\Programs\Clicky
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName=Clicky
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=output
OutputBaseFilename=Clicky-Setup
SetupIconFile=clicky.ico
UninstallDisplayIcon={app}\Clicky.Agent.exe
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
fr.Claude=Connecter Claude Code
en.Claude=Connect Claude Code
fr.Discord=Connecter Discord
en.Discord=Connect Discord
fr.ClaudeRun=Connecter Claude Code (ajoute les hooks de Clicky aux tiens, après une sauvegarde)
en.ClaudeRun=Connect Claude Code (adds Clicky's hooks to yours, after a backup)
fr.OpenRun=Ouvrir Clicky et relier mon téléphone
en.OpenRun=Open Clicky and connect my phone
fr.Firewall=Ouverture du pare-feu pour ton téléphone (Windows demande ton accord)…
en.Firewall=Opening the firewall for your phone (Windows asks for your consent)…

[InstallDelete]
; Les noms de ces fichiers changent à chaque version.
Type: filesandordirs; Name: "{app}\web"

[Files]
Source: "app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "..\web\dist\*"; DestDir: "{app}\web"; Flags: recursesubdirs ignoreversion
Source: "..\hooks\install.ps1"; DestDir: "{app}\hooks"; Flags: ignoreversion
Source: "..\hooks\settings.example.json"; DestDir: "{app}\hooks"; Flags: ignoreversion
Source: "..\hooks\statusline.ps1"; DestDir: "{app}\hooks"; Flags: ignoreversion
Source: "..\hooks\statusline-chain.sh"; DestDir: "{app}\hooks"; Flags: ignoreversion
Source: "..\agent\scripts\firewall.ps1"; DestDir: "{app}\scripts"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Clicky"; Filename: "{app}\Clicky.Agent.exe"; Parameters: "open"; WorkingDir: "{app}"
Name: "{group}\{cm:Claude}"; Filename: "powershell.exe"; Parameters: "-NoProfile -NoExit -ExecutionPolicy Bypass -File ""{app}\hooks\install.ps1"""; WorkingDir: "{app}"; IconFilename: "{app}\Clicky.Agent.exe"
Name: "{group}\{cm:Discord}"; Filename: "{app}\Clicky.Agent.exe"; Parameters: "discord-login"; WorkingDir: "{app}"
; Même nom que le raccourci d'autostart.ps1 : une seule version démarre avec Windows.
Name: "{userstartup}\Clicky"; Filename: "{app}\Clicky.Agent.exe"; WorkingDir: "{app}"

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\scripts\firewall.ps1"""; Verb: "runas"; StatusMsg: "{cm:Firewall}"; Flags: shellexec waituntilterminated runhidden; Check: FirewallClosed
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\hooks\install.ps1"""; Description: "{cm:ClaudeRun}"; Flags: postinstall skipifsilent runhidden; Check: HasClaude
Filename: "{app}\Clicky.Agent.exe"; Parameters: "open"; WorkingDir: "{app}"; Description: "{cm:OpenRun}"; Flags: postinstall skipifsilent nowait

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM Clicky.Agent.exe"; Flags: runhidden; RunOnceId: "Stop"
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\hooks\install.ps1"" -Remove"; Flags: runhidden; RunOnceId: "Hooks"
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\scripts\firewall.ps1"" -Remove"; Verb: "runas"; Flags: shellexec waituntilterminated runhidden; RunOnceId: "Firewall"

[Code]
function HasClaude: Boolean;
begin
  Result := DirExists(ExpandConstant('{%USERPROFILE}\.claude'));
end;

function FirewallClosed: Boolean;
var
  Code: Integer;
begin
  Result := not (Exec(ExpandConstant('{sys}\netsh.exe'), 'advfirewall firewall show rule name="Clicky (7893, 7894)"', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  // Un agent qui tourne verrouille ses fichiers, et ses ports.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM Clicky.Agent.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
  Result := '';
end;
