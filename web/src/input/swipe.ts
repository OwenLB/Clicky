// Balayer l'écran vers la gauche ou la droite = écran suivant ou précédent (raccourci de la molette).

export const SWIPE_MIN_PX = 60
export const SWIPE_MAX_MS = 700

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

  /** +1 (écran suivant) pour un balayage vers la gauche, −1 vers la droite, 0 si ce n'en est pas un. */
  up(x: number, y: number, t: number): -1 | 0 | 1 {
    if (!this.active) return 0
    this.active = false
    const dx = x - this.x0
    const dy = y - this.y0
    if (t - this.t0 > SWIPE_MAX_MS || Math.abs(dx) < SWIPE_MIN_PX || Math.abs(dx) < 2 * Math.abs(dy)) return 0
    return dx < 0 ? 1 : -1
  }

  cancel(): void {
    this.active = false
  }
}
