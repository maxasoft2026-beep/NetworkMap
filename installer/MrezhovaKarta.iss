; Инсталатор на „Мрежова карта“ (Inno Setup 6). Компилира се от tools\build-release.ps1:
;   ISCC /DMyAppVersion=X.Y.Z installer\MrezhovaKarta.iss
; Съдържа само publish\MrezhovaKarta.exe (нужен е .NET 10 Desktop Runtime) — без данни, профили или настройки от която и да е мрежа.
; Данните на потребителя се създават при първото пускане в %LOCALAPPDATA%\MrezhovaKarta.

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#define MyAppName "Мрежова карта"
; видимото име е на езика, избран в инсталатора: Network Map / Мрежова карта ([CustomMessages])
#define MyShownName "{cm:ShownName}"
#define MyAppExe "MrezhovaKarta.exe"

[Setup]
AppId={{6E1A3B2C-6F2D-4A57-9D3E-8B1F5C2A7E40}
AppName={#MyShownName}
AppVersion={#MyAppVersion}
AppVerName={#MyShownName} {#MyAppVersion}
AppPublisher=MaxaSoft
AppPublisherURL=https://maxasoft.app/
AppSupportURL=mailto:maxasoft2026@gmail.com
AppContact=maxasoft2026@gmail.com
AppCopyright=© 2026 MaxaSoft
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany=MaxaSoft
; НЕ се сменя: по това име програмата познава инсталатора при тихото обновяване (Updater.Product)
VersionInfoProductName={#MyAppName}
VersionInfoDescription=Network Map Setup
; без администраторски права и без въпрос: инсталира се в %LOCALAPPDATA%\Programs\MrezhovaKarta
; („за всички потребители“ само от командния ред с /ALLUSERS — тогава Windows иска администраторски права)
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
DefaultDirName={autopf}\MrezhovaKarta
DisableProgramGroupPage=yes
OutputDir=..\release
OutputBaseFilename=MrezhovaKarta-Setup-{#MyAppVersion}
SetupIconFile=..\src\MrezhovaKarta.App\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyShownName} {#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
LanguageDetectionMethod=none
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=yes
; подпис Certum (tools\sign.ps1) за инсталатора и деинсталатора – само с build-release.ps1 -Sign
#ifdef Sign
SignTool=maxasoft
SignedUninstaller=yes
#endif
AppMutex=MrezhovaKarta.SingleInstance.v1

[Languages]
; English е пръв; избраният език става езикът на програмата при първото пускане (language.txt)
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "bg"; MessagesFile: "compiler:Languages\Bulgarian.isl"

[CustomMessages]
en.ShownName=Network Map
bg.ShownName=Мрежова карта

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; до 0.5.0 преките пътища бяха с българското име и при английския инсталатор
Type: files; Name: "{autoprograms}\{#MyAppName}.lnk"; Languages: en
Type: files; Name: "{autodesktop}\{#MyAppName}.lnk"; Languages: en; Tasks: desktopicon

[UninstallDelete]
; свалените обновления и бележките за последната проверка
Type: filesandordirs; Name: "{app}\update"
Type: files; Name: "{app}\language.txt"

[Icons]
Name: "{autoprograms}\{#MyShownName}"; Filename: "{app}\{#MyAppExe}"
Name: "{autodesktop}\{#MyShownName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Code]
// The program needs the .NET 10 Desktop Runtime (it is not bundled, to keep the download small).
function HasDesktopRuntime10: Boolean;
var
  R: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), R);
  if Result then FindClose(R);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  F: String;
begin
  F := ExpandConstant('{app}\language.txt');
  if (CurStep = ssPostInstall) and not FileExists(F) then SaveStringToFile(F, ActiveLanguage, False);
end;

function InitializeSetup: Boolean;
var
  Code: Integer;
  Msg: String;
begin
  Result := True;
  if HasDesktopRuntime10 then Exit;
  if ActiveLanguage = 'bg' then
    Msg := 'За да работи „Мрежова карта“, на компютъра трябва да има .NET 10 Desktop Runtime (безплатен, от Microsoft).' + #13#10#13#10 +
           'Да отворя ли официалната страница на Microsoft за изтегляне? Инсталирането на програмата продължава; пуснете я, след като инсталирате .NET 10 Desktop Runtime (x64).'
  else
    Msg := 'Network Map needs the .NET 10 Desktop Runtime (free, from Microsoft).' + #13#10#13#10 +
           'Open the official Microsoft download page? The installation continues; start the program after installing the .NET 10 Desktop Runtime (x64).';
  if SuppressibleMsgBox(Msg, mbConfirmation, MB_YESNO, IDNO) = IDYES then
    ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchProgram,{#MyShownName}}"; Flags: nowait postinstall skipifsilent
