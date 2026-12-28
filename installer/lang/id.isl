; *** Inno Setup version 6.5.0+ Indonesian messages ***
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
LanguageName=Bahasa Indonesia
LanguageID=$0421
; LanguageCodePage should always be set if possible, even if this file is Unicode
; For English it's set to zero anyway because English only uses ASCII characters
LanguageCodePage=1252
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
SetupAppTitle=Penginstal
SetupWindowTitle=Penginstal - %1
UninstallAppTitle=Penghapus Instalan
UninstallAppFullTitle=Penghapus Instalan %1

; *** Misc. common
InformationTitle=Informasi
ConfirmTitle=Konfirmasi
ErrorTitle=Kesalahan

; *** SetupLdr messages
SetupLdrStartupMessage=Ini akan menginstal %1. Apakah Anda ingin melanjutkan?
LdrCannotCreateTemp=Tidak dapat membuat file sementara. Penginstalan dibatalkan
LdrCannotExecTemp=Tidak dapat menjalankan file di direktori sementara. Penginstalan dibatalkan
HelpTextNote=

; *** Startup error messages
LastErrorMessage=%1.%n%nKesalahan %2: %3
SetupFileMissing=File %1 tidak ada di direktori instalasi. Perbaiki masalah ini atau dapatkan salinan baru program.
SetupFileCorrupt=File penginstal rusak. Dapatkan salinan baru program.
SetupFileCorruptOrWrongVer=File penginstal rusak, atau tidak kompatibel dengan versi Penginstal ini. Perbaiki masalah ini atau dapatkan salinan baru program.
InvalidParameter=Parameter yang tidak valid diberikan pada baris perintah:%n%n%1
SetupAlreadyRunning=Penginstal sudah berjalan.
WindowsVersionNotSupported=Program ini tidak mendukung versi Windows yang berjalan di komputer Anda.
WindowsServicePackRequired=Program ini memerlukan %1 Service Pack %2 atau yang lebih baru.
NotOnThisPlatform=Program ini tidak akan berjalan di %1.
OnlyOnThisPlatform=Program ini harus dijalankan di %1.
OnlyOnTheseArchitectures=Program ini hanya dapat diinstal pada versi Windows yang dirancang untuk arsitektur prosesor berikut:%n%n%1
WinVersionTooLowError=Program ini memerlukan %1 versi %2 atau yang lebih baru.
WinVersionTooHighError=Program ini tidak dapat diinstal pada %1 versi %2 atau yang lebih baru.
AdminPrivilegesRequired=Anda harus masuk sebagai administrator saat menginstal program ini.
; 'Power Users group' is an outdated term but should still be translated, not dropped or modernized
PowerUserPrivilegesRequired=Anda harus masuk sebagai administrator atau sebagai anggota grup Power Users saat menginstal program ini.
; 'instance' may also be translated as 'copy'
SetupAppRunningError=Penginstal mendeteksi bahwa %1 sedang berjalan.%n%nTutup semua salinannya sekarang, lalu klik OK untuk melanjutkan, atau Batal untuk keluar.
UninstallAppRunningError=Penghapus Instalan mendeteksi bahwa %1 sedang berjalan.%n%nTutup semua salinannya sekarang, lalu klik OK untuk melanjutkan, atau Batal untuk keluar.

; *** Startup questions
PrivilegesRequiredOverrideTitle=Pilih Mode Instalasi Penginstal
PrivilegesRequiredOverrideInstruction=Pilih mode instalasi
PrivilegesRequiredOverrideText1=%1 dapat diinstal untuk semua pengguna (memerlukan hak administratif), atau hanya untuk Anda.
PrivilegesRequiredOverrideText2=%1 dapat diinstal hanya untuk Anda, atau untuk semua pengguna (memerlukan hak administratif).
PrivilegesRequiredOverrideAllUsers=Instal untuk &semua pengguna
PrivilegesRequiredOverrideAllUsersRecommended=Instal untuk &semua pengguna (disarankan)
PrivilegesRequiredOverrideCurrentUser=Instal &hanya untuk saya
PrivilegesRequiredOverrideCurrentUserRecommended=Instal &hanya untuk saya (disarankan)

