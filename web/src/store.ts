// L'état affiché : le dernier snapshot de l'agent, mis à jour message par message. L'écran dessine ce qu'il reçoit
// (la logique est dans l'agent), à une exception près : un changement d'écran demandé au doigt s'affiche tout de suite,
// puis l'agent le confirme ou le corrige.
import { reactive } from 'vue'
import type { LinkStatus } from './link/AgentLink'
import { SCREENS, screensOf, type ClientMessage, type Keys, type Message, type Mode, type Snapshot, type View } from './protocol/messages'

export function applyMessage(s: Snapshot, m: Message): Snapshot {
  switch (m.t) {
    case 'snapshot': return m.d
    case 'time': return { ...s, time: m.d }
    case 'view': return { ...s, view: m.d }
    case 'keys': return { ...s, keys: m.d }
    case 'mascot': return { ...s, mascot: m.d }
    case 'power': return { ...s, power: m.d }
    case 'home': return { ...s, home: m.d }
    case 'focus': return { ...s, focus: m.d }
    case 'hw': return { ...s, hw: m.d }
    case 'media': return { ...s, media: m.d }
    case 'game': return { ...s, game: m.d }
    case 'discord': return { ...s, discord: m.d }
    case 'sounds': return { ...s, sounds: m.d }
    case 'dev': return { ...s, dev: m.d }
    case 'perm': return { ...s, perm: m.d }
    case 'ask': return { ...s, ask: m.d }
    default: return s // cover, err, et les messages que seul l'écran envoie
  }
}

export interface Model {
  status: LinkStatus | 'pairing'
  snapshot: Snapshot | null
  /** Écart entre l'horloge de l'agent et celle du téléphone, pour afficher l'heure de l'agent. */
  skewMs: number
  /** Fuseau de l'agent, en minutes. */
  tzOff: number
  /** Incrémenté à chaque appui : Clicky joue alors l'animation Appui. */
  pressSeq: number
  pressMode: Mode
  /** Pochette du morceau en cours (envoyée à part, une fois par morceau). */
  cover: { id: string; data: string } | null
}

export const model = reactive<Model>({
  status: 'pairing',
  snapshot: null,
  skewMs: 0,
  tzOff: 0,
  pressSeq: 0,
  pressMode: 'home',
  cover: null,
})

// ── Navigation affichée d'avance ───────────────────────────────────────────

/** Sans confirmation de l'agent au bout de ce délai, son écran à lui revient. */
export const CONFIRM_MS = 1_500

const idOf = (v: { mode: Mode; screen: string }) => `${v.mode}/${v.screen}`
const MODES = Object.keys(SCREENS) as Mode[]

/** Ce que dit l'agent, même quand l'écran a pris de l'avance. */
let actual: { view: View; keys: Keys } | null = null
/** Dernier en-tête et dernières touches reçus pour chaque écran, pour le redessiner sans attendre. */
const known = new Map<string, { view: View; keys: Keys }>()
let awaited: { id: string; timer: ReturnType<typeof setTimeout> } | null = null

function settle(): void {
  if (awaited) clearTimeout(awaited.timer)
  awaited = null
}

/** Un message vient de partir : si c'est un changement d'écran, on l'affiche sans attendre l'aller-retour. */
export function predict(m: ClientMessage): void {
  const s = model.snapshot
  if (!s) return
  let to: { mode: Mode; screen: string } | undefined
  if (m.t === 'goto') to = m.d
  if (m.t === 'enc' && !m.d.hold) {
    // Comme l'agent : les cartes sans demande sont sautées, même en partant de l'une d'elles.
    const at = idOf(s.view)
    const all = MODES.flatMap((mode) => SCREENS[mode].map((screen) => ({ mode, screen })))
    const open = all.filter((c) => screensOf(c.mode, s).includes(c.screen) || idOf(c) === at)
    const n = open.length
    const from = open.findIndex((c) => idOf(c) === at)
    if (from >= 0) to = open[(((from + m.d.delta) % n) + n) % n]
  }
  if (!to || idOf(to) === idOf(s.view)) return
  const { mode, screen } = to
  const siblings = SCREENS[mode].filter((x) => x === screen || screensOf(mode, s).includes(x))
  const id = idOf(to)
  const last = known.get(id)
  settle()
  awaited = {
    id,
    timer: setTimeout(() => {
      awaited = null
      if (model.snapshot && actual) model.snapshot = { ...model.snapshot, ...actual }
    }, CONFIRM_MS),
  }
  model.snapshot = {
    ...s,
    view: {
      ...s.view,
      // Écran jamais vu : titres et touches restent vides le temps que l'agent les donne, plutôt que faux.
      ...(last ? { name: last.view.name, title: last.view.title, chips: last.view.chips } : { name: mode === s.view.mode ? s.view.name : '', title: '', chips: [] }),
      mode, screen, sel: 0, i: siblings.indexOf(screen), n: siblings.length,
    },
    keys: last?.keys ?? { labels: ['', '', '', ''], primary: 0, hold: null },
  }
}

/** Range ce que dit l'agent, et dit si l'écran doit le montrer (non : il date d'avant le dernier geste). */
function accept(m: Message): boolean {
  if (m.t === 'snapshot') {
    settle()
    known.clear()
    actual = { view: m.d.view, keys: m.d.keys }
    known.set(idOf(m.d.view), actual)
    return true
  }
  // Une nouvelle demande d'autorisation ou une question passe devant tout : la prochaine vue de l'agent s'affiche, quelle qu'elle soit.
  if ((m.t === 'perm' || m.t === 'ask') && m.d && m.d.id !== model.snapshot?.[m.t]?.id) settle()
  if (!actual || (m.t !== 'view' && m.t !== 'keys')) return true
  if (m.t === 'view') {
    actual = { ...actual, view: m.d }
    if (awaited?.id === idOf(m.d)) settle()
  } else {
    // Les touches suivent toujours la vue à laquelle elles appartiennent.
    actual = { ...actual, keys: m.d }
    known.set(idOf(actual.view), actual)
  }
  return !awaited
}

export function receive(m: Message): void {
  const show = accept(m)
  if (m.t === 'snapshot' || m.t === 'time') {
    const t = m.t === 'snapshot' ? m.d.time : m.d
    model.skewMs = t.ts * 1000 - Date.now()
    model.tzOff = t.off
  }
  if (m.t === 'cover') model.cover = m.d
  if (m.t === 'snapshot') {
    model.snapshot = m.d
  } else if (model.snapshot && show) {
    model.snapshot = applyMessage(model.snapshot, m)
  }
}

/** « Maintenant » selon l'agent. */
export const agentNow = (): number => Date.now() + model.skewMs
