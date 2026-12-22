// @vitest-environment happy-dom
import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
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

  it("l'appui se joue en entier, même si la tenue change au milieu", async () => {
    vi.useFakeTimers()
    const w = mount(Clicky, { props: { anim: 'mode', mode: 'discord', pressSeq: 0, left: 0, top: 0 } })
    const last = () => w.findAll('img').at(-1)!
    await w.setProps({ pressSeq: 1 })
    const pressing = last().element
    expect(last().attributes('src')).toContain('press_discord')
    await w.setProps({ mode: 'mute' })
    expect(last().element).toBe(pressing) // ni remplacé, ni relancé
    vi.advanceTimersByTime(800)
    await nextTick()
    expect(last().attributes('src')).toContain('mode_mute')
    w.unmount()
    vi.useRealTimers()
  })
})
