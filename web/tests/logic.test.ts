import { describe, expect, it } from 'vitest'
import { clock, dateLabel, inLabel, mmss, ringDash, tokens, gaugeColor } from '../src/format'
import { SwipeGesture } from '../src/input/swipe'
import { outfitFor, spriteFor, spriteUrl } from '../src/sprites'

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

describe('balayage', () => {
  const swipe = (x: number, y: number, ms = 200) => {
    const s = new SwipeGesture()
    s.down(300, 200, 0)
    return s.up(300 + x, 200 + y, ms)
  }

  it('horizontal = écran suivant ou précédent', () => {
    expect(swipe(-100, 10)).toEqual({ delta: 1, hold: false })
    expect(swipe(100, -10)).toEqual({ delta: -1, hold: false })
  })

  it('vertical = réglage ou défilement, plusieurs crans si le geste est long', () => {
    expect(swipe(5, -50)).toEqual({ delta: 1, hold: true })
    expect(swipe(5, 180)).toEqual({ delta: -3, hold: true })
  })

  it('ni trop court, ni en diagonale, ni trop lent', () => {
    expect(swipe(30, 0)).toBeNull()
    expect(swipe(100, 90)).toBeNull()
    expect(swipe(-100, 0, 2000)).toBeNull()
  })
})

describe('Clicky sur Discord', () => {
  const outfit = (discord: { channel?: string; mute: boolean; deaf: boolean } | null) =>
    outfitFor({ view: { mode: 'discord' }, media: null, focus: {}, discord: discord && { members: [], ...discord } } as unknown as Parameters<typeof outfitFor>[0])

  it('parle, se tait micro coupé, et n’entend plus rien en sourdine ou hors salon', () => {
    expect(outfit({ channel: 'Général', mute: false, deaf: false })).toBe('discord')
    expect(outfit({ channel: 'Général', mute: true, deaf: false })).toBe('mute')
    expect(outfit({ channel: 'Général', mute: true, deaf: true })).toBe('deaf')
    expect(outfit({ channel: 'Général', mute: false, deaf: true })).toBe('deaf')
    expect(outfit({ mute: false, deaf: false })).toBe('deaf')
    expect(outfit(null)).toBe('deaf')
  })

  it('a un dessin pour chaque tenue', () => {
    for (const o of ['mute', 'deaf'] as const) expect(spriteUrl(spriteFor('mode', o))).toContain(`mode_${o}`)
  })
})
