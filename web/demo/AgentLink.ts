// La démo de la page de présentation : ce fichier remplace src/link/AgentLink.ts (voir vite.demo.config.ts).
// L'application est la vraie, sans une ligne changée ; seul l'agent est joué ici, avec des données inventées.
// Le ► de l'agent devient ▶, son allure sur l'iPhone (la police de Windows le déforme).
// Libellés, puces et règles de Clicky : repris de agent/State/ScreenCatalog.cs et des modules.
import { SCREENS, type ClientMessage, type Message, type Mode, type Perm, type Snapshot } from '../src/protocol/messages'
import { lang, t } from '../src/i18n'
import { outfitFor, spriteFor } from '../src/sprites'
import type { LinkOptions, LinkStatus } from '../src/link/AgentLink'
export type { LinkStatus }

type ScreenId = `${Mode}/${string}`
const NAMES: Record<Mode, string> = { home: 'HOME', deep: 'DEEP WORK', dev: 'DEV', discord: 'DISCORD', game: t('JEU', 'GAME'), music: t('MUSIQUE', 'MUSIC'), pc: 'PC' }
const HOME = [t('✓ Fait', '✓ Done'), t('▼ Suivante', '▼ Next'), '▶︎ Deep work', t('☾ Veille', '☾ Sleep')]
const CATALOG: Record<ScreenId, [title: string, keys: string[], primary: number, hold: string]> = {
  'home/main': [t('Accueil', 'Home'), HOME, 1, t('Tâche ▲▼', 'Task ▲▼')],
  'home/agenda': ['Agenda', HOME, 1, t('Défiler ▲▼', 'Scroll ▲▼')],
  'home/tasks': [t('Tâches', 'Tasks'), HOME, 1, t('Défiler ▲▼', 'Scroll ▲▼')],
  'deep/timer': [t('Minuteur', 'Timer'), ['▌▌ Pause', '+5 min', t('▶︎▶︎ Passer', '▶︎▶︎ Skip'), '■ Stop'], 1, t('Durée ± 1 min', 'Length ± 1 min')],
  'dev/session': ['Session', ['—', '—', t('Silence', 'Mute'), '—'], 0, t('Fichier ▲▼', 'File ▲▼')],
  'dev/perm': [t('Autorisation', 'Permission'), [t('✓ Autoriser', '✓ Allow'), t('✕ Refuser', '✕ Deny'), t('Détail', 'Details'), '↗ Terminal'], 1, t('Commande ▲▼', 'Command ▲▼')],
  'discord/voice': [t('Vocal', 'Voice'), [t('Micro', 'Mic'), t('Sourdine', 'Deafen'), t('Rejoindre', 'Rejoin'), t('Quitter', 'Leave')], 0, t('Défiler ▲▼', 'Scroll ▲▼')],
  'discord/sounds': ['Soundboard', [t('Son 1', 'Sound 1'), t('Son 2', 'Sound 2'), t('Son 3', 'Sound 3'), t('Son 4', 'Sound 4')], 0, 'Page ▲▼'],
  'game/match': [t('Partie', 'Match'), ['Clip', '—', '—', '—'], 1, '—'],
  'music/now': [t('Lecture', 'Now playing'), [t('Préc.', 'Prev'), t('Lecture', 'Play'), t('Suiv.', 'Next'), t('Aléatoire', 'Shuffle')], 2, '—'],
  'pc/overview': [t("Vue d'ensemble", 'Overview'), [t('Courbes 10 min', '10 min graph'), t('Gestionnaire', 'Task Manager'), t('Enregistrer', 'Record'), '—'], 0, '—'],
  'pc/cooling': [t('Refroidissement', 'Cooling'), ['—', t('Gestionnaire', 'Task Manager'), t('Enregistrer', 'Record'), '—'], 0, '—'],
}
const ALL = (Object.keys(SCREENS) as Mode[]).flatMap((m) => SCREENS[m].map((s): ScreenId => `${m}/${s}`))
/** Ce que montre l'AUTO de la démo, tour à tour. */
const TOUR: ScreenId[] = ['home/main', 'dev/session', 'dev/perm', 'discord/voice', 'music/now', 'game/match', 'deep/timer', 'pc/overview']
const TOUR_S = 7, HANDS_OFF_S = 30

