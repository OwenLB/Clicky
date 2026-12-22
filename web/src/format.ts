// Mise en forme de l'heure, de la date et des durées. Toutes les heures viennent de l'agent
// (secondes depuis 1970 + décalage du fuseau en minutes) : l'écran n'a pas de fuseau à lui.

import { num, t } from './i18n'

const pad = (n: number) => String(n).padStart(2, '0')

/** Date « décalée » : ses getters UTC donnent l'heure murale du fuseau de l'agent. */
function wall(ms: number, offMin: number): Date {
  return new Date(ms + offMin * 60_000)
}

export function clock(ms: number, offMin: number): string {
  const d = wall(ms, offMin)
  return `${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}`
}

/** « LUNDI 21 DÉCEMBRE » */
export function dateLabel(ms: number, offMin: number): string {
  return wall(ms, offMin)
    .toLocaleDateString(t('fr-FR', 'en-GB'), { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' })
    .toUpperCase()
}

/** « dans 2 h 38 », « dans 12 min », « maintenant » */
export function inLabel(targetMs: number, nowMs: number): string {
  const min = Math.round((targetMs - nowMs) / 60_000)
  if (min <= 0) return t('maintenant', 'now')
  if (min < 60) return `${t('dans', 'in')} ${min} min`
  const h = Math.floor(min / 60)
  const m = min % 60
  return m === 0 ? `${t('dans', 'in')} ${h} h` : `${t('dans', 'in')} ${h} h ${pad(m)}`
}

/** 118500 → « 119 k », 1000000 → « 1 M » */
export function tokens(n: number): string {
  if (n >= 1_000_000) return `${num(n / 1_000_000)} M`
  return `${Math.round(n / 1000)} k`
}

/** Couleur d'une jauge : la sienne, puis orange à l'approche de la fin et rouge au bout. */
export function gaugeColor(used: number | undefined, base: string): string {
  if (used === undefined) return base
  return used >= 90 ? '#F84848' : used >= 75 ? '#FF7A2F' : base
}

/** 1492 → « 24:52 » */
export function mmss(seconds: number): string {
  const s = Math.max(0, Math.round(seconds))
  return `${pad(Math.floor(s / 60))}:${pad(s % 60)}`
}

/** Segments de l'anneau du minuteur : `filled` segments de 3,75 séparés de 1,25, sur un total de 100. */
export function ringDash(filled: number, segments = 20): string {
  const k = Math.max(0, Math.min(segments, Math.round(filled)))
  if (k === 0) return '0 100'
  const step = 100 / segments
  const dash = step * 0.75
  const parts: string[] = []
  for (let i = 0; i < k - 1; i++) parts.push(String(dash), String(step - dash))
  parts.push(String(dash), String(100 - ((k - 1) * step + dash)))
  return parts.join(' ')
}
