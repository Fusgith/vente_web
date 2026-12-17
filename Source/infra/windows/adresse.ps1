# The server's LAN address, found on this PC at each install and start (T-109): nobody types it,
# and a PC whose address changed, or that has no network at all, still opens the application.
# Dot-sourced by installer.ps1 and services.ps1.

# Kept while this PC still has it (an address reserved on the box never moves); else the address
# of the card that reaches the box; 127.0.0.1 without any network: the application then opens on
# this PC alone, at https://localhost.
function Get-ShopAddress([string]$current) {
  $own = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object {
      $_.IPAddress -ne '127.0.0.1' -and $_.IPAddress -notlike '169.254.*' -and $_.AddressState -eq 'Preferred' } |
    ForEach-Object { $_.IPAddress })
  if ($current -and $own -contains $current) { return $current }
  $routed = Get-NetIPConfiguration -ErrorAction SilentlyContinue |
    Where-Object { $_.IPv4DefaultGateway -and $_.NetAdapter.Status -eq 'Up' } |
    ForEach-Object { $_.IPv4Address.IPAddress } | Where-Object { $own -contains $_ } | Select-Object -First 1
  if ($routed) { return $routed }
  if ($own.Count -gt 0) { return $own[0] }
  return '127.0.0.1'
}

# Writes the address into the data .env when it changed; $true then: Caddy (and the local DNS)
# must restart to serve it.
function Update-ShopAddress([string]$envFile) {
  $lines = [Collections.Generic.List[string]]@([IO.File]::ReadAllLines($envFile))
  $index = -1
  for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^\s*LAN_IP=') { $index = $i } }
  $current = if ($index -ge 0) { ($lines[$index] -replace '^\s*LAN_IP=', '').Trim() } else { '' }
  $address = Get-ShopAddress $current
  if ($address -eq $current) { return $false }
  if ($index -ge 0) { $lines[$index] = "LAN_IP=$address" } else { $lines.Add("LAN_IP=$address") }
  [IO.File]::WriteAllText($envFile, (($lines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding $false))
  Write-Host "Adresse du serveur : $(if ($current) { $current } else { 'aucune' }) -> $address"
  return $true
}
