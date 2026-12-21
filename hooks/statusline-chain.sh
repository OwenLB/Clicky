#!/usr/bin/env bash
# Transmet le JSON de la barre de statut à l'agent Clicky, puis lance ta propre barre de statut.
# Usage : statusline-chain.sh '<ta commande>'. L'agent éteint ne bloque rien.
input=$(cat)
if [ -n "$BUDDY_TOKEN" ]; then
  printf '%s' "$input" | curl -s -m 1 -X POST http://127.0.0.1:7891/hooks/statusline \
    -H "X-Buddy-Token: $BUDDY_TOKEN" -H 'Content-Type: application/json; charset=utf-8' --data-binary @- >/dev/null 2>&1
fi
printf '%s' "$input" | eval "$1"
