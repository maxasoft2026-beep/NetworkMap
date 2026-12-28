# Прави инсталатора на Мрежова карта в папка release\: тестове → publish → [подпис] → инсталатор.
# -Sign: подписва програмата, деинсталатора и инсталатора със сертификата Certum Open Source
#        (tools\sign.ps1; трябва SimplySign Desktop с вход).
# -TestSign: пробен инсталатор, подписан със собствения сертификат CN=MaxaSoft (tools\sign-test.ps1) – не е за публикуване.
# Старите папки publish\ и release\ не се трият автоматично – ако ги има, скриптът спира.
param([switch]$Sign, [switch]$TestSign, [switch]$SkipTests)
$ErrorActionPreference = 'Stop'
if ($Sign -and $TestSign) { throw "Само едно от -Sign и -TestSign." }
$root = Split-Path $PSScriptRoot -Parent
$ver = ([xml](Get-Content "$root\Directory.Build.props" -Encoding UTF8)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$pub = "$root\publish"
$rel = "$root\release"
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Няма Inno Setup 6 (ISCC.exe)." }
if (Test-Path $pub) { throw "Има стара папка $pub – изтрий я ръчно." }
if (Test-Path "$rel\MrezhovaKarta-Setup-$ver.exe") { throw "Вече има инсталатор за $ver." }
if ($Sign -and -not (Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Issuer -match 'Certum' -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) })) {
  throw "Няма сертификат Certum в CurrentUser\My – влез в SimplySign Desktop или пусни без -Sign."
}
Write-Host "Версия $ver"
if (-not $SkipTests) {
  dotnet test "$root\tests\MrezhovaKarta.Tests" -nologo -v q
  if ($LASTEXITCODE) { throw "Тестовете не минаха" }
}
dotnet publish "$root\src\MrezhovaKarta.App" -c Release -o $pub -nologo -v q
if ($LASTEXITCODE) { throw "publish не мина" }
$signArgs = @()
$signer = if ($Sign) { 'sign.ps1' } elseif ($TestSign) { 'sign-test.ps1' }
if ($signer) {
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$root\tools\$signer" "$pub\MrezhovaKarta.exe"
  if ($LASTEXITCODE) { throw "Подписът не мина" }
  $signArgs = @('/DSign', "/Smaxasoft=powershell.exe -NoProfile -ExecutionPolicy Bypass -File `$q$root\tools\$signer`$q `$f")
}
New-Item -ItemType Directory -Force $rel | Out-Null
& $iscc /Q "/DMyAppVersion=$ver" @signArgs "$root\installer\MrezhovaKarta.iss"
if ($LASTEXITCODE) { throw "Inno Setup не мина" }
Get-ChildItem $rel | ForEach-Object { "{0}  {1:N1} МБ  SHA-256 {2}" -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_.FullName).Hash }
