import type { Component } from 'vue'
import type { View } from '../protocol/messages'
import DeepTimer from './DeepTimer.vue'
import DevAsk from './DevAsk.vue'
import DevPerm from './DevPerm.vue'
import DevSession from './DevSession.vue'
import DiscordSounds from './DiscordSounds.vue'
import DiscordVoice from './DiscordVoice.vue'
import GameMatch from './GameMatch.vue'
import Home from './Home.vue'
import MusicNow from './MusicNow.vue'
import PcCooling from './PcCooling.vue'
import PcOverview from './PcOverview.vue'
import ListScreens from './ListScreens.vue'
import Placeholder from './Placeholder.vue'

/** Où Clicky se tient : colonne de gauche [x, largeur, haut], comme dans les maquettes. */
export type MascotColumn = [x: number, width: number, top: number]

interface ScreenDef {
  component: Component
  props?: Record<string, unknown>
  column: MascotColumn
}

const DEFAULT_COLUMN: MascotColumn = [0, 200, 48]

const screens: Record<string, ScreenDef> = {
  'dev/session': { component: DevSession, column: DEFAULT_COLUMN },
  'dev/ask': { component: DevAsk, column: DEFAULT_COLUMN },
  'dev/perm': { component: DevPerm, column: DEFAULT_COLUMN },
  'discord/sounds': { component: DiscordSounds, column: DEFAULT_COLUMN },
  'pc/cooling': { component: PcCooling, column: [0, 200, 48] },
  'pc/overview': { component: PcOverview, column: [0, 200, 48] },
  'game/match': { component: GameMatch, column: [0, 200, 48] },
  'music/now': { component: MusicNow, column: [0, 210, 48] },
  'discord/voice': { component: DiscordVoice, column: DEFAULT_COLUMN },
  'home/main': { component: Home, column: [0, 320, 184] },
  'home/agenda': { component: ListScreens, props: { kind: 'agenda' }, column: DEFAULT_COLUMN },
  'home/tasks': { component: ListScreens, props: { kind: 'tasks' }, column: DEFAULT_COLUMN },
  'deep/timer': { component: DeepTimer, column: [0, 260, 48] },
}

export function screenFor(view: View): ScreenDef {
  return screens[`${view.mode}/${view.screen}`] ?? { component: Placeholder, column: DEFAULT_COLUMN }
}

/** Position de Clicky : centré dans l'espace libre de sa colonne (même calcul que les maquettes). */
export function mascotPosition([x, w, top]: MascotColumn): { left: number; top: number } {
  return { left: Math.round(x + (w - 128) / 2), top: Math.round(top + (408 - top - 128) / 2) }
}
