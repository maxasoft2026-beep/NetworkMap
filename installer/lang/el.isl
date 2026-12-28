; *** Inno Setup version 6.5.0+ Greek messages ***
;
; To download user-contributed translations of this file, go to:
;   https://jrsoftware.org/files/istrans/

[LangOptions]
; The following three entries are very important. Be sure to read and
; understand the '[LangOptions] section' topic in the help file.
LanguageName=Ελληνικά
LanguageID=$0408
; LanguageCodePage should always be set if possible, even if this file is Unicode
LanguageCodePage=1253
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
SetupAppTitle=Εγκατάσταση
SetupWindowTitle=Εγκατάσταση - %1
UninstallAppTitle=Απεγκατάσταση
UninstallAppFullTitle=Απεγκατάσταση - %1

; *** Misc. common
InformationTitle=Πληροφορίες
ConfirmTitle=Επιβεβαίωση
ErrorTitle=Σφάλμα

; *** SetupLdr messages
SetupLdrStartupMessage=Θα γίνει εγκατάσταση του %1. Θέλετε να συνεχίσετε;
LdrCannotCreateTemp=Δεν είναι δυνατή η δημιουργία προσωρινού αρχείου. Η εγκατάσταση ματαιώθηκε
LdrCannotExecTemp=Δεν είναι δυνατή η εκτέλεση αρχείου στον προσωρινό κατάλογο. Η εγκατάσταση ματαιώθηκε
HelpTextNote=

; *** Startup error messages
LastErrorMessage=%1.%n%nΣφάλμα %2: %3
SetupFileMissing=Το αρχείο %1 λείπει από τον κατάλογο εγκατάστασης. Διορθώστε το πρόβλημα ή αποκτήστε νέο αντίγραφο του προγράμματος.
SetupFileCorrupt=Τα αρχεία εγκατάστασης είναι κατεστραμμένα. Αποκτήστε νέο αντίγραφο του προγράμματος.
SetupFileCorruptOrWrongVer=Τα αρχεία εγκατάστασης είναι κατεστραμμένα ή δεν είναι συμβατά με αυτή την έκδοση του προγράμματος εγκατάστασης. Διορθώστε το πρόβλημα ή αποκτήστε νέο αντίγραφο του προγράμματος.
InvalidParameter=Δόθηκε μη έγκυρη παράμετρος στη γραμμή εντολών:%n%n%1
SetupAlreadyRunning=Το πρόγραμμα εγκατάστασης εκτελείται ήδη.
WindowsVersionNotSupported=Αυτό το πρόγραμμα δεν υποστηρίζει την έκδοση των Windows που εκτελείται στον υπολογιστή σας.
WindowsServicePackRequired=Αυτό το πρόγραμμα απαιτεί %1 Service Pack %2 ή νεότερο.
NotOnThisPlatform=Αυτό το πρόγραμμα δεν εκτελείται σε %1.
OnlyOnThisPlatform=Αυτό το πρόγραμμα πρέπει να εκτελείται σε %1.
OnlyOnTheseArchitectures=Αυτό το πρόγραμμα μπορεί να εγκατασταθεί μόνο σε εκδόσεις των Windows που έχουν σχεδιαστεί για τις εξής αρχιτεκτονικές επεξεργαστή:%n%n%1
WinVersionTooLowError=Αυτό το πρόγραμμα απαιτεί %1 έκδοση %2 ή νεότερη.
WinVersionTooHighError=Αυτό το πρόγραμμα δεν μπορεί να εγκατασταθεί σε %1 έκδοση %2 ή νεότερη.
AdminPrivilegesRequired=Πρέπει να είστε συνδεδεμένοι ως διαχειριστής κατά την εγκατάσταση αυτού του προγράμματος.
; 'Power Users group' is an outdated term but should still be translated, not dropped or modernized
PowerUserPrivilegesRequired=Πρέπει να είστε συνδεδεμένοι ως διαχειριστής ή ως μέλος της ομάδας Power Users κατά την εγκατάσταση αυτού του προγράμματος.
; 'instance' may also be translated as 'copy'
SetupAppRunningError=Το πρόγραμμα εγκατάστασης εντόπισε ότι το %1 εκτελείται αυτή τη στιγμή.%n%nΚλείστε τώρα όλα τα αντίγραφά του που εκτελούνται και πατήστε «OK» για να συνεχίσετε ή «Άκυρο» για έξοδο.
UninstallAppRunningError=Το πρόγραμμα απεγκατάστασης εντόπισε ότι το %1 εκτελείται αυτή τη στιγμή.%n%nΚλείστε τώρα όλα τα αντίγραφά του που εκτελούνται και πατήστε «OK» για να συνεχίσετε ή «Άκυρο» για έξοδο.

