# Drives the real window through Baby Mode and Couch Co-op, from the list to removing them. guided.ps1 -Root <folder> -Server <url>, both from stand-in.mjs.
# It never presses "Copy and open Steam", so your clipboard and Steam stay as they are.
param([string]$Root, [string]$Server)
. "$PSScriptRoot\ui-tools.ps1"
$env:MIXUTIN_DATA = "$Root\data"; $env:MIXUTIN_STEAM = "$Root\steam"; $env:MIXUTIN_SERVER = $env:MIXUTIN_GITHUB = $Server; $env:MIXUTIN_PADS = '120ps'
$normal = "$Root\steam\steamapps\common\Devil May Cry HD Collection"; $copy = "$Root\steam\steamapps\content\app_631510\depot_631511"
function Files($dir) { if (Test-Path $dir) { (Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($dir.Length) + ':' + (Get-FileHash $_.FullName).Hash }) -join "`n" } }
function See($name) { [bool](Wait-For { $win.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $name))) }) }
function See-Like($text) { [bool](Wait-For { @($win.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { try { $_.Current.Name -like "*$text*" } catch { $false } }).Count }) }
function Log($text) { Add-Content "$Root\steam\logs\console_log.txt" "[$((Get-Date).ToString('yyyy-MM-dd HH:mm:ss', [cultureinfo]::InvariantCulture))] $text" -Encoding ascii }
$game = Files $normal; $co = 'Devil May Cry 3, 2018 version'
try {
  Start-App; Press 'Browse'; Press 'Install Baby Mode'; Check (Wait-For { (Test-Path "$normal\dinput8.dll") -and (Test-Path "$normal\babymode.ini") }) 'Baby Mode: Install puts both files in the game'
  Check (See 'Baby mode, 1 of 4') 'Baby Mode: the setup opens by itself'; Press 'Hold attack to keep the combo going'; Check (Wait-For { (Get-Content "$normal\babymode.ini" -Raw) -match '(?m)^hold=0' }) 'Baby Mode: a choice is saved right away'
  Press 'Next'; $null = See 'On and off, 2 of 4'; Press 'Next'; Check (See 'Games, 3 of 4') 'Baby Mode: it asks for the games'; Press 'Devil May Cry 2'; Check (Wait-For { (Get-Content "$normal\babymode.ini" -Raw) -match '(?m)^dmc2=0' }) 'Baby Mode: a game can be left out'
  Press 'Next'; Check ((See 'How to play, 4 of 4') -and (See-Like 'Press F8 on the keyboard')) 'Baby Mode: the last page shows how to use it'; Press 'Back'; $null = See 'Games, 3 of 4'; Press 'Next'; Press 'Finish'; Check ((See 'Set up Baby Mode step by step') -and (See-Like 'Press F8 on the keyboard')) 'Baby Mode: the page keeps the instructions'
  Press 'Remove Baby Mode'; Start-Sleep -Milliseconds 500; Press 'Remove'; Check (Wait-For { (Files $normal) -eq $game }) 'Baby Mode: removing it leaves the game as it was'

  Press 'Browse'; Press 'Set up Couch Co-op'; Check (See "Step 1: Get $co") 'Couch Co-op: the steps open instead of an install'; Check (See-Like 'download_depot 631510 631511 7469687047717691926') 'Couch Co-op: the command is on screen'
  Check (See 'Step 4, later: Install Couch Co-op') 'Couch Co-op: installing waits for the steps'
  Press 'Download DMC3 Crimson V0.5a'; Check (See 'Step 2, done: Get the files from DMC3 Crimson V0.5a') 'Couch Co-op: the other files are downloaded and checked'; Press 'Copy my saves'; Check (See 'Step 3, done: Copy your saves') 'Couch Co-op: the saves are copied'; Check (@(Get-ChildItem "$Root\data\saves" -Recurse -Filter dmc3.sav).Count -eq 1) 'Couch Co-op: the copy is there'
  $null = New-Item -ItemType Directory "$copy\data\dmc3" -Force; Log 'Downloading depot 631511 (267 files, 11563 MB) ...'; Copy-Item "$Root\older\dmc3.exe" $copy; Check (See-Like 'Steam is downloading it') 'Couch Co-op: the download is noticed'
  Stop-App; Start-App; Press 'Browse'; Press 'Set up Couch Co-op'; Check ((See-Like 'Steam is downloading it') -and (See 'Step 2, done: Get the files from DMC3 Crimson V0.5a') -and (See 'Step 3, done: Copy your saves')) 'Couch Co-op: closing the app halfway loses nothing'
  Copy-Item "$Root\older\*" $copy -Recurse -Force; Set-Content "$copy\dmc3.exe" 'another version'; Log 'Depot download complete : "x\depot_631511" (manifest 7469687047717691926)'; Check (See-Like 'This is another version of the game') 'Couch Co-op: a wrong version is recognised'
  Copy-Item "$Root\older\dmc3.exe" $copy -Force; Check (See "Step 1, done: Get $co") 'Couch Co-op: the right one is found by itself'; $clean = Files $copy
  Press 'Install Couch Co-op'; Check (Wait-For { (Test-Path "$copy\Crimson.dll") -and (Test-Path "$copy\Crimson\Assets\one.txt") -and (Test-Path "$copy\play.cmd") }) 'Couch Co-op: both mods are in the older copy'; Check ((Files $normal) -eq $game -and -not (Test-Path "$copy\Patcher.exe")) 'Couch Co-op: the normal game is untouched'
  Check (See 'Controllers, 1 of 7') 'Couch Co-op: the setup starts with the controllers'; Check ((See '2 controllers connected.') -and (See-Like 'A PlayStation controller is connected')) 'Couch Co-op: it shows who has a controller, and helps with PlayStation ones'
  Press 'Next'; $null = See 'Players, 2 of 7'; Press 'How many: 3'; Check (Wait-For { (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?m)^players=3' }) 'Couch Co-op: 3 players is saved'
  Press 'Next'; $null = See 'Names, 3 of 7'; Check ((Find-Box 'Player 3') -and -not (Find-Box 'Player 4')) 'Couch Co-op: it asks for three names, not four'; $t = Find-Box 'Player 2'; $t.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Vy'); $t.SetFocus(); (Find-Box 'Player 1').SetFocus(); Check (Wait-For { (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?m)^p2=Vy' }) 'Couch Co-op: a name is saved'
  Press 'Next'; $null = See 'Colours, 4 of 7'; Press 'Player 1: Purple'; Check (Wait-For { (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?ms)\[colors\].*?^p1=#B06CFF' }) 'Couch Co-op: a colour is saved'
  Press 'Next'; $null = See 'Looks, 5 of 7'; Press 'Player 2: Sparda'; Check (Wait-For { (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?m)^p2=game:sparda' }) 'Couch Co-op: a look is saved'
  Press 'Next'; $null = See 'Camera, 6 of 7'; Press 'How you see the game: Split screen'; Check (Wait-For { (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?m)^split_screen=1' }) 'Couch Co-op: split screen is saved'
  Press 'Next'; Check (See 'How to play, 7 of 7') 'Couch Co-op: the last page shows how to play'; Press 'Finish'; Check ((See 'Set up Couch Co-op step by step') -and (See 'How many: 3')) 'Couch Co-op: every setting is on its page afterwards'
  Set-Content "$copy\Crimson\configs.txt" 'x'; Remove-Item "$copy\Crimson\configs.txt"; $null = New-Item -ItemType Directory "$copy\Crimson\configs" -Force; Set-Content "$copy\Crimson\configs\CrimsonExp.json" 'progress'
  Press 'Couch Co-op'; Check (Wait-For { (Files $copy) -eq $clean }) 'Couch Co-op: turning it off gives the clean older copy'; Press 'Couch Co-op'; Check (Wait-For { (Test-Path "$copy\Crimson\configs\CrimsonExp.json") -and (Get-Content "$copy\dmc3coop.ini" -Raw) -match '(?m)^players=3' }) 'Couch Co-op: turning it on brings everything back'; Start-Sleep -Milliseconds 700
  Press 'Remove Couch Co-op'; Start-Sleep -Milliseconds 500; Press 'Remove'; Check (Wait-For { (Files $copy) -eq $clean -and -not (Test-Path "$Root\data\packs\*") }) 'Couch Co-op: removing it leaves nothing behind'; Check (See-Like 'is still on your PC') 'Couch Co-op: it says the older copy is still there'; Check ((Files $normal) -eq $game) 'The normal game never changed'
} finally { Stop-App }
exit $script:bad