const SOUNDS = [t('Applaudissements', 'Applause'), t('Trombone triste', 'Sad trombone'), t('Klaxon', 'Horn'), t('Roulement', 'Drum roll'), 'Buzzer', t('Grillons', 'Crickets'), 'Tada', t('Oh non', 'Oh no')]
const TRACKS = [
  { src: 'Spotify', title: t('Nuit mécanique', 'Mechanical Night'), artist: t('Les Keycaps', 'The Keycaps'), album: t('Rangée du milieu', 'Home Row'), dur: 222, hue: 0 },
  { src: 'Spotify', title: t('Pluie sur le clavier', 'Rain on the Keyboard'), artist: 'Studio Pixel', album: t('Rangée du milieu', 'Home Row'), dur: 187, hue: 1 },
  { src: 'YouTube', title: t('Deux heures de lo-fi pour coder', 'Two hours of lo-fi to code to'), artist: t('Chaîne du Soir', 'Evening Channel'), album: null, dur: 7200, hue: 2 },
]
const ASKS = [
  { tool: 'Bash', summary: t('Lancer les tests du projet', 'Run the project tests'), risk: 'low', impact: [t('Build ou tests du projet', 'Project build or tests')], cmd: 'npm test' },
  { tool: 'Bash', summary: t('Installer la validation des messages', 'Install message validation'), risk: 'mid', impact: [t('Installe des paquets (réseau)', 'Installs packages (network)')], cmd: 'npm install zod' },
  { tool: 'Bash', summary: t('Supprimer l\'ancien build', 'Delete the old build'), risk: 'high', impact: [t('Peut supprimer des fichiers', 'May delete files')], cmd: 'rm -rf dist' },
] as const

/** Une pochette en gros pixels, dessinée sur place. */
function cover(n: number): string {
  if (typeof document === 'undefined') return ''
  const wide = n === 2, w = wide ? 32 : 24, h = wide ? 18 : 24, k = 16
  const c = document.createElement('canvas')
  c.width = w * k
  c.height = h * k
  const g = c.getContext('2d')
  if (!g) return ''
  const box = (x: number, y: number, a: number, b: number, color: string) => { g.fillStyle = color; g.fillRect(x * k, y * k, a * k, b * k) }
  const [sky, sun, far, near] = [['#FF7A2F', '#F0E8D8', '#783010', '#181008'], ['#22384A', '#8FB4C8', '#16242F', '#0B1218'], ['#3A2A4E', '#FF7A2F', '#241A33', '#120D1A']][n]! as [string, string, string, string]
  box(0, 0, w, h, sky)
  const sx = wide ? 20 : 13
  box(sx + 1, 3, 4, 6, sun); box(sx, 4, 6, 4, sun)
  for (let x = 0; x < w; x += 3) box(x, h - 6 - ((x * 7 + n * 5) % 6), 3, h, far)
  for (let x = 0; x < w; x += 4) {
    const top = h - 3 - ((x * 5 + n * 3) % 5)
    box(x, top, 4, h, near)
    if ((x / 4 + n) % 2) box(x + 1, top + 1, 1, 1, sun)
  }
  return c.toDataURL('image/png').split(',')[1] ?? ''
}

const secs = () => Math.floor(Date.now() / 1000)
const clamp = (v: number, a: number, b: number) => Math.min(b, Math.max(a, v))

export class AgentLink {
  private s!: Snapshot
  private timer: ReturnType<typeof setInterval> | undefined
  private locked = false
  private sel = 0
  private at: ScreenId = 'home/main'
  private back: ScreenId = 'dev/session'
  private touched = -Infinity
  private shownAt = 0
  private beat = 0
  private asked = 0
  private nextAsk = Infinity
  private party = 0
  private clip = 0
  private soundEnd = 0
  private silent = false
  private track = 0
  private accepted: { text: string; count: number }[] = [{ text: 'npm run typecheck', count: 3 }]
  private cpu: number[] = []
  private gpu: number[] = []
  /** Un écran seul (#dev/perm) : ni tour automatique, ni changement de module. */
  private only: ScreenId | null
  private readonly still: boolean

