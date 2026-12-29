// La démo de la page de présentation : ce fichier remplace src/link/AgentLink.ts (voir vite.demo.config.ts).
// L'application est la vraie, sans une ligne changée ; seul l'agent est joué ici, avec des données inventées.
// Le ► de l'agent devient ▶, son allure sur l'iPhone (la police de Windows le déforme).
// Libellés, puces et règles de Clicky : repris de agent/State/ScreenCatalog.cs et des modules.
import { SCREENS, screensOf, type Ask, type ClientMessage, type Message, type Mode, type Perm, type Snapshot } from '../src/protocol/messages'
import { outfitFor, spriteFor } from '../src/sprites'
import type { LinkOptions, LinkStatus } from '../src/link/AgentLink'
export type { LinkStatus }

type ScreenId = `${Mode}/${string}`
const NAMES: Record<Mode, string> = { home: 'HOME', deep: 'DEEP WORK', dev: 'DEV', discord: 'DISCORD', game: 'JEU', music: 'MUSIQUE', pc: 'PC' }
const HOME = ['✓ Fait', '▼ Suivante', '▶︎ Deep work', '☾ Veille']
const CATALOG: Record<ScreenId, [title: string, keys: string[], primary: number, hold: string]> = {
  'home/main': ['Accueil', HOME, 1, 'Tâche ▲▼'],
  'home/agenda': ['Agenda', HOME, 1, 'Défiler ▲▼'],
  'home/tasks': ['Tâches', HOME, 1, 'Défiler ▲▼'],
  'deep/timer': ['Minuteur', ['▌▌ Pause', '+5 min', '▶︎▶︎ Passer', '■ Stop'], 1, 'Durée ± 1 min'],
  'dev/session': ['Session', ['—', '—', 'Silence', '—'], 0, 'Fichier ▲▼'],
  'dev/perm': ['Autorisation', ['✓ Autoriser', '✕ Refuser', 'Détail', '↗ Terminal'], 1, 'Commande ▲▼'],
  'dev/ask': ['Question', ['—', '—', '—', '↗ Terminal'], 0, '—'],
  'discord/voice': ['Vocal', ['Micro', 'Sourdine', 'Rejoindre', 'Quitter'], 0, 'Défiler ▲▼'],
  'discord/sounds': ['Soundboard', ['Son 1', 'Son 2', 'Son 3', 'Son 4'], 0, 'Page ▲▼'],
  'game/match': ['Partie', ['Clip', '—', '—', '—'], 1, '—'],
  'music/now': ['Lecture', ['Préc.', 'Lecture', 'Suiv.', 'Aléatoire'], 2, '—'],
  'pc/overview': ["Vue d'ensemble", ['Courbes 10 min', 'Gestionnaire', 'Enregistrer', '—'], 0, '—'],
  'pc/cooling': ['Refroidissement', ['—', 'Gestionnaire', 'Enregistrer', '—'], 0, '—'],
}
const ALL = (Object.keys(SCREENS) as Mode[]).flatMap((m) => SCREENS[m].map((s): ScreenId => `${m}/${s}`))
/** Ce que montre l'AUTO de la démo, tour à tour. */
const TOUR: ScreenId[] = ['home/main', 'dev/session', 'dev/perm', 'dev/ask', 'discord/voice', 'music/now', 'game/match', 'deep/timer', 'pc/overview']
const TOUR_S = 7, HANDS_OFF_S = 30

