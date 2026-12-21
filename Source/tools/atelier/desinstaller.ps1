<#
  Efface de ce PC une installation de Vente Web et toutes ses données (T-117, H91) : services Windows, tunnel d'accès
  distant, tâche de sauvegarde, règles du pare-feu, certificat du magasin, raccourci du Bureau, C:\ProgramData\VenteWeb
  (bases de ventes, sauvegardes, paramètres, journaux), puis le dossier de l'installation lui-même.
  Outil du concepteur : lancé par l'atelier (« Effacer l'installation de ce PC »), jamais livré au magasin.
  Sans droits d'administrateur, il se relance avec (fenêtre « Oui » de Windows), puis recopie ce qu'il a fait.
#>
param([string]$Journal)
$ErrorActionPreference = 'Stop'

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  $log = Join-Path $env:TEMP ('VenteWeb-effacement-' + [guid]::NewGuid().ToString('N') + '.txt')
  try {
    $elevated = Start-Process (Join-Path $PSHOME 'powershell.exe') -Verb RunAs -WindowStyle Hidden -Wait -PassThru `
      -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$PSCommandPath`"",
        '-Journal', "`"$log`"")
  } catch {
    Write-Host "::Red::Rien n'a été effacé : la fenêtre de Windows qui demande l'accord a été refusée ($($_.Exception.Message))."
    exit 1
  }
  $code = if ($elevated -and $null -ne $elevated.ExitCode) { [int]$elevated.ExitCode } else { 1 }
  if (Test-Path $log) {
    Get-Content -Encoding UTF8 $log | ForEach-Object { Write-Host $_ }
    Remove-Item -Force $log -ErrorAction SilentlyContinue
  } else {
    Write-Host "::Red::L'effacement n'a produit aucun compte rendu (code $code) : rien n'est sûr d'avoir été effacé."
    if ($code -eq 0) { $code = 1 }
  }
  exit $code
}

function Say([string]$color, [string]$text) {
  $line = if ($color) { "::$($color)::$text" } else { $text }
  Write-Host $line
  if ($Journal) { Add-Content -Encoding UTF8 -LiteralPath $Journal -Value $line }
}

# Removes a whole folder, long paths included (node_modules goes past 260 characters); retries while the
# processes just stopped release their files.
function Remove-Folder([string]$path) {
  # rd writes « access denied » to stderr on a locked file: under Stop that would end the script at the first try.
  $ErrorActionPreference = 'Continue'
  foreach ($attempt in 1..6) {
    if (-not (Test-Path -LiteralPath $path)) { return $true }
    & (Join-Path $env:SystemRoot 'System32\cmd.exe') /d /c rd /s /q "\\?\$path" 2>&1 | Out-Null
    if (-not (Test-Path -LiteralPath $path)) { return $true }
    Start-Sleep -Seconds 2
  }
  return $false
}

try {
  $data = Join-Path $env:ProgramData 'VenteWeb'
  $services = 'VenteWeb-Distant', 'VenteWeb-Caddy', 'VenteWeb-DNS', 'VenteWeb-API', 'VenteWeb-PostgreSQL'
  $tunnel = 'WireGuardTunnel$VenteWeb'

  # The installation folder: written by installer.ps1 (version, then its « app » folder), else the database service.
  $app = $null
  $info = Join-Path $data 'installation.txt'
  if (Test-Path $info) {
    $lines = @(Get-Content -Encoding UTF8 $info | Where-Object { $_.Trim() })
    if ($lines.Count -ge 2) { $app = $lines[1].Trim() }
  }
  if (-not $app) {
    $db = Get-CimInstance Win32_Service -Filter "Name='VenteWeb-PostgreSQL'" -ErrorAction SilentlyContinue
    if ($db -and $db.PathName -match '^"?(.+?\\app)\\pgsql\\bin\\pg_ctl\.exe') { $app = $Matches[1] }
  }
  $folder = $null
  if ($app) {
    $app = [IO.Path]::GetFullPath($app).TrimEnd('\')
    $candidate = Split-Path -Parent $app
    # Only the folder of a Vente Web installation (« app » folder with its version), never a drive, a system or
    # user folder, a folder that holds one of those, nor the folder of this very tool (the sources, Dist).
    $isInstall = (Split-Path -Leaf $app) -eq 'app' -and (Test-Path -LiteralPath (Join-Path $app 'version.txt'))
    $isRoot = [IO.Path]::GetPathRoot($candidate).TrimEnd('\') -eq $candidate
    $users = Split-Path -Parent $env:USERPROFILE
    $protected = @($env:SystemRoot, $env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:USERPROFILE, $env:ProgramData,
      $users, $PSScriptRoot, (Get-Location).Path, [Environment]::GetFolderPath('Desktop'),
      [Environment]::GetFolderPath('MyDocuments'), [Environment]::GetFolderPath('CommonDesktopDirectory')) |
      Where-Object { $_ } | ForEach-Object { $_.TrimEnd('\') }
    $unsafe = @($protected | Where-Object {
      $_ -eq $candidate -or $_.StartsWith($candidate + '\', [StringComparison]::OrdinalIgnoreCase)
    }).Count -gt 0
    $unsafe = $unsafe -or (Split-Path -Parent $candidate) -eq $users
    if ($isInstall -and -not $isRoot -and -not $unsafe) { $folder = $candidate }
    elseif (Test-Path $candidate) { Say 'Yellow' "Le dossier $candidate n'est pas reconnu comme une installation : il est laissé en place." }
  }

  $installed = @(@($tunnel) + $services | Where-Object { Get-Service -Name $_ -ErrorAction SilentlyContinue })
  if (-not $folder -and -not $installed.Count -and -not (Test-Path -LiteralPath $data)) {
    Say 'Green' "Rien à effacer : aucune installation de Vente Web sur ce PC."
    exit 0
  }

  Say 'Cyan' 'Arrêt des services de Vente Web…'
  foreach ($id in @($tunnel) + $services) {
    if (Get-Service -Name $id -ErrorAction SilentlyContinue) { Stop-Service -Name $id -Force -ErrorAction SilentlyContinue }
  }
  if (Get-Service -Name $tunnel -ErrorAction SilentlyContinue) {
    $wg = Join-Path $env:ProgramFiles 'WireGuard\wireguard.exe'
    if (Test-Path $wg) { & { $ErrorActionPreference = 'Continue'; & $wg /uninstalltunnelservice VenteWeb 2>&1 | Out-Null } }
  }
  foreach ($id in $services + @($tunnel)) {
    if (Get-Service -Name $id -ErrorAction SilentlyContinue) {
      & (Join-Path $env:SystemRoot 'System32\sc.exe') delete $id | Out-Null
      Say '' "Service supprimé : $id"
    }
  }

  # A program still running from these folders (database, API, the shop window) would keep its files locked.
  $roots = @($data) + @($folder | Where-Object { $_ }) | ForEach-Object { $_.TrimEnd('\') + '\' }
  Get-CimInstance Win32_Process | Where-Object {
    $path = $_.ExecutablePath
    $_.ProcessId -ne $PID -and $path -and @($roots | Where-Object { $path.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0
  } | ForEach-Object {
    Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
    Say '' "Programme arrêté : $($_.Name)"
  }

  Say 'Cyan' 'Retrait de la sauvegarde automatique, du pare-feu et du certificat…'
  if (Get-ScheduledTask -TaskName 'VenteWeb-Sauvegarde' -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName 'VenteWeb-Sauvegarde' -Confirm:$false
  }
  Remove-NetFirewallRule -DisplayName 'VenteWeb HTTPS' -ErrorAction SilentlyContinue
  Remove-NetFirewallRule -DisplayName 'VenteWeb DNS' -ErrorAction SilentlyContinue
  $root = Join-Path $data 'caddy\pki\authorities\local\root.crt'
  if (Test-Path $root) {
    $thumbprint = (New-Object Security.Cryptography.X509Certificates.X509Certificate2 $root).Thumbprint
    Get-ChildItem Cert:\LocalMachine\Root | Where-Object { $_.Thumbprint -eq $thumbprint } | Remove-Item -Force
  }
  $shortcut = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Gestion du magasin.lnk'
  if (Test-Path $shortcut) {
    $target = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath
    $ours = $folder -and $target -and $target.StartsWith($folder + '\', [StringComparison]::OrdinalIgnoreCase)
    if ($ours -or -not ($target -and (Test-Path $target))) { Remove-Item -Force $shortcut }
  }

  Say 'Cyan' 'Effacement des bases de données, des sauvegardes et des paramètres…'
  if (-not (Remove-Folder $data)) {
    Say 'Red' "$data n'a pas pu être effacé en entier : redémarrez le PC, puis recommencez."
    exit 1
  }
  if ($folder) {
    Say 'Cyan' "Effacement du dossier $folder…"
    if (-not (Remove-Folder $folder)) {
      Say 'Red' ("Les données sont effacées, mais pas tout le dossier $folder : fermez ce qui l'utilise encore " +
        "(Explorateur ouvert dessus, éditeur), puis recommencez.")
      exit 1
    }
  }
  $left = @(@($tunnel) + $services | Where-Object { Get-Service -Name $_ -ErrorAction SilentlyContinue })
  if ($left.Count) {
    Say 'Yellow' "Windows finira de retirer ces services au prochain redémarrage : $($left -join ', ')."
  }
  $what = if ($folder) { "le dossier $folder et toutes ses données" } else { 'toutes ses données' }
  Say 'Green' "Installation effacée de ce PC : $what."
  exit 0
} catch {
  Say 'Red' "L'effacement s'est arrêté : $($_.Exception.Message)"
  exit 1
}