  constructor(private readonly o: LinkOptions) {
    const hash = decodeURIComponent(location.hash.slice(1)) as ScreenId
    this.only = hash in CATALOG ? hash : null
    this.still = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches
  }

  start(): void {
    this.at = this.only ?? 'home/main'
    this.shownAt = secs()
    for (let i = 0; i < 600; i++) this.sample(i)
    this.s = this.initial()
    if (this.only === 'dev/perm') this.ask()
    this.refresh()
    this.o.onStatus('online')
    this.emit({ t: 'snapshot', d: this.s })
    this.emit({ t: 'cover', d: { id: '0', data: cover(0) } })
    this.timer = setInterval(() => this.second(), 1000)
    addEventListener('message', this.fromPage)
  }
  stop(): void {
    clearInterval(this.timer)
    removeEventListener('message', this.fromPage)
  }
  resume(): void {}

  /** Les boutons de la page : { clicky: 'music' }, ou un écran précis ({ clicky: 'dev/session' }) quand il est montré seul. */
  private readonly fromPage = (e: MessageEvent) => {
    const [mode, screen] = String((e.data as { clicky?: string } | null)?.clicky).split('/') as [Mode, string?]
    if (e.source !== parent || !Object.hasOwn(SCREENS, mode)) return
    if (this.only) {
      this.s.perm = null // la demande en attente ne suit pas sur les autres modules
      this.nextAsk = Infinity
      this.s.power = { on: true }
    }
    this.send({ t: 'goto', d: { mode, screen: screen ?? SCREENS[mode][0]! } })
  }

  send(m: ClientMessage): void {
    this.touched = secs()
    const s = this.s
    switch (m.t) {
      case 'goto':
        if (m.d.screen === 'perm' && !s.perm) this.ask()
        this.show(`${m.d.mode}/${m.d.screen}`)
        if (this.only) this.only = this.at
        break
      case 'click': this.locked = !this.locked; if (!this.locked) this.touched = -Infinity; break
      case 'enc': this.turn(m.d.delta, m.d.hold); break
      case 'key': this.key(m.d.n); break
      case 'wake': s.power = { on: true }; break
      case 'perm.answer':
        if (s.perm?.id === m.d.id) this.answer(m.d.decision === 'allow')
        break
      case 'media.seek': if (s.media) s.media.pos = m.d.pos; break
      case 'media.source': this.play(m.d.i === 1 ? 2 : 0); break
    }
    this.push()
  }

  // ── Navigation ───────────────────────────────────────────────────────────
  private show(id: ScreenId): void {
    if (!(id in CATALOG)) return
    if (id === 'dev/perm' && this.at !== id) this.back = this.at
    this.at = id
    this.sel = 0
    this.shownAt = secs()
  }

  private turn(delta: number, hold: boolean): void {
    const s = this.s
    if (!hold) {
      if (this.only) return
      const seen = ALL.filter((x) => x !== 'dev/perm' || s.perm)
      this.show(seen[(seen.indexOf(this.at) + delta + seen.length * 9) % seen.length]!)
    } else if (this.at === 'discord/sounds') this.page(s.sounds.page + delta)
    else if (this.at === 'deep/timer') {
      const f = s.focus
      f.total = clamp(f.total + delta * 60, 60, 5400)
      f.left = clamp(f.left + delta * 60, 1, f.total)
    } else {
      const rows = { home: s.home.tasks.length, dev: s.dev.current?.files.length ?? 0, discord: 3 }[this.at.split('/')[0] as 'home']
      this.sel = clamp(this.sel + delta, 0, Math.max(0, (rows ?? 1) - 1))
    }
  }

