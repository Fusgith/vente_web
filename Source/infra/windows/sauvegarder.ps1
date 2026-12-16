# Runs a backup now (T-081): the scheduled task "VenteWeb-Sauvegarde" itself, so two backups
# never run at once; then shows the end of its log. Launched without a console by the shop window
# (tools/magasin, ADR-0011), as administrator.
#Requires -RunAsAdministrator
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false

# "::Colour::text" is a message shown by the shop window; any other line goes to its details.
function Say($color, $text) { Write-Host "::${color}::$text" }
trap {
  Say Red "Échec : $_"
  exit 1
}

$Task = 'VenteWeb-Sauvegarde'
$Log = Join-Path $env:ProgramData 'VenteWeb\journaux\sauvegarde.log'
if (-not (Get-ScheduledTask -TaskName $Task -ErrorAction SilentlyContinue)) {
  throw "Sauvegarde automatique absente : installez d'abord l'application."
}

Say Cyan 'Sauvegarde en cours'
Start-ScheduledTask -TaskName $Task
do { Start-Sleep -Seconds 2 } while ((Get-ScheduledTask -TaskName $Task).State -eq 'Running')
Get-Content $Log -Tail 5 -Encoding UTF8
$result = (Get-ScheduledTaskInfo -TaskName $Task).LastTaskResult
if ($result -ne 0) { throw "sauvegarde incomplète (code $result). Voir $Log" }
Say Green 'Sauvegarde terminée.'