; *** Startup questions
PrivilegesRequiredOverrideTitle=Επιλογή τρόπου εγκατάστασης
PrivilegesRequiredOverrideInstruction=Επιλέξτε τρόπο εγκατάστασης
PrivilegesRequiredOverrideText1=Το %1 μπορεί να εγκατασταθεί για όλους τους χρήστες (απαιτεί δικαιώματα διαχειριστή) ή μόνο για εσάς.
PrivilegesRequiredOverrideText2=Το %1 μπορεί να εγκατασταθεί μόνο για εσάς ή για όλους τους χρήστες (απαιτεί δικαιώματα διαχειριστή).
PrivilegesRequiredOverrideAllUsers=Εγκατάσταση για &όλους τους χρήστες
PrivilegesRequiredOverrideAllUsersRecommended=Εγκατάσταση για &όλους τους χρήστες (συνιστάται)
PrivilegesRequiredOverrideCurrentUser=Εγκατάσταση &μόνο για εμένα
PrivilegesRequiredOverrideCurrentUserRecommended=Εγκατάσταση &μόνο για εμένα (συνιστάται)

; *** Misc. errors
ErrorCreatingDir=Το πρόγραμμα εγκατάστασης δεν μπόρεσε να δημιουργήσει τον κατάλογο «%1»
ErrorTooManyFilesInDir=Δεν είναι δυνατή η δημιουργία αρχείου στον κατάλογο «%1», επειδή περιέχει πάρα πολλά αρχεία

; *** Setup common messages
ExitSetupTitle=Έξοδος από την εγκατάσταση
ExitSetupMessage=Η εγκατάσταση δεν έχει ολοκληρωθεί. Αν κάνετε έξοδο τώρα, το πρόγραμμα δεν θα εγκατασταθεί.%n%nΜπορείτε να εκτελέσετε ξανά το πρόγραμμα εγκατάστασης κάποια άλλη στιγμή για να ολοκληρώσετε την εγκατάσταση.%n%nΈξοδος από την εγκατάσταση;
AboutSetupMenuItem=&Πληροφορίες για το πρόγραμμα εγκατάστασης...
AboutSetupTitle=Πληροφορίες για το πρόγραμμα εγκατάστασης
AboutSetupMessage=%1 %2%n%3%n%nΑρχική σελίδα του %1:%n%4
AboutSetupNote=
TranslatorNote=

; *** Buttons
ButtonBack=< &Πίσω
ButtonNext=&Επόμενο >
ButtonInstall=Ε&γκατάσταση
ButtonOK=OK
ButtonCancel=Άκυρο
ButtonYes=&Ναι
ButtonYesToAll=Ναι σε &όλα
ButtonNo=Ό&χι
ButtonNoToAll=Όχι &σε όλα
ButtonFinish=&Τέλος
ButtonBrowse=&Αναζήτηση...
ButtonWizardBrowse=Αναζή&τηση...
ButtonNewFolder=&Δημιουργία νέου φακέλου

; *** "Select Language" dialog messages
SelectLanguageTitle=Επιλογή γλώσσας εγκατάστασης
SelectLanguageLabel=Επιλέξτε τη γλώσσα που θα χρησιμοποιηθεί κατά την εγκατάσταση.

; *** Common wizard text
ClickNext=Πατήστε «Επόμενο» για να συνεχίσετε ή «Άκυρο» για έξοδο από την εγκατάσταση.
BeveledLabel=
BrowseDialogTitle=Αναζήτηση φακέλου
BrowseDialogLabel=Επιλέξτε έναν φάκελο από την παρακάτω λίστα και πατήστε «OK».
NewFolderName=Νέος φάκελος

; *** "Welcome" wizard page
WelcomeLabel1=Καλώς ορίσατε στον Οδηγό εγκατάστασης του [name]
WelcomeLabel2=Θα γίνει εγκατάσταση του [name/ver] στον υπολογιστή σας.%n%nΣυνιστάται να κλείσετε όλες τις άλλες εφαρμογές πριν συνεχίσετε.

; *** "Password" wizard page
WizardPassword=Κωδικός πρόσβασης
PasswordLabel1=Αυτή η εγκατάσταση προστατεύεται με κωδικό πρόσβασης.
PasswordLabel3=Δώστε τον κωδικό πρόσβασης και πατήστε «Επόμενο» για να συνεχίσετε. Στους κωδικούς πρόσβασης γίνεται διάκριση πεζών-κεφαλαίων.
PasswordEditLabel=&Κωδικός πρόσβασης:
IncorrectPassword=Ο κωδικός πρόσβασης που δώσατε δεν είναι σωστός. Δοκιμάστε ξανά.

