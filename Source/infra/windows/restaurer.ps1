# Restores the database from a backup (T-081, CDC technique §2.3): a dump of this server or of
# the external disk, or the newest one of the OVH vault; then the issued files missing here.
# Launched without a console by the shop window (tools/magasin, ADR-0011), as administrator, once
# the user confirmed; on a new server, right after the installation. VW_SAUVEGARDE: the path of
# the dump, or OVH; VW_ENVELOPPE: the vault password of the sealed envelope (empty: this server's
# own). The base replaced is dumped first (avant-restauration-*).
#Requires -RunAsAdministrator
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

$Task = 'VenteWeb-Sauvegarde'
# "::Colour::text" is a message shown by the shop window; any other line goes to its details.
function Say($color, $text) { Write-Host "::${color}::$text" }
trap {
  Say Red "Échec : $_. Corrigez la cause, puis recommencez."
  Enable-ScheduledTask -TaskName $Task -ErrorAction SilentlyContinue | Out-Null
  exit 1
}

$App = Split-Path -Parent $PSScriptRoot
$Data = Join-Path $env:ProgramData 'VenteWeb'
$Node = Join-Path $App 'node\node.exe'
$Pg = Join-Path $App 'pgsql\bin'
$EnvFile = Join-Path $Data '.env'
$Backup = Join-Path $PSScriptRoot 'sauvegarde.mjs'
$Utf8 = New-Object System.Text.UTF8Encoding $false

function Step($text) { Say Cyan $text }

function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what (code $LASTEXITCODE)" } }

function Read-EnvFile($path) {
  $values = [ordered]@{}
  foreach ($line in [IO.File]::ReadAllLines($path)) {
    if ($line -match '^\s*([A-Z0-9_]+)=(.*)$') { $values[$Matches[1]] = $Matches[2].Trim() }
  }
  return $values
}

if (-not (Test-Path $EnvFile)) {
  throw "serveur non installé : installez d'abord l'application"
}
$values = Read-EnvFile $EnvFile

$choice = "$env:VW_SAUVEGARDE".Trim()
$fetched = $null
if ($choice -eq 'OVH') {
  if (-not $values['BACKUP_S3_BUCKET']) { throw "ce magasin n'a pas de coffre OVH" }
  Step 'Récupération depuis le coffre OVH'
  $typed = "$env:VW_ENVELOPPE".Trim()
  # Tried first through the environment, which wins over the .env; kept once it opened the vault.
  if ($typed) { $env:BACKUP_PASSPHRASE = $typed }
  $incoming = Join-Path $Data 'restauration'
  New-Item -ItemType Directory -Force -Path $incoming | Out-Null
  $fetched = & $Node "--env-file=$EnvFile" $Backup ovh-dernier $incoming | Select-Object -Last 1
  Check 'Récupération depuis le coffre OVH'
  if ($typed) {
    $lines = [IO.File]::ReadAllLines($EnvFile) | Where-Object { $_ -notmatch '^\s*BACKUP_PASSPHRASE=' }
    [IO.File]::WriteAllText($EnvFile, ((@($lines) + "BACKUP_PASSPHRASE=$typed") -join "`n") + "`n", $Utf8)
  }
  $choice = $fetched
}
if (-not $choice -or -not (Test-Path -LiteralPath $choice -PathType Leaf)) { throw "fichier introuvable : $choice" }
$file = $choice
Write-Host "Sauvegarde choisie : $file"

Step "Arrêt de l'API et des sauvegardes automatiques"
Disable-ScheduledTask -TaskName $Task -ErrorAction SilentlyContinue | Out-Null
if (Get-Service 'VenteWeb-API' -ErrorAction SilentlyContinue) { Stop-Service 'VenteWeb-API' -Force }

$env:PGPASSWORD = $values['POSTGRES_PASSWORD']
# Ports chosen by the installation (T-111); 5432 and 3000 before it.
$dbPort = if ($values['DB_PORT']) { $values['DB_PORT'] } else { '5432' }
$apiPort = if ($values['API_PORT']) { $values['API_PORT'] } else { '3000' }
$psql = Join-Path $Pg 'psql.exe'
$exists = & $psql -h 127.0.0.1 -p $dbPort -U postgres -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'vente_web'"
Check 'Connexion à PostgreSQL'
if ($exists -eq '1') {
  Step 'Sauvegarde de la base actuelle'
  $before = Join-Path $Data ("sauvegardes\avant-restauration-{0:yyyyMMdd-HHmmss}.dump" -f (Get-Date))
  & (Join-Path $Pg 'pg_dump.exe') -h 127.0.0.1 -p $dbPort -U postgres -Fc -f $before vente_web
  Check 'Sauvegarde (pg_dump)'
  Write-Host "Sauvegarde : $before"
}

Step 'Restauration'
@"
DROP DATABASE IF EXISTS vente_web WITH (FORCE);
CREATE DATABASE vente_web OWNER vente_web;
REVOKE ALL ON DATABASE vente_web FROM PUBLIC;
GRANT CONNECT ON DATABASE vente_web TO vente_web_api;
"@ | & $psql -h 127.0.0.1 -p $dbPort -U postgres -d postgres -q -v ON_ERROR_STOP=1
Check 'Nouvelle base'
& (Join-Path $Pg 'pg_restore.exe') -h 127.0.0.1 -p $dbPort -U postgres -d vente_web --exit-on-error $file
Check 'Restauration (pg_restore)'
Remove-Item Env:\PGPASSWORD
if ($fetched) { Remove-Item $fetched -Force }

Step 'Fichiers émis manquants (disque externe, coffre OVH)'
& $Node "--env-file=$EnvFile" $Backup fichiers
if ($LASTEXITCODE -ne 0) {
  Say Yellow 'Fichiers non récupérés : recommencez plus tard, la base est déjà restaurée.'
}

Step 'Migrations de la base'
& $Node "--env-file=$EnvFile" (Join-Path $App 'api\dist\cli\migrate.js')
Check 'Migrations'

Step 'Redémarrage'
Start-Service 'VenteWeb-API'
$healthy = $false
foreach ($attempt in 1..30) {
  try {
    $health = Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 "http://127.0.0.1:$apiPort/healthz"
    if ($health.StatusCode -eq 200) { $healthy = $true; break }
  } catch { Start-Sleep -Seconds 2 }
}
if (-not $healthy) { throw "L'API ne répond pas : voir $Data\journaux\VenteWeb-API.err.log" }
Enable-ScheduledTask -TaskName $Task -ErrorAction SilentlyContinue | Out-Null

Say Green "Terminé : la base est restaurée et l'application en service."