  // ── Touches ──────────────────────────────────────────────────────────────
  private key(n: number): void {
    const s = this.s
    const f = s.focus
    switch (this.at.split('/')[0] as Mode) {
      case 'home': {
        const t = s.home.tasks[this.sel]
        if (n === 1 && t) { t.done = !t.done; if (t.done) this.party = secs() + 3 }
        if (n === 2) this.sel = (this.sel + 1) % s.home.tasks.length
        if (n === 3) {
          if (f.phase === 'off') this.phase('work')
          this.show('deep/timer')
        }
        if (n === 4) s.power = { on: false }
        break
      }
      case 'deep':
        if (n === 1) { if (f.phase === 'off') this.phase('work'); else f.paused = !f.paused }
        if (n === 2 && f.phase !== 'off') { f.left += 300; f.total += 300 }
        if (n === 3 && f.phase !== 'off') this.phase(f.phase === 'work' ? 'break' : 'work')
        if (n === 4) this.phase('off')
        break
      case 'dev':
        if (this.at === 'dev/session') { if (n === 3) this.silent = !this.silent }
        else if (s.perm && n === 3) s.perm.open = s.perm.open ? null : true
        else if (s.perm && n === 4) this.close()
        break
      case 'discord': {
        if (this.at === 'discord/sounds') {
          const name = s.sounds.names[n - 1]
          if (!name) break
          s.sounds.playing = s.sounds.playing === name ? null : name
          this.soundEnd = secs() + 4
          break
        }
        const d = s.discord!
        if (n === 1) d.mute = !d.mute
        if (n === 2) d.deaf = !d.deaf
        if (n === 3 && !d.channel) s.discord = voice()
        if (n === 4) s.discord = { ...d, channel: null, server: null, members: [] }
        break
      }
      case 'game': if (n === 1) this.clip = secs() + 3; break
      case 'music': {
        const m = s.media!
        if (n === 1) { if (this.track === 1) this.play(0); else m.pos = 0 }
        if (n === 2) m.playing = !m.playing
        if (n === 3 && this.track < 2) this.play(1 - this.track)
        if (n === 4) m.shuffle = !m.shuffle
        break
      }
      case 'pc':
        if (n === 1 && this.at === 'pc/overview') s.hw.range = s.hw.range === 1 ? 10 : 1
        if (n === 3) {
          if (s.hw.rec != null) { s.hw.lastRecord = `${s.hw.rec} s ${t('enregistrées', 'recorded')}`; s.hw.rec = null } else s.hw.rec = 0
        }
    }
  }

  private phase(phase: 'work' | 'break' | 'off'): void {
    const f = this.s.focus
    const total = { work: 1500, break: 300, off: 0 }[phase]
    if (phase === 'work' && f.phase === 'break') f.cycle = (f.cycle % f.cycles) + 1
    Object.assign(f, { phase, total, left: total, paused: false })
    if (phase !== 'off') f.cycle ||= 1
    if (phase === 'work') f.task ??= this.s.home.tasks.find((t) => !t.done)?.title ?? null
  }

  private page(p: number): void {
    const pages = SOUNDS.length / 4
    const page = clamp(p, 0, pages - 1)
    this.s.sounds = { ...this.s.sounds, page, pages, names: SOUNDS.slice(page * 4, page * 4 + 4) }
  }

  private play(track: number): void {
    this.track = track
    const { hue, ...t } = TRACKS[track]!
    const web = track === 2
    this.s.media = { ...t, playing: true, pos: web ? 1260 : 0, shuffle: web ? null : (this.s.media?.shuffle ?? false),
      canPrev: true, canNext: !web, canShuffle: !web, canSeek: true, sources: ['Spotify', 'YouTube'], source: web ? 1 : 0 }
    this.emit({ t: 'cover', d: { id: String(track), data: cover(hue) } })
  }

  // ── Claude Code ──────────────────────────────────────────────────────────
  private ask(): void {
    const a = ASKS[this.asked % ASKS.length]!
    this.s.perm = { id: `p${++this.asked}`, project: t('mon-projet', 'my-project'), ...a, impact: [...a.impact], expires: secs() + 600, q: 1, accepted: this.accepted.slice(-3) } as Perm
    this.s.dev.current!.state = 'waiting'
    this.s.dev.sessions[0]!.state = 'waiting'
    this.nextAsk = Infinity
  }

