# Installs or updates the shop server from this folder (T-080, ADR-0007); the same script for
# both, run again at will. Launched without a console by the shop window (tools/magasin,
# ADR-0011), as administrator; VW_ADMIN_ID and VW_ADMIN_NAME: the first admin account.
# Data stay outside the application folder, in C:\ProgramData\VenteWeb: database, issued
# files, backups, certificates, logs and the .env of secrets.
#Requires -RunAsAdministrator
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
. (Join-Path $PSScriptRoot 'adresse.ps1')

# "::Colour::text" is a message shown by the shop window; any other line goes to its details.
function Say($color, $text) { Write-Host "::${color}::$text" }
trap {
  Say Red "Échec : $_. Rien n'est perdu : corrigez la cause, puis recommencez."
  exit 1
}

$App = Split-Path -Parent $PSScriptRoot
$Data = Join-Path $env:ProgramData 'VenteWeb'
$Node = Join-Path $App 'node\node.exe'
$Pg = Join-Path $App 'pgsql\bin'
$EnvFile = Join-Path $Data '.env'
$Services = Join-Path $Data 'services'
$Utf8 = New-Object System.Text.UTF8Encoding $false
$AppName = (Get-Content (Join-Path $App 'nom.json') -Raw -Encoding UTF8 | ConvertFrom-Json).name
$Version = (Get-Content (Join-Path $App 'version.txt') -Raw).Trim()

# PostgreSQL's own messages in plain English: its French ones reach the window unreadable (T-121).
$env:LC_MESSAGES = 'C'

function Step($text) { Say Cyan $text }

function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what (code $LASTEXITCODE)" } }

function Read-EnvFile($path) {
  $values = [ordered]@{}
  if (Test-Path $path) {
    foreach ($line in [IO.File]::ReadAllLines($path)) {
      if ($line -match '^\s*([A-Z0-9_]+)=(.*)$') { $values[$Matches[1]] = $Matches[2].Trim() }
    }
  }
  return $values
}

function Write-EnvFile($path, $values) {
  $lines = foreach ($key in $values.Keys) { "$key=$($values[$key])" }
  [IO.File]::WriteAllText($path, (($lines -join "`n") + "`n"), $Utf8)
}

# A Windows service run by WinSW: its XML is read at each start, so an update only rewrites it.
function Install-AppService($id, $title, $exe, $arguments, $depend) {
  $x = { param($text) [Security.SecurityElement]::Escape($text) }
  $dependLine = if ($depend) { "<depend>$depend</depend>" } else { '' }
  $xml = @"
<service>
  <id>$id</id>
  <name>$(& $x "$AppName - $title")</name>
  <description>$(& $x "$title ($AppName, version $Version)")</description>
  <executable>$(& $x $exe)</executable>
  <arguments>$(& $x $arguments)</arguments>
  <workingdirectory>$(& $x $App)</workingdirectory>
  <startmode>Automatic</startmode>
  $dependLine
  <onfailure action="restart" delay="10 sec"/>
  <resetfailure>1 hour</resetfailure>
  <logpath>$(& $x (Join-Path $Data 'journaux'))</logpath>
  <log mode="roll-by-size"><sizeThreshold>10240</sizeThreshold><keepFiles>8</keepFiles></log>
  <env name="VW_APP" value="$(& $x ($App -replace '\\', '/'))"/>
  <env name="VW_DATA" value="$(& $x ($Data -replace '\\', '/'))"/>
</service>
"@
  Copy-Item (Join-Path $App 'winsw.exe') (Join-Path $Services "$id.exe") -Force
  [IO.File]::WriteAllText((Join-Path $Services "$id.xml"), $xml, $Utf8)
  if (-not (Get-Service $id -ErrorAction SilentlyContinue)) {
    & (Join-Path $Services "$id.exe") install | Out-Null
    Check "Création du service $id"
  }
}

# Stopped before anything moves: they hold the ports chosen below and the files of their folder.
function Stop-AppServices {
  foreach ($id in 'VenteWeb-Distant', 'VenteWeb-Caddy', 'VenteWeb-DNS', 'VenteWeb-API', 'VenteWeb-PostgreSQL') {
    if (Get-Service $id -ErrorAction SilentlyContinue) { Stop-Service $id -Force }
  }
}

# A TCP port nobody listens on, and that Windows lets a program take (Hyper-V and WSL reserve
# whole ranges without listening on them).
function Test-FreePort([int]$port) {
  if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { return $false }
  try {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Any, $port)
    $listener.Start()
    $listener.Stop()
    return $true
  } catch { return $false }
}

