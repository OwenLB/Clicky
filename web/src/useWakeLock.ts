// Garde l'écran allumé tant que l'application est visible (Screen Wake Lock : HTTPS obligatoire).
// Sur iOS, dans une application installée, cela peut ne pas fonctionner : alors, Réglages > Luminosité > Verrouillage « Jamais ».
export function useWakeLock(): void {
  let lock: { release(): Promise<void> } | null = null

  async function acquire() {
    if (document.visibilityState !== 'visible' || !('wakeLock' in navigator)) return
    try {
      lock = await (navigator as Navigator & { wakeLock: { request(t: 'screen'): Promise<{ release(): Promise<void> }> } }).wakeLock.request('screen')
    } catch {
      lock = null // refusé (économie d'énergie, contexte non sécurisé) : on réessaiera au prochain toucher
    }
  }

  document.addEventListener('visibilitychange', acquire)
  window.addEventListener('pointerdown', () => { if (!lock) void acquire() }, { passive: true })
  void acquire()
}