; *** Misc. errors
ErrorCreatingDir=Penginstal tidak dapat membuat direktori "%1"
ErrorTooManyFilesInDir=Tidak dapat membuat file di direktori "%1" karena berisi terlalu banyak file

; *** Setup common messages
ExitSetupTitle=Keluar dari Penginstal
ExitSetupMessage=Penginstalan belum selesai. Jika Anda keluar sekarang, program tidak akan diinstal.%n%nAnda dapat menjalankan Penginstal lagi di lain waktu untuk menyelesaikan instalasi.%n%nKeluar dari Penginstal?
AboutSetupMenuItem=&Tentang Penginstal...
AboutSetupTitle=Tentang Penginstal
AboutSetupMessage=%1 %2%n%3%n%nBeranda %1:%n%4
AboutSetupNote=
TranslatorNote=

; *** Buttons
ButtonBack=< &Kembali
ButtonNext=&Berikutnya >
ButtonInstall=&Instal
ButtonOK=OK
ButtonCancel=Batal
ButtonYes=&Ya
ButtonYesToAll=Ya untuk &Semua
ButtonNo=&Tidak
ButtonNoToAll=T&idak untuk Semua
ButtonFinish=&Selesai
ButtonBrowse=&Telusuri...
ButtonWizardBrowse=T&elusuri...
ButtonNewFolder=&Buat Folder Baru

; *** "Select Language" dialog messages
SelectLanguageTitle=Pilih Bahasa Penginstal
SelectLanguageLabel=Pilih bahasa yang akan digunakan selama instalasi.

; *** Common wizard text
ClickNext=Klik Berikutnya untuk melanjutkan, atau Batal untuk keluar dari Penginstal.
BeveledLabel=
BrowseDialogTitle=Telusuri Folder
BrowseDialogLabel=Pilih folder dalam daftar di bawah, lalu klik OK.
NewFolderName=Folder Baru

; *** "Welcome" wizard page
WelcomeLabel1=Selamat datang di Wizard Penginstal [name]
WelcomeLabel2=Ini akan menginstal [name/ver] di komputer Anda.%n%nSebaiknya tutup semua aplikasi lain sebelum melanjutkan.

; *** "Password" wizard page
WizardPassword=Kata Sandi
PasswordLabel1=Instalasi ini dilindungi kata sandi.
PasswordLabel3=Masukkan kata sandi, lalu klik Berikutnya untuk melanjutkan. Kata sandi peka huruf besar/kecil.
PasswordEditLabel=Kata &sandi:
IncorrectPassword=Kata sandi yang Anda masukkan tidak benar. Coba lagi.

; *** "License Agreement" wizard page
WizardLicense=Perjanjian Lisensi
LicenseLabel=Baca informasi penting berikut sebelum melanjutkan.
LicenseLabel3=Baca Perjanjian Lisensi berikut. Anda harus menerima ketentuan perjanjian ini sebelum melanjutkan instalasi.
LicenseAccepted=Saya &menerima perjanjian ini
LicenseNotAccepted=Saya &tidak menerima perjanjian ini

; *** "Information" wizard pages
WizardInfoBefore=Informasi
InfoBeforeLabel=Baca informasi penting berikut sebelum melanjutkan.
InfoBeforeClickLabel=Jika Anda siap melanjutkan penginstalan, klik Berikutnya.
WizardInfoAfter=Informasi
InfoAfterLabel=Baca informasi penting berikut sebelum melanjutkan.
InfoAfterClickLabel=Jika Anda siap melanjutkan penginstalan, klik Berikutnya.

