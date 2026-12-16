# Starts or stops the application (the window's buttons, tools/magasin, ADR-0011), as administrator.
# PostgreSQL keeps running when the application stops: the automatic backups need it.
#Requires -RunAsAdministrator
param([Parameter(Mandatory)][ValidateSet('demarrer', 'arreter')][string]$Action)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

# "::Colour::text" is a message shown by the shop window; any other line goes to its details.
function Say($color, $text) { Write-Host "::${color}::$text" }
trap {
  Say Red "Échec : $_"
  exit 1
}

$installed = @('VenteWeb-PostgreSQL', 'VenteWeb-API', 'VenteWeb-Caddy', 'VenteWeb-DNS', 'VenteWeb-Distant' |
    Where-Object { Get-Service $_ -ErrorAction SilentlyContinue })
if ($installed -notcontains 'VenteWeb-API') { throw "l'application n'est pas installée sur ce PC" }

if ($Action -eq 'arreter') {
  Say Cyan "Arrêt de l'application"
  [array]::Reverse($installed)
  foreach ($id in $installed) { if ($id -ne 'VenteWeb-PostgreSQL') { Stop-Service $id -Force } }
  Say Green 'Application arrêtée : les tablettes ne la trouvent plus.'
  exit 0
}

Say Cyan "Démarrage de l'application"
foreach ($id in $installed) { Start-Service $id }
$healthy = $false
foreach ($attempt in 1..30) {
  try {
    $health = Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 'http://127.0.0.1:3000/healthz'
    if ($health.StatusCode -eq 200) { $healthy = $true; break }
  } catch { Start-Sleep -Seconds 2 }
}
if (-not $healthy) { throw "l'API ne répond pas. Voir $env:ProgramData\VenteWeb\journaux\VenteWeb-API.err.log" }
Say Green 'Application en marche.'
