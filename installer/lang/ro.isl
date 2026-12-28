; *** Inno Setup version 6.5.0+ Romanian messages ***
;
; To download user-contributed translations of this file, go to:
;   https://jrsoftware.org/files/istrans/
;
; Note: When translating this text:
; - All translations should back-translate to the same meaning.
; - Do not add to or change the meaning of messages to suit your personal taste.
; - Do not add or remove sentences, or add or omit information within sentences.
; - Do not remove these words: all, only, automatically, now, later, may, must, and not.
; - Do not add periods (.) or colons (:) or ellipses (...) to the end of messages that didn't have them already.
;   Exception: for languages with their own period character, such as Japanese and Chinese, it was added
;   to the end of messages as needed.
; - Do not remove periods or colons or ellipses or question marks from the end of messages.
;   Exception: Thai and Lao remove trailing periods and question marks.
; - Do not replace periods with colons. Replacing '...' with '…' is allowed.
; - Do not add or remove number placeholders (%1, %2, etc.). Changing the order is allowed.
; - Do not add or remove named placeholders ([name], [name/ver], etc.). Do not replace one with another.
; - Do not add or remove line breaks (%n).
; - Do not add accelerators (&) or create collisions. Remove an accelerator only if it cannot be moved to another letter.
; - Do not add new custom messages to the [CustomMessages] section.
; - Do not translate comments like these.
; - Keep AboutSetupNote empty.
; Before you start, decide how you will translate each of these recurring terms:
; - Setup, Uninstall (the program), uninstall (the verb), Cannot uninstall,
;   program, application, component, task,
;   shortcut, Start menu, folder, directory, path, location, drive,
;   existing file, source file, registry, INI entries, README,
;   computer, Windows, version, administrator, all users, current user,
;   Downloading files, Extracting files, aborted, corrupted, close (applications), restart,
;   Select action, try again, anyway, at least,
;   and the button captions OK, Cancel, Yes, No, Next, Back, Install, Browse, Finish.
; - When in doubt, use Microsoft Terminology Search from:
;   https://msit.powerbi.com/view?r=eyJrIjoiODJmYjU4Y2YtM2M0ZC00YzYxLWE1YTktNzFjYmYxNTAxNjQ0IiwidCI6IjcyZjk4OGJmLTg2ZjEtNDFhZi05MWFiLTJkN2NkMDExZGI0NyIsImMiOjV9
; - Also use Microsoft's Localization Style Guide for your language, from:
;   https://learn.microsoft.com/en-us/globalization/reference/microsoft-style-guides
; Removing this section from your translation is allowed, but do not disregard it.

[LangOptions]
; The following three entries are very important. Be sure to read and
; understand the '[LangOptions] section' topic in the help file.
LanguageName=Română
LanguageID=$0418
; LanguageCodePage should always be set if possible, even if this file is Unicode
LanguageCodePage=1250
; If the language you are translating to requires special font faces or
; sizes, uncomment any of the following entries and change them accordingly.
;DialogFontName=
;DialogFontSize=9
;DialogFontBaseScaleWidth=7
;DialogFontBaseScaleHeight=15
;WelcomeFontName=Segoe UI
;WelcomeFontSize=14

[Messages]

; *** Application titles
SetupAppTitle=Instalare
SetupWindowTitle=Instalare - %1
UninstallAppTitle=Dezinstalare
UninstallAppFullTitle=Dezinstalare %1

; *** Misc. common
InformationTitle=Informații
ConfirmTitle=Confirmare
ErrorTitle=Eroare

; *** SetupLdr messages
SetupLdrStartupMessage=Se va instala %1. Doriți să continuați?
LdrCannotCreateTemp=Nu se poate crea un fișier temporar. Instalarea a fost abandonată
LdrCannotExecTemp=Nu se poate executa fișierul din directorul temporar. Instalarea a fost abandonată
HelpTextNote=