; *** "User Information" wizard page
WizardUserInfo=Informasi Pengguna
UserInfoDesc=Masukkan informasi Anda.
UserInfoName=&Nama Pengguna:
UserInfoOrg=&Organisasi:
UserInfoSerial=Nomor &Seri:
UserInfoNameRequired=Anda harus memasukkan nama.

; *** "Select Destination Location" wizard page
WizardSelectDir=Pilih Lokasi Tujuan
SelectDirDesc=Di mana [name] harus diinstal?
SelectDirLabel3=Penginstal akan menginstal [name] ke folder berikut.
SelectDirBrowseLabel=Untuk melanjutkan, klik Berikutnya. Jika Anda ingin memilih folder lain, klik Telusuri.
DiskSpaceGBLabel=Diperlukan setidaknya [gb] GB ruang disk kosong.
DiskSpaceMBLabel=Diperlukan setidaknya [mb] MB ruang disk kosong.
CannotInstallToNetworkDrive=Penginstal tidak dapat menginstal ke drive jaringan.
CannotInstallToUNCPath=Penginstal tidak dapat menginstal ke jalur UNC.
InvalidPath=Anda harus memasukkan jalur lengkap dengan huruf drive; misalnya:%n%nC:\App%n%natau jalur UNC dalam bentuk:%n%n\\server\share
InvalidDrive=Drive atau berbagi UNC yang Anda pilih tidak ada atau tidak dapat diakses. Pilih yang lain.
DiskSpaceWarningTitle=Ruang Disk Tidak Cukup
DiskSpaceWarning=Penginstal memerlukan setidaknya %1 KB ruang kosong untuk menginstal, tetapi drive yang dipilih hanya memiliki %2 KB yang tersedia.%n%nApakah Anda tetap ingin melanjutkan?
DirNameTooLong=Nama folder atau jalur terlalu panjang.
InvalidDirName=Nama folder tidak valid.
BadDirName32=Nama folder tidak boleh berisi karakter berikut:%n%n%1
DirExistsTitle=Folder Sudah Ada
DirExists=Folder:%n%n%1%n%nsudah ada. Apakah Anda tetap ingin menginstal ke folder tersebut?
DirDoesntExistTitle=Folder Tidak Ada
DirDoesntExist=Folder:%n%n%1%n%ntidak ada. Apakah Anda ingin folder tersebut dibuat?

; *** "Select Components" wizard page
WizardSelectComponents=Pilih Komponen
SelectComponentsDesc=Komponen mana yang harus diinstal?
SelectComponentsLabel2=Pilih komponen yang ingin Anda instal; hapus centang komponen yang tidak ingin Anda instal. Klik Berikutnya jika Anda siap melanjutkan.
; don't translate 'Full' as 'Normal' or 'Default'
FullInstallation=Instalasi lengkap
; don't translate 'Compact' as 'Minimal' or 'Default'
CompactInstallation=Instalasi ringkas
CustomInstallation=Instalasi kustom
NoUninstallWarningTitle=Komponen Sudah Ada
NoUninstallWarning=Penginstal mendeteksi bahwa komponen berikut sudah terinstal di komputer Anda:%n%n%1%n%nMembatalkan pilihan komponen ini tidak akan menghapus instalannya.%n%nApakah Anda tetap ingin melanjutkan?
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=Pilihan saat ini memerlukan setidaknya [gb] GB ruang disk.
ComponentsDiskSpaceMBLabel=Pilihan saat ini memerlukan setidaknya [mb] MB ruang disk.

; *** "Select Additional Tasks" wizard page
WizardSelectTasks=Pilih Tugas Tambahan
SelectTasksDesc=Tugas tambahan mana yang harus dilakukan?
SelectTasksLabel2=Pilih tugas tambahan yang Anda ingin Penginstal lakukan saat menginstal [name], lalu klik Berikutnya.