  private answer(allow: boolean): void {
    const cmd = this.s.perm!.cmd!
    if (allow) {
      const known = this.accepted.find((a) => a.text === cmd)
      if (known) known.count++
      else this.accepted.push({ text: cmd, count: 1 })
      this.act(cmd)
    }
    this.close()
  }

  private close(): void {
    this.s.perm = null
    this.s.dev.current!.state = 'tool'
    this.s.dev.sessions[0]!.state = 'tool'
    this.nextAsk = secs() + 6
    if (this.at === 'dev/perm') this.show(this.only ? 'dev/session' : this.back)
  }

  private act(text: string): void {
    const c = this.s.dev.current!
    c.action = text
    c.actions++
    c.history = [{ ts: secs(), text }, ...c.history].slice(0, 6)
  }

  // ── Une seconde ──────────────────────────────────────────────────────────
  private second(): void {
    const s = this.s
    const now = secs()
    this.beat++
    s.time = clockNow()

    const f = s.focus
    if (f.phase !== 'off' && !f.paused && --f.left <= 0) { this.party = now + 3; this.phase(f.phase === 'work' ? 'break' : 'work') }

    const m = s.media!
    if (m.playing && ++m.pos >= m.dur) this.play(this.track === 2 ? 2 : 1 - this.track)

    if (s.discord?.channel) {
      // Une conversation : quelqu'un parle deux ou trois secondes, puis un autre.
      const turn = [1, 1, 0, 0, 3, 3, 3, -1, 2, 2, 0, 5, 5, -1][this.beat % 14]
      s.discord.members.forEach((p, i) => { p.speaking = i === turn && !p.mute && !p.deaf })
      const me = s.discord.members[0]!
      me.mute = s.discord.mute
      me.deaf = s.discord.deaf
      if (me.mute || me.deaf) me.speaking = false
    }
    if (s.sounds.playing && now >= this.soundEnd) s.sounds.playing = null

    const g = s.game!
    g.time = g.time! + 1
    g.gold = g.gold! + 2
    if (this.beat % 4 === 0) g.cs = g.cs! + 1

    this.sample(600 + this.beat)
    if (s.hw.rec != null) s.hw.rec++
    if (!s.perm && this.beat % 9 === 0) this.act([t('Lire store.ts', 'Read store.ts'), t('Modifier Header.vue', 'Edit Header.vue'), 'npm run typecheck', t('Chercher « swipe »', 'Search “swipe”')][(this.beat / 9) % 4]!)

    if (this.only) { if (!s.perm && now >= this.nextAsk) { this.ask(); this.show('dev/perm') } }
    else if (!this.locked && !this.still && s.power.on && now - this.touched > HANDS_OFF_S && now - this.shownAt >= TOUR_S) {
      const next = TOUR[(TOUR.indexOf(this.at) + 1) % TOUR.length]!
      if (next === 'dev/perm') { if (!s.perm) this.ask() } else s.perm = null
      this.show(next)
    }
    this.push()
  }

  private sample(t: number): void {
    const wave = (p: number, a: number, b: number) => a + (b - a) * (0.5 + 0.5 * Math.sin((t * 2 * Math.PI) / p))
    const noise = (k: number) => (Math.sin(t * k) * 43758.5453) % 1
    this.cpu.push(Math.round(clamp(wave(47, 14, 38) + noise(12.9) * 9, 2, 100)))
    this.gpu.push(Math.round(clamp(wave(71, 52, 74) + noise(78.2) * 5, 2, 100)))
    if (this.cpu.length > 600) { this.cpu.shift(); this.gpu.shift() }
  }

