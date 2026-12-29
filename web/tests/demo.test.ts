// @vitest-environment happy-dom
// La démo du site : quoi qu'on touche, le faux agent n'envoie que des messages valides pour le protocole.
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { AgentLink } from '../demo/AgentLink'
import { Message, SCREENS, type Mode, type Snapshot } from '../src/protocol/messages'

let last: Snapshot
let link: AgentLink
beforeEach(() => {
  vi.useFakeTimers()
  link = new AgentLink({
    url: '', token: '', firmware: '', onStatus: () => {},
    onMessage: (m) => { const r = Message.parse(m); if (r.t === 'snapshot') last = r.d },
  })
  link.start()
})
afterEach(() => { link.stop(); vi.useRealTimers() })

const all = (Object.keys(SCREENS) as Mode[]).flatMap((mode) => SCREENS[mode].map((screen) => ({ mode, screen })))
it.each(all)('$mode/$screen : touches et réglages', ({ mode, screen }) => {
  for (const n of [1, 2, 3, 4, 1, 2, 3, 4]) {
    link.send({ t: 'wake', d: {} })
    link.send({ t: 'goto', d: { mode, screen } })
    expect(last.view).toMatchObject({ mode, screen })
    link.send({ t: 'key', d: { n } })
    link.send({ t: 'enc', d: { delta: n % 2 ? 1 : -1, hold: true } })
    vi.advanceTimersByTime(3000)
  }
})

it('autoriser ferme la demande et revient à l\'écran d\'avant', () => {
  link.send({ t: 'goto', d: { mode: 'music', screen: 'now' } })
  link.send({ t: 'goto', d: { mode: 'dev', screen: 'perm' } })
  expect(last.mascot.anim).toBe('alert')
  link.send({ t: 'perm.answer', d: { id: last.perm!.id, decision: 'allow' } })
  expect(last.perm).toBeNull()
  expect(last.view.mode).toBe('music')
})

it('le tour automatique passe par chaque module, et s\'arrête une fois figé', () => {
  const seen = new Set<Mode>()
  for (let i = 0; i < 70; i++) { vi.advanceTimersByTime(1000); seen.add(last.view.mode) }
  expect(seen.size).toBe(7)
  link.send({ t: 'click', d: {} })
  const { mode } = last.view
  vi.advanceTimersByTime(120_000)
  expect(last.view.mode).toBe(mode)
})

it('répondre à une question : Claude finit, la marque reste jusqu\'à ce qu\'on ouvre DEV puis qu\'on en sorte', () => {
  const marked = () => last.view.chips.some((c) => c.go)
  link.send({ t: 'goto', d: { mode: 'music', screen: 'now' } })
  link.send({ t: 'goto', d: { mode: 'dev', screen: 'ask' } })
  expect(last.keys.labels[0]).toBe(last.ask!.options[0]!.label)
  link.send({ t: 'ask.answer', d: { id: last.ask!.id, n: 1 } })
  expect(last.ask).toBeNull()
  expect(last.view.mode).toBe('music')
  vi.advanceTimersByTime(7000)
  expect(marked()).toBe(true)
  link.send({ t: 'goto', d: { mode: 'dev', screen: 'session' } })
  expect(last.dev.done).toHaveLength(1)
  link.send({ t: 'goto', d: { mode: 'pc', screen: 'overview' } })
  expect(marked()).toBe(false)
})