; *** "License Agreement" wizard page
WizardLicense=Άδεια χρήσης
LicenseLabel=Διαβάστε τις παρακάτω σημαντικές πληροφορίες πριν συνεχίσετε.
LicenseLabel3=Διαβάστε την παρακάτω άδεια χρήσης. Πρέπει να αποδεχτείτε τους όρους της πριν συνεχίσετε με την εγκατάσταση.
LicenseAccepted=&Αποδέχομαι την άδεια χρήσης
LicenseNotAccepted=&Δεν αποδέχομαι την άδεια χρήσης

; *** "Information" wizard pages
WizardInfoBefore=Πληροφορίες
InfoBeforeLabel=Διαβάστε τις παρακάτω σημαντικές πληροφορίες πριν συνεχίσετε.
InfoBeforeClickLabel=Όταν είστε έτοιμοι να συνεχίσετε με την εγκατάσταση, πατήστε «Επόμενο».
WizardInfoAfter=Πληροφορίες
InfoAfterLabel=Διαβάστε τις παρακάτω σημαντικές πληροφορίες πριν συνεχίσετε.
InfoAfterClickLabel=Όταν είστε έτοιμοι να συνεχίσετε με την εγκατάσταση, πατήστε «Επόμενο».

; *** "User Information" wizard page
WizardUserInfo=Στοιχεία χρήστη
UserInfoDesc=Εισαγάγετε τα στοιχεία σας.
UserInfoName=Όνομα &χρήστη:
UserInfoOrg=&Οργανισμός:
UserInfoSerial=&Σειριακός αριθμός:
UserInfoNameRequired=Πρέπει να εισαγάγετε ένα όνομα.

; *** "Select Destination Location" wizard page
WizardSelectDir=Επιλογή θέσης προορισμού
SelectDirDesc=Πού θέλετε να εγκατασταθεί το [name];
SelectDirLabel3=Το πρόγραμμα εγκατάστασης θα εγκαταστήσει το [name] στον παρακάτω φάκελο.
SelectDirBrowseLabel=Για να συνεχίσετε, πατήστε «Επόμενο». Αν θέλετε να επιλέξετε άλλον φάκελο, πατήστε «Αναζήτηση».
DiskSpaceGBLabel=Απαιτούνται τουλάχιστον [gb] GB ελεύθερου χώρου στον δίσκο.
DiskSpaceMBLabel=Απαιτούνται τουλάχιστον [mb] MB ελεύθερου χώρου στον δίσκο.
CannotInstallToNetworkDrive=Δεν είναι δυνατή η εγκατάσταση σε μονάδα δικτύου.
CannotInstallToUNCPath=Δεν είναι δυνατή η εγκατάσταση σε διαδρομή UNC.
InvalidPath=Πρέπει να εισαγάγετε πλήρη διαδρομή με γράμμα μονάδας δίσκου· για παράδειγμα:%n%nC:\App%n%nή διαδρομή UNC της μορφής:%n%n\\server\share
InvalidDrive=Η μονάδα δίσκου ή ο κοινόχρηστος πόρος UNC που επιλέξατε δεν υπάρχει ή δεν είναι προσβάσιμος. Επιλέξτε κάτι άλλο.
DiskSpaceWarningTitle=Ο χώρος στον δίσκο δεν επαρκεί
DiskSpaceWarning=Η εγκατάσταση απαιτεί τουλάχιστον %1 KB ελεύθερου χώρου, αλλά η επιλεγμένη μονάδα δίσκου διαθέτει μόνο %2 KB.%n%nΘέλετε να συνεχίσετε ούτως ή άλλως;
DirNameTooLong=Το όνομα ή η διαδρομή του φακέλου είναι πολύ μεγάλη.
InvalidDirName=Το όνομα του φακέλου δεν είναι έγκυρο.
BadDirName32=Τα ονόματα φακέλων δεν μπορούν να περιέχουν κανέναν από τους παρακάτω χαρακτήρες:%n%n%1
DirExistsTitle=Ο φάκελος υπάρχει
DirExists=Ο φάκελος:%n%n%1%n%nυπάρχει ήδη. Θέλετε να γίνει η εγκατάσταση σε αυτόν τον φάκελο ούτως ή άλλως;
DirDoesntExistTitle=Ο φάκελος δεν υπάρχει
DirDoesntExist=Ο φάκελος:%n%n%1%n%nδεν υπάρχει. Θέλετε να δημιουργηθεί;

