# Lance l'agent Clicky à chaque ouverture de session Windows, sans fenêtre. Sans droits administrateur.
#   powershell -ExecutionPolicy Bypass -File agent\scripts\autostart.ps1            # installer, ou mettre à jour
#   powershell -ExecutionPolicy Bypass -File agent\scripts\autostart.ps1 -Remove    # retirer
#
# L'agent est construit dans %LOCALAPPDATA%\Clicky\agent : « dotnet run » et les tests ne sont donc pas bloqués par lui.
# Il lit ses réglages et l'application web dans le dossier du dépôt : si tu déplaces ce dossier, relance ce script.
param([switch]$Remove)

$ErrorActionPreference = 'Stop'
$agent = Split-Path $PSScriptRoot -Parent
$target = Join-Path $env:LOCALAPPDATA 'Clicky\agent'
$exe = Join-Path $target 'Clicky.Agent.exe'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'Clicky.lnk'

# N'arrête que la version installée ici, jamais un « dotnet run » ouvert dans un terminal.
function Stop-InstalledAgent {
    Get-Process -Name 'Clicky.Agent' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
        Stop-Process -Id $_.Id -Force
        $_.WaitForExit(5000) | Out-Null
    }
}

if ($Remove) {
    Stop-InstalledAgent
    if (Test-Path $link) { Remove-Item $link }
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    Write-Host "Clicky ne se lance plus au démarrage. Tes réglages et tes téléphones appairés sont gardés."
    exit 0
}

Stop-InstalledAgent
# WinExe : la même application, sans fenêtre de console.
dotnet publish (Join-Path $agent 'Agent.csproj') -c Release -o $target -p:OutputType=WinExe --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Write-Host "La construction a échoué : rien n'a été ajouté au démarrage." -ForegroundColor Red; exit 1 }

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $agent
$shortcut.Description = 'Agent Clicky'
$shortcut.Save()
Write-Host "Clicky se lancera à chaque ouverture de session."

if (Get-NetTCPConnection -LocalPort 7891 -State Listen -ErrorAction SilentlyContinue) {
    Write-Host "Un agent tourne déjà dans un terminal : il reste en place. Pour passer à la version sans fenêtre, arrête-le (Ctrl+C) puis ouvre le raccourci :"
    Write-Host "  $link"
} else {
    Start-Process $exe -WorkingDirectory $agent
    Write-Host "Clicky est lancé."
}
