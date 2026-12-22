// Les gestes sur l'écran : balayer à gauche ou à droite change d'écran, balayer vers le haut ou le bas
// règle ou fait défiler l'écran affiché (comme « maintenir + tourner » sur l’objet physique).

export const SWIPE_MIN_PX = 40
export const SWIPE_STEP_PX = 60
export const SWIPE_MAX_MS = 700

/** `hold` : balayage vertical. Vers la gauche ou vers le haut = +1. À la verticale, un cran tous les 60 px, au fil du geste. */
export interface Swipe { delta: number; hold: boolean }

const crans = (up: number): number => Math.sign(up) * Math.round(Math.abs(up) / SWIPE_STEP_PX)

export class SwipeGesture {
  private active = false
  private x0 = 0
  private y0 = 0
  private t0 = 0
  /** Crans déjà rendus par un balayage vertical en cours, ou null s'il n'a pas commencé. */
  private steps: number | null = null

  down(x: number, y: number, t: number): void {
    this.active = true
    this.x0 = x
    this.y0 = y
    this.t0 = t
    this.steps = null
  }

  /**
   * Pendant le geste, sans attendre que le doigt se lève : un balayage horizontal compte dès qu'il est net ;
   * un vertical rend ses crans un à un, et les reprend si le doigt revient.
   */
  move(x: number, y: number, t: number): Swipe | null {
    if (!this.active) return null
    if (this.steps !== null) return this.scroll(y)
    const s = this.read(x, y, t)
    if (!s) return null
    if (s.hold) {
      this.steps = 0
      return this.scroll(y)
    }
    this.active = false
    return s
  }

  up(x: number, y: number, t: number): Swipe | null {
    if (!this.active) return null
    this.active = false
    return this.steps !== null ? this.scroll(y) : this.read(x, y, t)
  }

  private scroll(y: number): Swipe | null {
    const total = crans(this.y0 - y)
    const delta = total - (this.steps ?? 0)
    this.steps = total
    return delta ? { delta, hold: true } : null
  }

  private read(x: number, y: number, t: number): Swipe | null {
    const dx = x - this.x0
    const dy = y - this.y0
    const [long, short] = Math.abs(dx) > Math.abs(dy) ? [Math.abs(dx), Math.abs(dy)] : [Math.abs(dy), Math.abs(dx)]
    // Trop lent, trop court ou en diagonale : ce n'est pas un balayage.
    if (t - this.t0 > SWIPE_MAX_MS || long < SWIPE_MIN_PX || long < 1.5 * short) return null
    if (long === Math.abs(dx)) return { delta: dx < 0 ? 1 : -1, hold: false }
    return { delta: crans(-dy), hold: true }
  }

  cancel(): void {
    this.active = false
  }
}