; *** "Select Start Menu Folder" wizard page
WizardSelectProgramGroup=Pilih Folder Menu Mulai
SelectStartMenuFolderDesc=Di mana Penginstal harus menempatkan pintasan program?
SelectStartMenuFolderLabel3=Penginstal akan membuat pintasan program di folder menu Mulai berikut.
SelectStartMenuFolderBrowseLabel=Untuk melanjutkan, klik Berikutnya. Jika Anda ingin memilih folder lain, klik Telusuri.
MustEnterGroupName=Anda harus memasukkan nama folder.
GroupNameTooLong=Nama folder atau jalur terlalu panjang.
InvalidGroupName=Nama folder tidak valid.
BadGroupName=Nama folder tidak boleh berisi karakter berikut:%n%n%1
NoProgramGroupCheck2=&Jangan buat folder menu Mulai

; *** "Ready to Install" wizard page
WizardReady=Siap Menginstal
ReadyLabel1=Penginstal kini siap mulai menginstal [name] di komputer Anda.
ReadyLabel2a=Klik Instal untuk melanjutkan instalasi, atau klik Kembali jika Anda ingin meninjau atau mengubah pengaturan.
ReadyLabel2b=Klik Instal untuk melanjutkan instalasi.
ReadyMemoUserInfo=Informasi pengguna:
ReadyMemoDir=Lokasi tujuan:
ReadyMemoType=Tipe penginstalan:
ReadyMemoComponents=Komponen yang dipilih:
ReadyMemoGroup=Folder menu Mulai:
ReadyMemoTasks=Tugas tambahan:

; *** TDownloadWizardPage wizard page and DownloadTemporaryFile
DownloadingLabel2=Mengunduh file...
ButtonStopDownload=&Hentikan unduhan
StopDownload=Apakah Anda yakin ingin menghentikan unduhan?
ErrorDownloadAborted=Unduhan dibatalkan
ErrorDownloadFailed=Unduhan gagal: %1 %2
ErrorDownloadSizeFailed=Gagal mendapatkan ukuran: %1 %2
ErrorProgress=Kemajuan tidak valid: %1 dari %2
ErrorFileSize=Ukuran file tidak valid: seharusnya %1, ditemukan %2

; *** TExtractionWizardPage wizard page and ExtractArchive
ExtractingLabel=Mengekstrak file...
ButtonStopExtraction=&Hentikan ekstraksi
StopExtraction=Apakah Anda yakin ingin menghentikan ekstraksi?
ErrorExtractionAborted=Ekstraksi dibatalkan
ErrorExtractionFailed=Ekstraksi gagal: %1

; *** Archive extraction failure details
ArchiveIncorrectPassword=Kata sandi tidak benar
ArchiveIsCorrupted=Arsip rusak
ArchiveUnsupportedFormat=Format arsip tidak didukung

; *** "Preparing to Install" wizard page
WizardPreparing=Bersiap Menginstal
PreparingDesc=Penginstal sedang bersiap menginstal [name] di komputer Anda.
PreviousInstallNotCompleted=Instalasi/penghapusan program sebelumnya belum selesai. Anda perlu memulai ulang komputer untuk menyelesaikan instalasi tersebut.%n%nSetelah memulai ulang komputer, jalankan Penginstal lagi untuk menyelesaikan instalasi [name].
CannotContinue=Penginstal tidak dapat melanjutkan. Klik Batal untuk keluar.
ApplicationsFound=Aplikasi berikut menggunakan file yang perlu diperbarui oleh Penginstal. Sebaiknya izinkan Penginstal menutup aplikasi ini secara otomatis.
ApplicationsFound2=Aplikasi berikut menggunakan file yang perlu diperbarui oleh Penginstal. Sebaiknya izinkan Penginstal menutup aplikasi ini secara otomatis. Setelah instalasi selesai, Penginstal akan mencoba memulai ulang aplikasi tersebut.
CloseApplications=Tutup aplikasi secara &otomatis
DontCloseApplications=&Jangan tutup aplikasi
ErrorCloseApplications=Penginstal tidak dapat menutup semua aplikasi secara otomatis. Sebelum melanjutkan, sebaiknya tutup semua aplikasi yang menggunakan file yang perlu diperbarui oleh Penginstal.
PrepareToInstallNeedsRestart=Penginstal harus memulai ulang komputer Anda. Setelah memulai ulang komputer, jalankan Penginstal lagi untuk menyelesaikan instalasi [name].%n%nApakah Anda ingin memulai ulang sekarang?

