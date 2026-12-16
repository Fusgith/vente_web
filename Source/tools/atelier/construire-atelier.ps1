<#
  Construit Source\tools\atelier\VenteWeb-Atelier.exe (l'atelier du concepteur : essayer l'application, comptes et mots
  de passe de démonstration, version d'un client, GitHub, sans fenêtre de terminal) avec le compilateur C# fourni par
  Windows (.NET Framework 4.8) : rien à installer. Crée aussi le raccourci « Vente Web - Atelier » sur le Bureau.
  Lancé par « Ouvrir l'atelier.vbs » (racine du dépôt) quand l'atelier n'est pas encore construit ou que son code a changé.
  -Ouvrir : ouvre l'atelier à la fin (et montre l'erreur dans une fenêtre si la construction échoue).
#>
param([switch]$Ouvrir)
$ErrorActionPreference = 'Stop'
# Le dessin de l'icône utilise System.Drawing du .NET Framework : construire avec Windows PowerShell.
if ($PSVersionTable.PSEdition -eq 'Core') {
  $relance = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath)
  if ($Ouvrir) { $relance += '-Ouvrir' }
  & (Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe') @relance
  exit $LASTEXITCODE
}
$exe = Join-Path $PSScriptRoot 'VenteWeb-Atelier.exe'
$icone = Join-Path $env:TEMP 'VenteWeb-Atelier.ico'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
try {
  if (-not (Test-Path $csc)) { throw "Compilateur C# de Windows introuvable : $csc" }
  Add-Type -TypeDefinition (Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'Logo.cs')) -ReferencedAssemblies 'System.Drawing'
  [IO.File]::WriteAllBytes($icone, [VenteWebAtelier.Logo]::Ico())

  $fichiers = @(Get-ChildItem -Path $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName })
  $sortie = & $csc /nologo /target:winexe /codepage:65001 /utf8output /optimize+ "/win32icon:$icone" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll "/out:$exe" @fichiers
  $code = $LASTEXITCODE
  $sortie | ForEach-Object { Write-Host $_ }
  Remove-Item -Force $icone -ErrorAction SilentlyContinue
  if ($code -ne 0) { throw "La compilation de l'atelier a échoué. S'il est ouvert, fermez-le, puis relancez.`n`n$($sortie -join "`n")" }

  $shell = New-Object -ComObject WScript.Shell
  $lien = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Vente Web - Atelier.lnk'))
  # Le raccourci passe par le .vbs, qui reconstruit l'atelier quand son code a changé.
  $lien.TargetPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..\Ouvrir l''atelier.vbs'))
  $lien.WorkingDirectory = $PSScriptRoot
  $lien.IconLocation = "$exe,0"
  $lien.Description = "Outils du concepteur de Vente Web, sans fenêtre de terminal"
  $lien.Save()
  Write-Host "Atelier construit : $exe (raccourci « Vente Web - Atelier » sur le Bureau)" -ForegroundColor Green
  if ($Ouvrir) { Start-Process $exe }
} catch {
  if (-not $Ouvrir) { throw }
  # Lancé sans fenêtre par « Ouvrir l'atelier.vbs » : l'erreur est montrée dans une boîte de dialogue.
  Add-Type -AssemblyName System.Windows.Forms
  [void][Windows.Forms.MessageBox]::Show("$($_.Exception.Message)", 'Vente Web - Atelier', 'OK', 'Error')
  exit 1
}