; *** Startup error messages
LastErrorMessage=%1.%n%nEroarea %2: %3
SetupFileMissing=Fișierul %1 lipsește din directorul de instalare. Corectați problema sau obțineți o copie nouă a programului.
SetupFileCorrupt=Fișierele de instalare sunt deteriorate. Obțineți o copie nouă a programului.
SetupFileCorruptOrWrongVer=Fișierele de instalare sunt deteriorate sau sunt incompatibile cu această versiune a programului de instalare. Corectați problema sau obțineți o copie nouă a programului.
InvalidParameter=A fost transmis un parametru nevalid în linia de comandă:%n%n%1
SetupAlreadyRunning=Programul de instalare rulează deja.
WindowsVersionNotSupported=Acest program nu acceptă versiunea de Windows care rulează pe computerul dvs.
WindowsServicePackRequired=Acest program necesită %1 Service Pack %2 sau o versiune ulterioară.
NotOnThisPlatform=Acest program nu va rula pe %1.
OnlyOnThisPlatform=Acest program trebuie rulat pe %1.
OnlyOnTheseArchitectures=Acest program poate fi instalat doar pe versiuni de Windows proiectate pentru următoarele arhitecturi de procesor:%n%n%1
WinVersionTooLowError=Acest program necesită %1 versiunea %2 sau o versiune ulterioară.
WinVersionTooHighError=Acest program nu poate fi instalat pe %1 versiunea %2 sau o versiune ulterioară.
AdminPrivilegesRequired=Trebuie să fiți conectat ca administrator când instalați acest program.
; 'Power Users group' is an outdated term but should still be translated, not dropped or modernized
PowerUserPrivilegesRequired=Trebuie să fiți conectat ca administrator sau ca membru al grupului Power Users când instalați acest program.
; 'instance' may also be translated as 'copy'
SetupAppRunningError=Programul de instalare a detectat că %1 rulează în acest moment.%n%nÎnchideți acum toate instanțele sale, apoi faceți clic pe OK pentru a continua sau pe Anulare pentru a ieși.
UninstallAppRunningError=Programul de dezinstalare a detectat că %1 rulează în acest moment.%n%nÎnchideți acum toate instanțele sale, apoi faceți clic pe OK pentru a continua sau pe Anulare pentru a ieși.

; *** Startup questions
PrivilegesRequiredOverrideTitle=Selectarea modului de instalare
PrivilegesRequiredOverrideInstruction=Selectați modul de instalare
PrivilegesRequiredOverrideText1=%1 se poate instala pentru toți utilizatorii (necesită privilegii administrative) sau doar pentru dvs.
PrivilegesRequiredOverrideText2=%1 se poate instala doar pentru dvs. sau pentru toți utilizatorii (necesită privilegii administrative).
PrivilegesRequiredOverrideAllUsers=Instalare pentru &toți utilizatorii
PrivilegesRequiredOverrideAllUsersRecommended=Instalare pentru &toți utilizatorii (recomandat)
PrivilegesRequiredOverrideCurrentUser=Instalare doar pentru &mine
PrivilegesRequiredOverrideCurrentUserRecommended=Instalare doar pentru &mine (recomandat)

; *** Misc. errors
ErrorCreatingDir=Programul de instalare nu a putut crea directorul „%1”
ErrorTooManyFilesInDir=Nu se poate crea un fișier în directorul „%1”, deoarece acesta conține prea multe fișiere

; *** Setup common messages
ExitSetupTitle=Ieșire din instalare
ExitSetupMessage=Instalarea nu este finalizată. Dacă ieșiți acum, programul nu va fi instalat.%n%nPuteți rula din nou programul de instalare altă dată pentru a finaliza instalarea.%n%nIeșiți din programul de instalare?
AboutSetupMenuItem=&Despre programul de instalare...
AboutSetupTitle=Despre programul de instalare
AboutSetupMessage=%1 %2%n%3%n%nPagina de pornire %1:%n%4
AboutSetupNote=
TranslatorNote=

; *** Buttons
ButtonBack=< Îna&poi
ButtonNext=&Următorul >
ButtonInstall=&Instalare
ButtonOK=OK
ButtonCancel=Anulare
ButtonYes=&Da
ButtonYesToAll=Da pentru &toate
ButtonNo=&Nu
ButtonNoToAll=N&u pentru toate
ButtonFinish=&Finalizare
ButtonBrowse=&Răsfoire...
ButtonWizardBrowse=Ră&sfoire...
ButtonNewFolder=&Creare folder nou

; *** "Select Language" dialog messages
SelectLanguageTitle=Selectarea limbii de instalare
SelectLanguageLabel=Selectați limba care va fi folosită în timpul instalării.