; *** "Installing" wizard page
WizardInstalling=Menginstal
InstallingLabel=Tunggu sementara Penginstal menginstal [name] di komputer Anda.

; *** "Setup Completed" wizard page
FinishedHeadingLabel=Menyelesaikan Wizard Penginstal [name]
FinishedLabelNoIcons=Penginstal telah selesai menginstal [name] di komputer Anda.
FinishedLabel=Penginstal telah selesai menginstal [name] di komputer Anda. Aplikasi dapat dijalankan dengan memilih pintasan yang terinstal.
ClickFinish=Klik Selesai untuk keluar dari Penginstal.
FinishedRestartLabel=Untuk menyelesaikan instalasi [name], Penginstal harus memulai ulang komputer Anda. Apakah Anda ingin memulai ulang sekarang?
FinishedRestartMessage=Untuk menyelesaikan instalasi [name], Penginstal harus memulai ulang komputer Anda.%n%nApakah Anda ingin memulai ulang sekarang?
ShowReadmeCheck=Ya, saya ingin melihat file README
YesRadio=&Ya, mulai ulang komputer sekarang
NoRadio=&Tidak, saya akan memulai ulang komputer nanti
; used for example as 'Run MyProg.exe'
RunEntryExec=Jalankan %1
; used for example as 'View Readme.txt'
RunEntryShellExec=Lihat %1

; *** "Setup Needs the Next Disk" stuff
ChangeDiskTitle=Penginstal Memerlukan Disk Berikutnya
SelectDiskLabel2=Masukkan Disk %1 dan klik OK.%n%nJika file pada disk ini dapat ditemukan di folder selain yang ditampilkan di bawah, masukkan jalur yang benar atau klik Telusuri.
PathLabel=&Jalur:
FileNotInDir2=File "%1" tidak dapat ditemukan di "%2". Masukkan disk yang benar atau pilih folder lain.
SelectDirectoryLabel=Tentukan lokasi disk berikutnya.

; *** Installation phase messages
SetupAborted=Penginstalan tidak selesai.%n%nPerbaiki masalah ini dan jalankan Penginstal lagi.
AbortRetryIgnoreSelectAction=Pilih tindakan
AbortRetryIgnoreRetry=&Coba lagi
AbortRetryIgnoreIgnore=&Abaikan kesalahan dan lanjutkan
AbortRetryIgnoreCancel=Batalkan instalasi
RetryCancelSelectAction=Pilih tindakan
RetryCancelRetry=&Coba lagi
RetryCancelCancel=Batal

; *** Installation status messages
StatusClosingApplications=Menutup aplikasi...
StatusCreateDirs=Membuat direktori...
StatusExtractFiles=Mengekstrak file...
StatusDownloadFiles=Mengunduh file...
StatusCreateIcons=Membuat pintasan...
StatusCreateIniEntries=Membuat entri INI...
StatusCreateRegistryEntries=Membuat entri registri...
StatusRegisterFiles=Mendaftarkan file...
StatusSavingUninstall=Menyimpan informasi penghapusan instalan...
StatusRunProgram=Menyelesaikan instalasi...
StatusRestartingApplications=Memulai ulang aplikasi...
StatusRollback=Mengembalikan perubahan...

; *** Misc. errors
ErrorInternal2=Kesalahan internal: %1
ErrorFunctionFailedNoCode=%1 gagal
ErrorFunctionFailed=%1 gagal; kode %2
ErrorFunctionFailedWithMessage=%1 gagal; kode %2.%n%3
ErrorExecutingProgram=Tidak dapat menjalankan file:%n%1