; *** "Select Components" wizard page
WizardSelectComponents=Επιλογή στοιχείων
SelectComponentsDesc=Ποια στοιχεία θέλετε να εγκατασταθούν;
SelectComponentsLabel2=Επιλέξτε τα στοιχεία που θέλετε να εγκαταστήσετε και καταργήστε την επιλογή όσων δεν θέλετε να εγκαταστήσετε. Πατήστε «Επόμενο» όταν είστε έτοιμοι να συνεχίσετε.
; don't translate 'Full' as 'Normal' or 'Default'
FullInstallation=Πλήρης εγκατάσταση
; don't translate 'Compact' as 'Minimal' or 'Default'
CompactInstallation=Συμπαγής εγκατάσταση
CustomInstallation=Προσαρμοσμένη εγκατάσταση
NoUninstallWarningTitle=Υπάρχουν ήδη στοιχεία
NoUninstallWarning=Το πρόγραμμα εγκατάστασης εντόπισε ότι τα παρακάτω στοιχεία είναι ήδη εγκατεστημένα στον υπολογιστή σας:%n%n%1%n%nΗ κατάργηση της επιλογής τους δεν θα τα απεγκαταστήσει.%n%nΘέλετε να συνεχίσετε ούτως ή άλλως;
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=Η τρέχουσα επιλογή απαιτεί τουλάχιστον [gb] GB χώρου στον δίσκο.
ComponentsDiskSpaceMBLabel=Η τρέχουσα επιλογή απαιτεί τουλάχιστον [mb] MB χώρου στον δίσκο.

; *** "Select Additional Tasks" wizard page
WizardSelectTasks=Επιλογή πρόσθετων εργασιών
SelectTasksDesc=Ποιες πρόσθετες εργασίες θέλετε να εκτελεστούν;
SelectTasksLabel2=Επιλέξτε τις πρόσθετες εργασίες που θέλετε να εκτελέσει το πρόγραμμα εγκατάστασης κατά την εγκατάσταση του [name] και πατήστε «Επόμενο».

; *** "Select Start Menu Folder" wizard page
WizardSelectProgramGroup=Επιλογή φακέλου στο μενού Έναρξη
SelectStartMenuFolderDesc=Πού θέλετε να τοποθετηθούν οι συντομεύσεις του προγράμματος;
SelectStartMenuFolderLabel3=Το πρόγραμμα εγκατάστασης θα δημιουργήσει τις συντομεύσεις του προγράμματος στον παρακάτω φάκελο του μενού Έναρξη.
SelectStartMenuFolderBrowseLabel=Για να συνεχίσετε, πατήστε «Επόμενο». Αν θέλετε να επιλέξετε άλλον φάκελο, πατήστε «Αναζήτηση».
MustEnterGroupName=Πρέπει να εισαγάγετε όνομα φακέλου.
GroupNameTooLong=Το όνομα ή η διαδρομή του φακέλου είναι πολύ μεγάλη.
InvalidGroupName=Το όνομα του φακέλου δεν είναι έγκυρο.
BadGroupName=Το όνομα του φακέλου δεν μπορεί να περιέχει κανέναν από τους παρακάτω χαρακτήρες:%n%n%1
NoProgramGroupCheck2=&Να μη δημιουργηθεί φάκελος στο μενού Έναρξη

; *** "Ready to Install" wizard page
WizardReady=Έτοιμο για εγκατάσταση
ReadyLabel1=Το πρόγραμμα εγκατάστασης είναι τώρα έτοιμο να ξεκινήσει την εγκατάσταση του [name] στον υπολογιστή σας.
ReadyLabel2a=Πατήστε «Εγκατάσταση» για να συνεχίσετε με την εγκατάσταση ή «Πίσω» αν θέλετε να ελέγξετε ή να αλλάξετε κάποιες ρυθμίσεις.
ReadyLabel2b=Πατήστε «Εγκατάσταση» για να συνεχίσετε με την εγκατάσταση.
ReadyMemoUserInfo=Στοιχεία χρήστη:
ReadyMemoDir=Θέση προορισμού:
ReadyMemoType=Τύπος εγκατάστασης:
ReadyMemoComponents=Επιλεγμένα στοιχεία:
ReadyMemoGroup=Φάκελος στο μενού Έναρξη:
ReadyMemoTasks=Πρόσθετες εργασίες:

; *** TDownloadWizardPage wizard page and DownloadTemporaryFile
DownloadingLabel2=Λήψη αρχείων...
ButtonStopDownload=&Διακοπή λήψης
StopDownload=Θέλετε σίγουρα να διακόψετε τη λήψη;
ErrorDownloadAborted=Η λήψη ματαιώθηκε
ErrorDownloadFailed=Η λήψη απέτυχε: %1 %2
ErrorDownloadSizeFailed=Η ανάκτηση του μεγέθους απέτυχε: %1 %2
ErrorProgress=Μη έγκυρη πρόοδος: %1 από %2
ErrorFileSize=Μη έγκυρο μέγεθος αρχείου: αναμενόταν %1, βρέθηκε %2

