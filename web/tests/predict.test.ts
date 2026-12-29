import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { SwipeGesture } from '../src/input/swipe'
import { SCREENS, type Keys, type Mode, type Snapshot, type View } from '../src/protocol/messages'
import { CONFIRM_MS, model, predict, receive } from '../src/store'

const read = (p: string) => readFileSync(resolve(__dirname, '../..', p), 'utf8')
const example = read('docs/protocol/examples.jsonl').split('\n').filter(Boolean).map((l) => JSON.parse(l)).find((e) => e.t === 'snapshot').d as Snapshot

const view = (mode: Mode, screen: string, title = screen): View => ({ ...example.view, mode, screen, title, name: mode, sel: 0 })
const keys = (label: string): Keys => ({ labels: [label, '—', '—', '—'], primary: 1, hold: null })
const says = (mode: Mode, screen: string) => { receive({ t: 'view', d: view(mode, screen) }); receive({ t: 'keys', d: keys(`${mode}/${screen}`) }) }
const goTo = (mode: Mode, screen: string) => predict({ t: 'goto', d: { mode, screen } })
const shown = () => `${model.snapshot!.view.mode}/${model.snapshot!.view.screen}`

beforeEach(() => {
  vi.useFakeTimers()
  receive({ t: 'snapshot', d: { ...example, view: view('home', 'main'), keys: keys('home/main'), perm: null } })
})
afterEach(() => vi.useRealTimers())

describe("changement d'écran affiché d'avance", () => {
  it("le carrousel du téléphone est dans l'ordre de celui de l'agent", () => {
    const agent = [...read('agent/State/ScreenCatalog.cs').matchAll(/new\(Mode\.(\w+), "(\w+)"/g)].map((m) => `${m[1]!.toLowerCase()}/${m[2]}`)
    expect((Object.keys(SCREENS) as Mode[]).flatMap((m) => SCREENS[m].map((s) => `${m}/${s}`))).toEqual(agent)
  })

  it("s'affiche tout de suite, sans touches inventées, puis prend celles de l'agent", () => {
    goTo('music', 'now')
    expect(shown()).toBe('music/now')
    expect(model.snapshot!.keys.labels).toEqual(['', '', '', ''])
    says('music', 'now')
    expect(model.snapshot!.view.title).toBe('now')
    expect(model.snapshot!.keys.labels[0]).toBe('music/now')
  })

  it('un écran déjà vu revient avec ses touches', () => {
    says('music', 'now')
    goTo('home', 'main')
    expect(model.snapshot!.keys.labels[0]).toBe('home/main')
  })

  it('un balayage suit le carrousel, dans les deux sens ; un réglage ne change pas d’écran', () => {
    predict({ t: 'enc', d: { delta: 1, hold: true } })
    expect(shown()).toBe('home/main')
    predict({ t: 'enc', d: { delta: -1, hold: false } })
    expect(shown()).toBe('pc/cooling')
    predict({ t: 'enc', d: { delta: 1, hold: false } })
    expect(shown()).toBe('home/main')
  })

  it('le balayage saute les cartes sans demande, et s\'y arrête quand il y en a une', () => {
    says('dev', 'session')
    predict({ t: 'enc', d: { delta: 1, hold: false } })
    expect(shown()).toBe('discord/voice')
    receive({ t: 'snapshot', d: { ...example, view: view('dev', 'session'), perm: null, ask: { id: 'q', project: 'p', question: '?', options: [{ label: 'a' }], i: 0, n: 1, expires: 0, q: 1 } } })
    predict({ t: 'enc', d: { delta: 1, hold: false } })
    expect(shown()).toBe('dev/ask')
    expect(model.snapshot!.view).toMatchObject({ i: 1, n: 2 })
  })

  it('deux gestes rapides : la réponse au premier ne ramène pas en arrière', () => {
    goTo('music', 'now')
    goTo('pc', 'overview')
    says('music', 'now')
    expect(shown()).toBe('pc/overview')
    says('pc', 'overview')
    says('dev', 'session') // confirmé : l'agent mène de nouveau
    expect(shown()).toBe('dev/session')
  })

  it("sans confirmation, l'écran de l'agent revient", () => {
    goTo('music', 'now')
    says('dev', 'session')
    vi.advanceTimersByTime(CONFIRM_MS)
    expect(shown()).toBe('dev/session')
    expect(model.snapshot!.keys.labels[0]).toBe('dev/session')
  })

  it("une demande d'autorisation n'attend pas", () => {
    goTo('music', 'now')
    receive({ t: 'perm', d: { id: 'p9', project: 'Clicky', tool: 'Bash', summary: 'x', expires: 0, risk: 'low', impact: [], q: 1 } })
    says('dev', 'perm')
    expect(shown()).toBe('dev/perm')
  })
})

describe('balayage pendant le geste', () => {
  it('horizontal : part avant que le doigt se lève, une seule fois', () => {
    const s = new SwipeGesture()
    s.down(300, 200, 0)
    expect(s.move(280, 200, 30)).toBeNull()
    expect(s.move(255, 202, 60)).toEqual({ delta: 1, hold: false })
    expect(s.move(200, 202, 90)).toBeNull()
    expect(s.up(150, 202, 120)).toBeNull()
  })

  it('vertical : un cran après l’autre, même lentement, et le doigt peut revenir', () => {
    const s = new SwipeGesture()
    s.down(300, 300, 0)
    expect(s.move(300, 270, 30)).toBeNull()
    expect(s.move(300, 255, 60)).toEqual({ delta: 1, hold: true })
    expect(s.move(300, 240, 90)).toBeNull()
    expect(s.move(330, 180, 1500)).toEqual({ delta: 1, hold: true })
    expect(s.move(330, 240, 1800)).toEqual({ delta: -1, hold: true })
    expect(s.up(330, 240, 1900)).toBeNull()
  })
})
