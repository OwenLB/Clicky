// Les sprites de Clicky, générés par tools/sprites/generate.py (jamais retouchés à la main).
import manifest from '../../firmware/assets/sprites/manifest.json'
import type { Anim, Mode } from './protocol/messages'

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

/** Nom du sprite pour une animation demandée par l'agent (`mode` = tenue du mode affiché). */
export function spriteFor(anim: Anim, mode: Mode): string {
  return anim === 'mode' ? `mode_${mode}` : anim
}

export function pressSprite(mode: Mode): string {
  return `press_${mode}`
}

/** Durée d'une animation sans boucle (appui, fête), en ms. */
export function durationMs(name: string): number {
  return (animations[name]?.durations_ms ?? []).reduce((a, b) => a + b, 0)
}

export function loops(name: string): boolean {
  return animations[name]?.loop ?? true
}
