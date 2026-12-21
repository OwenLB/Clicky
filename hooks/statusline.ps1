# Barre de statut de Claude Code : affiche une ligne courte et transmet le JSON recu a l'agent Clicky.
# A declarer dans ~/.claude/settings.json (voir hooks/README.md). L'agent eteint ne bloque rien.
$ErrorActionPreference = 'SilentlyContinue'
$stdin = [Console]::OpenStandardInput()
$buffer = New-Object IO.MemoryStream
$stdin.CopyTo($buffer)
$bytes = $buffer.ToArray()
$data = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json

if ($env:BUDDY_TOKEN) {
    Invoke-RestMethod -Uri 'http://127.0.0.1:7891/hooks/statusline' -Method Post -Body $bytes `
        -ContentType 'application/json; charset=utf-8' -Headers @{ 'X-Buddy-Token' = $env:BUDDY_TOKEN } -TimeoutSec 1 | Out-Null
}

$line = $data.model.display_name
$used = $data.context_window.used_percentage
if ($null -ne $used) { $line += " | contexte libre $([math]::Round(100 - $used)) %" }
Write-Output $line
