// Types et validation du protocole agent ↔ écran (voir docs/PROTOCOL.md).
// Miroir de agent/Contracts/Messages.cs : les deux sont testés contre docs/protocol/examples.jsonl.
import { z } from 'zod'

export const PROTO_VERSION = 1

// ── Briques communes ───────────────────────────────────────────────────────

export const Mode = z.enum(['home', 'deep', 'dev', 'discord', 'game', 'music', 'pc'])
export type Mode = z.infer<typeof Mode>

/** Écrans de chaque mode, dans l'ordre du carrousel. */
export const SCREENS: Record<Mode, readonly string[]> = {
  home: ['main', 'agenda', 'tasks'],
  deep: ['timer'],
  dev: ['session', 'perm', 'ask'],
  discord: ['voice', 'sounds'],
  game: ['match'],
  music: ['now'],
  pc: ['overview', 'cooling'],
}

/** Les écrans qu'on peut atteindre : « Autorisation » et « Question » n'existent que le temps d'une demande. */
export function screensOf(mode: Mode, s?: { perm?: unknown; ask?: unknown } | null): string[] {
  return SCREENS[mode].filter((id) => (id !== 'perm' || !!s?.perm) && (id !== 'ask' || !!s?.ask))
}

const int = z.number().int()
const opt = <T extends z.ZodType>(t: T) => t.nullish()

// ── Contenus ───────────────────────────────────────────────────────────────

export const Time = z.strictObject({ ts: int, off: int })

export const Goto = z.strictObject({ mode: Mode, screen: z.string() })

/** `go` : l'écran que la puce ouvre quand on la touche. */
export const Chip = z.strictObject({ text: z.string(), accent: opt(z.boolean()), pulse: opt(z.boolean()), go: opt(Goto) })

export const View = z.strictObject({
  mode: Mode,
  screen: z.string(),
  name: z.string(),
  title: z.string(),
  i: int,
  n: int,
  auto: z.boolean(),
  locked: z.boolean(),
  sel: int,
  chips: z.array(Chip),
})

export const Keys = z.strictObject({
  labels: z.array(z.string()).length(4),
  primary: int.min(0).max(4),
  hold: opt(z.string()),
})

export const Anim = z.enum(['mode', 'idle', 'think', 'alert', 'celebrate', 'sleep'])
export const Bar = z.enum(['off', 'white', 'orangePulse', 'greenFlash', 'red'])
export const Mascot = z.strictObject({ anim: Anim, bar: Bar })

export const Power = z.strictObject({ on: z.boolean() })

export const Home = z.strictObject({
  weather: opt(
    z.strictObject({
      now: int,
      icon: z.enum(['clear', 'partly', 'cloud', 'rain', 'snow', 'storm', 'fog']),
      min: int,
      max: int,
      note: opt(z.string()),
    }),
  ),
  events: z.array(z.strictObject({ start: int, title: z.string() })),
  tasks: z.array(z.strictObject({ id: z.string(), title: z.string(), done: z.boolean() })),
  tasksOk: z.boolean(),
})

export const Focus = z.strictObject({
  phase: z.enum(['work', 'break', 'off']),
  left: int,
  total: int,
  count: int,
  cycle: int,
  cycles: int,
  paused: z.boolean(),
  task: opt(z.string()),
})

export const Hw = z.strictObject({
  cpu: z.strictObject({ load: opt(int), temp: opt(int) }),
  gpu: z.strictObject({
    load: opt(int),
    temp: opt(int),
    hot: opt(int),
    vram: opt(int),
    vramMax: opt(int),
    clk: opt(int),
  }),
  ram: z.strictObject({ used: opt(int), max: opt(int) }),
  fans: opt(z.array(z.strictObject({ id: z.string(), name: z.string(), rpm: int, pct: opt(int) }))),
  temps: opt(z.array(z.strictObject({ name: z.string(), c: opt(int), limit: opt(int) }))),
  alert: opt(z.string()),
  rec: opt(int),
  lastRecord: opt(z.string()),
  cpuName: opt(z.string()),
  gpuName: opt(z.string()),
  up: opt(int),
  range: opt(int),
  cpuHist: opt(z.array(int)),
  gpuHist: opt(z.array(int)),
})

