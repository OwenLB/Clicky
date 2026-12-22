// @vitest-environment happy-dom
import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { effectScope, ref } from 'vue'
import KeyRow from '../src/ui/KeyRow.vue'
import { GRACE_MS, useGrace } from '../src/useGrace'

afterEach(() => vi.useRealTimers())

describe('touches', () => {
  const slide = async (dx: number, strict = 0) => {
    const w = mount(KeyRow, { props: { keys: { labels: ['A', 'B', 'C', 'D'], primary: 0 }, strict } })
    const k = w.findAll('.k')[0]!
    Object.assign(k.element, { setPointerCapture: () => {}, getBoundingClientRect: () => ({ left: 0, right: 100, top: 0, bottom: 60 }) })
    await k.trigger('pointerdown', { clientX: 50, clientY: 30, pointerId: 1 })
    await k.trigger('pointerup', { clientX: 50 + dx, clientY: 30, pointerId: 1 })
    return w.emitted('press')?.length ?? 0
  }
  it('le doigt peut glisser sans quitter la touche', async () => {
    expect(await slide(35)).toBe(1)
    expect(await slide(60)).toBe(0)
  })
  it('sauf sur Autoriser et Refuser', async () => {
    expect(await slide(5, 2)).toBe(1)
    expect(await slide(35, 2)).toBe(0)
  })
})

it('une coupure brève garde le dernier écran ; une longue, non', () => {
  vi.useFakeTimers()
  const linked = ref(false)
  const scope = effectScope()
  const held = scope.run(() => useGrace(linked))!
  expect(held.value).toBe(false) // première connexion : rien à garder
  linked.value = true
  linked.value = false
  expect(held.value).toBe(true)
  vi.advanceTimersByTime(GRACE_MS)
  expect(held.value).toBe(false)
  scope.stop()
})
