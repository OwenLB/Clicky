# Ouvre les ports du téléphone (7893, et 7894 pour son installation) sur le réseau PRIVÉ et depuis le réseau local seulement.
# À lancer une fois, dans un PowerShell ouvert « en tant qu'administrateur » :
#   powershell -ExecutionPolicy Bypass -File .\firewall.ps1
# Pour annuler : la même commande, avec -Remove.
param([switch]$Remove)

$ErrorActionPreference = 'Stop'
$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Host "Ce script doit tourner en administrateur. Rien n'a été modifié." -ForegroundColor Red
    exit 1
}
$name = "Clicky (7893, 7894)"
# Le nom d'avant, sans le port 7894.
Get-NetFirewallRule -DisplayName "Clicky - téléphone (7893)" -ErrorAction SilentlyContinue | Remove-NetFirewallRule

if ($Remove) {
    Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    Write-Host "Règle retirée."
    exit 0
}

if (Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue) {
    Write-Host "La règle existe déjà : $name"
    exit 0
}

New-NetFirewallRule `
    -DisplayName $name `
    -Direction Inbound `
    -Action Allow `
    -Protocol TCP `
    -LocalPort 7893, 7894 `
    -Profile Private `
    -RemoteAddress LocalSubnet | Out-Null

Write-Host "Règle créée : $name (profil Privé, sous-réseau local)."
Write-Host "Vérifie que ta connexion Wi-Fi ou Ethernet est bien classée « Réseau privé » : Paramètres > Réseau et Internet."
Write-Host "Les ports 7891 (hooks et page du PC) et 7892 (simulateur) n'écoutent que sur 127.0.0.1 : aucune règle n'est nécessaire."
