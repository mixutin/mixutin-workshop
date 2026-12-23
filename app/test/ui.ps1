# Drives the real window against a made-up Steam folder: install, change settings, turn off and on, remove. ui.ps1 -Root <folder> -Server <url>
param([string]$Root, [string]$Server)
if (-not $Root -or -not (Test-Path "$Root\steam\steamapps")) { throw "Start stand-in.mjs first. Without its Steam folder this could change your own games." }
. "$PSScriptRoot\ui-tools.ps1"
$env:MIXUTIN_DATA = "$Root\data"; $env:MIXUTIN_STEAM = "$Root\steam"; $env:MIXUTIN_SERVER = $Server; $game = "$Root\steam\steamapps\common\Lego Star Wars Saga"
try {
  Start-App
  Check ($null -ne (Find-Item 'Multiversal Studios logo')) 'The logo is there'; Press 'Browse'; $f = Find-Box 'Search mods'; $f.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('zzz'); $none = Wait-For { -not $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Install 4 Players'))) }; $f.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('lego'); $null = Find-Item 'Install 4 Players'; Check $none 'Search finds the right mods'
  Press 'Install 4 Players'; Check (Wait-For { (Test-Path "$game\dinput8.dll") -and (Test-Path "$game\lsw4p.ini") }) 'Install puts both files in the game'
  Press 'How many: 3'; Check (Wait-For { (Get-Content "$game\lsw4p.ini" -Raw) -match '(?m)^count=3' }) 'Picking 3 players is saved'
  $t = Find-Box 'Player 2'; $t.SetFocus(); $t.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Vyzuu'); (Find-Box 'Player 3').SetFocus(); Check (Wait-For { (Get-Content "$game\lsw4p.ini" -Raw) -match '(?m)^p2=Vyzuu' }) 'A name is saved when you leave the box'
  Press '4 Players'; Check (Wait-For { -not (Test-Path "$game\dinput8.dll") -and -not (Test-Path "$game\lsw4p.ini") }) 'Turning it off empties the game folder'
  Press '4 Players'; Check (Wait-For { (Test-Path "$game\lsw4p.ini") -and (Get-Content "$game\lsw4p.ini" -Raw) -match '(?ms)^count=3.*^p2=Vyzuu' }) 'Turning it on brings the settings back'
  Start-Process "$PSScriptRoot\..\build\MixutinWorkshop.exe" 'mixutinworkshop://install/lsw-4-players'; $d = $null; Check (Wait-For { $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, '4 Players is already installed.'))) }) 'A link from the site reaches the open window'
  Press 'Remove 4 Players'; Start-Sleep -Milliseconds 500; Press 'Remove' # in the question
  Check (Wait-For { @(Get-ChildItem $game).Count -eq 1 }) 'Removing leaves only the game'; $null = Find-Item 'Install 4 Players'; Press 'Install 4 Players'; Check (Wait-For { Test-Path "$game\dinput8.dll" }) 'It can be installed again'; Start-Sleep 1
  $sw = Find-Item '4 Players'; $sw.SetFocus(); Press '4 Players'; Check (Wait-For { -not (Test-Path "$game\dinput8.dll") }) 'The switch works again after reinstalling'; Start-Sleep -Milliseconds 600; $f = $A::FocusedElement.Current; if ($f.ProcessId -ne $p.Id) { 'skip  The keyboard stays on the switch: another window is in front' } else { Check ($f.Name -eq '4 Players') "The keyboard stays on the switch ($($f.Name))" }; Press '4 Players'; $null = Wait-For { Test-Path "$game\dinput8.dll" }; Start-Sleep -Milliseconds 500
  Press 'My mods'; $null = Find-Item '4 Players'; Press 'Settings'; Press 'Minimize this app when a game starts'; Press 'Live black hole'; Press 'Live black hole'; Press 'Home'; $null = Find-Item 'Play LEGO Star Wars: The Complete Saga'; $see = Find-Item 'See 4 Players'; $see.SetFocus(); Press 'See 4 Players'; $null = Find-Item 'Remove 4 Players'; Start-Sleep -Milliseconds 500; $f = $A::FocusedElement.Current; if ($f.ProcessId -ne $p.Id) { 'skip  Keyboard on a new page: another window is in front' } else { Check ($f.Name -notmatch '^Remove|^4 Players$') "A new page doesn't put the keyboard on a risky button ($($f.Name))" }; Check $true 'Every page opens'
  $null = $p.CloseMainWindow(); Check ($p.WaitForExit(4000)) 'The window closes'; Check ((Get-Content "$Root\data\state.json" -Raw) -match '"minimize":true') 'Settings are remembered'
  # Without internet: the last list shows at once, and says so.
  $env:MIXUTIN_SERVER = 'http://10.255.255.1'; $t = Get-Date; Start-App
  $null = Find-Item 'See 4 Players'; Check (((Get-Date) - $t).TotalSeconds -lt 6) "Usable at once on a dead network ($([int]((Get-Date) - $t).TotalSeconds) s)"; for ($i = 0; $i -lt 3; $i++) { try { $null = Find-Item 'Try again'; break } catch {} }; Check ($i -lt 3) 'Then offers to try again'
} finally { Stop-App }
exit $script:bad
