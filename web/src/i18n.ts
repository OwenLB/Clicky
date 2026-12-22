// La langue de l'écran : celle que l'agent annonce, gardée pour les fois où il n'est pas là. Les deux textes sont côte à côte.
import { ref } from 'vue'

export type Lang = 'fr' | 'en'
const KEY = 'clicky.lang'

function first(): Lang {
  try {
    const kept = localStorage.getItem(KEY)
    if (kept === 'fr' || kept === 'en') return kept
  } catch { /* stockage refusé */ }
  return typeof navigator === 'undefined' || navigator.language.toLowerCase().startsWith('fr') ? 'fr' : 'en'
}

export const lang = ref<Lang>(first())

export function setLang(l: Lang): void {
  if (l === lang.value) return
  lang.value = l
  try { localStorage.setItem(KEY, l) } catch { /* stockage refusé */ }
}

export const t = (fr: string, en: string): string => (lang.value === 'en' ? en : fr)

/** Un nombre à la française (1 240,5) ou à l'anglaise (1,240.5). */
export const num = (n: number, digits = 1): string => n.toLocaleString(t('fr-FR', 'en-US'), { maximumFractionDigits: digits })

/** Les sondes gardent leur nom français dans le protocole : c'est leur identifiant. */
const PROBES: Record<string, string> = { 'GPU point chaud': 'GPU hot spot', 'Mémoire GPU': 'GPU memory', 'Carte mère': 'Motherboard' }
export const probe = (name: string): string => t(name, PROBES[name] ?? name)