; *** Common wizard text
ClickNext=Faceți clic pe Următorul pentru a continua sau pe Anulare pentru a ieși din programul de instalare.
BeveledLabel=
BrowseDialogTitle=Căutare folder
BrowseDialogLabel=Selectați un folder din lista de mai jos, apoi faceți clic pe OK.
NewFolderName=Folder nou

; *** "Welcome" wizard page
WelcomeLabel1=Bun venit la Expertul de instalare [name]
WelcomeLabel2=Se va instala [name/ver] pe computerul dvs.%n%nSe recomandă să închideți toate celelalte aplicații înainte de a continua.

; *** "Password" wizard page
WizardPassword=Parolă
PasswordLabel1=Această instalare este protejată prin parolă.
PasswordLabel3=Introduceți parola, apoi faceți clic pe Următorul pentru a continua. Parolele fac distincție între litere mari și mici.
PasswordEditLabel=Pa&rolă:
IncorrectPassword=Parola introdusă nu este corectă. Încercați din nou.

; *** "License Agreement" wizard page
WizardLicense=Acord de licență
LicenseLabel=Citiți următoarele informații importante înainte de a continua.
LicenseLabel3=Citiți următorul Acord de licență. Trebuie să acceptați termenii acestui acord înainte de a continua instalarea.
LicenseAccepted=&Accept acordul
LicenseNotAccepted=&Nu accept acordul

; *** "Information" wizard pages
WizardInfoBefore=Informații
InfoBeforeLabel=Citiți următoarele informații importante înainte de a continua.
InfoBeforeClickLabel=Când sunteți gata să continuați instalarea, faceți clic pe Următorul.
WizardInfoAfter=Informații
InfoAfterLabel=Citiți următoarele informații importante înainte de a continua.
InfoAfterClickLabel=Când sunteți gata să continuați instalarea, faceți clic pe Următorul.

; *** "User Information" wizard page
WizardUserInfo=Informații despre utilizator
UserInfoDesc=Introduceți informațiile dvs.
UserInfoName=&Nume utilizator:
UserInfoOrg=&Organizație:
UserInfoSerial=Număr de &serie:
UserInfoNameRequired=Trebuie să introduceți un nume.

; *** "Select Destination Location" wizard page
WizardSelectDir=Selectarea locației de destinație
SelectDirDesc=Unde doriți să fie instalat [name]?
SelectDirLabel3=Programul de instalare va instala [name] în următorul folder.
SelectDirBrowseLabel=Pentru a continua, faceți clic pe Următorul. Dacă doriți să selectați alt folder, faceți clic pe Răsfoire.
DiskSpaceGBLabel=Este necesar un spațiu liber pe disc de cel puțin [gb] GB.
DiskSpaceMBLabel=Este necesar un spațiu liber pe disc de cel puțin [mb] MB.
CannotInstallToNetworkDrive=Programul de instalare nu poate instala pe o unitate de rețea.
CannotInstallToUNCPath=Programul de instalare nu poate instala într-o cale UNC.
InvalidPath=Trebuie să introduceți o cale completă, cu litera unității; de exemplu:%n%nC:\App%n%nsau o cale UNC de forma:%n%n\\server\share
InvalidDrive=Unitatea sau partajarea UNC selectată nu există sau nu este accesibilă. Selectați alta.
DiskSpaceWarningTitle=Spațiu insuficient pe disc
DiskSpaceWarning=Programul de instalare necesită cel puțin %1 KB de spațiu liber pentru instalare, dar unitatea selectată are doar %2 KB disponibili.%n%nDoriți să continuați oricum?
DirNameTooLong=Numele folderului sau calea este prea lungă.
InvalidDirName=Numele folderului nu este valid.
BadDirName32=Numele de foldere nu pot include niciunul dintre următoarele caractere:%n%n%1
DirExistsTitle=Folderul există
DirExists=Folderul:%n%n%1%n%nexistă deja. Doriți să instalați oricum în acest folder?
DirDoesntExistTitle=Folderul nu există
DirDoesntExist=Folderul:%n%n%1%n%nnu există. Doriți să fie creat folderul?