export const Media = z.strictObject({
  src: z.string(),
  title: z.string(),
  artist: z.string(),
  album: opt(z.string()),
  playing: z.boolean(),
  pos: int,
  dur: int,
  shuffle: opt(z.boolean()),
  canPrev: opt(z.boolean()),
  canNext: opt(z.boolean()),
  canShuffle: opt(z.boolean()),
  canSeek: opt(z.boolean()),
  sources: opt(z.array(z.string())),
  source: opt(int),
})

export const Cover = z.strictObject({ id: z.string(), data: z.string() })

export const Champ = z.strictObject({ id: int, name: z.string(), position: opt(z.string()), me: opt(z.boolean()), locked: opt(z.boolean()) })

export const Draft = z.strictObject({
  phase: z.enum(['plan', 'ban', 'pick', 'final', 'load']),
  left: int,
  allies: z.array(Champ),
  enemies: z.array(Champ),
  bans: z.array(Champ),
  enemyBans: z.array(Champ),
  position: opt(z.string()),
  yourTurn: opt(z.boolean()),
  banSlots: opt(int),
  enemyBanSlots: opt(int),
  bench: opt(z.array(Champ)),
  rerolls: opt(int),
})

export const Game = z.strictObject({
  name: z.string(),
  since: int,
  champion: opt(z.string()),
  position: opt(z.string()),
  level: opt(int),
  kills: opt(int),
  deaths: opt(int),
  assists: opt(int),
  participation: opt(int),
  teamKills: opt(int),
  enemyKills: opt(int),
  cs: opt(int),
  gold: opt(int),
  vision: opt(int),
  time: opt(int),
  event: opt(z.string()),
  eventAt: opt(int),
  result: opt(z.enum(['win', 'lose'])),
  over: opt(z.boolean()),
  draft: opt(Draft),
})

export const Discord = z.strictObject({
  mute: z.boolean(),
  deaf: z.boolean(),
  channel: opt(z.string()),
  server: opt(z.string()),
  icon: opt(z.string()),
  members: z.array(
    z.strictObject({ name: z.string(), speaking: z.boolean(), mute: z.boolean(), deaf: z.boolean(), avatar: opt(z.string()) }),
  ),
})


export const Sounds = z.strictObject({
  page: int,
  pages: int,
  names: z.array(z.string()).length(4),
  playing: opt(z.string()),
  note: opt(z.string()),
})

export const SessionState = z.enum(['idle', 'thinking', 'tool', 'waiting', 'done', 'error'])
const Quota = z.strictObject({ left: int, reset: int })

export const Dev = z.strictObject({
  sessions: z.array(
    z.strictObject({ id: z.string(), project: z.string(), state: SessionState, tool: opt(z.string()) }),
  ),
  ctx: opt(int),
  r5: opt(Quota),
  r7: opt(Quota),
  model: opt(z.string()),
  add: opt(int),
  del: opt(int),
  current: opt(
    z.strictObject({
      project: z.string(),
      state: SessionState,
      since: int,
      actions: int,
      history: z.array(z.strictObject({ ts: int, text: z.string() })),
      files: z.array(z.strictObject({ name: z.string(), add: int, del: int })),
      plan: z.array(z.strictObject({ text: z.string(), status: z.string() })),
      action: opt(z.string()),
    }),
  ),
  silent: opt(z.boolean()),
  ctxTok: opt(int),
  ctxMax: opt(int),
  ctxRead: opt(int),
  cacheUntil: opt(int),
  done: opt(z.array(z.strictObject({ project: z.string(), at: int, text: opt(z.string()), error: opt(z.boolean()) }))),
})

export const Perm = z.strictObject({
  id: z.string(),
  project: z.string(),
  tool: z.string(),
  summary: z.string(),
  expires: int,
  risk: z.enum(['low', 'mid', 'high']),
  impact: z.array(z.string()),
  cmd: opt(z.string()),
  q: int,
  accepted: opt(z.array(z.strictObject({ text: z.string(), count: int }))),
  open: opt(z.boolean()),
})

export const Ask = z.strictObject({
  id: z.string(),
  project: z.string(),
  question: z.string(),
  options: z.array(z.strictObject({ label: z.string(), desc: opt(z.string()) })),
  i: int,
  n: int,
  expires: int,
  q: int,
  header: opt(z.string()),
  terminal: opt(z.boolean()),
})

