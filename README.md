# Clicky

Un écran compagnon pour le PC fixe, avec une mascotte en pixel art (Clicky, une touche de clavier) et sept modes : HOME, DEEP WORK, DEV (Claude Code), DISCORD, JEU, MUSIQUE et PC. Tout tourne en local.

- **Phase 1** : application web (PWA) plein écran sur iPhone, reliée à l'agent par WebSocket chiffré.
- **Phase 2** : objet physique, écran CrowPanel 7" avec firmware LVGL.

Même agent, même protocole, même toile logique de 800 × 480, mêmes sprites.

Lire dans cet ordre : [`HANDOVER.md`](HANDOVER.md), [`docs/cahier-des-charges.md`](docs/cahier-des-charges.md), [`docs/PROTOCOL.md`](docs/PROTOCOL.md).

## Arborescence

| Dossier | Contenu |
| --- | --- |
| `agent/` | agent Windows en C# .NET 10 : collecte, état central, hooks Claude Code, transports |
| `web/` | application web Vue 3 + Vite + TypeScript (phase 1) |
| `firmware/` | firmware PlatformIO / LVGL (phase 2) et sprites générés |
| `hooks/` | exemples de configuration Claude Code à coller soi-même |
| `tools/sprites/` | générateur des sprites de Clicky |
| `docs/` | cahier des charges, protocole, maquettes |

## Boucle de développement

```bash
# Agent (Windows) : agent + hooks + TCP + WebSocket
cd agent && dotnet watch

# Lister toutes les sondes matérielles (à lancer avec et sans droits administrateur)
cd agent && dotnet run -- probes

# Tests
cd agent-tests && dotnet test
cd web && npm test
```