; *** "Select Components" wizard page
WizardSelectComponents=Selectarea componentelor
SelectComponentsDesc=Ce componente doriți să fie instalate?
SelectComponentsLabel2=Selectați componentele pe care doriți să le instalați; debifați componentele pe care nu doriți să le instalați. Faceți clic pe Următorul când sunteți gata să continuați.
; don't translate 'Full' as 'Normal' or 'Default'
FullInstallation=Instalare completă
; don't translate 'Compact' as 'Minimal' or 'Default'
CompactInstallation=Instalare compactă
CustomInstallation=Instalare particularizată
NoUninstallWarningTitle=Componentele există
NoUninstallWarning=Programul de instalare a detectat că următoarele componente sunt deja instalate pe computerul dvs.:%n%n%1%n%nDeselectarea acestor componente nu le va dezinstala.%n%nDoriți să continuați oricum?
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=Selecția curentă necesită cel puțin [gb] GB de spațiu pe disc.
ComponentsDiskSpaceMBLabel=Selecția curentă necesită cel puțin [mb] MB de spațiu pe disc.

; *** "Select Additional Tasks" wizard page
WizardSelectTasks=Selectarea activităților suplimentare
SelectTasksDesc=Ce activități suplimentare doriți să fie efectuate?
SelectTasksLabel2=Selectați activitățile suplimentare pe care programul de instalare să le efectueze în timp ce instalează [name], apoi faceți clic pe Următorul.

; *** "Select Start Menu Folder" wizard page
WizardSelectProgramGroup=Selectarea folderului din meniul Start
SelectStartMenuFolderDesc=Unde doriți ca programul de instalare să plaseze comenzile rapide ale programului?
SelectStartMenuFolderLabel3=Programul de instalare va crea comenzile rapide ale programului în următorul folder din meniul Start.
SelectStartMenuFolderBrowseLabel=Pentru a continua, faceți clic pe Următorul. Dacă doriți să selectați alt folder, faceți clic pe Răsfoire.
MustEnterGroupName=Trebuie să introduceți un nume de folder.
GroupNameTooLong=Numele folderului sau calea este prea lungă.
InvalidGroupName=Numele folderului nu este valid.
BadGroupName=Numele folderului nu poate include niciunul dintre următoarele caractere:%n%n%1
NoProgramGroupCheck2=&Nu se creează un folder în meniul Start

; *** "Ready to Install" wizard page
WizardReady=Gata de instalare
ReadyLabel1=Programul de instalare este acum gata să înceapă instalarea [name] pe computerul dvs.
ReadyLabel2a=Faceți clic pe Instalare pentru a continua instalarea sau pe Înapoi dacă doriți să revedeți ori să modificați setările.
ReadyLabel2b=Faceți clic pe Instalare pentru a continua instalarea.
ReadyMemoUserInfo=Informații despre utilizator:
ReadyMemoDir=Locația de destinație:
ReadyMemoType=Tipul instalării:
ReadyMemoComponents=Componente selectate:
ReadyMemoGroup=Folderul din meniul Start:
ReadyMemoTasks=Activități suplimentare:

; *** TDownloadWizardPage wizard page and DownloadTemporaryFile
DownloadingLabel2=Se descarcă fișierele...
ButtonStopDownload=&Oprire descărcare
StopDownload=Sigur doriți să opriți descărcarea?
ErrorDownloadAborted=Descărcare abandonată
ErrorDownloadFailed=Descărcarea nu a reușit: %1 %2
ErrorDownloadSizeFailed=Obținerea dimensiunii nu a reușit: %1 %2
ErrorProgress=Progres nevalid: %1 din %2
ErrorFileSize=Dimensiune de fișier nevalidă: se aștepta %1, s-a găsit %2

; *** TExtractionWizardPage wizard page and ExtractArchive
ExtractingLabel=Se extrag fișierele...
ButtonStopExtraction=&Oprire extragere
StopExtraction=Sigur doriți să opriți extragerea?
ErrorExtractionAborted=Extragere abandonată
ErrorExtractionFailed=Extragerea nu a reușit: %1

; *** Archive extraction failure details
ArchiveIncorrectPassword=Parola este incorectă
ArchiveIsCorrupted=Arhiva este deteriorată
ArchiveUnsupportedFormat=Formatul arhivei nu este acceptat

