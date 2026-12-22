// Les sprites de Clicky, générés par tools/sprites/generate.py (jamais retouchés à la main).
import manifest from '../../firmware/assets/sprites/manifest.json'
import type { Anim, Mode, Snapshot } from './protocol/messages'

const urls = import.meta.glob('../../firmware/assets/sprites/svg/*.svg', {
  eager: true,
  query: '?url',
  import: 'default',
}) as Record<string, string>

const byName = new Map<string, string>(
  Object.entries(urls).map(([path, url]) => [path.split('/').pop()!.replace('.svg', ''), url]),
)

type AnimInfo = { frames: string[]; durations_ms: number[]; loop: boolean }
const animations = manifest.animations as Record<string, AnimInfo>

export function spriteUrl(name: string): string {
  return byName.get(name) ?? byName.get('idle')!
}

/** Une tenue par mode, plus DEEP WORK en pause et à l'arrêt, MUSIQUE sans lecture, DISCORD micro coupé et en sourdine. */
export type Outfit = Mode | 'break' | 'ready' | 'chill' | 'mute' | 'deaf'

/** La tenue de Clicky selon ce qui se passe vraiment dans le mode affiché. */
export function outfitFor(s: Pick<Snapshot, 'media' | 'focus' | 'discord'> & { view: Pick<Snapshot['view'], 'mode'> }): Outfit {
  const mode = s.view.mode
  // MUSIQUE : il ne hoche la tête que si quelque chose joue.
  if (mode === 'music') return s.media?.playing ? 'music' : 'chill'
  // DISCORD : il parle micro ouvert, entend sans parler micro coupé, et ne fait ni l'un ni l'autre en sourdine ou hors salon.
  if (mode === 'discord') {
    if (!s.discord?.channel || s.discord.deaf) return 'deaf'
    return s.discord.mute ? 'mute' : 'discord'
  }
  // DEEP WORK : sourcils froncés en focus seulement, tasse en pause, détendu sinon (à l'arrêt ou minuteur suspendu).
  if (mode === 'deep') {
    if (s.focus.phase === 'break') return 'break'
    return s.focus.phase === 'work' && !s.focus.paused ? 'deep' : 'ready'
  }
  return mode
}

/** Nom du sprite pour une animation demandée par l'agent (`mode` = tenue du mode affiché). */
export function spriteFor(anim: Anim, mode: Outfit): string {
  return anim === 'mode' ? `mode_${mode}` : anim
}

export function pressSprite(mode: Outfit): string {
  return `press_${mode}`
}

/** Durée d'une animation sans boucle (appui, fête), en ms. */
export function durationMs(name: string): number {
  return (animations[name]?.durations_ms ?? []).reduce((a, b) => a + b, 0)
}

export function loops(name: string): boolean {
  return animations[name]?.loop ?? true
}

let warmed = false
/** Télécharge d'avance tous les dessins, un par un pour laisser passer le reste ; le navigateur les garde. */
export async function warmSprites(fetcher: typeof fetch = fetch): Promise<void> {
  if (warmed) return
  warmed = true
  for (const url of byName.values()) {
    try {
      await (await fetcher(url)).blob()
    } catch {
      warmed = false // liaison coupée : on reprendra à la prochaine connexion
      return
    }
  }
}
