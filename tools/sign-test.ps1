# Signs a TEST build with the own certificate CN=MaxaSoft. Public releases use sign.ps1 (Certum).
# The signing script and the certificate are not part of this repository.
param([Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)][string[]]$Files)
$ErrorActionPreference = 'Stop'
# The script finds the key next to its real folder, so the link is resolved first.
$link = Get-Item (Join-Path $env:USERPROFILE '.claude\obsht')
$root = if ($link.Target) { @($link.Target)[0] } else { $link.FullName }
$script = Get-ChildItem (Join-Path $root 'MaxaSoft-*\sign-maxasoft.ps1') | Select-Object -First 1
if (-not $script) { throw 'sign-maxasoft.ps1 not found' }
& $script.FullName @Files
