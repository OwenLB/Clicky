# A lancer par toi : branche Claude Code sur Clicky.
#   powershell -ExecutionPolicy Bypass -File hooks\install.ps1
# Cree BUDDY_TOKEN s'il manque, sauvegarde settings.json, puis AJOUTE les hooks de Clicky aux tiens
# (rien n'est retire). Peut etre relance sans creer de doublons.
param(
    [string]$Settings = "$env:USERPROFILE\.claude\settings.json",
    [switch]$SkipToken,
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'
$fr = (Get-UICulture).TwoLetterISOLanguageName -eq 'fr'

# -Remove : retire ce que Clicky a ajoute, et rien d'autre.
if ($Remove) {
    if (-not (Test-Path $Settings)) { exit 0 }
    $current = Get-Content $Settings -Raw -Encoding UTF8 | ConvertFrom-Json
    Copy-Item $Settings "$Settings.avant-clicky-$(Get-Date -Format yyyyMMdd-HHmmss)"
    if ($current.hooks) {
        foreach ($event in @($current.hooks.PSObject.Properties)) {
            $kept = @($event.Value | Where-Object { -not ($_.hooks.url -like 'http://127.0.0.1:7891/*') })
            if ($kept.Count) { $event.Value = $kept } else { $current.hooks.PSObject.Properties.Remove($event.Name) }
        }
    }
    if ($current.statusLine.command -match "statusline-chain\.sh`"? '(.*)'$") {
        $current.statusLine.command = $Matches[1] -replace "'\\''", "'"
    } elseif ($current.statusLine.command -like "*$("$PSScriptRoot\statusline.ps1" -replace '\\', '/')*") {
        $current.PSObject.Properties.Remove('statusLine')
    }
    [IO.File]::WriteAllText($Settings, ($current | ConvertTo-Json -Depth 30), (New-Object Text.UTF8Encoding $false))
    exit 0
}

if (-not $SkipToken -and -not [Environment]::GetEnvironmentVariable('BUDDY_TOKEN', 'User')) {
    $token = -join ((48..57) + (97..102) | Get-Random -Count 16 | ForEach-Object { [char]$_ })
    $token += [guid]::NewGuid().ToString('N').Substring(0, 16)
    [Environment]::SetEnvironmentVariable('BUDDY_TOKEN', $token, 'User')
    Write-Host 'BUDDY_TOKEN cree.'
}

$example = Get-Content "$PSScriptRoot\settings.example.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$script = "$PSScriptRoot\statusline.ps1" -replace '\\', '/'
$example.statusLine.command = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$script`""

if (Test-Path $Settings) {
    Copy-Item $Settings "$Settings.avant-clicky-$(Get-Date -Format yyyyMMdd-HHmmss)"
    $current = Get-Content $Settings -Raw -Encoding UTF8 | ConvertFrom-Json
} else {
    New-Item -ItemType Directory -Force (Split-Path $Settings) | Out-Null
    $current = [pscustomobject]@{}
}

if (-not $current.hooks) { $current | Add-Member -NotePropertyName hooks -NotePropertyValue ([pscustomobject]@{}) -Force }
foreach ($event in $example.hooks.PSObject.Properties) {
    $existing = @()
    if ($current.hooks.PSObject.Properties.Name -contains $event.Name) { $existing = @($current.hooks.($event.Name)) }
    $already = @($existing | ForEach-Object { $_.hooks.url } | Where-Object { $_ -like 'http://127.0.0.1:7891/*' }).Count -gt 0
    if (-not $already) {
        $current.hooks | Add-Member -NotePropertyName $event.Name -NotePropertyValue @($existing + @($event.Value)) -Force
    } elseif ($event.Name -eq 'PermissionRequest') {
        # Déjà branché : on met seulement le délai à jour.
        $existing.hooks | Where-Object { $_.url -like 'http://127.0.0.1:7891/*' } |
            ForEach-Object { $_.timeout = $event.Value.hooks[0].timeout }
    }
}

if (-not $current.statusLine) {
    $current | Add-Member -NotePropertyName statusLine -NotePropertyValue $example.statusLine -Force
} elseif ($current.statusLine.command -notlike '*statusline.ps1*' -and $current.statusLine.command -notlike '*statusline-chain.sh*') {
    # Ta barre de statut reste affichee : elle passe seulement par Clicky d'abord.
    $chain = "$PSScriptRoot\statusline-chain.sh" -replace '\\', '/'
    $mine = $current.statusLine.command -replace "'", "'\''"
    $current.statusLine.command = "bash `"$chain`" '$mine'"
    Write-Host 'Ta statusLine est gardee, et transmet maintenant ses chiffres a Clicky.'
}

[IO.File]::WriteAllText($Settings, ($current | ConvertTo-Json -Depth 30), (New-Object Text.UTF8Encoding $false))
Write-Host "Reglages mis a jour : $Settings"
if ($fr) { Write-Host 'Ferme ton editeur et tes terminaux, rouvre-les, puis demarre une nouvelle session claude.' }
else { Write-Host 'Close your editor and terminals, reopen them, then start a new claude session.' }