; *** Registry errors
ErrorRegOpenKey=Kesalahan saat membuka kunci registri:%n%1\%2
ErrorRegCreateKey=Kesalahan saat membuat kunci registri:%n%1\%2
ErrorRegWriteKey=Kesalahan saat menulis ke kunci registri:%n%1\%2

; *** INI errors
ErrorIniEntry=Kesalahan saat membuat entri INI di file "%1".

; *** File copying errors
FileAbortRetryIgnoreSkipNotRecommended=&Lewati file ini (tidak disarankan)
FileAbortRetryIgnoreIgnoreNotRecommended=&Abaikan kesalahan dan lanjutkan (tidak disarankan)
SourceIsCorrupted=File sumber rusak
SourceDoesntExist=File sumber "%1" tidak ada
SourceVerificationFailed=Verifikasi file sumber gagal: %1
VerificationSignatureDoesntExist=File tanda tangan "%1" tidak ada
VerificationSignatureInvalid=File tanda tangan "%1" tidak valid
VerificationKeyNotFound=File tanda tangan "%1" menggunakan kunci yang tidak dikenal
VerificationFileNameIncorrect=Nama file tidak benar
VerificationFileTagIncorrect=Tag file tidak benar
VerificationFileSizeIncorrect=Ukuran file tidak benar
VerificationFileHashIncorrect=Hash file tidak benar
ExistingFileReadOnly2=File yang ada tidak dapat diganti karena ditandai baca-saja.
ExistingFileReadOnlyRetry=&Hapus atribut baca-saja dan coba lagi
ExistingFileReadOnlyKeepExisting=&Pertahankan file yang ada
ErrorReadingExistingDest=Terjadi kesalahan saat mencoba membaca file yang ada:
FileExistsSelectAction=Pilih tindakan
FileExists2=File sudah ada.
FileExistsOverwriteExisting=&Timpa file yang ada
FileExistsKeepExisting=&Pertahankan file yang ada
FileExistsOverwriteOrKeepAll=&Lakukan ini untuk konflik berikutnya
ExistingFileNewerSelectAction=Pilih tindakan
ExistingFileNewer2=File yang ada lebih baru daripada file yang coba diinstal oleh Penginstal.
ExistingFileNewerOverwriteExisting=&Timpa file yang ada
ExistingFileNewerKeepExisting=&Pertahankan file yang ada (disarankan)
ExistingFileNewerOverwriteOrKeepAll=&Lakukan ini untuk konflik berikutnya
ErrorChangingAttr=Terjadi kesalahan saat mencoba mengubah atribut file yang ada:
ErrorCreatingTemp=Terjadi kesalahan saat mencoba membuat file di direktori tujuan:
ErrorReadingSource=Terjadi kesalahan saat mencoba membaca file sumber:
ErrorCopying=Terjadi kesalahan saat mencoba menyalin file:
ErrorDownloading=Terjadi kesalahan saat mencoba mengunduh file:
ErrorExtracting=Terjadi kesalahan saat mencoba mengekstrak arsip:
ErrorReplacingExistingFile=Terjadi kesalahan saat mencoba mengganti file yang ada:
; 'RestartReplace' is an internal name, you may keep it as is
ErrorRestartReplace=RestartReplace gagal:
ErrorRenamingTemp=Terjadi kesalahan saat mencoba mengganti nama file di direktori tujuan:
ErrorRegisterServer=Tidak dapat mendaftarkan DLL/OCX: %1
ErrorRegSvr32Failed=RegSvr32 gagal dengan kode keluar %1
ErrorRegisterTypeLib=Tidak dapat mendaftarkan pustaka tipe: %1