  // ── Ce que l'agent déduit : vue, touches, puces, Clicky ──────────────────
  private refresh(): void {
    const s = this.s
    const now = secs()
    const [mode, screen] = this.at.split('/') as [Mode, string]
    const [title, keys, primary, hold] = CATALOG[this.at]!
    const labels = [...keys]
    const chips: Snapshot['view']['chips'] = this.locked || this.only ? [] : [{ text: 'Auto' }]
    const f = s.focus
    if (mode === 'home') chips.push({ text: t('9° Nuageux', '9° Cloudy') })
    if (mode === 'deep') {
      if (f.phase === 'off') labels[0] = t('▶︎ Démarrer', '▶︎ Start')
      else {
        if (f.paused) labels[0] = t('▶︎ Reprendre', '▶︎ Resume')
        const two = (n: number) => String(n).padStart(2, '0')
        chips.push({ text: `${two(Math.floor(f.left / 60))}:${two(f.left % 60)}`, accent: f.phase === 'break' ? true : null })
      }
    }
    if (mode === 'dev') {
      chips.push(s.perm ? { text: t('Claude attend ton OK', 'Claude needs your OK'), accent: true, pulse: true } : { text: t('Claude travaille', 'Claude is working'), pulse: true }, { text: 'Opus' })
      if (screen === 'session' && this.silent) labels[2] = t('Réactiver', 'Unmute')
      s.dev.silent = this.silent
    }
    if (this.at === 'discord/voice') {
      if (s.discord!.mute) labels[0] = t('Réactiver micro', 'Unmute mic')
      if (s.discord!.deaf) labels[1] = t('Réactiver son', 'Undeafen')
    }
    if (this.at === 'discord/sounds') s.sounds.names.forEach((n, i) => (labels[i] = !n ? '—' : n.length > 14 ? n.slice(0, 13) + '…' : n))
    if (mode === 'music') labels[1] = s.media!.playing ? 'Pause' : t('Lecture', 'Play')
    if (mode === 'game' && now < this.clip) labels[0] = t('Clip envoyé', 'Clip sent')
    if (mode === 'pc') {
      if (s.hw.range === 10 && screen === 'overview') labels[0] = t('Courbes 1 min', '1 min graph')
      if (s.hw.rec != null) labels[2] = t('Arrêter', 'Stop')
    }

    const last = <T,>(a: T[], n: number) => a.slice(-n)
    const series = (a: number[]) => s.hw.range === 10
      ? Array.from({ length: 60 }, (_, i) => Math.round(a.slice(i * 10, i * 10 + 10).reduce((x, y) => x + y, 0) / 10))
      : last(a, 60)
    s.hw.cpu.load = last(this.cpu, 1)[0]!
    s.hw.gpu.load = last(this.gpu, 1)[0]!
    s.hw.cpuHist = series(this.cpu)
    s.hw.gpuHist = series(this.gpu)

    s.view = { mode, screen, name: NAMES[mode], title, i: SCREENS[mode].indexOf(screen), n: SCREENS[mode].length, auto: true, locked: this.locked, sel: this.sel, chips }
    s.keys = { labels, primary, hold }
    s.mascot = !s.power.on ? { anim: 'sleep', bar: 'off' }
      : s.perm ? { anim: 'alert', bar: 'orangePulse' }
      : now < this.party ? { anim: 'celebrate', bar: 'greenFlash' }
      : mode === 'dev' ? { anim: 'think', bar: 'white' }
      : { anim: 'mode', bar: 'white' }
  }

  private push(): void {
    this.refresh()
    if (!this.only && parent !== window) parent.postMessage({ clicky: this.s.view.mode, sprite: spriteFor(this.s.mascot.anim, outfitFor(this.s)) }, '*')
    this.emit({ t: 'snapshot', d: this.s })
  }
  private emit(m: Message): void { this.o.onMessage(structuredClone(m)) }

