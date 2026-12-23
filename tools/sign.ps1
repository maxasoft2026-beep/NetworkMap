# Подписва .exe/.dll със сертификата Certum Open Source + времеви печат (от 11.12.2026).
# САМО за безплатни програми с публичен код (напр. NumPad). При търговска употреба Certum отнема сертификата —
# търговските и всички останали програми се подписват със sign.ps1 (CN=MaxaSoft).
# Сертификатът е в облака: трябва да е инсталиран SimplySign Desktop и да сте влезли в него (код от телефона).
# Използване:  powershell -ExecutionPolicy Bypass -File sign-certum.ps1 <файл> [<файл> ...]
param([Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)][string[]]$Files)
$ErrorActionPreference = 'Stop'
$thumb = '1934929DF3F881ACAC0FD5BD94EF6E7925B89869'   # Certum, валиден до 11.12.2027
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Thumbprint -eq $thumb -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) }
if (-not $cert) {
    # след подновяване отпечатъкът е друг — взима се най-новият валиден от Certum
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Issuer -match 'Certum' -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
}
if (-not $cert) { throw 'Няма сертификат Certum в CurrentUser\My — влезте в SimplySign Desktop (код от телефона).' }
Write-Host "Сертификат: $($cert.Subject) (до $($cert.NotAfter.ToString('dd.MM.yyyy')))"
$stamps = 'http://time.certum.pl', 'http://timestamp.digicert.com', 'http://timestamp.sectigo.com'
foreach ($f in $Files) {
    $done = $false
    foreach ($ts in $stamps) {
        try {
            $r = Set-AuthenticodeSignature -FilePath $f -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $ts
            if ($r.Status -eq 'Valid' -and $r.SignerCertificate.Thumbprint -eq $cert.Thumbprint) { $done = $true; break }
        } catch { Write-Host "  времеви печат $ts не отговори: $($_.Exception.Message)" }
    }
    if (-not $done) { throw "Неуспешно подписване (без времеви печат не подписвам с Certum): $f" }
    Write-Host "OK  подписан с Certum: $f"
}
