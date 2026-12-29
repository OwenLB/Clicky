# Brancher Claude Code sur Clicky

Clicky ne modifie jamais `~/.claude/settings.json` : c'est à toi de coller le bloc.

## Le plus simple

```powershell
powershell -ExecutionPolicy Bypass -File hooks\install.ps1
```

Le script crée `BUDDY_TOKEN`, sauvegarde tes réglages et ajoute les hooks aux tiens. Sinon, à la main :

## 1. Le jeton

Une seule fois, dans PowerShell :

```powershell
$token = -join ((48..57) + (97..102) | Get-Random -Count 32 | ForEach-Object { [char]$_ })
[Environment]::SetEnvironmentVariable("BUDDY_TOKEN", $token, "User")
```

Ferme puis rouvre les terminaux (et WebStorm) : l'agent et Claude Code doivent voir la variable.

## 2. Les réglages

Fusionne le contenu de [`settings.example.json`](settings.example.json) dans `%USERPROFILE%\.claude\settings.json`
(garde tes réglages existants). Si tu as déjà une `statusLine`, `install.ps1` la garde et la fait passer par
[`statusline-chain.sh`](statusline-chain.sh), qui transmet d'abord les chiffres à Clicky.
Le chemin du script `statusline.ps1` est à adapter si le dépôt change de place.

## 3. Ce qui se passe

- Sans écran connecté, ou en mode « Silence », les demandes restent dans le terminal, sans attente.
- Sinon la carte s'affiche 10 min (le hook attend 610 s). Seul « Autoriser » accorde. Sans réponse, la demande revient dans le terminal.
- Les questions à choix de Claude arrivent par le même hook : rien à ajouter à tes réglages. Tu réponds sur le téléphone ou dans le terminal, la première réponse compte. Si plusieurs choix sont possibles, c'est dans le terminal.
- Quand Claude a fini, « Claude a fini » reste affiché jusqu'à ce que tu ouvres DEV.
- Agent éteint : les hooks échouent sans bloquer Claude Code.

Les hooks ne se déclenchent que pour les sessions démarrées après la modification des réglages.