; *** "Preparing to Install" wizard page
WizardPreparing=Pregătirea instalării
PreparingDesc=Programul de instalare se pregătește să instaleze [name] pe computerul dvs.
PreviousInstallNotCompleted=Instalarea/eliminarea unui program anterior nu a fost finalizată. Va trebui să reporniți computerul pentru a finaliza acea instalare.%n%nDupă repornirea computerului, rulați din nou programul de instalare pentru a finaliza instalarea [name].
CannotContinue=Programul de instalare nu poate continua. Faceți clic pe Anulare pentru a ieși.
ApplicationsFound=Următoarele aplicații folosesc fișiere care trebuie actualizate de programul de instalare. Se recomandă să permiteți programului de instalare să închidă automat aceste aplicații.
ApplicationsFound2=Următoarele aplicații folosesc fișiere care trebuie actualizate de programul de instalare. Se recomandă să permiteți programului de instalare să închidă automat aceste aplicații. După finalizarea instalării, programul de instalare va încerca să repornească aplicațiile.
CloseApplications=Închideți &automat aplicațiile
DontCloseApplications=&Nu închideți aplicațiile
ErrorCloseApplications=Programul de instalare nu a putut închide automat toate aplicațiile. Înainte de a continua, se recomandă să închideți toate aplicațiile care folosesc fișiere ce trebuie actualizate de programul de instalare.
PrepareToInstallNeedsRestart=Programul de instalare trebuie să repornească computerul. După repornirea computerului, rulați din nou programul de instalare pentru a finaliza instalarea [name].%n%nDoriți să reporniți acum?

; *** "Installing" wizard page
WizardInstalling=Instalare în curs
InstallingLabel=Așteptați ca programul de instalare să instaleze [name] pe computerul dvs.

; *** "Setup Completed" wizard page
FinishedHeadingLabel=Finalizarea Expertului de instalare [name]
FinishedLabelNoIcons=Programul de instalare a terminat de instalat [name] pe computerul dvs.
FinishedLabel=Programul de instalare a terminat de instalat [name] pe computerul dvs. Aplicația poate fi lansată prin selectarea comenzilor rapide instalate.
ClickFinish=Faceți clic pe Finalizare pentru a ieși din programul de instalare.
FinishedRestartLabel=Pentru a finaliza instalarea [name], programul de instalare trebuie să repornească computerul. Doriți să reporniți acum?
FinishedRestartMessage=Pentru a finaliza instalarea [name], programul de instalare trebuie să repornească computerul.%n%nDoriți să reporniți acum?
ShowReadmeCheck=Da, doresc să văd fișierul README
YesRadio=&Da, repornesc computerul acum
NoRadio=&Nu, voi reporni computerul mai târziu
; used for example as 'Run MyProg.exe'
RunEntryExec=Rulare %1
; used for example as 'View Readme.txt'
RunEntryShellExec=Vizualizare %1

; *** "Setup Needs the Next Disk" stuff
ChangeDiskTitle=Programul de instalare are nevoie de discul următor
SelectDiskLabel2=Introduceți discul %1 și faceți clic pe OK.%n%nDacă fișierele de pe acest disc se găsesc în alt folder decât cel afișat mai jos, introduceți calea corectă sau faceți clic pe Răsfoire.
PathLabel=&Cale:
FileNotInDir2=Fișierul „%1” nu a putut fi găsit în „%2”. Introduceți discul corect sau selectați alt folder.
SelectDirectoryLabel=Specificați locația discului următor.

; *** Installation phase messages
SetupAborted=Instalarea nu a fost finalizată.%n%nCorectați problema și rulați din nou programul de instalare.
AbortRetryIgnoreSelectAction=Selectați acțiunea
AbortRetryIgnoreRetry=Încercați &din nou
AbortRetryIgnoreIgnore=&Ignorați eroarea și continuați
AbortRetryIgnoreCancel=Anulați instalarea
RetryCancelSelectAction=Selectați acțiunea
RetryCancelRetry=Încercați &din nou
RetryCancelCancel=Anulare