# T-111: a port another program holds never stops the installation. The application keeps the
# port it had while still free (the tablets keep their address), else takes the first free one.
function Select-Port($had, [int[]]$wanted) {
  foreach ($port in @($had | Where-Object { $_ }) + $wanted) { if (Test-FreePort $port) { return [string]$port } }
  throw "aucun port libre de $($wanted[0]) à $($wanted[-1])"
}

# The local DNS answers on the LAN address, port 53 (UDP): the tablets ask there, never elsewhere.
function Test-FreeDns([string]$address) {
  try {
    ([Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Parse($address), 53))).Close()
    return $true
  } catch { return $false }
}

Write-Host "$AppName — installation ou mise à jour (version $Version)"
Write-Host "Application : $App"
Write-Host "Données     : $Data"

# T-111: a folder on a USB key or a network share, or in a user's documents, may leave with them;
# the application then runs from its copy in C:\VenteWeb (window and guide included).
$folder = Split-Path -Parent $App
$fixed = try { [IO.DriveInfo]::new([IO.Path]::GetPathRoot($folder)).DriveType -eq 'Fixed' } catch { $false }
$users = Split-Path -Parent $env:USERPROFILE
if (-not $fixed -or $folder.StartsWith("$users\", [StringComparison]::OrdinalIgnoreCase)) {
  $copy = Join-Path "$env:SystemDrive\VenteWeb" (Split-Path -Leaf $folder)
  for ($n = 2; (Test-Path $copy) -and -not (Test-Path (Join-Path $copy 'app\version.txt')); $n++) {
    $copy = Join-Path "$env:SystemDrive\VenteWeb" "$(Split-Path -Leaf $folder)-$n"
  }
  Step "Copie du dossier dans $copy"
  Stop-AppServices
  & robocopy $folder $copy /MIR /R:3 /W:2 /NFL /NDL /NJH /NJS /NP | Out-Null
  if ($LASTEXITCODE -ge 8) {
    throw "copie dans $copy (code $LASTEXITCODE) : fermez la fenêtre « Gestion du magasin » ouverte depuis ce dossier"
  }
  Write-Host "L'application tourne depuis $copy : le dossier d'origine peut être retiré."
  & (Join-Path $PSHOME 'powershell.exe') -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Join-Path $copy 'app\scripts\installer.ps1')
  $code = $LASTEXITCODE
  if ($code -eq 0) { Remove-Item (Join-Path $App 'installation.env') -Force -ErrorAction SilentlyContinue }
  exit $code
}

Step 'Arrêt des services'
Stop-AppServices

Step 'Dossier des données'
$first = -not (Test-Path (Join-Path $Data 'pgdata\PG_VERSION'))
foreach ($dir in 'pgdata', 'fichiers', 'sauvegardes', 'caddy', 'journaux', 'services') {
  New-Item -ItemType Directory -Force -Path (Join-Path $Data $dir) | Out-Null
}
# SYSTEM and Administrators only (SIDs: the names change with the Windows language);
# PostgreSQL runs as NetworkService and must also reach its binaries.
& icacls $Data /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' /Q | Out-Null
Check 'Droits du dossier des données'
& icacls (Join-Path $Data 'pgdata') /grant '*S-1-5-20:(OI)(CI)M' /Q | Out-Null
Check 'Droits du dossier de la base'
& icacls (Join-Path $App 'pgsql') /grant '*S-1-5-20:(OI)(CI)RX' /Q | Out-Null
Check 'Droits des programmes PostgreSQL'
# The shop logo printed on its documents (H80); a folder built without one keeps the installed one.
$logo = Join-Path $App 'logo-client.png'
if (Test-Path $logo) { Copy-Item $logo (Join-Path $Data 'fichiers\logo-client.png') -Force }

