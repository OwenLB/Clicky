// @vitest-environment happy-dom
import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import Clicky from '../src/ui/Clicky.vue'

describe('Clicky change de tenue', () => {
  it("l'ancien dessin reste visible jusqu'à ce que le nouveau soit prêt", async () => {
    const w = mount(Clicky, { props: { anim: 'mode', mode: 'discord', pressSeq: 0, left: 0, top: 0 } })
    const visible = () => w.findAll('img').filter((i) => (i.element as HTMLElement).style.opacity === '1').map((i) => /(\w+)\.svg/.exec(i.attributes('src')!)![1])
    const load = async () => { await w.findAll('img').at(-1)!.trigger('load'); await flushPromises() }
    await load()
    expect(visible()).toEqual(['mode_discord'])

    await w.setProps({ mode: 'mute' })
    expect(visible()).toEqual(['mode_discord'])
    await w.setProps({ mode: 'deaf' }) // sourdine avant que « micro coupé » soit prêt
    expect(visible()).toEqual(['mode_discord'])
    await load()
    expect(visible()).toEqual(['mode_deaf'])
    expect(w.findAll('img')).toHaveLength(1)
    w.unmount()
  })
})
