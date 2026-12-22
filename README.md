<div align="center">

<img src="firmware/assets/sprites/preview/mode_home.gif" width="112" alt="Clicky on HOME">
<img src="firmware/assets/sprites/preview/mode_deep.gif" width="112" alt="Clicky focused">
<img src="firmware/assets/sprites/preview/mode_dev.gif" width="112" alt="Clicky as a terminal">
<img src="firmware/assets/sprites/preview/mode_discord.gif" width="112" alt="Clicky on Discord">
<img src="firmware/assets/sprites/preview/mode_game.gif" width="112" alt="Clicky gaming">
<img src="firmware/assets/sprites/preview/mode_music.gif" width="112" alt="Clicky listening to music">

# Clicky

**A desk companion for your Windows PC, living on your phone.**

[Download](https://github.com/OwenLB/Clicky/releases/latest/download/Clicky-Setup.exe) · [Try the demo](https://clicky-companion.netlify.app/en/) · [Français](README.fr.md)

</div>

Put your phone next to the keyboard: Clicky shows what matters right now and gives you four keys to act on it. Everything runs on your PC and your local network, with no Clicky account and no outside server.

| Module | What it does |
| --- | --- |
| **HOME** | Time, date and weather |
| **DEEP WORK** | Pomodoro timer: 25 min of work, 5 min of break |
| **DEV** | Claude Code live: current action, context, quotas, and permissions to allow or deny |
| **DISCORD** | Voice channel, mic, deafen and soundboard |
| **GAME** | League of Legends: champ select, match, summary, and a Clip key |
| **MUSIC** | Title, cover and controls, for Spotify, YouTube and other players |
| **PC** | Load, temperatures, overheating alerts, performance recording |

In **AUTO** mode, the screen changes on its own to follow what you do.

> **Project status**: Clicky is used on iPhone. Android runs the same app but has not been tried yet. The calendar and tasks on HOME are not connected to a real source yet.

## Install

You need a **Windows 10 or 11** PC and a **phone** on the **same network**.

1. Download and open **[Clicky-Setup.exe](https://github.com/OwenLB/Clicky/releases/latest/download/Clicky-Setup.exe)**. Windows asks for your consent once, for the firewall.
2. Clicky's page opens. Scan its QR code with your phone and follow the steps: they install a certificate, needed to keep the screen on.
3. Open Clicky from your phone's home screen and type the 6-digit code shown on the PC.

Turn the phone sideways: you're ready. 🎉

> "Windows protected your PC": the program is not signed, because signing costs money. **More info → Run anyway**. Every release is built by [GitHub Actions](.github/workflows/tests.yml) from this code.

Clicky then starts with Windows, in the background. Open it from the Start menu to connect another phone, change the language or city, or quit. The weather follows your PC's location, if location is turned on in Windows.

**Update**: run the latest Clicky-Setup.exe. Your settings and phones are kept.
**Uninstall**: Settings → Apps. The Claude Code hooks and the firewall rule are removed too.

## Using it

| Gesture | Effect |
| --- | --- |
| Tap a module on the right | Open it; tap again for its next screen |
| Swipe left or right | Next or previous screen |
| Swipe up or down | Adjust or scroll |
| Tap one of the 4 bottom keys | Do what it says |
| Tap **AUTO** | Lock the screen, or let AUTO take over again |

**AUTO order**: Claude permission, game, running timer, joining a voice channel, Claude working, voice channel, music, then HOME. After a touch, it waits 30 seconds before taking over.

## Optional modules

MUSIC and PC work right away, and so does GAME if League of Legends is in its usual folder.

### Claude Code

Tick **Connect Claude Code** at the end of the setup, or run that shortcut later from the Start menu. It backs up your `~/.claude/settings.json`, then adds its hooks without removing yours. Then **close and reopen** your terminals and editor, and start a new Claude session.

### Discord

You need to create a small Discord application of your own. Discord keeps this feature for approved apps and their testers, so it may be refused.

1. On the [Discord developer portal](https://discord.com/developers/applications), click **New Application**.
2. Under **OAuth2**, add the redirect `http://localhost`, save, then copy the **Client ID** and **Client Secret**.
3. Start menu → **Connect Discord**: paste both values.
4. With Discord open, quit Clicky, start it again and accept the authorisation request.

If it is refused, add your account under **App Testers** on the portal, then restart Clicky.

### Soundboard and clips

- **Soundboard**: drop your sounds in `%LOCALAPPDATA%\Clicky\sons`. For others to hear them, you need a virtual audio cable such as [VB-CABLE](https://vb-audio.com/Cable/).
- **Clip key**: it sends `Ctrl+Shift+S` to your capture software.
- Advanced settings are described in [`agent/README.md`](agent/README.md#configuration) (in French).

## Troubleshooting

| Problem | Check |
| --- | --- |
| The phone can't find the page | Same network, set to **Private** in Settings → Network & internet. Guest Wi-Fi often keeps devices apart. |
| "Open Clicky on your PC first" | The phone page closes after 15 minutes: open Clicky again from the Start menu. |
| "Connection is not private" | On iPhone: Settings → General → About → **Certificate Trust Settings**, turn on Clicky. |
| "Code refused or expired" | Reload the PC page for a new code. After 5 errors, wait 5 minutes. |
| Clicky stops connecting after a router change | Open Clicky on the PC and scan the QR code again: the address changed. |
| Nothing comes from Claude Code | Reopen your terminals and start a **new** Claude session. |
| CPU temperature is missing | Windows often keeps it for administrators. Everything else works without it. |
| Clicky doesn't start | Look at `%LOCALAPPDATA%\Clicky\erreur.txt`. |

## Security

- **Claude permissions**: nothing is ever allowed on its own. If you don't answer, the request goes back to the terminal.
- **Network**: the app uses HTTPS (port 7893) with a paired phone. Port 7894 only sets up the phone and closes after 15 minutes. The hooks and the PC page listen on the PC only.
- **Certificate**: it belongs to your PC and only covers `.local` names and private addresses. Compare its fingerprint on both screens before installing it.
- **Secrets**: the certificate key and Discord credentials live in Windows Credential Manager.
- **Lost phone**: open Clicky on the PC and click **Forget all phones**.
- **Services contacted**: Open-Meteo for the weather, with your city or a location rounded to about a kilometre, and Discord if you turn it on.

## Development

You need [Git](https://git-scm.com), the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node](https://nodejs.org).

```powershell
git clone https://github.com/OwenLB/Clicky.git
cd Clicky\web
npm ci
npm run build
cd ..\agent
dotnet run          # then open http://127.0.0.1:7891/pair
```

Once, in an administrator PowerShell: `powershell -ExecutionPolicy Bypass -File agent\scripts\firewall.ps1`.

Tests: `dotnet test agent-tests` and `npm test` in `web/`. The code comments and docs are in French; every text shown to the user exists in both languages, side by side (`L.T("…", "…")` in C#, `t('…', '…')` in the web app).

## Licence

[MIT](LICENSE). Included components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

League of Legends and Riot Games are trademarks of Riot Games, Inc. Clicky is not affiliated with or endorsed by Riot Games, Discord or Anthropic.