; *** Installation status messages
StatusClosingApplications=Se închid aplicațiile...
StatusCreateDirs=Se creează directoarele...
StatusExtractFiles=Se extrag fișierele...
StatusDownloadFiles=Se descarcă fișierele...
StatusCreateIcons=Se creează comenzile rapide...
StatusCreateIniEntries=Se creează intrările INI...
StatusCreateRegistryEntries=Se creează intrările de registry...
StatusRegisterFiles=Se înregistrează fișierele...
StatusSavingUninstall=Se salvează informațiile de dezinstalare...
StatusRunProgram=Se finalizează instalarea...
StatusRestartingApplications=Se repornesc aplicațiile...
StatusRollback=Se anulează modificările...

; *** Misc. errors
ErrorInternal2=Eroare internă: %1
ErrorFunctionFailedNoCode=%1 nu a reușit
ErrorFunctionFailed=%1 nu a reușit; cod %2
ErrorFunctionFailedWithMessage=%1 nu a reușit; cod %2.%n%3
ErrorExecutingProgram=Nu se poate executa fișierul:%n%1

; *** Registry errors
ErrorRegOpenKey=Eroare la deschiderea cheii de registry:%n%1\%2
ErrorRegCreateKey=Eroare la crearea cheii de registry:%n%1\%2
ErrorRegWriteKey=Eroare la scrierea în cheia de registry:%n%1\%2

; *** INI errors
ErrorIniEntry=Eroare la crearea intrării INI în fișierul „%1”.

; *** File copying errors
FileAbortRetryIgnoreSkipNotRecommended=&Omiteți acest fișier (nerecomandat)
FileAbortRetryIgnoreIgnoreNotRecommended=&Ignorați eroarea și continuați (nerecomandat)
SourceIsCorrupted=Fișierul sursă este deteriorat
SourceDoesntExist=Fișierul sursă „%1” nu există
SourceVerificationFailed=Verificarea fișierului sursă nu a reușit: %1
VerificationSignatureDoesntExist=Fișierul de semnătură „%1” nu există
VerificationSignatureInvalid=Fișierul de semnătură „%1” nu este valid
VerificationKeyNotFound=Fișierul de semnătură „%1” folosește o cheie necunoscută
VerificationFileNameIncorrect=Numele fișierului este incorect
VerificationFileTagIncorrect=Eticheta fișierului este incorectă
VerificationFileSizeIncorrect=Dimensiunea fișierului este incorectă
VerificationFileHashIncorrect=Codul hash al fișierului este incorect
ExistingFileReadOnly2=Fișierul existent nu a putut fi înlocuit, deoarece este marcat doar în citire.
ExistingFileReadOnlyRetry=&Eliminați atributul doar în citire și încercați din nou
ExistingFileReadOnlyKeepExisting=&Păstrați fișierul existent
ErrorReadingExistingDest=A apărut o eroare la încercarea de a citi fișierul existent:
FileExistsSelectAction=Selectați acțiunea
FileExists2=Fișierul există deja.
FileExistsOverwriteExisting=&Suprascrieți fișierul existent
FileExistsKeepExisting=&Păstrați fișierul existent
FileExistsOverwriteOrKeepAll=&Aplicați această acțiune la următoarele conflicte
ExistingFileNewerSelectAction=Selectați acțiunea
ExistingFileNewer2=Fișierul existent este mai nou decât cel pe care încearcă să îl instaleze programul de instalare.
ExistingFileNewerOverwriteExisting=&Suprascrieți fișierul existent
ExistingFileNewerKeepExisting=&Păstrați fișierul existent (recomandat)
ExistingFileNewerOverwriteOrKeepAll=&Aplicați această acțiune la următoarele conflicte
ErrorChangingAttr=A apărut o eroare la încercarea de a modifica atributele fișierului existent:
ErrorCreatingTemp=A apărut o eroare la încercarea de a crea un fișier în directorul de destinație:
ErrorReadingSource=A apărut o eroare la încercarea de a citi fișierul sursă:
ErrorCopying=A apărut o eroare la încercarea de a copia un fișier:
ErrorDownloading=A apărut o eroare la încercarea de a descărca un fișier:
ErrorExtracting=A apărut o eroare la încercarea de a extrage o arhivă:
ErrorReplacingExistingFile=A apărut o eroare la încercarea de a înlocui fișierul existent:
; 'RestartReplace' is an internal name, you may keep it as is
ErrorRestartReplace=RestartReplace nu a reușit:
ErrorRenamingTemp=A apărut o eroare la încercarea de a redenumi un fișier în directorul de destinație:
ErrorRegisterServer=Nu se poate înregistra fișierul DLL/OCX: %1
ErrorRegSvr32Failed=RegSvr32 nu a reușit; cod de ieșire %1
ErrorRegisterTypeLib=Nu se poate înregistra biblioteca de tipuri: %1