Step 'Paramètres (.env)'
$values = Read-EnvFile $EnvFile
$client = Join-Path $App 'installation.env'
foreach ($pair in (Read-EnvFile $client).GetEnumerator()) { $values[$pair.Key] = $pair.Value }
if (-not $values['POSTGRES_PASSWORD']) {
  foreach ($line in (& $Node (Join-Path $PSScriptRoot 'secrets.mjs'))) {
    $key, $value = $line -split '=', 2
    $values[$key] = $value
  }
  Check 'Création des secrets'
}
# Without a domain the shop is served on its LAN only, at https://LAN_IP (ADR-0009), and on this
# PC at https://localhost. The address is this PC's own, found again at each start (T-109).
# A domain without its OVH keys gets no certificate (T-111): the shop is then served on its LAN.
$local = -not $values['APP_DOMAIN']
$values['LAN_IP'] = Get-ShopAddress $values['LAN_IP']
$missing = @('OVH_APPLICATION_KEY', 'OVH_APPLICATION_SECRET', 'OVH_CONSUMER_KEY' | Where-Object { -not $values[$_] })
if (-not $local -and $missing.Count -gt 0) {
  Say Yellow "Clés OVH absentes ($($missing -join ', ')) : le magasin est installé sur son réseau local, sans le domaine $($values['APP_DOMAIN'])."
  $values['APP_DOMAIN'] = ''
  $local = $true
}
# Ports: see Select-Port. The database and the API are reached from this PC only: a new install
# takes neither 5432 nor 3000, often taken by another PostgreSQL or a development tool, nor 49152 and up, where Windows
# reserves ranges anew at each start (Hyper-V).
$values['DB_PORT'] = Select-Port $values['DB_PORT'] (15432..15531)
$values['API_PORT'] = Select-Port $values['API_PORT'] (13000..13099)
$values['HTTPS_PORT'] = Select-Port $values['HTTPS_PORT'] (@(443) + (8443..8542))
$values['HTTP_PORT'] = Select-Port $values['HTTP_PORT'] (@(80) + (8080..8179))
foreach ($key in 'DB_PORT', 'API_PORT', 'HTTPS_PORT', 'HTTP_PORT') { Write-Host "$key : $($values[$key])" }
$dbPort = $values['DB_PORT']
$apiHealth = "http://127.0.0.1:$($values['API_PORT'])/healthz"
# What the tablets type: the port only when it is not the usual one.
$https = if ($values['HTTPS_PORT'] -eq '443') { '' } else { ":$($values['HTTPS_PORT'])" }
$http = if ($values['HTTP_PORT'] -eq '80') { '' } else { ":$($values['HTTP_PORT'])" }
$address = if ($local) { $values['LAN_IP'] } else { $values['APP_DOMAIN'] }
if (-not $values['OVH_ENDPOINT']) { $values['OVH_ENDPOINT'] = 'ovh-eu' }
if (-not $values['VAPID_SUBJECT']) { $values['VAPID_SUBJECT'] = "https://$address$https" }
$values['NODE_ENV'] = 'production'
$values['APP_NAME'] = "`"$AppName`""
$values['API_HOST'] = '127.0.0.1'
$values['TZ'] = 'Indian/Antananarivo'
$values['LOG_LEVEL'] = 'info'
$values['FILES_DIR'] = Join-Path $Data 'fichiers'
$values['BACKUP_STATUS_FILE'] = Join-Path $Data 'derniere-sauvegarde.txt'
$values['DATABASE_URL'] = "postgresql://vente_web_api:$($values['API_PASSWORD'])@127.0.0.1:$dbPort/vente_web"
$values['MIGRATION_DATABASE_URL'] = "postgresql://vente_web:$($values['OWNER_PASSWORD'])@127.0.0.1:$dbPort/vente_web"
# The key of the OVH vault (rclone crypt, T-081): kept on a sealed envelope out of the shop,
# the only way to read the backups once this server is lost. Hex: copied by hand.
$newVaultKey = $values['BACKUP_S3_BUCKET'] -and -not $values['BACKUP_PASSPHRASE']
if ($newVaultKey) {
  $bytes = New-Object byte[] 16
  [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
  $values['BACKUP_PASSPHRASE'] = (($bytes | ForEach-Object { $_.ToString('x2') }) -join '') -replace '(.{4})(?!$)', '$1-'
}
Write-EnvFile $EnvFile $values
if (Test-Path $client) { Remove-Item $client -Force }
if ($newVaultKey) {
  # Shown by the window only, never in its details nor in a log.
  Write-Host "::Secret-coffre::$($values['BACKUP_PASSPHRASE'])"
}
$remote = -not $local -and [bool]$values['WG_PRIVATE_KEY']
# rclone serves the vault only (T-081): kept in the data folder, so an update without it keeps it.
if (Test-Path (Join-Path $App 'rclone.exe')) { Copy-Item (Join-Path $App 'rclone.exe') $Data -Force }

$env:PGPASSWORD = $values['POSTGRES_PASSWORD']
$pgdata = Join-Path $Data 'pgdata'
$psql = Join-Path $Pg 'psql.exe'
if ($first) {
  Step 'Création de la base PostgreSQL'
  $pwfile = Join-Path $Data 'pw.tmp'
  [IO.File]::WriteAllText($pwfile, $values['POSTGRES_PASSWORD'], $Utf8)
  # Started as administrator, initdb gives those rights up at once: only this user's own rights
  # still count for it, and the data folder gives it none. Granted here, taken back below (T-121).
  $me = '*' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
  try {
    & icacls $pgdata /grant "${me}:(OI)(CI)M" /Q | Out-Null
    Check 'Droits du dossier de la base'
    & icacls $pwfile /grant "${me}:R" /Q | Out-Null
    Check 'Droits du mot de passe de la base'
    & (Join-Path $Pg 'initdb.exe') -D $pgdata -U postgres "--pwfile=$pwfile" -E UTF8 --locale=C `
      --locale-provider=icu --icu-locale=fr -A scram-sha-256
    $code = $LASTEXITCODE
  } finally {
    Remove-Item $pwfile -Force
    & icacls $pgdata /remove:g $me /Q | Out-Null
  }
  if ($code -ne 0) { throw "initdb (code $code)" }
  Add-Content -Path (Join-Path $pgdata 'postgresql.conf') -Encoding Ascii -Value @(
    "listen_addresses = '127.0.0.1'", 'logging_collector = on')
}

