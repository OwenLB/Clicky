// L'état affiché : le dernier snapshot de l'agent, mis à jour message par message. Rien d'autre ne vit ici :
// l'écran dessine ce qu'il reçoit (la logique est dans l'agent).
import { reactive } from 'vue'
import type { LinkStatus } from './link/AgentLink'
import type { Message, Mode, Snapshot } from './protocol/messages'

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
    default: return s // cover, speak, err, et les messages que seul l'écran envoie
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

export function receive(m: Message): void {
  if (m.t === 'snapshot' || m.t === 'time') {
    const t = m.t === 'snapshot' ? m.d.time : m.d
    model.skewMs = t.ts * 1000 - Date.now()
    model.tzOff = t.off
  }
  if (m.t === 'cover') model.cover = m.d
  if (m.t === 'snapshot') {
    model.snapshot = m.d
  } else if (model.snapshot) {
    model.snapshot = applyMessage(model.snapshot, m)
  }
}

/** « Maintenant » selon l'agent. */
export const agentNow = (): number => Date.now() + model.skewMs
