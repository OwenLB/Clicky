import { describe, expect, it } from 'vitest'
import { clock, dateLabel, inLabel, mmss, ringDash, tokens, gaugeColor } from '../src/format'
import { WheelGesture, NOTCH_PX } from '../src/input/wheel'
import { SwipeGesture } from '../src/input/swipe'

describe('jauges', () => {
  it("garde sa couleur, puis passe à l’orange et au rouge", () => {
    expect([10, 74, 75, 90].map((u) => gaugeColor(u, "bleu"))).toEqual(["bleu", "bleu", "#FF7A2F", "#F84848"])
  })
  it("écrit les tokens en k ou en M", () => {
    expect([tokens(118_500), tokens(1_000_000)]).toEqual(["119 k", "1 M"])
  })
})

describe('format', () => {
  // 2026-12-21 13:52:00 UTC, fuseau +60 min : 14:52 chez l'agent
  const ts = Date.UTC(2026, 11, 21, 13, 52)

  it("affiche l'heure et la date du fuseau de l'agent", () => {
    expect(clock(ts, 60)).toBe('14:52')
    expect(clock(ts, 0)).toBe('13:52')
    expect(dateLabel(ts, 60)).toBe('LUNDI 21 DÉCEMBRE')
  })

  it('change de jour avec le fuseau', () => {
    expect(dateLabel(Date.UTC(2026, 11, 21, 23, 30), 60)).toBe('MARDI 22 DÉCEMBRE')
  })

  it('dit dans combien de temps', () => {
    const now = ts
    expect(inLabel(now + 158 * 60_000, now)).toBe('dans 2 h 38')
    expect(inLabel(now + 120 * 60_000, now)).toBe('dans 2 h')
    expect(inLabel(now + 12 * 60_000, now)).toBe('dans 12 min')
    expect(inLabel(now - 1000, now)).toBe('maintenant')
  })

  it('formate le temps restant', () => {
    expect(mmss(1492)).toBe('24:52')
    expect(mmss(-3)).toBe('00:00')
    expect(mmss(60)).toBe('01:00')
  })

  it("dessine les segments de l'anneau comme la maquette", () => {
    expect(ringDash(5)).toBe('3.75 1.25 3.75 1.25 3.75 1.25 3.75 1.25 3.75 76.25')
    expect(ringDash(0)).toBe('0 100')
    expect(ringDash(20)).toBe(Array(20).fill('3.75 1.25').join(' '))
  })
})

describe('molette virtuelle', () => {
  it('un cran tous les 24 points, vers le bas = positif', () => {
    const w = new WheelGesture()
    w.down(100, 0)
    expect(w.move(110)).toEqual([])
    expect(w.move(100 + NOTCH_PX)).toEqual([{ type: 'enc', delta: 1, hold: false }])
    expect(w.move(100 + NOTCH_PX * 3 + 5)).toEqual([{ type: 'enc', delta: 2, hold: false }])
    expect(w.move(100 + NOTCH_PX * 2 - 5)).toEqual([{ type: 'enc', delta: -1, hold: false }])
  })

  it('un toucher bref est un clic, pas un glissement ni un appui long', () => {
    const w = new WheelGesture()
    w.down(100, 0)
    expect(w.up(120)).toEqual([{ type: 'click' }])

    w.down(100, 0)
    expect(w.up(900)).toEqual([])

    w.down(100, 0)
    w.move(160)
    expect(w.up(100)).toEqual([])
  })

  it('appui long puis glisser = maintenir + tourner, et pas de clic au relâchement', () => {
    const w = new WheelGesture()
    w.down(100, 0)
    expect(w.armHold()).toBe(true)
    expect(w.move(100 + NOTCH_PX)).toEqual([{ type: 'enc', delta: 1, hold: true }])
    expect(w.up(2000)).toEqual([])
  })

  it("l'appui long ne s'arme pas si on a déjà glissé", () => {
    const w = new WheelGesture()
    w.down(100, 0)
    w.move(140)
    expect(w.armHold()).toBe(false)
  })
})

describe('balayage', () => {
  it('gauche = suivant, droite = précédent, et seulement si c\'est franc et horizontal', () => {
    const s = new SwipeGesture()
    s.down(300, 200, 0)
    expect(s.up(200, 210, 200)).toBe(1)
    s.down(200, 200, 0)
    expect(s.up(300, 190, 200)).toBe(-1)
    s.down(200, 200, 0)
    expect(s.up(230, 200, 200)).toBe(0) // trop court
    s.down(200, 200, 0)
    expect(s.up(300, 300, 200)).toBe(0) // diagonal
    s.down(300, 200, 0)
    expect(s.up(200, 200, 2000)).toBe(0) // trop lent
  })
})