; *** TExtractionWizardPage wizard page and ExtractArchive
ExtractingLabel=Εξαγωγή αρχείων...
ButtonStopExtraction=&Διακοπή εξαγωγής
StopExtraction=Θέλετε σίγουρα να διακόψετε την εξαγωγή;
ErrorExtractionAborted=Η εξαγωγή ματαιώθηκε
ErrorExtractionFailed=Η εξαγωγή απέτυχε: %1

; *** Archive extraction failure details
ArchiveIncorrectPassword=Ο κωδικός πρόσβασης δεν είναι σωστός
ArchiveIsCorrupted=Το συμπιεσμένο αρχείο είναι κατεστραμμένο
ArchiveUnsupportedFormat=Η μορφή του συμπιεσμένου αρχείου δεν υποστηρίζεται

; *** "Preparing to Install" wizard page
WizardPreparing=Προετοιμασία εγκατάστασης
PreparingDesc=Το πρόγραμμα εγκατάστασης προετοιμάζεται να εγκαταστήσει το [name] στον υπολογιστή σας.
PreviousInstallNotCompleted=Η εγκατάσταση/κατάργηση ενός προηγούμενου προγράμματος δεν ολοκληρώθηκε. Θα χρειαστεί να επανεκκινήσετε τον υπολογιστή σας για να ολοκληρωθεί εκείνη η εγκατάσταση.%n%nΜετά την επανεκκίνηση του υπολογιστή, εκτελέστε ξανά το πρόγραμμα εγκατάστασης για να ολοκληρώσετε την εγκατάσταση του [name].
CannotContinue=Η εγκατάσταση δεν μπορεί να συνεχιστεί. Πατήστε «Άκυρο» για έξοδο.
ApplicationsFound=Οι παρακάτω εφαρμογές χρησιμοποιούν αρχεία που πρέπει να ενημερωθούν από το πρόγραμμα εγκατάστασης. Συνιστάται να επιτρέψετε στο πρόγραμμα εγκατάστασης να κλείσει αυτόματα αυτές τις εφαρμογές.
ApplicationsFound2=Οι παρακάτω εφαρμογές χρησιμοποιούν αρχεία που πρέπει να ενημερωθούν από το πρόγραμμα εγκατάστασης. Συνιστάται να επιτρέψετε στο πρόγραμμα εγκατάστασης να κλείσει αυτόματα αυτές τις εφαρμογές. Μετά την ολοκλήρωση της εγκατάστασης, το πρόγραμμα εγκατάστασης θα προσπαθήσει να επανεκκινήσει τις εφαρμογές.
CloseApplications=&Αυτόματο κλείσιμο των εφαρμογών
DontCloseApplications=&Να μην κλείσουν οι εφαρμογές
ErrorCloseApplications=Το πρόγραμμα εγκατάστασης δεν μπόρεσε να κλείσει αυτόματα όλες τις εφαρμογές. Πριν συνεχίσετε, συνιστάται να κλείσετε όλες τις εφαρμογές που χρησιμοποιούν αρχεία τα οποία πρέπει να ενημερωθούν από το πρόγραμμα εγκατάστασης.
PrepareToInstallNeedsRestart=Το πρόγραμμα εγκατάστασης πρέπει να επανεκκινήσει τον υπολογιστή σας. Μετά την επανεκκίνηση του υπολογιστή, εκτελέστε ξανά το πρόγραμμα εγκατάστασης για να ολοκληρώσετε την εγκατάσταση του [name].%n%nΘέλετε να γίνει επανεκκίνηση τώρα;

; *** "Installing" wizard page
WizardInstalling=Εγκατάσταση σε εξέλιξη
InstallingLabel=Περιμένετε όσο το πρόγραμμα εγκατάστασης εγκαθιστά το [name] στον υπολογιστή σας.

; *** "Setup Completed" wizard page
FinishedHeadingLabel=Ολοκλήρωση του Οδηγού εγκατάστασης του [name]
FinishedLabelNoIcons=Η εγκατάσταση του [name] στον υπολογιστή σας ολοκληρώθηκε.
FinishedLabel=Η εγκατάσταση του [name] στον υπολογιστή σας ολοκληρώθηκε. Μπορείτε να ξεκινήσετε την εφαρμογή επιλέγοντας τις εγκατεστημένες συντομεύσεις.
ClickFinish=Πατήστε «Τέλος» για έξοδο από την εγκατάσταση.
FinishedRestartLabel=Για να ολοκληρωθεί η εγκατάσταση του [name], πρέπει να γίνει επανεκκίνηση του υπολογιστή σας. Θέλετε να γίνει επανεκκίνηση τώρα;
FinishedRestartMessage=Για να ολοκληρωθεί η εγκατάσταση του [name], πρέπει να γίνει επανεκκίνηση του υπολογιστή σας.%n%nΘέλετε να γίνει επανεκκίνηση τώρα;
ShowReadmeCheck=Ναι, θέλω να δω το αρχείο README
YesRadio=&Ναι, να γίνει επανεκκίνηση του υπολογιστή τώρα
NoRadio=Ό&χι, θα επανεκκινήσω τον υπολογιστή αργότερα
; used for example as 'Run MyProg.exe'
RunEntryExec=Εκτέλεση του %1
; used for example as 'View Readme.txt'
RunEntryShellExec=Προβολή του %1