; *** Uninstall display name markings
; used for example as 'My Program (32-bit)'
UninstallDisplayNameMark=%1 (%2)
; used for example as 'My Program (32-bit, All users)'
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32-bit
UninstallDisplayNameMark64Bit=64-bit
UninstallDisplayNameMarkAllUsers=Semua pengguna
UninstallDisplayNameMarkCurrentUser=Pengguna saat ini

; *** Post-installation errors
ErrorOpeningReadme=Terjadi kesalahan saat mencoba membuka file README.
ErrorRestartingComputer=Penginstal tidak dapat memulai ulang komputer. Lakukan secara manual.

; *** Uninstaller messages
UninstallNotFound=File "%1" tidak ada. Tidak dapat menghapus instalan.
UninstallOpenError=File "%1" tidak dapat dibuka. Tidak dapat menghapus instalan
UninstallUnsupportedVer=File log penghapusan instalan "%1" menggunakan format yang tidak dikenali oleh versi penghapus instalan ini. Tidak dapat menghapus instalan
UninstallUnknownEntry=Entri tidak dikenal (%1) ditemukan dalam log penghapusan instalan
ConfirmUninstall=Apakah Anda yakin ingin menghapus sepenuhnya %1 dan semua komponennya?
UninstallOnlyOnWin64=Instalasi ini hanya dapat dihapus pada Windows 64-bit.
OnlyAdminCanUninstall=Instalasi ini hanya dapat dihapus oleh pengguna dengan hak administratif.
UninstallStatusLabel=Tunggu sementara %1 dihapus dari komputer Anda.
UninstalledAll=%1 berhasil dihapus dari komputer Anda.
UninstalledMost=Penghapusan instalan %1 selesai.%n%nBeberapa elemen tidak dapat dihapus. Elemen tersebut dapat dihapus secara manual.
UninstalledAndNeedsRestart=Untuk menyelesaikan penghapusan instalan %1, komputer Anda harus dimulai ulang.%n%nApakah Anda ingin memulai ulang sekarang?
UninstallDataCorrupted=File "%1" rusak. Tidak dapat menghapus instalan

; *** Uninstallation phase messages
ConfirmDeleteSharedFileTitle=Hapus File Bersama?
ConfirmDeleteSharedFile2=Sistem menunjukkan bahwa file bersama berikut tidak lagi digunakan oleh program apa pun. Apakah Anda ingin Penghapus Instalan menghapus file bersama ini?%n%nJika ada program yang masih menggunakan file ini dan file ini dihapus, program tersebut mungkin tidak berfungsi dengan benar. Jika Anda tidak yakin, pilih Tidak. Membiarkan file ini di sistem Anda tidak akan menimbulkan masalah apa pun.
SharedFileNameLabel=Nama file:
SharedFileLocationLabel=Lokasi:
WizardUninstalling=Status Penghapusan Instalan
StatusUninstalling=Menghapus instalan %1...

; *** Shutdown block reasons
ShutdownBlockReasonInstallingApp=Menginstal %1.
ShutdownBlockReasonUninstallingApp=Menghapus instalan %1.

; The custom messages below aren't used by Setup itself, but if you make
; use of them in your scripts, you'll want to translate them.

[CustomMessages]

NameAndVersion=%1 versi %2
AdditionalIcons=Pintasan tambahan:
CreateDesktopIcon=Buat pintasan &desktop
CreateQuickLaunchIcon=Buat pintasan &Quick Launch
ProgramOnTheWeb=%1 di Web
UninstallProgram=Hapus instalan %1
LaunchProgram=Jalankan %1
AssocFileExtension=K&aitkan %1 dengan ekstensi file %2
AssocingFileExtension=Mengaitkan %1 dengan ekstensi file %2...
AutoStartProgramGroupDescription=Startup:
AutoStartProgram=Mulai %1 secara otomatis
AddonHostProgramNotFound=%1 tidak dapat ditemukan di folder yang Anda pilih.%n%nApakah Anda tetap ingin melanjutkan?
