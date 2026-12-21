// Les gestes sur l'écran : balayer à gauche ou à droite change d'écran, balayer vers le haut ou le bas
// règle ou fait défiler l'écran affiché (ce que « maintenir + tourner » fait avec la molette).

export const SWIPE_MIN_PX = 40
export const SWIPE_STEP_PX = 60
export const SWIPE_MAX_MS = 700

/** `hold` : balayage vertical. Vers la gauche ou vers le haut = +1 ; un long balayage vertical vaut plusieurs crans. */
export interface Swipe { delta: number; hold: boolean }

export class SwipeGesture {
  private active = false
  private x0 = 0
  private y0 = 0
  private t0 = 0

  down(x: number, y: number, t: number): void {
    this.active = true
    this.x0 = x
    this.y0 = y
    this.t0 = t
  }

  up(x: number, y: number, t: number): Swipe | null {
    if (!this.active) return null
    this.active = false
    const dx = x - this.x0
    const dy = y - this.y0
    const [long, short] = Math.abs(dx) > Math.abs(dy) ? [Math.abs(dx), Math.abs(dy)] : [Math.abs(dy), Math.abs(dx)]
    // Trop lent, trop court ou en diagonale : ce n'est pas un balayage.
    if (t - this.t0 > SWIPE_MAX_MS || long < SWIPE_MIN_PX || long < 1.5 * short) return null
    if (long === Math.abs(dx)) return { delta: dx < 0 ? 1 : -1, hold: false }
    const steps = Math.min(5, Math.max(1, Math.round(long / SWIPE_STEP_PX)))
    return { delta: dy < 0 ? steps : -steps, hold: true }
  }

  cancel(): void {
    this.active = false
  }
}
