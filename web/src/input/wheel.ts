// Le geste de la molette virtuelle, sans DOM ni horloge : le composant lui passe les positions et l'heure.
//
//   glisser vers le haut ou le bas  → tourner, un cran tous les 24 points
//   toucher                         → clic (verrouiller ou déverrouiller l'AUTO)
//   appui long, puis glisser        → « maintenir + tourner »

export const NOTCH_PX = 24
export const LONG_PRESS_MS = 350
export const TAP_MAX_MS = 400
export const TAP_MAX_MOVE_PX = 8

export type WheelEvent =
  | { type: 'enc'; delta: number; hold: boolean }
  | { type: 'click' }

export class WheelGesture {
  private active = false
  private startY = 0
  private startT = 0
  private carried = 0 // déplacement pas encore converti en crans
  private lastY = 0
  private moved = false
  hold = false

  down(y: number, t: number): void {
    this.active = true
    this.startY = this.lastY = y
    this.startT = t
    this.carried = 0
    this.moved = false
    this.hold = false
  }

  /** L'appui est long : les crans suivants valent « maintenir + tourner ». Rien ne se passe si on a déjà glissé. */
  armHold(): boolean {
    if (!this.active || this.moved) return false
    this.hold = true
    return true
  }

  move(y: number): WheelEvent[] {
    if (!this.active) return []
    if (Math.abs(y - this.startY) > TAP_MAX_MOVE_PX) this.moved = true
    this.carried += y - this.lastY
    this.lastY = y
    if (!this.moved) return []

    // vers le bas = positif, comme dans le protocole
    const notches = Math.trunc(this.carried / NOTCH_PX)
    if (notches === 0) return []
    this.carried -= notches * NOTCH_PX
    return [{ type: 'enc', delta: notches, hold: this.hold }]
  }

  up(t: number): WheelEvent[] {
    if (!this.active) return []
    this.active = false
    const tap = !this.moved && !this.hold && t - this.startT <= TAP_MAX_MS
    this.hold = false
    return tap ? [{ type: 'click' }] : []
  }

  cancel(): void {
    this.active = false
    this.hold = false
  }

  get isActive(): boolean {
    return this.active
  }
}