; *** "Setup Needs the Next Disk" stuff
ChangeDiskTitle=Απαιτείται ο επόμενος δίσκος
SelectDiskLabel2=Τοποθετήστε τον δίσκο %1 και πατήστε «OK».%n%nΑν τα αρχεία αυτού του δίσκου βρίσκονται σε φάκελο διαφορετικό από αυτόν που εμφανίζεται παρακάτω, εισαγάγετε τη σωστή διαδρομή ή πατήστε «Αναζήτηση».
PathLabel=&Διαδρομή:
FileNotInDir2=Το αρχείο «%1» δεν βρέθηκε στο «%2». Τοποθετήστε τον σωστό δίσκο ή επιλέξτε άλλον φάκελο.
SelectDirectoryLabel=Καθορίστε τη θέση του επόμενου δίσκου.

; *** Installation phase messages
SetupAborted=Η εγκατάσταση δεν ολοκληρώθηκε.%n%nΔιορθώστε το πρόβλημα και εκτελέστε ξανά το πρόγραμμα εγκατάστασης.
AbortRetryIgnoreSelectAction=Επιλέξτε ενέργεια
AbortRetryIgnoreRetry=&Δοκιμή ξανά
AbortRetryIgnoreIgnore=&Παράβλεψη του σφάλματος και συνέχεια
AbortRetryIgnoreCancel=Ακύρωση της εγκατάστασης
RetryCancelSelectAction=Επιλέξτε ενέργεια
RetryCancelRetry=&Δοκιμή ξανά
RetryCancelCancel=Άκυρο

; *** Installation status messages
StatusClosingApplications=Κλείσιμο εφαρμογών...
StatusCreateDirs=Δημιουργία καταλόγων...
StatusExtractFiles=Εξαγωγή αρχείων...
StatusDownloadFiles=Λήψη αρχείων...
StatusCreateIcons=Δημιουργία συντομεύσεων...
StatusCreateIniEntries=Δημιουργία καταχωρίσεων INI...
StatusCreateRegistryEntries=Δημιουργία καταχωρίσεων μητρώου...
StatusRegisterFiles=Καταχώριση αρχείων...
StatusSavingUninstall=Αποθήκευση πληροφοριών απεγκατάστασης...
StatusRunProgram=Ολοκλήρωση της εγκατάστασης...
StatusRestartingApplications=Επανεκκίνηση εφαρμογών...
StatusRollback=Αναίρεση αλλαγών...

; *** Misc. errors
ErrorInternal2=Εσωτερικό σφάλμα: %1
ErrorFunctionFailedNoCode=Αποτυχία: %1
ErrorFunctionFailed=Αποτυχία: %1· κωδικός %2
ErrorFunctionFailedWithMessage=Αποτυχία: %1· κωδικός %2.%n%3
ErrorExecutingProgram=Δεν είναι δυνατή η εκτέλεση του αρχείου:%n%1

; *** Registry errors
ErrorRegOpenKey=Σφάλμα κατά το άνοιγμα του κλειδιού μητρώου:%n%1\%2
ErrorRegCreateKey=Σφάλμα κατά τη δημιουργία του κλειδιού μητρώου:%n%1\%2
ErrorRegWriteKey=Σφάλμα κατά την εγγραφή στο κλειδί μητρώου:%n%1\%2

; *** INI errors
ErrorIniEntry=Σφάλμα κατά τη δημιουργία καταχώρισης INI στο αρχείο «%1».

