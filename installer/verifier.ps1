# Installe Clicky-Setup.exe, le vérifie, puis le désinstalle. Pour la machine de test de GitHub, pas pour ton PC.
$ErrorActionPreference = 'Stop'
$app = "$env:LOCALAPPDATA\Programs\Clicky"
function Check([bool]$ok, [string]$what) { if (-not $ok) { throw "RATE : $what" }; Write-Host "ok  $what" }

$setup = Start-Process "$PSScriptRoot\output\Clicky-Setup.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=setup.log' -PassThru -Wait
if ($setup.ExitCode -ne 0) { Get-Content setup.log -Tail 40; throw "installation : code $($setup.ExitCode)" }
Check (Test-Path "$app\Clicky.Agent.exe") 'le programme est en place'
Check (Test-Path "$app\web\index.html") "l'application web aussi"
Check (Test-Path "$([Environment]::GetFolderPath('Startup'))\Clicky.lnk") 'il demarre avec Windows'
$rule = Get-NetFirewallRule -DisplayName 'Clicky (7893, 7894)'
Check ("$($rule.Profile)" -eq 'Private') 'le pare-feu ne s''ouvre que sur un reseau prive'

# Les hooks : ajoutes aux tiens, puis retires sans rien perdre.
$settings = "$env:RUNNER_TEMP\claude\settings.json"
New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
$mine = '{"model":"x","hooks":{"Stop":[{"hooks":[{"type":"command","command":"echo a toi"}]}]},"statusLine":{"type":"command","command":"echo ''salut''"}}'
[IO.File]::WriteAllText($settings, $mine)
powershell -NoProfile -ExecutionPolicy Bypass -File "$app\hooks\install.ps1" -Settings $settings
$with = Get-Content $settings -Raw | ConvertFrom-Json
Check ($with.hooks.Stop.Count -eq 2 -and $with.hooks.PermissionRequest) 'les hooks s''ajoutent'
Check ($with.statusLine.command -like '*statusline-chain.sh*') 'la barre de statut passe par Clicky'
powershell -NoProfile -ExecutionPolicy Bypass -File "$app\hooks\install.ps1" -Settings $settings -Remove
$back = Get-Content $settings -Raw | ConvertFrom-Json
Check ($back.hooks.Stop.Count -eq 1 -and -not $back.hooks.PermissionRequest) 'les hooks se retirent'
Check ($back.statusLine.command -eq "echo 'salut'") 'ta barre de statut revient'

$login = Start-Process "$app\Clicky.Agent.exe" 'discord-login' -PassThru
Start-Sleep 4
Check (-not $login.HasExited) 'la connexion a Discord attend une saisie dans sa fenetre'
$login.Kill()

Start-Process "$app\Clicky.Agent.exe" -WorkingDirectory $app
node "$PSScriptRoot\verifier.mjs"
if ($LASTEXITCODE -ne 0) {
    Get-Content "$env:LOCALAPPDATA\Clicky\erreur.txt" -ErrorAction SilentlyContinue
    throw 'verification du telephone'
}

Start-Process "$app\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES' -Wait
Start-Sleep 3
Check (-not (Test-Path "$app\Clicky.Agent.exe")) 'desinstalle'
Check (-not (Get-NetFirewallRule -DisplayName 'Clicky (7893, 7894)' -ErrorAction SilentlyContinue)) 'le pare-feu est referme'
