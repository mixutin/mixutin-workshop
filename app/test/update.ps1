# Lets an older app update itself to the one in build\, under its old file name and the new one, and checks that nothing is lost and that the two never run side by side.
# update.ps1 -Root <folder> -Server <url> -Old <older exe>. Start stand-in.mjs with APP=<build\MixutinWorkshop.exe>.
param([string]$Root, [string]$Server, [string]$Old)
if (-not $Root -or -not (Test-Path "$Root\steam\steamapps")) { throw "Start stand-in.mjs first. Without its Steam folder this could change your own games." }
. "$PSScriptRoot\ui-tools.ps1"
$new = "$PSScriptRoot\..\build\MixutinWorkshop.exe"; $want = (Get-Item $new).VersionInfo.FileVersion; $env:MIXUTIN_STEAM = "$Root\steam"; $env:MIXUTIN_SERVER = $Server; $game = "$Root\steam\steamapps\common\Lego Star Wars Saga"; $env:MIXUTIN_LINK = "mixutinworkshop-test-$PID"; $key = "HKCU:\Software\Classes\$env:MIXUTIN_LINK"
function Open-Window($exe, $arguments) { if ($exe) { $script:p = if ($arguments) { Start-Process $exe $arguments -PassThru } else { Start-Process $exe -PassThru } }; $script:win = $null }
function Get-Mine { @(Get-CimInstance Win32_Process -Filter "Name='MixutinWorkshop.exe' OR Name='MultiversalStudios.exe'" | Where-Object { $_.ExecutablePath -like "$Root\*" }) }
function Wait-Window($title) { for ($i = 0; $i -lt 100; $i++) { foreach ($x in Get-Mine) { $w = $A::RootElement.FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, [int]$x.ProcessId))); if ($w -and $w.Current.Name -eq $title -and $w.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Browse')))) { $script:win = $w; $script:p = Get-Process -Id $x.ProcessId; return $true } }; Start-Sleep -Milliseconds 200 }; $false }
function Close-Mine { foreach ($x in Get-Mine) { $q = Get-Process -Id $x.ProcessId -ErrorAction SilentlyContinue; if ($q) { $null = $q.CloseMainWindow(); if (-not $q.WaitForExit(4000)) { Stop-Process -Id $q.Id } } } }
try {
  foreach ($name in 'MixutinWorkshop.exe', 'MultiversalStudios.exe') {
    $dir = "$Root\apps\$name"; New-Item -ItemType Directory -Force $dir | Out-Null; $exe = "$dir\$name"; Copy-Item $Old $exe; $env:MIXUTIN_DATA = "$Root\data-$name"
    Open-Window $exe 'mixutinworkshop://install/lsw-4-players'; Check (Wait-Window 'Mixutin Workshop') "$name`: the old app opens"
    $d = $null; Check (Wait-For { $script:d = $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ClassNameProperty, 'Window'))); $script:d }) "$name`: a link asks to install"; Press 'Install' $script:d; Check (Wait-For { Test-Path "$game\lsw4p.ini" }) "$name`: a mod is installed"
    $ini = Get-ChildItem $game -Filter *.ini | Select-Object -First 1; Add-Content $ini.FullName '; mine'; $files = (Get-ChildItem $game -Recurse -File | Get-FileHash).Hash -join ','
    Press "Update app to $($want -replace '\.0$')"; Check (Wait-Window 'Multiversal Studios') "$name`: updates itself and opens with the new name"
    Check ((Get-Item $exe).VersionInfo.FileVersion -eq $want -and (Get-Item $exe).VersionInfo.ProductName -eq 'Multiversal Studios') "$name`: the same file is the new version"
    Check (((Get-ChildItem $game -Recurse -File | Get-FileHash).Hash -join ',') -eq $files) "$name`: the mod and its settings are as they were"
    Check (Wait-For { -not (Test-Path "$exe.old") }) "$name`: the old file is cleaned up"
    Check ((Get-Item "$key\shell\open\command").GetValue('') -eq "`"$exe`" `"%1`"" -and (Get-Item $key).GetValue('') -eq 'URL:Multiversal Studios') "$name`: the link opens this file"
    # The old app next to it, with the same folder: it hands over to the open one.
    $side = "$dir\second"; New-Item -ItemType Directory -Force $side | Out-Null; foreach ($o in 'MixutinWorkshop.exe', 'MultiversalStudios.exe') { Copy-Item $Old "$side\$o"; $q = Start-Process "$side\$o" -PassThru; Check ($q.WaitForExit(8000) -and @(Get-Mine).Count -eq 1) "$name`: an old $o doesn't run next to it" }
    Close-Mine
    # And the other way round: the new app hands a link over to an open old one.
    Open-Window "$side\MixutinWorkshop.exe"; $null = Wait-Window 'Mixutin Workshop'; $q = Start-Process $exe 'mixutinworkshop://install/lsw-4-players' -PassThru; Check ($q.WaitForExit(8000) -and @(Get-Mine).Count -eq 1) "$name`: the new one doesn't run next to an open old one"
    Check (Wait-For { $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, '4 Players, mod page'))) }) "$name`: and its link still arrives"; Close-Mine
    Open-Window $exe; $null = Wait-Window 'Multiversal Studios'; Press 'See 4 Players'; Press 'Remove 4 Players'; $d = $null; if (Wait-For { $script:d = $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ClassNameProperty, 'Window'))); $script:d }) { Press 'Remove' $script:d }; Check (Wait-For { @(Get-ChildItem $game -Recurse -File).Count -eq 1 }) "$name`: removing it leaves only the game"; Close-Mine
  }
} finally { Close-Mine; Remove-Item $key -Recurse -ErrorAction SilentlyContinue }
exit $script:bad