const SOUNDS = ['Applaudissements', 'Trombone triste', 'Klaxon', 'Roulement', 'Buzzer', 'Grillons', 'Tada', 'Oh non']
const TRACKS = [
  { src: 'Spotify', title: 'Nuit mécanique', artist: 'Les Keycaps', album: 'Rangée du milieu', dur: 222, hue: 0 },
  { src: 'Spotify', title: 'Pluie sur le clavier', artist: 'Studio Pixel', album: 'Rangée du milieu', dur: 187, hue: 1 },
  { src: 'YouTube', title: 'Deux heures de lo-fi pour coder', artist: 'Chaîne du Soir', album: null, dur: 7200, hue: 2 },
]
const ASKS = [
  { tool: 'Bash', summary: 'Lancer les tests du projet', risk: 'low', impact: ['Build ou tests du projet'], cmd: 'npm test' },
  { tool: 'Bash', summary: 'Installer la validation des messages', risk: 'mid', impact: ['Installe des paquets (réseau)'], cmd: 'npm install zod' },
  { tool: 'Bash', summary: 'Supprimer l\'ancien build', risk: 'high', impact: ['Peut supprimer des fichiers'], cmd: 'rm -rf dist' },
] as const
/** Les questions de Claude, et ce qu'il répond une fois le travail fini. */
const QUESTIONS = [
  { header: 'Stockage', question: 'Où enregistrer les réglages ?', options: [
    { label: 'Fichier local', desc: 'Simple, reste sur ce PC' }, { label: 'SQLite', desc: 'Mieux si la liste grandit' }, { label: 'Navigateur', desc: 'Rien à installer, mais effaçable' }],
    reply: 'C\'est en place : les réglages sont enregistrés et relus au démarrage. Les 116 tests passent. Il reste à choisir le nom du fichier.' },
  { header: 'Style', question: 'Quel style pour le nouveau bouton ?', options: [
    { label: 'Plein orange', desc: 'Le plus visible' }, { label: 'Contour', desc: 'Plus discret, comme les autres' }],
    reply: 'Le bouton est ajouté sur les trois écrans, avec son état appuyé. J\'ai aussi retiré l\'ancien style, qui ne servait plus.' },
]
const isCard = (id: string) => id === 'dev/perm' || id === 'dev/ask'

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
  private questioned = 0
  private finishAt = Infinity
  private seen = false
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
  private readonly first: string
  private readonly still: boolean

  constructor(private readonly o: LinkOptions) {
    const hash = decodeURIComponent(location.hash.slice(1)) as ScreenId
    this.only = hash in CATALOG ? hash : null
    this.first = this.only ?? ''
    this.still = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches
  }

  start(): void {
    this.at = this.only ?? 'home/main'
    this.shownAt = secs()
    for (let i = 0; i < 600; i++) this.sample(i)
    this.s = this.initial()
    if (isCard(this.at)) this.raise(this.at)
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
      this.s.perm = this.s.ask = null // la demande en attente ne suit pas sur les autres modules
      this.nextAsk = Infinity
      this.s.power = { on: true }
    }
    // « dev/done » n'est pas un écran : Claude finit pendant que la musique joue.
    if (screen === 'done') { this.close(); this.finish(); return this.show('music/now') }
    this.send({ t: 'goto', d: { mode, screen: screen ?? SCREENS[mode][0]! } })
  }

  send(m: ClientMessage): void {
    this.touched = secs()
    const s = this.s
    const before = this.at
    switch (m.t) {
      case 'goto':
        this.raise(`${m.d.mode}/${m.d.screen}`)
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
      case 'ask.answer':
        if (s.ask?.id === m.d.id && s.ask.options[m.d.n - 1]) this.choose(s.ask.options[m.d.n - 1]!.label)
        break
      case 'media.seek': if (s.media) s.media.pos = m.d.pos; break
      case 'media.source': this.play(m.d.i === 1 ? 2 : 0); break
    }
    if (s.dev.done) this.seen ||= before === 'dev/session' || this.at === 'dev/session'
    this.leave()
    this.push()
  }

  // ── Navigation ───────────────────────────────────────────────────────────
  private show(id: ScreenId): void {
    if (!(id in CATALOG)) return
    if (isCard(id) && !isCard(this.at)) this.back = this.at
    this.at = id
    this.sel = 0
    this.shownAt = secs()
  }

  private turn(delta: number, hold: boolean): void {
    const s = this.s
    if (!hold) {
      if (this.only) return
      const seen = ALL.filter((x) => { const [mode, screen] = x.split('/') as [Mode, string]; return screensOf(mode, s).includes(screen) || x === this.at })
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
        else if (this.at === 'dev/ask') { if (n === 4 && s.ask) this.close() }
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
          if (s.hw.rec != null) { s.hw.lastRecord = `${s.hw.rec} s enregistrées`; s.hw.rec = null } else s.hw.rec = 0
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
    this.s.perm = { id: `p${++this.asked}`, project: 'mon-projet', ...a, impact: [...a.impact], expires: secs() + 600, q: 1, accepted: this.accepted.slice(-3) } as Perm
    this.state('waiting')
    this.s.dev.done = null
    this.finishAt = this.nextAsk = Infinity
  }

  /** Une carte n'existe que le temps d'une demande : l'ouvrir en crée une. */
  private raise(id: string): void {
    if (id === 'dev/perm' && !this.s.perm) { this.s.ask = null; this.ask() }
    if (id === 'dev/ask' && !this.s.ask) { this.s.perm = null; this.question() }
  }

  private question(): void {
    const { reply: _, ...q } = QUESTIONS[this.questioned++ % QUESTIONS.length]!
    this.s.ask = { id: `q${this.questioned}`, project: 'mon-projet', ...q, i: 0, n: 1, expires: secs() + 600, q: 1 } satisfies Ask
    this.state('waiting')
    this.s.dev.done = null
    this.finishAt = this.nextAsk = Infinity
  }

  private choose(label: string): void {
    this.act(`Ta réponse : ${label}`)
    this.close()
    this.finishAt = secs() + 5
  }

  /** Claude a fini : la réponse attend d'être vue. */
  private finish(): void {
    this.finishAt = Infinity
    this.nextAsk = secs() + 12
    this.seen = false
    this.party = secs() + 3
    this.state('done')
    this.s.dev.done = [{ project: 'mon-projet', at: secs(), text: QUESTIONS[(this.questioned + QUESTIONS.length - 1) % QUESTIONS.length]!.reply }]
  }

  /** Vue, puis quittée : elle s'efface, et Claude reprend autre chose. */
  private leave(): void {
    if (!this.s.dev.done || !this.seen || this.at.startsWith('dev/')) return
    this.resumeWork()
  }

  private resumeWork(): void {
    this.s.dev.done = null
    this.seen = false
    this.state('tool')
  }

  private state(state: 'tool' | 'waiting' | 'done'): void {
    this.s.dev.current!.state = state
    this.s.dev.sessions[0]!.state = state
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
    this.s.perm = this.s.ask = null
    this.state('tool')
    this.nextAsk = secs() + 6
    if (isCard(this.at)) this.show(this.only ? 'dev/session' : this.back)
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
    if (now >= this.finishAt) this.finish()
    if (!s.perm && !s.ask && !s.dev.done && this.beat % 9 === 0) this.act(['Lire store.ts', 'Modifier Header.vue', 'npm run typecheck', 'Chercher « swipe »'][(this.beat / 9) % 4]!)

    if (this.only) { if (isCard(this.first) && !s.perm && !s.ask && now >= this.nextAsk && this.finishAt === Infinity) { this.raise(this.first); this.show(this.first as ScreenId) } }
    else if (!this.locked && !this.still && s.power.on && now - this.touched > HANDS_OFF_S && now - this.shownAt >= TOUR_S) {
      const next = TOUR[(TOUR.indexOf(this.at) + 1) % TOUR.length]!
      // Le tour raconte une histoire : Claude demande, pose sa question, finit, puis repart au tour suivant.
      if (this.at === 'dev/ask' && s.ask) { s.ask = null; this.finish() }
      if (next === 'home/main' && s.dev.done) this.resumeWork()
      if (isCard(next)) this.raise(next)
      else if (s.perm) { s.perm = null; this.state('tool') }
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
    if (mode === 'home') chips.push({ text: '9° Nuageux' })
    if (mode === 'deep') {
      if (f.phase === 'off') labels[0] = '▶︎ Démarrer'
      else {
        if (f.paused) labels[0] = '▶︎ Reprendre'
        const two = (n: number) => String(n).padStart(2, '0')
        chips.push({ text: `${two(Math.floor(f.left / 60))}:${two(f.left % 60)}`, accent: f.phase === 'break' ? true : null })
      }
    }
    if (mode === 'dev') {
      if (s.perm || s.ask) chips.push({ text: s.ask ? 'Question de Claude' : 'Claude attend ton OK', accent: true, pulse: true })
      else if (!s.dev.done) chips.push({ text: 'Claude travaille', pulse: true })
      chips.push({ text: 'Opus' })
      if (screen === 'session' && this.silent) labels[2] = 'Réactiver'
      s.dev.silent = this.silent
    }
    else if (s.dev.done) chips.push({ text: 'Claude a fini', accent: true, go: { mode: 'dev', screen: 'session' } })
    if (s.ask && screen === 'ask') s.ask.options.forEach((o, i) => (labels[i] = o.label.length > 14 ? o.label.slice(0, 13) + '…' : o.label))
    if (this.at === 'discord/voice') {
      if (s.discord!.mute) labels[0] = 'Réactiver micro'
      if (s.discord!.deaf) labels[1] = 'Réactiver son'
    }
    if (this.at === 'discord/sounds') s.sounds.names.forEach((n, i) => (labels[i] = !n ? '—' : n.length > 14 ? n.slice(0, 13) + '…' : n))
    if (mode === 'music') labels[1] = s.media!.playing ? 'Pause' : 'Lecture'
    if (mode === 'game' && now < this.clip) labels[0] = 'Clip envoyé'
    if (mode === 'pc') {
      if (s.hw.range === 10 && screen === 'overview') labels[0] = 'Courbes 1 min'
      if (s.hw.rec != null) labels[2] = 'Arrêter'
    }

    const last = <T,>(a: T[], n: number) => a.slice(-n)
    const series = (a: number[]) => s.hw.range === 10
      ? Array.from({ length: 60 }, (_, i) => Math.round(a.slice(i * 10, i * 10 + 10).reduce((x, y) => x + y, 0) / 10))
      : last(a, 60)
    s.hw.cpu.load = last(this.cpu, 1)[0]!
    s.hw.gpu.load = last(this.gpu, 1)[0]!
    s.hw.cpuHist = series(this.cpu)
    s.hw.gpuHist = series(this.gpu)

    const dots = SCREENS[mode].filter((x) => x === screen || screensOf(mode, s).includes(x))
    s.view = { mode, screen, name: NAMES[mode], title, i: dots.indexOf(screen), n: dots.length, auto: true, locked: this.locked, sel: this.sel, chips }
    s.keys = { labels, primary, hold }
    s.mascot = !s.power.on ? { anim: 'sleep', bar: 'off' }
      : s.perm || s.ask ? { anim: 'alert', bar: 'orangePulse' }
      : now < this.party ? { anim: 'celebrate', bar: 'greenFlash' }
      : mode === 'dev' && !s.dev.done ? { anim: 'think', bar: 'white' }
      : { anim: 'mode', bar: s.dev.done ? 'off' : 'white' }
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
        weather: { now: 9, icon: 'cloud', min: 4, max: 11, note: 'pluie vers 18 h' },
        events: [{ start: now + 9480, title: 'Sport' }, { start: now + 18300, title: 'Appel famille' }],
        tasks: [{ id: 't1', title: 'Répondre à Léa', done: false }, { id: 't2', title: 'Relire la maquette', done: false }, { id: 't3', title: 'Ranger le bureau', done: true }],
        tasksOk: true,
      },
      focus: { phase: 'work', left: 1104, total: 1500, count: 1, cycle: 2, cycles: 4, paused: false, task: 'Relire la maquette' },
      hw: {
        cpu: { load: 0, temp: 54 },
        gpu: { load: 0, temp: 63, hot: 78, vram: 6144, vramMax: 12288, clk: 2400 },
        ram: { used: 14336, max: 32768 },
        fans: [
          { id: 'cpu', name: 'Carte mère · CPU Fan', rpm: 1180, pct: 46 },
          { id: 'case', name: 'Carte mère · Boîtier', rpm: 820, pct: 38 },
          { id: 'gpu', name: 'GeForce · GPU Fan', rpm: 1420, pct: 41 },
        ],
        temps: [{ name: 'CPU', c: 54 }, { name: 'GPU', c: 63 }, { name: 'GPU point chaud', c: 78, limit: 105 }, { name: 'SSD', c: 41, limit: 70 }, { name: 'Carte mère', c: 38 }],
        cpuName: 'AMD Ryzen 5 7600 6-Core Processor', gpuName: 'NVIDIA GeForce RTX 4070', up: 201, range: 1,
      },
      media: { ...(({ hue: _, ...t }) => t)(TRACKS[0]!), playing: true, pos: 74, shuffle: false, canPrev: true, canNext: true, canShuffle: true, canSeek: true, sources: ['Spotify', 'YouTube'], source: 0 },
      game: {
        name: 'League of Legends', since: now - 1453, champion: 'Ahri', position: 'Mid', level: 14, kills: 6, deaths: 2, assists: 9,
        participation: 68, teamKills: 22, enemyKills: 15, cs: 182, gold: 1240, vision: 21, time: 1453, event: 'Dragon pour ton équipe', eventAt: 1391,
      },
      discord: voice(),
      sounds: { page: 0, pages: SOUNDS.length / 4, names: SOUNDS.slice(0, 4) },
      dev: {
        sessions: [{ id: 's1', project: 'mon-projet', state: 'tool', tool: 'Bash' }],
        ctx: 66, r5: { left: 58, reset: now + 7920 }, r7: { left: 69, reset: now + 260000 }, model: 'Opus', add: 214, del: 38,
        ctxTok: 68400, ctxMax: 200000, ctxRead: 61200, cacheUntil: now + 3300,
        current: {
          project: 'mon-projet', state: 'tool', since: now - 840, actions: 27, action: 'Modifier Header.vue',
          history: [{ ts: now - 4, text: 'Modifier Header.vue' }, { ts: now - 21, text: 'Lire theme.css' }, { ts: now - 38, text: 'npm run typecheck' }, { ts: now - 60, text: 'Lire store.ts' }],
          files: [{ name: 'Header.vue', add: 96, del: 12 }, { name: 'store.ts', add: 74, del: 20 }, { name: 'theme.css', add: 44, del: 6 }],
          plan: [],
        },
      },
      perm: null,
      ask: null,
    }
  }
}

function clockNow() {
  return { ts: secs(), off: -new Date().getTimezoneOffset() }
}

function voice(): NonNullable<Snapshot['discord']> {
  const p = (name: string, o: { mute?: boolean; deaf?: boolean } = {}) => ({ name, speaking: false, mute: false, deaf: false, ...o })
  return { mute: false, deaf: false, channel: 'Général', server: 'Les Keycaps', members: [p('Toi'), p('Léa'), p('Milo'), p('Nox'), p('Sam', { mute: true }), p('Zoé')] }
}