; *** File copying errors
FileAbortRetryIgnoreSkipNotRecommended=&Παράλειψη αυτού του αρχείου (δεν συνιστάται)
FileAbortRetryIgnoreIgnoreNotRecommended=Παράβλεψη του &σφάλματος και συνέχεια (δεν συνιστάται)
SourceIsCorrupted=Το αρχείο προέλευσης είναι κατεστραμμένο
SourceDoesntExist=Το αρχείο προέλευσης «%1» δεν υπάρχει
SourceVerificationFailed=Η επαλήθευση του αρχείου προέλευσης απέτυχε: %1
VerificationSignatureDoesntExist=Το αρχείο υπογραφής «%1» δεν υπάρχει
VerificationSignatureInvalid=Το αρχείο υπογραφής «%1» δεν είναι έγκυρο
VerificationKeyNotFound=Το αρχείο υπογραφής «%1» χρησιμοποιεί άγνωστο κλειδί
VerificationFileNameIncorrect=Το όνομα του αρχείου δεν είναι σωστό
VerificationFileTagIncorrect=Η ετικέτα του αρχείου δεν είναι σωστή
VerificationFileSizeIncorrect=Το μέγεθος του αρχείου δεν είναι σωστό
VerificationFileHashIncorrect=Ο κατακερματισμός του αρχείου δεν είναι σωστός
ExistingFileReadOnly2=Δεν ήταν δυνατή η αντικατάσταση του υπάρχοντος αρχείου, επειδή έχει επισημανθεί ως μόνο για ανάγνωση.
ExistingFileReadOnlyRetry=&Κατάργηση του χαρακτηριστικού «μόνο για ανάγνωση» και δοκιμή ξανά
ExistingFileReadOnlyKeepExisting=&Διατήρηση του υπάρχοντος αρχείου
ErrorReadingExistingDest=Παρουσιάστηκε σφάλμα κατά την προσπάθεια ανάγνωσης του υπάρχοντος αρχείου:
FileExistsSelectAction=Επιλέξτε ενέργεια
FileExists2=Το αρχείο υπάρχει ήδη.
FileExistsOverwriteExisting=&Αντικατάσταση του υπάρχοντος αρχείου
FileExistsKeepExisting=&Διατήρηση του υπάρχοντος αρχείου
FileExistsOverwriteOrKeepAll=&Να γίνει το ίδιο για τις επόμενες διενέξεις
ExistingFileNewerSelectAction=Επιλέξτε ενέργεια
ExistingFileNewer2=Το υπάρχον αρχείο είναι νεότερο από αυτό που προσπαθεί να εγκαταστήσει το πρόγραμμα εγκατάστασης.
ExistingFileNewerOverwriteExisting=&Αντικατάσταση του υπάρχοντος αρχείου
ExistingFileNewerKeepExisting=&Διατήρηση του υπάρχοντος αρχείου (συνιστάται)
ExistingFileNewerOverwriteOrKeepAll=&Να γίνει το ίδιο για τις επόμενες διενέξεις
ErrorChangingAttr=Παρουσιάστηκε σφάλμα κατά την προσπάθεια αλλαγής των χαρακτηριστικών του υπάρχοντος αρχείου:
ErrorCreatingTemp=Παρουσιάστηκε σφάλμα κατά την προσπάθεια δημιουργίας αρχείου στον κατάλογο προορισμού:
ErrorReadingSource=Παρουσιάστηκε σφάλμα κατά την προσπάθεια ανάγνωσης του αρχείου προέλευσης:
ErrorCopying=Παρουσιάστηκε σφάλμα κατά την προσπάθεια αντιγραφής αρχείου:
ErrorDownloading=Παρουσιάστηκε σφάλμα κατά την προσπάθεια λήψης αρχείου:
ErrorExtracting=Παρουσιάστηκε σφάλμα κατά την προσπάθεια εξαγωγής συμπιεσμένου αρχείου:
ErrorReplacingExistingFile=Παρουσιάστηκε σφάλμα κατά την προσπάθεια αντικατάστασης του υπάρχοντος αρχείου:
; 'RestartReplace' is an internal name, you may keep it as is
ErrorRestartReplace=Το RestartReplace απέτυχε:
ErrorRenamingTemp=Παρουσιάστηκε σφάλμα κατά την προσπάθεια μετονομασίας αρχείου στον κατάλογο προορισμού:
ErrorRegisterServer=Δεν είναι δυνατή η καταχώριση του DLL/OCX: %1
ErrorRegSvr32Failed=Το RegSvr32 απέτυχε με κωδικό εξόδου %1
ErrorRegisterTypeLib=Δεν είναι δυνατή η καταχώριση της βιβλιοθήκης τύπων: %1

; *** Uninstall display name markings
; used for example as 'My Program (32-bit)'
UninstallDisplayNameMark=%1 (%2)
; used for example as 'My Program (32-bit, All users)'
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32 bit
UninstallDisplayNameMark64Bit=64 bit
UninstallDisplayNameMarkAllUsers=Όλοι οι χρήστες
UninstallDisplayNameMarkCurrentUser=Τρέχων χρήστης

