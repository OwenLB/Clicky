import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AgentLink, CONNECT_TIMEOUT_MS, IDLE_TIMEOUT_MS, type LinkStatus, type SocketLike } from '../src/link/AgentLink'
import { applyMessage, receive, model } from '../src/store'
import { parseMessage, type Message, type Snapshot } from '../src/protocol/messages'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

class FakeSocket implements SocketLike {
  static all: FakeSocket[] = []
  sent: string[] = []
  closed = false
  onopen: (() => void) | null = null
  onmessage: ((e: { data: unknown }) => void) | null = null
  onclose: (() => void) | null = null
  onerror: (() => void) | null = null
  constructor(public url: string) { FakeSocket.all.push(this) }
  send(d: string) { this.sent.push(d) }
  close() { if (!this.closed) { this.closed = true; this.onclose?.() } }
  open() { this.onopen?.() }
  receive(o: unknown) { this.onmessage?.({ data: JSON.stringify(o) }) }
}

const examples = readFileSync(resolve(__dirname, '../../docs/protocol/examples.jsonl'), 'utf8')
  .split('\n').filter(Boolean).map((l) => JSON.parse(l))
const snapshotMsg = examples.find((e) => e.t === 'snapshot')

describe('AgentLink', () => {
  let statuses: LinkStatus[]
  let messages: Message[]
  const make = () =>
    new AgentLink({
      url: 'wss://test/ws', token: 'secret', firmware: 'web-test',
      onMessage: (m) => messages.push(m), onStatus: (s) => statuses.push(s),
      socketFactory: (u) => new FakeSocket(u),
    })

  beforeEach(() => { vi.useFakeTimers(); FakeSocket.all = []; statuses = []; messages = [] })
  afterEach(() => vi.useRealTimers())

  it('envoie hello avec le jeton, puis passe en ligne au snapshot', () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open()
    expect(JSON.parse(s.sent[0]!)).toEqual({ t: 'hello', d: { fw: 'web-test', proto: 1, kind: 'web', token: 'secret' } })
    expect(statuses).toEqual(['connecting'])

    s.receive(snapshotMsg)
    expect(statuses).toEqual(['connecting', 'online'])
    expect(messages.map((m) => m.t)).toEqual(['snapshot'])
    link.stop()
  })

  it("n'envoie rien tant que la liaison n'est pas en ligne", () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open()
    link.send({ t: 'key', d: { n: 1 } })
    expect(s.sent).toHaveLength(1) // le hello seulement
    s.receive(snapshotMsg)
    link.send({ t: 'key', d: { n: 1 } })
    expect(JSON.parse(s.sent.at(-1)!)).toEqual({ t: 'key', d: { n: 1 } })
    link.stop()
  })

  it("n'attend pas indéfiniment un agent muet", () => {
    const link = make(); link.start()
    vi.advanceTimersByTime(CONNECT_TIMEOUT_MS)
    expect(statuses).toEqual(['connecting', 'offline'])
    vi.advanceTimersByTime(1_000)
    expect(FakeSocket.all).toHaveLength(2)
    FakeSocket.all[1]!.open(); FakeSocket.all[1]!.receive(snapshotMsg)
    vi.advanceTimersByTime(CONNECT_TIMEOUT_MS)
    expect(statuses.at(-1)).toBe('online') // le délai ne coupe pas une liaison établie
    link.stop()
  })

  it('répond pong à un ping', () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open(); s.receive(snapshotMsg)
    s.receive({ t: 'ping', d: { ts: 42 } })
    expect(JSON.parse(s.sent.at(-1)!)).toEqual({ t: 'pong', d: { ts: 42 } })
    link.stop()
  })

  it('un jeton refusé arrête tout : pas de reconnexion', () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open()
    s.receive({ t: 'err', d: { code: 'auth', msg: 'jeton refusé' } })
    s.close()
    vi.advanceTimersByTime(60_000)
    expect(statuses.at(-1)).toBe('rejected')
    expect(FakeSocket.all).toHaveLength(1)
  })

  it('se reconnecte après une coupure, avec un délai qui double jusqu\'à 5 s', () => {
    const link = make(); link.start()
    FakeSocket.all[0]!.open(); FakeSocket.all[0]!.close()
    expect(statuses.at(-1)).toBe('offline')

    vi.advanceTimersByTime(999); expect(FakeSocket.all).toHaveLength(1)
    vi.advanceTimersByTime(1);   expect(FakeSocket.all).toHaveLength(2)
    FakeSocket.all[1]!.close()
    vi.advanceTimersByTime(2000); expect(FakeSocket.all).toHaveLength(3)
    FakeSocket.all[2]!.close()
    vi.advanceTimersByTime(4000); expect(FakeSocket.all).toHaveLength(4)
    FakeSocket.all[3]!.close()
    vi.advanceTimersByTime(5000); expect(FakeSocket.all).toHaveLength(5) // plafonné à 5 s
    link.stop()
  })

  it("au retour au premier plan, rouvre la liaison sans attendre", () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open(); s.receive(snapshotMsg)
    link.resume()
    expect(s.closed).toBe(true)
    expect(FakeSocket.all).toHaveLength(2)
    vi.advanceTimersByTime(4_000)
    expect(FakeSocket.all).toHaveLength(2) // pas de seconde reconnexion en parallèle
    link.stop()
  })

  it('raccroche après 15 s sans nouvelles de l\'agent', () => {
    const link = make(); link.start()
    const s = FakeSocket.all[0]!
    s.open(); s.receive(snapshotMsg)
    vi.advanceTimersByTime(IDLE_TIMEOUT_MS + 5_000)
    expect(s.closed).toBe(true)
    expect(statuses.at(-1)).toBe('offline')
    link.stop()
  })
})

describe('store', () => {
  const snap = parseMessage(JSON.stringify(snapshotMsg))
  const base = (snap.ok && snap.msg.t === 'snapshot' ? snap.msg.d : null) as Snapshot

  it('remplace la section reçue sans toucher aux autres', () => {
    const next = applyMessage(base, { t: 'mascot', d: { anim: 'celebrate', bar: 'greenFlash' } })
    expect(next.mascot).toEqual({ anim: 'celebrate', bar: 'greenFlash' })
    expect(next.view).toBe(base.view)
  })

  it('une section « rien à afficher » devient null', () => {
    expect(applyMessage(base, { t: 'media', d: null }).media).toBeNull()
  })

  it("garde l'écart avec l'horloge de l'agent", () => {
    receive({ t: 'snapshot', d: { ...base, time: { ts: Math.round(Date.now() / 1000) + 3600, off: 60 } } })
    expect(Math.round(model.skewMs / 1000)).toBe(3600)
    expect(model.tzOff).toBe(60)
  })
})
