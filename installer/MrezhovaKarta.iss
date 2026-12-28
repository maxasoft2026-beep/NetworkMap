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
; езикът на Windows се избира сам; ако не е сред 21-те – английски
LanguageDetectionMethod=uilanguage
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; работещата програма се затваря от [Code] (StopApp): първо учтиво, после принудително и само копието от нашата папка
CloseApplications=no
; Нов запис за махането: старият (до 0.5.1) пази проверка „програмата работи“, която спира тихото махане
UninstallLogMode=overwrite
; логото на MaxaSoft горе вдясно
WizardSmallImageFile=maxasoft-logo-128.png
; подпис Certum (tools\sign.ps1) за инсталатора и деинсталатора – само с build-release.ps1 -Sign
#ifdef Sign
SignTool=maxasoft
SignedUninstaller=yes
#endif

; езиците и текстовете: [Languages], [CustomMessages] и ShownNames
#include "languages.iss"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\{#MyAppExe}"; DestDir: "{app}"; Flags: ignoreversion

[UninstallDelete]
; свалените обновления и бележките за последната проверка
Type: filesandordirs; Name: "{app}\update"
Type: files; Name: "{app}\language.txt"
; папката може да е създадена от по-стара версия (виж UninstallLogMode); маха се само ако е празна
Type: dirifempty; Name: "{app}"
; данните на демо режима и временните файлове на самата програма
Type: filesandordirs; Name: "{%TEMP}\MrezhovaKarta-demo"
Type: filesandordirs; Name: "{%TEMP}\.net\MrezhovaKarta"
Type: dirifempty; Name: "{%TEMP}\.net"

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

// The running copies from our folder. With Stop they are ended by force. Copies from other folders are not touched.
function Running(const Stop: Boolean): Integer;
var
  Wmi, List, P: Variant;
  I: Integer;
begin
  Result := 0;
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Wmi := Wmi.ConnectServer('.', 'root\cimv2');
    List := Wmi.ExecQuery('SELECT * FROM Win32_Process WHERE Name = ''{#MyAppExe}''');
    for I := 0 to List.Count - 1 do begin
      P := List.ItemIndex(I);
      if not VarIsNull(P.ExecutablePath) then
        if CompareText(P.ExecutablePath, ExpandConstant('{app}\{#MyAppExe}')) = 0 then begin
          Result := Result + 1;
          if Stop then P.Terminate();
        end;
    end;
  except
    Log('Running: ' + GetExceptionMessage);
  end;
end;

// First the program is asked to close (--exit, from 0.6.0); only if it does not, it is ended by force.
procedure StopApp;
var
  Code, I: Integer;
  V: Int64;
begin
  if Running(False) = 0 then Exit;
  if GetPackedVersion(ExpandConstant('{app}\{#MyAppExe}'), V) and (ComparePackedVersion(V, PackVersionComponents(0, 6, 0, 0)) >= 0) then
    for I := 0 to 19 do begin
      if I mod 6 = 0 then Exec(ExpandConstant('{app}\{#MyAppExe}'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
      Sleep(500);
      if Running(False) = 0 then Break;
    end;
  if Running(True) > 0 then Log('Stopped by force') else Log('Closed politely');
  Sleep(500);
end;

// Shortcuts from an earlier installation in another language. Only those that open our program.
procedure DropOldShortcuts(const Dir: String);
var
  Names, Name: String;
  Shell, Folder, Link: Variant;
  I: Integer;
begin
  Names := '{#ShownNames}';
  try
    // not WScript.Shell: it cannot open names in letters that are not of the language of Windows
    Shell := CreateOleObject('Shell.Application');
    Folder := Shell.NameSpace(Dir);
    while Names <> '' do begin
      I := Pos('|', Names);
      Name := Copy(Names, 1, I - 1) + '.lnk';
      Delete(Names, 1, I);
      if FileExists(Dir + '\' + Name) then begin
        Link := Folder.ParseName(Name).GetLink;
        if CompareText(Link.Path, ExpandConstant('{app}\{#MyAppExe}')) = 0 then DeleteFile(Dir + '\' + Name);
      end;
    end;
  except
    Log('DropOldShortcuts: ' + GetExceptionMessage);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  StopApp;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  F: String;
begin
  if CurStep = ssInstall then begin
    DropOldShortcuts(ExpandConstant('{autoprograms}'));
    if WizardIsTaskSelected('desktopicon') then DropOldShortcuts(ExpandConstant('{autodesktop}'));
  end;
  // The language chosen here becomes the language of the program at its first start.
  F := ExpandConstant('{app}\language.txt');
  if (CurStep = ssPostInstall) and not FileExists(F) then SaveStringToFile(F, ActiveLanguage, False);
end;

function InitializeSetup: Boolean;
var
  Code: Integer;
begin
  Result := True;
  if HasDesktopRuntime10 then Exit;
  if SuppressibleMsgBox(CustomMessage('NeedDotNet'), mbConfirmation, MB_YESNO, IDNO) = IDYES then
    ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

// The data (devices, names, corrections, history) belong to the user: they stay unless the user agrees.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Run, Data: String;
begin
  if CurUninstallStep = usUninstall then begin
    StopApp;
    DropOldShortcuts(ExpandConstant('{autoprograms}'));
    DropOldShortcuts(ExpandConstant('{autodesktop}'));
  end;
  if CurUninstallStep = usPostUninstall then begin
    Run := '';
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'MrezhovaKarta', Run) and
       (Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Run)) > 0) then
      RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'MrezhovaKarta');
    Data := ExpandConstant('{localappdata}\MrezhovaKarta');
    if DirExists(Data) and (SuppressibleMsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
      DelTree(Data, True, True, True);
  end;
end;

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:LaunchProgram,{#MyShownName}}"; Flags: nowait postinstall skipifsilent
