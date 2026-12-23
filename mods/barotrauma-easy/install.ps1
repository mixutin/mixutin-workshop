# Puts Easier Barotrauma in the game's LocalMods folder, or switches its strength.
param([ValidateSet('', 'light', 'normal', 'big')][string]$Strength = '', [string]$Game = '')
$ErrorActionPreference = 'Stop'
if (-not $Strength) {
  Write-Host "How much easier?`n  1  A little`n  2  Clearly (the normal choice)`n  3  Very easy"
  switch (Read-Host 'Type 1, 2 or 3') { '1' { $Strength = 'light' } '2' { $Strength = 'normal' } '3' { $Strength = 'big' } default { Write-Host 'Nothing was changed.'; exit 1 } }
}
if (-not $Game) {
  $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
  $libs = @($steam)
  $list = if ($steam) { Join-Path $steam 'steamapps\libraryfolders.vdf' }
  if ($list -and (Test-Path -LiteralPath $list)) { $libs += [regex]::Matches((Get-Content -LiteralPath $list -Raw), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' } }
  $Game = $libs | Where-Object { $_ } | ForEach-Object { Join-Path $_ 'steamapps\common\Barotrauma' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'Barotrauma.exe') } | Select-Object -First 1
}
if (-not $Game -or -not (Test-Path -LiteralPath (Join-Path $Game 'Barotrauma.exe'))) { Write-Host 'Barotrauma was not found on this PC.'; exit 1 }
if (Get-Process Barotrauma, DedicatedServer -ErrorAction SilentlyContinue) { Write-Host 'Close Barotrauma first, then try again. Nothing was changed.'; exit 1 }
$from = Join-Path $PSScriptRoot "presets\$Strength\Easier Barotrauma"
$to = Join-Path $Game 'LocalMods\Easier Barotrauma'
$files = Get-ChildItem -LiteralPath $from -File
if (Test-Path -LiteralPath $to) {
  $crew = Join-Path $to 'crew.xml'
  if (-not (Test-Path -LiteralPath $crew) -or -not (Select-String -LiteralPath $crew -SimpleMatch 'mixutineasy_' -Quiet)) { Write-Host "Another mod already uses this folder, so nothing was changed: $to"; exit 1 }
} else { New-Item -ItemType Directory -Path $to | Out-Null }
$files | Copy-Item -Destination $to -Force
Write-Host "Done. Easier Barotrauma is set to '$Strength'. The next time you start the game it uses this."
