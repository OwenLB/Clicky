// @vitest-environment happy-dom
// Chaque écran se dessine avec un état complet, puis avec un état vide, sans erreur.
import { mount } from '@vue/test-utils'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import { SCREENS, type Mode, type Snapshot, type View } from '../src/protocol/messages'
import { screenFor } from '../src/screens'
import { receive } from '../src/store'
import Header from '../src/ui/Header.vue'
import NavRail from '../src/ui/NavRail.vue'

const example = readFileSync(resolve(__dirname, '../../docs/protocol/examples.jsonl'), 'utf8')
  .split('\n').filter(Boolean).map((l) => JSON.parse(l)).find((e) => e.t === 'snapshot').d as Snapshot

const all = (Object.keys(SCREENS) as Mode[]).flatMap((mode) => SCREENS[mode].map((screen) => ({ mode, screen })))
const view = (mode: Mode, screen: string): View => ({ ...example.view, mode, screen, sel: 0 })
const load = (change: Partial<Snapshot>) => receive({ t: 'snapshot', d: { ...structuredClone(example), ...change } })

const perm = (id: string) => ({ id, project: 'Clicky', tool: 'Bash', summary: 'Compiler', expires: 0, risk: 'low', impact: [], cmd: 'ls\n'.repeat(40), q: 1 }) as unknown as Snapshot['perm']

beforeEach(() => { vi.spyOn(console, 'warn').mockImplementation((m) => { throw new Error(String(m)) }) })

describe('écrans', () => {
  it.each(all)('$mode/$screen', ({ mode, screen }) => {
    const v = view(mode, screen)
    const def = screenFor(v)
    load({ view: v })
    mount(def.component, { props: def.props }).unmount()
    load({ view: v, media: null, game: null, discord: null, perm: null, dev: { sessions: [] } })
    const empty = mount(def.component, { props: def.props })
    expect(empty.html()).not.toBe('')
    empty.unmount()
  })

  it("le défilement au doigt d'une commande n'est pas annulé par le message suivant", async () => {
    load({ view: view('dev', 'perm'), perm: perm('p1') })
    const w = mount(screenFor(view('dev', 'perm')).component)
    await nextTick() // premier rendu terminé
    const code = w.find('.code').element
    code.scrollTop = 90
    receive({ t: 'time', d: { ts: 1, off: 0 } })
    await nextTick()
    expect(code.scrollTop).toBe(90)
    receive({ t: 'view', d: { ...view('dev', 'perm'), sel: 2 } })
    await nextTick()
    expect(code.scrollTop).toBe(36)
    w.unmount()
  })

  it('un balayage qui part de la liste des membres remonte jusqu’à la navigation', () => {
    load({ view: view('discord', 'voice'), discord: { mute: false, deaf: false, channel: 'Général', members: [{ name: 'Nox', speaking: false, mute: false, deaf: false }] } as unknown as Snapshot['discord'] })
    const seen = vi.fn()
    const host = document.createElement('div')
    document.body.append(host)
    host.addEventListener('pointerdown', seen)
    const voice = mount(screenFor(view('discord', 'voice')).component, { attachTo: host })
    host.querySelector('.members')!.dispatchEvent(new Event('pointerdown', { bubbles: true }))
    expect(seen).toHaveBeenCalledOnce()
    voice.unmount()
  })
})

describe('question et réponse de Claude', () => {
  const ask = (more: object = {}) => ({ id: 'p1.0', project: 'Clicky', question: 'Quelle base ?', options: [{ label: 'SQLite' }, { label: 'Postgres' }], i: 0, n: 1, expires: 0, q: 1, ...more }) as Snapshot['ask']
  const tap = async (n: number, dx = 0) => {
    const w = mount(screenFor(view('dev', 'ask')).component)
    await w.findAll('.option')[n]!.trigger('pointerdown', { clientX: 50, clientY: 50 })
    await w.findAll('.option')[n]!.trigger('pointerup', { clientX: 50 + dx, clientY: 50 })
    return w.emitted('key')
  }

  it('toucher une option vaut un appui sur sa touche ; un balayage, ou un choix multiple, non', async () => {
    load({ view: view('dev', 'ask'), ask: ask() })
    expect(await tap(1)).toEqual([[2]])
    expect(await tap(1, 120)).toBeUndefined()
    load({ view: view('dev', 'ask'), ask: ask({ terminal: true }) })
    expect(await tap(0)).toBeUndefined()
  })

  it('DEV montre la réponse pas encore vue, et la puce y mène', async () => {
    load({ view: view('dev', 'session'), dev: { sessions: [], done: [{ project: 'api', at: 0, text: 'Les tests passent.' }, { project: 'web', at: 0 }] } })
    const text = mount(screenFor(view('dev', 'session')).component).text()
    expect(text).toContain('Les tests passent.')
    expect(text).toContain('A fini aussi : web')
    const h = mount(Header, { props: { view: { ...view('music', 'now'), chips: [{ text: 'Auto' }, { text: 'Claude a fini', accent: true, go: { mode: 'dev', screen: 'session' } }] } } })
    await h.find('button.chip').trigger('click')
    expect(h.emitted('go')).toEqual([['dev', 'session']])
  })
})

describe('barre des modules', () => {
  it('ouvre un module, puis son écran suivant, et saute Autorisation sans demande', async () => {
    const w = mount(NavRail, { props: { view: view('dev', 'session'), perm: false } })
    const button = (label: string) => w.findAll('button').find((b) => b.text() === label)!
    await button('PC').trigger('click')
    await button('DEV').trigger('click')
    await w.setProps({ perm: true })
    await button('DEV').trigger('click')
    expect(w.emitted('go')).toEqual([['pc', 'overview'], ['dev', 'session'], ['dev', 'perm']])
  })
})