# Registered again at each run: the application folder of a new version may sit elsewhere. The
# port is on its command line, which wins over postgresql.conf (5432 there before T-111).
Step 'Service PostgreSQL'
if (Get-Service 'VenteWeb-PostgreSQL' -ErrorAction SilentlyContinue) {
  Stop-Service 'VenteWeb-PostgreSQL' -Force
  & (Join-Path $Pg 'pg_ctl.exe') unregister -N VenteWeb-PostgreSQL
  Check "Retrait de l'ancien service PostgreSQL"
}
& (Join-Path $Pg 'pg_ctl.exe') register -N VenteWeb-PostgreSQL -U 'NT AUTHORITY\NetworkService' `
  -D $pgdata -S auto -w -o "-p $dbPort"
Check 'Création du service PostgreSQL'
Start-Service 'VenteWeb-PostgreSQL'

$exists = & $psql -h 127.0.0.1 -p $dbPort -U postgres -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'vente_web'"
Check 'Connexion à PostgreSQL'
if ($exists -eq '1') {
  Step 'Sauvegarde avant mise à jour'
  $dump = Join-Path $Data ("sauvegardes\avant-mise-a-jour-{0:yyyyMMdd-HHmmss}.dump" -f (Get-Date))
  & (Join-Path $Pg 'pg_dump.exe') -h 127.0.0.1 -p $dbPort -U postgres -Fc -f $dump vente_web
  Check 'Sauvegarde (pg_dump)'
  Write-Host "Sauvegarde : $dump"
}

Step 'Rôles et base'
$owner = $values['OWNER_PASSWORD']
$api = $values['API_PASSWORD']
@"
SELECT 'CREATE ROLE vente_web LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'vente_web') \gexec
SELECT 'CREATE ROLE vente_web_api LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'vente_web_api') \gexec
ALTER ROLE vente_web PASSWORD '$owner';
ALTER ROLE vente_web_api PASSWORD '$api';
SELECT 'CREATE DATABASE vente_web OWNER vente_web' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'vente_web') \gexec
REVOKE ALL ON DATABASE vente_web FROM PUBLIC;
GRANT CONNECT ON DATABASE vente_web TO vente_web_api;
"@ | & $psql -h 127.0.0.1 -p $dbPort -U postgres -d postgres -q -v ON_ERROR_STOP=1
Check 'Rôles et base'
Remove-Item Env:\PGPASSWORD

Step 'Migrations de la base'
& $Node "--env-file=$EnvFile" (Join-Path $App 'api\dist\cli\migrate.js')
Check 'Migrations'

Step "Services de l'application"
$envArg = "--env-file=`"$EnvFile`""
Install-AppService 'VenteWeb-API' 'API' $Node "$envArg `"$(Join-Path $App 'api\dist\index.js')`"" 'VenteWeb-PostgreSQL'
# The local DNS only answers the shop's domain on the LAN: none without a domain, nor when another
# program of this PC holds port 53 (T-111): the box must then answer the domain itself.
$dns = -not $local -and (Test-FreeDns $values['LAN_IP'])
if (-not $local -and -not $dns) {
  Say Yellow "Le port 53 (DNS) est pris par un autre programme : pas de DNS local. La box doit renvoyer $($values['APP_DOMAIN']) vers $($values['LAN_IP'])."
}
if (-not $dns) {
  if (Get-Service 'VenteWeb-DNS' -ErrorAction SilentlyContinue) {
    & (Join-Path $Services 'VenteWeb-DNS.exe') uninstall | Out-Null
    Check 'Retrait du service DNS local'
  }
} else {
  Install-AppService 'VenteWeb-DNS' 'DNS local' $Node "$envArg `"$(Join-Path $PSScriptRoot 'dns-local.mjs')`"" $null
}
$caddy = Join-Path $App 'caddy\caddy.exe'
$caddyArgs = { param($file) "run --adapter caddyfile --config `"$(Join-Path $App "caddy\$file")`" --envfile `"$EnvFile`"" }
$caddyFile = if ($local) { 'Caddyfile-local' } else { 'Caddyfile' }
Install-AppService 'VenteWeb-Caddy' 'HTTPS' $caddy (& $caddyArgs $caddyFile) $null

if ($remote) {
  Step 'Accès distant (WireGuard)'
  $wg = Join-Path $env:ProgramFiles 'WireGuard\wireguard.exe'
  if (-not (Test-Path $wg)) {
    $msi = Join-Path $App 'wireguard.msi'
    $setup = Start-Process msiexec.exe -Wait -PassThru -ArgumentList @('/i', "`"$msi`"", '/qn', 'DO_NOT_LAUNCH=1')
    if ($setup.ExitCode -ne 0) { throw "Installation de WireGuard (code $($setup.ExitCode))" }
  }
  $conf = Join-Path $Data 'VenteWeb.conf'
  $tunnel = @(
    '[Interface]', "PrivateKey = $($values['WG_PRIVATE_KEY'])", "Address = $($values['WG_ADDRESS'])/32", '',
    '[Peer]', "PublicKey = $($values['RELAY_PUBLIC_KEY'])", "Endpoint = $($values['RELAY_ENDPOINT'])",
    "AllowedIPs = $($values['RELAY_WG_IP'])/32", 'PersistentKeepalive = 25')
  [IO.File]::WriteAllText($conf, (($tunnel -join "`n") + "`n"), $Utf8)
  if (Get-Service 'WireGuardTunnel$VenteWeb' -ErrorAction SilentlyContinue) {
    Restart-Service 'WireGuardTunnel$VenteWeb' -Force
  } else {
    & $wg /installtunnelservice $conf
    Check 'Tunnel WireGuard'
  }
  Install-AppService 'VenteWeb-Distant' 'accès distant' $caddy (& $caddyArgs 'Caddyfile-distant') $null
}

Step 'Pare-feu'
$rules = @(@{ Name = 'VenteWeb HTTPS'; Protocol = 'TCP'; Port = @($values['HTTP_PORT'], $values['HTTPS_PORT']); From = 'Any' })
if ($dns) { $rules += @{ Name = 'VenteWeb DNS'; Protocol = 'UDP'; Port = @('53'); From = 'LocalSubnet' } }
Remove-NetFirewallRule -DisplayName 'VenteWeb DNS' -ErrorAction SilentlyContinue
foreach ($rule in $rules) {
  Remove-NetFirewallRule -DisplayName $rule.Name -ErrorAction SilentlyContinue
  New-NetFirewallRule -DisplayName $rule.Name -Direction Inbound -Action Allow -Profile Any `
    -Protocol $rule.Protocol -LocalPort $rule.Port -RemoteAddress $rule.From | Out-Null
}

Step 'Démarrage'
# A stop asked from the shop window ends with the installation (T-114).
Remove-Item (Join-Path $Data 'arret-volontaire') -Force -ErrorAction SilentlyContinue
$started = @('VenteWeb-API', 'VenteWeb-Caddy')
if ($dns) { $started += 'VenteWeb-DNS' }
if ($remote) { $started += 'VenteWeb-Distant' }
foreach ($id in $started) { Start-Service $id }
$healthy = $false
foreach ($attempt in 1..30) {
  try {
    $health = Invoke-WebRequest -UseBasicParsing -TimeoutSec 2 $apiHealth
    if ($health.StatusCode -eq 200) { $healthy = $true; break }
  } catch { Start-Sleep -Seconds 2 }
}
if (-not $healthy) { throw "L'API ne répond pas : voir $Data\journaux\VenteWeb-API.err.log" }
Write-Host 'API : en marche.'

if ($local) {
  # Caddy creates its authority on first start; this PC trusts it like any tablet (appareils/).
  $root = Join-Path $Data 'caddy\pki\authorities\local\root.crt'
  foreach ($attempt in 1..30) { if (Test-Path $root) { break }; Start-Sleep -Seconds 1 }
  if (-not (Test-Path $root)) { throw "Certificat du magasin absent : voir $Data\journaux\VenteWeb-Caddy.err.log" }
  Import-Certificate -FilePath $root -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
  Write-Host 'Certificat du magasin : approuvé sur ce PC.'
}

# Every 15 minutes as SYSTEM (SID: the name changes with the Windows language); a run due while
# one still goes is skipped, never doubled. Run once now.
Step 'Sauvegardes automatiques'
$backupTask = 'VenteWeb-Sauvegarde'
$action = New-ScheduledTaskAction -Execute $Node -WorkingDirectory $App `
  -Argument "$envArg `"$(Join-Path $PSScriptRoot 'sauvegarde.mjs')`""
$trigger = New-ScheduledTaskTrigger -Daily -At '00:00'
$trigger.Repetition = (New-ScheduledTaskTrigger -Once -At '00:00' `
    -RepetitionInterval (New-TimeSpan -Minutes 15) -RepetitionDuration (New-TimeSpan -Days 1)).Repetition
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew `
  -ExecutionTimeLimit (New-TimeSpan -Hours 2)
$system = New-ScheduledTaskPrincipal -UserId 'S-1-5-18' -LogonType ServiceAccount -RunLevel Highest
Register-ScheduledTask -TaskName $backupTask -Action $action -Trigger $trigger -Settings $settings `
  -Principal $system -Force | Out-Null
Start-ScheduledTask -TaskName $backupTask
Write-Host "Toutes les 15 minutes ; journal : $Data\journaux\sauvegarde.log"
if (-not $values['BACKUP_S3_BUCKET']) {
  Write-Host 'Sauvegardes sur ce PC et le disque externe (pas de coffre OVH).'
}

$adminDone = Join-Path $Services 'premier-admin.ok'
if (-not (Test-Path $adminDone)) {
  Step 'Premier compte admin'
  $created = & $Node "--env-file=$EnvFile" (Join-Path $App 'api\dist\cli\admin-bootstrap.js') `
    --identifiant $env:VW_ADMIN_ID --nom $env:VW_ADMIN_NAME
  Check 'Création du premier admin'
  foreach ($line in $created) {
    if ($line -match '^Mot de passe provisoire.* : (\S+)$') { $line = "::Secret-admin::$($Matches[1])" }
    Write-Host $line
  }
  New-Item -ItemType File -Path $adminDone -Force | Out-Null
}

# What is installed, and from which folder: read by the shop window.
[IO.File]::WriteAllText((Join-Path $Data 'installation.txt'), "$Version`n$App`n", $Utf8)
$window = Join-Path (Split-Path -Parent $App) 'Gestion du magasin.exe'
# The one-file installer leaves this mark when its « shortcut on the Desktop » box was unticked (T-113).
if ((Test-Path $window) -and -not (Test-Path (Join-Path $App 'sans-raccourci-bureau'))) {
  $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut(
    (Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Gestion du magasin.lnk'))
  $shortcut.TargetPath = $window
  $shortcut.WorkingDirectory = Split-Path -Parent $App
  $shortcut.Save()
}

if ($local -and $address -eq '127.0.0.1') {
  Write-Host "Aucun réseau : l'application s'ouvre sur ce PC seulement, à https://localhost$https."
} elseif ($local) {
  Write-Host "Sur ce PC : https://localhost$https"
  Write-Host "Tablettes et autres PC : https://$address$https"
  Write-Host "Première fois sur chaque appareil : ouvrir http://$address$http et installer le certificat du magasin."
  Write-Host "Pour que cette adresse ne change pas, la box doit la réserver à ce serveur."
} else {
  Write-Host "Tablettes et PC : https://$address$https"
  Write-Host "La box doit donner $($values['LAN_IP']) comme DNS (DHCP) et cette adresse fixe au serveur."
}
Say Green "Terminé : $AppName $Version est en service."
