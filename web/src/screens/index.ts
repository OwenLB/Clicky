import type { Component } from 'vue'
import type { View } from '../protocol/messages'
import DeepTimer from './DeepTimer.vue'
import DevHistory from './DevHistory.vue'
import DevPerm from './DevPerm.vue'
import DevSession from './DevSession.vue'
import Home from './Home.vue'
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
  'dev/perm': { component: DevPerm, column: DEFAULT_COLUMN },
  'dev/history': { component: DevHistory, column: DEFAULT_COLUMN },
  'home/main': { component: Home, column: [0, 320, 184] },
  'home/agenda': { component: ListScreens, props: { kind: 'agenda' }, column: DEFAULT_COLUMN },
  'home/tasks': { component: ListScreens, props: { kind: 'tasks' }, column: DEFAULT_COLUMN },
  'deep/timer': { component: DeepTimer, column: [0, 260, 48] },
  'deep/recap': { component: ListScreens, props: { kind: 'recap' }, column: DEFAULT_COLUMN },
}

export function screenFor(view: View): ScreenDef {
  return screens[`${view.mode}/${view.screen}`] ?? { component: Placeholder, column: DEFAULT_COLUMN }
}

/** Position de Clicky : centré dans l'espace libre de sa colonne (même calcul que les maquettes). */
export function mascotPosition([x, w, top]: MascotColumn): { left: number; top: number } {
  return { left: Math.round(x + (w - 128) / 2), top: Math.round(top + (408 - top - 128) / 2) }
}
