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