export const Snapshot = z.strictObject({
  proto: int,
  time: Time,
  view: View,
  keys: Keys,
  mascot: Mascot,
  power: Power,
  home: Home,
  focus: Focus,
  hw: Hw,
  media: Media.nullable(),
  game: Game.nullable(),
  discord: Discord.nullable(),
  sounds: Sounds,
  dev: Dev,
  perm: Perm.nullable(),
  ask: Ask.nullable(),
})

export const Err = z.strictObject({ code: z.enum(['auth', 'proto']), msg: opt(z.string()) })

// ── Écran → agent ──────────────────────────────────────────────────────────

export const Hello = z.strictObject({
  fw: z.string(),
  proto: int,
  kind: z.enum(['web', 'firmware', 'sim']),
  token: opt(z.string()),
})
export const Key = z.strictObject({ n: int.min(1).max(4), long: opt(z.boolean()) })
export const Enc = z.strictObject({ delta: int, hold: z.boolean() })
export const AskAnswer = z.strictObject({ id: z.string(), n: int.min(1).max(4) })
export const PermAnswer = z.strictObject({ id: z.string(), decision: z.enum(['allow', 'deny']) })
export const MediaSeek = z.strictObject({ pos: int.min(0) })
export const MediaSource = z.strictObject({ i: int.min(0) })
export const Ping = z.strictObject({ ts: z.number() })

const msg = <T extends string, D extends z.ZodType>(t: T, d: D) => z.strictObject({ t: z.literal(t), d })

/** Tous les messages, dans les deux sens. */
export const Message = z.discriminatedUnion('t', [
  // agent → écran
  msg('snapshot', Snapshot),
  msg('time', Time),
  msg('view', View),
  msg('keys', Keys),
  msg('mascot', Mascot),
  msg('power', Power),
  msg('home', Home),
  msg('focus', Focus),
  msg('hw', Hw),
  msg('media', Media.nullable()),
  msg('cover', Cover),
  msg('game', Game.nullable()),
  msg('discord', Discord.nullable()),
  msg('sounds', Sounds),
  msg('dev', Dev),
  msg('perm', Perm.nullable()),
  msg('ask', Ask.nullable()),
  msg('err', Err),
  // écran → agent
  msg('hello', Hello),
  msg('key', Key),
  msg('enc', Enc),
  msg('click', z.strictObject({})),
  msg('perm.answer', PermAnswer),
  msg('ask.answer', AskAnswer),
  msg('wake', z.strictObject({})),
  msg('goto', Goto),
  msg('media.seek', MediaSeek),
  msg('media.source', MediaSource),
  // les deux sens
  msg('ping', Ping),
  msg('pong', Ping),
])

export type Message = z.infer<typeof Message>
export type Snapshot = z.infer<typeof Snapshot>
export type View = z.infer<typeof View>
export type Perm = z.infer<typeof Perm>
export type Ask = z.infer<typeof Ask>

/** Messages que l'écran peut envoyer. */
export type ClientMessage = Extract<Message, { t: 'hello' | 'key' | 'enc' | 'click' | 'perm.answer' | 'ask.answer' | 'wake' | 'goto' | 'media.seek' | 'media.source' | 'ping' | 'pong' }>

export type ParseResult = { ok: true; msg: Message } | { ok: false; error: string }

/** Décode un message reçu (ligne ou trame texte). Un message invalide ou inconnu est signalé, jamais levé. */
export function parseMessage(text: string): ParseResult {
  let json: unknown
  try {
    json = JSON.parse(text)
  } catch {
    return { ok: false, error: 'JSON invalide' }
  }
  const r = Message.safeParse(json)
  return r.success ? { ok: true, msg: r.data } : { ok: false, error: r.error.message }
}

export function encodeMessage(m: ClientMessage): string {
  return JSON.stringify(m)
}

export type Anim = z.infer<typeof Anim>
export type Bar = z.infer<typeof Bar>
export type Keys = z.infer<typeof Keys>
export type Home = z.infer<typeof Home>
export type Focus = z.infer<typeof Focus>