; *** Uninstall display name markings
; used for example as 'My Program (32-bit)'
UninstallDisplayNameMark=%1 (%2)
; used for example as 'My Program (32-bit, All users)'
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32 de biți
UninstallDisplayNameMark64Bit=64 de biți
UninstallDisplayNameMarkAllUsers=Toți utilizatorii
UninstallDisplayNameMarkCurrentUser=Utilizatorul curent

; *** Post-installation errors
ErrorOpeningReadme=A apărut o eroare la încercarea de a deschide fișierul README.
ErrorRestartingComputer=Programul de instalare nu a putut reporni computerul. Faceți acest lucru manual.

; *** Uninstaller messages
UninstallNotFound=Fișierul „%1” nu există. Nu se poate dezinstala.
UninstallOpenError=Fișierul „%1” nu a putut fi deschis. Nu se poate dezinstala
UninstallUnsupportedVer=Fișierul jurnal de dezinstalare „%1” are un format nerecunoscut de această versiune a programului de dezinstalare. Nu se poate dezinstala
UninstallUnknownEntry=S-a întâlnit o intrare necunoscută (%1) în jurnalul de dezinstalare
ConfirmUninstall=Sigur doriți să eliminați complet %1 și toate componentele sale?
UninstallOnlyOnWin64=Această instalare poate fi dezinstalată doar pe Windows pe 64 de biți.
OnlyAdminCanUninstall=Această instalare poate fi dezinstalată doar de un utilizator cu privilegii administrative.
UninstallStatusLabel=Așteptați ca %1 să fie eliminat de pe computerul dvs.
UninstalledAll=%1 a fost eliminat cu succes de pe computerul dvs.
UninstalledMost=Dezinstalarea %1 a fost finalizată.%n%nUnele elemente nu au putut fi eliminate. Acestea pot fi eliminate manual.
UninstalledAndNeedsRestart=Pentru a finaliza dezinstalarea %1, computerul trebuie repornit.%n%nDoriți să reporniți acum?
UninstallDataCorrupted=Fișierul „%1” este deteriorat. Nu se poate dezinstala

; *** Uninstallation phase messages
ConfirmDeleteSharedFileTitle=Eliminați fișierul partajat?
ConfirmDeleteSharedFile2=Sistemul indică faptul că următorul fișier partajat nu mai este folosit de niciun program. Doriți ca programul de dezinstalare să elimine acest fișier partajat?%n%nDacă există programe care încă folosesc acest fișier și el este eliminat, este posibil ca acele programe să nu funcționeze corect. Dacă nu sunteți sigur, alegeți Nu. Păstrarea fișierului în sistem nu va cauza nicio problemă.
SharedFileNameLabel=Nume fișier:
SharedFileLocationLabel=Locație:
WizardUninstalling=Starea dezinstalării
StatusUninstalling=Se dezinstalează %1...

; *** Shutdown block reasons
ShutdownBlockReasonInstallingApp=Se instalează %1.
ShutdownBlockReasonUninstallingApp=Se dezinstalează %1.

; The custom messages below aren't used by Setup itself, but if you make
; use of them in your scripts, you'll want to translate them.

[CustomMessages]

NameAndVersion=%1 versiunea %2
AdditionalIcons=Comenzi rapide suplimentare:
CreateDesktopIcon=Creare comandă rapidă pe &desktop
CreateQuickLaunchIcon=Creare comandă rapidă în bara &Lansare rapidă
ProgramOnTheWeb=%1 pe web
UninstallProgram=Dezinstalare %1
LaunchProgram=Lansare %1
AssocFileExtension=&Asociere %1 cu extensia de fișier %2
AssocingFileExtension=Se asociază %1 cu extensia de fișier %2...
AutoStartProgramGroupDescription=Pornire:
AutoStartProgram=Pornire automată %1
AddonHostProgramNotFound=%1 nu a putut fi găsit în folderul selectat.%n%nDoriți să continuați oricum?
