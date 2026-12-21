# Starts or stops the application (the window's buttons, tools/magasin, ADR-0011), as administrator.
# PostgreSQL keeps running when the application stops: the automatic backups need it.
# "adresse": takes this PC's new LAN address while the application runs (T-109).
#Requires -RunAsAdministrator
param([Parameter(Mandatory)][ValidateSet('demarrer', 'arreter', 'adresse')][string]$Action)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
. (Join-Path $PSScriptRoot 'adresse.ps1')

# "::Colour::text" is a message shown by the shop window; any other line goes to its details.
function Say($color, $text) { Write-Host "::${color}::$text" }
trap {
  Say Red "Échec : $_"
  exit 1
}

$EnvFile = Join-Path $env:ProgramData 'VenteWeb\.env'
# Left by "arreter", removed by "demarrer": the shop window restarts a stopped application by itself unless someone
# stopped it on purpose (T-114).
$StoppedMark = Join-Path $env:ProgramData 'VenteWeb\arret-volontaire'
# A value of the .env; the default for an installation older than the key.
function Get-EnvValue($key, $default) {
  $line = Get-Content $EnvFile | Where-Object { $_ -match "^$key=" } | Select-Object -First 1
  if ($line) { return ($line -replace "^$key=", '').Trim() }
  return $default
}
$installed = @('VenteWeb-PostgreSQL', 'VenteWeb-API', 'VenteWeb-Caddy', 'VenteWeb-DNS', 'VenteWeb-Distant' |
    Where-Object { Get-Service $_ -ErrorAction SilentlyContinue })
if ($installed -notcontains 'VenteWeb-API') { throw "l'application n'est pas installée sur ce PC" }

if ($Action -eq 'arreter') {
  Say Cyan "Arrêt de l'application"
  [array]::Reverse($installed)
  foreach ($id in $installed) { if ($id -ne 'VenteWeb-PostgreSQL') { Stop-Service $id -Force } }
  New-Item -ItemType File -Path $StoppedMark -Force | Out-Null
  Say Green 'Application arrêtée : les tablettes ne la trouvent plus.'
  exit 0
}

# Caddy serves the LAN address and the local DNS answers it: both read it when they start.
$moved = Update-ShopAddress $EnvFile
$readers = @('VenteWeb-Caddy', 'VenteWeb-DNS')
if ($Action -eq 'adresse') {
  if ($moved) {
    foreach ($id in $installed) { if ($readers -contains $id) { Restart-Service $id -Force } }
  }
  $address = Get-EnvValue 'LAN_IP' ''
  Say Green "Adresse du serveur : $address."
  exit 0
}

Say Cyan "Démarrage de l'application"
Remove-Item $StoppedMark -Force -ErrorAction SilentlyContinue
foreach ($id in $installed) {
  if ($moved -and $readers -contains $id) { Restart-Service $id -Force } else { Start-Service $id }
}
$healthy = $false
foreach ($attempt in 1..30) {
  try {
    $health = Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 "http://127.0.0.1:$(Get-EnvValue 'API_PORT' '3000')/healthz"
    if ($health.StatusCode -eq 200) { $healthy = $true; break }
  } catch { Start-Sleep -Seconds 2 }
}
if (-not $healthy) { throw "l'API ne répond pas. Voir $env:ProgramData\VenteWeb\journaux\VenteWeb-API.err.log" }
Say Green 'Application en marche.'