; *** Post-installation errors
ErrorOpeningReadme=Παρουσιάστηκε σφάλμα κατά την προσπάθεια ανοίγματος του αρχείου README.
ErrorRestartingComputer=Το πρόγραμμα εγκατάστασης δεν μπόρεσε να επανεκκινήσει τον υπολογιστή. Κάντε το με μη αυτόματο τρόπο.

; *** Uninstaller messages
UninstallNotFound=Το αρχείο «%1» δεν υπάρχει. Δεν είναι δυνατή η απεγκατάσταση.
UninstallOpenError=Δεν ήταν δυνατό το άνοιγμα του αρχείου «%1». Δεν είναι δυνατή η απεγκατάσταση
UninstallUnsupportedVer=Το αρχείο καταγραφής απεγκατάστασης «%1» έχει μορφή που δεν αναγνωρίζεται από αυτή την έκδοση του προγράμματος απεγκατάστασης. Δεν είναι δυνατή η απεγκατάσταση
UninstallUnknownEntry=Βρέθηκε άγνωστη καταχώριση (%1) στο αρχείο καταγραφής απεγκατάστασης
ConfirmUninstall=Θέλετε σίγουρα να καταργήσετε εντελώς το %1 και όλα τα στοιχεία του;
UninstallOnlyOnWin64=Αυτή η εγκατάσταση μπορεί να απεγκατασταθεί μόνο σε Windows 64 bit.
OnlyAdminCanUninstall=Αυτή η εγκατάσταση μπορεί να απεγκατασταθεί μόνο από χρήστη με δικαιώματα διαχειριστή.
UninstallStatusLabel=Περιμένετε όσο το %1 καταργείται από τον υπολογιστή σας.
UninstalledAll=Το %1 καταργήθηκε με επιτυχία από τον υπολογιστή σας.
UninstalledMost=Η απεγκατάσταση του %1 ολοκληρώθηκε.%n%nΟρισμένα στοιχεία δεν ήταν δυνατό να καταργηθούν. Μπορείτε να τα καταργήσετε με μη αυτόματο τρόπο.
UninstalledAndNeedsRestart=Για να ολοκληρωθεί η απεγκατάσταση του %1, πρέπει να γίνει επανεκκίνηση του υπολογιστή σας.%n%nΘέλετε να γίνει επανεκκίνηση τώρα;
UninstallDataCorrupted=Το αρχείο «%1» είναι κατεστραμμένο. Δεν είναι δυνατή η απεγκατάσταση

; *** Uninstallation phase messages
ConfirmDeleteSharedFileTitle=Κατάργηση κοινόχρηστου αρχείου;
ConfirmDeleteSharedFile2=Το σύστημα υποδεικνύει ότι το παρακάτω κοινόχρηστο αρχείο δεν χρησιμοποιείται πλέον από κανένα πρόγραμμα. Θέλετε το πρόγραμμα απεγκατάστασης να καταργήσει αυτό το κοινόχρηστο αρχείο;%n%nΑν κάποια προγράμματα χρησιμοποιούν ακόμη αυτό το αρχείο και καταργηθεί, ενδέχεται να μη λειτουργούν σωστά. Αν δεν είστε βέβαιοι, επιλέξτε «Όχι». Αν το αρχείο παραμείνει στο σύστημά σας, δεν θα προκαλέσει καμία βλάβη.
SharedFileNameLabel=Όνομα αρχείου:
SharedFileLocationLabel=Θέση:
WizardUninstalling=Κατάσταση απεγκατάστασης
StatusUninstalling=Απεγκατάσταση του %1...

; *** Shutdown block reasons
ShutdownBlockReasonInstallingApp=Εγκατάσταση του %1.
ShutdownBlockReasonUninstallingApp=Απεγκατάσταση του %1.

; The custom messages below aren't used by Setup itself, but if you make
; use of them in your scripts, you'll want to translate them.

[CustomMessages]

NameAndVersion=%1 έκδοση %2
AdditionalIcons=Πρόσθετες συντομεύσεις:
CreateDesktopIcon=Δημιουργία συντόμευσης στην επι&φάνεια εργασίας
CreateQuickLaunchIcon=Δημιουργία συντόμευσης στη &γρήγορη εκκίνηση
ProgramOnTheWeb=Το %1 στο Web
UninstallProgram=Απεγκατάσταση του %1
LaunchProgram=Εκκίνηση του %1
AssocFileExtension=&Συσχέτιση του %1 με την επέκταση αρχείου %2
AssocingFileExtension=Συσχέτιση του %1 με την επέκταση αρχείου %2...
AutoStartProgramGroupDescription=Εκκίνηση:
AutoStartProgram=Αυτόματη εκκίνηση του %1
AddonHostProgramNotFound=Το %1 δεν βρέθηκε στον φάκελο που επιλέξατε.%n%nΘέλετε να συνεχίσετε ούτως ή άλλως;