  private initial(): Snapshot {
    const now = secs()
    return {
      proto: 1,
      time: clockNow(),
      view: null!, keys: null!, mascot: null!, // posés par refresh()
      power: { on: true },
      home: {
        weather: { now: 9, icon: 'cloud', min: 4, max: 11, place: 'Paris', note: t('pluie vers 18 h', 'rain around 6 pm') },
        events: [{ start: now + 9480, title: 'Sport' }, { start: now + 18300, title: t('Appel famille', 'Family call') }],
        tasks: [{ id: 't1', title: t('Répondre à Léa', 'Reply to Lea'), done: false }, { id: 't2', title: t('Relire la maquette', 'Review the mockup'), done: false }, { id: 't3', title: t('Ranger le bureau', 'Tidy the desk'), done: true }],
        tasksOk: true,
      },
      focus: { phase: 'work', left: 1104, total: 1500, count: 1, cycle: 2, cycles: 4, paused: false, task: t('Relire la maquette', 'Review the mockup') },
      hw: {
        cpu: { load: 0, temp: 54 },
        gpu: { load: 0, temp: 63, hot: 78, vram: 6144, vramMax: 12288, clk: 2400 },
        ram: { used: 14336, max: 32768 },
        fans: [
          { id: 'cpu', name: t('Carte mère · CPU Fan', 'Motherboard · CPU Fan'), rpm: 1180, pct: 46 },
          { id: 'case', name: t('Carte mère · Boîtier', 'Motherboard · Case'), rpm: 820, pct: 38 },
          { id: 'gpu', name: 'GeForce · GPU Fan', rpm: 1420, pct: 41 },
        ],
        temps: [{ name: 'CPU', c: 54 }, { name: 'GPU', c: 63 }, { name: 'GPU point chaud', c: 78, limit: 105 }, { name: 'SSD', c: 41, limit: 70 }, { name: 'Carte mère', c: 38 }],
        cpuName: 'AMD Ryzen 5 7600 6-Core Processor', gpuName: 'NVIDIA GeForce RTX 4070', up: 201, range: 1,
      },
      media: { ...(({ hue: _, ...t }) => t)(TRACKS[0]!), playing: true, pos: 74, shuffle: false, canPrev: true, canNext: true, canShuffle: true, canSeek: true, sources: ['Spotify', 'YouTube'], source: 0 },
      game: {
        name: 'League of Legends', since: now - 1453, champion: 'Ahri', position: 'Mid', level: 14, kills: 6, deaths: 2, assists: 9,
        participation: 68, teamKills: 22, enemyKills: 15, cs: 182, gold: 1240, vision: 21, time: 1453, event: t('Dragon pour ton équipe', 'Dragon for your team'), eventAt: 1391,
      },
      discord: voice(),
      sounds: { page: 0, pages: SOUNDS.length / 4, names: SOUNDS.slice(0, 4) },
      dev: {
        sessions: [{ id: 's1', project: t('mon-projet', 'my-project'), state: 'tool', tool: 'Bash' }],
        ctx: 66, r5: { left: 58, reset: now + 7920 }, r7: { left: 69, reset: now + 260000 }, model: 'Opus', add: 214, del: 38,
        ctxTok: 68400, ctxMax: 200000, ctxRead: 61200, cacheUntil: now + 3300,
        current: {
          project: t('mon-projet', 'my-project'), state: 'tool', since: now - 840, actions: 27, action: t('Modifier Header.vue', 'Edit Header.vue'),
          history: [{ ts: now - 4, text: t('Modifier Header.vue', 'Edit Header.vue') }, { ts: now - 21, text: t('Lire theme.css', 'Read theme.css') }, { ts: now - 38, text: 'npm run typecheck' }, { ts: now - 60, text: t('Lire store.ts', 'Read store.ts') }],
          files: [{ name: 'Header.vue', add: 96, del: 12 }, { name: 'store.ts', add: 74, del: 20 }, { name: 'theme.css', add: 44, del: 6 }],
          plan: [],
        },
      },
      perm: null,
      lang: lang.value,
    }
  }
}

function clockNow() {
  return { ts: secs(), off: -new Date().getTimezoneOffset() }
}

function voice(): NonNullable<Snapshot['discord']> {
  const p = (name: string, o: { mute?: boolean; deaf?: boolean } = {}) => ({ name, speaking: false, mute: false, deaf: false, ...o })
  return { mute: false, deaf: false, channel: t('Général', 'General'), server: t('Les Keycaps', 'The Keycaps'), members: [p(t('Toi', 'You')), p(t('Léa', 'Lea')), p('Milo'), p('Nox'), p('Sam', { mute: true }), p(t('Zoé', 'Zoe'))] }
}
