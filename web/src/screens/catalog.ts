// Noms des écrans, dans l'ordre du carrousel : sert à la molette (précédent / suivant) et au panneau « Modes ».
// Miroir de agent/State/ScreenCatalog.cs.
import { SCREENS, type Mode } from '../protocol/messages'

export const MODE_NAMES: Record<Mode, string> = {
  home: 'HOME', deep: 'DEEP WORK', dev: 'DEV', discord: 'DISCORD', game: 'JEU', music: 'MUSIQUE', pc: 'PC',
}

const TITLES: Record<string, string> = {
  'home/main': 'Accueil', 'home/agenda': 'Agenda', 'home/tasks': 'Tâches',
  'deep/timer': 'Minuteur', 'deep/recap': 'Bilan',
  'dev/session': 'Session', 'dev/perm': 'Autorisation', 'dev/history': 'Historique',
  'discord/voice': 'Vocal', 'discord/sounds': 'Soundboard',
  'game/match': 'Partie', 'game/end': 'Fin de partie',
  'music/now': 'Lecture', 'music/next': 'À suivre',
  'pc/overview': "Vue d'ensemble", 'pc/cooling': 'Refroidissement',
}

export interface Entry { mode: Mode; screen: string; title: string }

export const CAROUSEL: Entry[] = (Object.keys(SCREENS) as Mode[]).flatMap((mode) =>
  SCREENS[mode].map((screen) => ({ mode, screen, title: TITLES[`${mode}/${screen}`] ?? screen })),
)

export function neighbour(mode: Mode, screen: string, delta: number): Entry {
  const i = CAROUSEL.findIndex((e) => e.mode === mode && e.screen === screen)
  return CAROUSEL[(i + delta + CAROUSEL.length) % CAROUSEL.length]!
}
