<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { AgentLink } from './link/AgentLink'
import { redeem, takeOtpFromUrl, tokenStorage } from './link/pairing'
import { SwipeGesture } from './input/swipe'
import { mascotPosition, screenFor } from './screens'
import { MODE_NAMES, neighbour, type Entry } from './screens/catalog'
import DebugPanel from './ui/DebugPanel.vue'
import { model, receive } from './store'
import Clicky from './ui/Clicky.vue'
import Header from './ui/Header.vue'
import KeyRow from './ui/KeyRow.vue'
import Offline from './ui/Offline.vue'
import Pairing from './ui/Pairing.vue'
import Wheel from './ui/Wheel.vue'
import { useWakeLock } from './useWakeLock'

const FIRMWARE = 'web-0.1.0'

// ?iphone : simule les marges de l'iPhone 15 Pro en paysage (Dynamic Island, barre d'accueil) pour les captures sur PC.
const iphone = new URLSearchParams(location.search).has('iphone')
const safeStyle = iphone ? { '--safe-l': '59px', '--safe-r': '59px', '--safe-b': '21px', '--safe-t': '0px' } : {}

let link: AgentLink | null = null
const pairingError = ref('')
const pairingBusy = ref(false)

function connect(token: string) {
  link?.stop()
  const proto = location.protocol === 'https:' ? 'wss' : 'ws'
  link = new AgentLink({
    url: `${proto}://${location.host}/ws`,
    token,
    firmware: FIRMWARE,
    onMessage: receive,
    onStatus: (s) => {
      model.status = s
      if (s === 'rejected') {
        tokenStorage.clear() // jeton révoqué ou agent réinstallé : il faut réappairer
        model.status = 'pairing'
        pairingError.value = 'Ce téléphone n\'est plus reconnu : saisis un nouveau code.'
      }
    },
  })
  link.start()
}

async function pair(secret: { otp: string } | { code: string }) {
  pairingBusy.value = true
  pairingError.value = ''
  const r = await redeem(secret)
  pairingBusy.value = false
  if (r.ok) {
    tokenStorage.set(r.token)
    connect(r.token)
    return
  }
  model.status = 'pairing'
  pairingError.value = {
    refused: 'Code refusé ou expiré.',
    locked: 'Trop d\'essais : attends quelques minutes.',
    network: 'Agent injoignable.',
  }[r.reason]
}

// ── Mise à l'échelle de la toile 800 × 480 ─────────────────────────────────
const box = ref<HTMLElement | null>(null)
const scale = ref(0.75)
let ro: ResizeObserver | undefined
function fit() {
  const el = box.value
  if (el) scale.value = Math.min(el.clientWidth / 800, el.clientHeight / 480)
}

onMounted(() => {
  useWakeLock()
  ro = new ResizeObserver(fit)
  if (box.value) ro.observe(box.value)
  fit()

  const otp = takeOtpFromUrl()
  const token = tokenStorage.get()
  if (otp) void pair({ otp })
  else if (token) connect(token)
  else model.status = 'pairing'
})
onBeforeUnmount(() => {
  ro?.disconnect()
  link?.stop()
})

// ── Entrées : tout part vers l'agent, qui décide ───────────────────────────
const view = computed(() => model.snapshot?.view)
const screen = computed(() => (view.value ? screenFor(view.value) : null))
const mascotAt = computed(() => (screen.value ? mascotPosition(screen.value.column) : { left: 0, top: 0 }))
const online = computed(() => model.status === 'online' && model.snapshot !== null)
const asleep = computed(() => online.value && model.snapshot!.power.on === false)

function wake() {
  link?.send({ t: 'wake', d: {} })
}
// La carte visée est celle affichée au moment où le doigt se pose : si elle change avant le relâchement, rien ne part.
let aimed: string | null = null
function key(n: number, long: boolean) {
  const card = aimed
  aimed = null
  if (card && n <= 2) {
    if (card === model.snapshot?.perm?.id) link?.send({ t: 'perm.answer', d: { id: card, decision: n === 1 ? 'allow' : 'deny' } })
    return
  }
  link?.send({ t: 'key', d: { n, long } })
}
function turn(delta: number, hold: boolean) {
  link?.send({ t: 'enc', d: { delta, hold } })
}
function press() {
  if (!view.value) return
  aimed = view.value.screen === 'perm' ? (model.snapshot?.perm?.id ?? null) : null
  model.pressMode = view.value.mode
  model.pressSeq++
}

const debug = ref(false)
const near = (d: number) => {
  if (!view.value) return undefined
  const e: Entry = neighbour(view.value.mode, view.value.screen, d)
  return e.mode === view.value.mode ? e.title : MODE_NAMES[e.mode]
}

// Sur PC : flèches haut/bas ou gauche/droite pour changer d'écran.
function onArrow(e: KeyboardEvent) {
  const d = { ArrowUp: -1, ArrowLeft: -1, ArrowDown: 1, ArrowRight: 1 }[e.key]
  if (d === undefined || model.status === 'pairing') return
  e.preventDefault()
  turn(d, e.shiftKey)
}
onMounted(() => window.addEventListener('keydown', onArrow))
onBeforeUnmount(() => window.removeEventListener('keydown', onArrow))

const swipe = new SwipeGesture()
function swipeDown(e: PointerEvent) { swipe.down(e.clientX, e.clientY, performance.now()) }
function swipeUp(e: PointerEvent) {
  const d = swipe.up(e.clientX, e.clientY, performance.now())
  if (d !== 0) turn(d, false)
}
</script>

<template>
  <div class="app" :style="safeStyle">
    <div ref="box" class="stagebox">
      <div
        class="stagewrap"
        :style="{ width: 800 * scale + 'px', height: 480 * scale + 'px' }"
        @pointerdown="swipeDown"
        @pointerup="swipeUp"
        @pointercancel="swipe.cancel()"
      >
        <div class="scr" :style="{ transform: `scale(${scale})` }">
          <template v-if="online && view && screen && model.snapshot">
            <Header :view="view" />
            <component :is="screen.component" v-bind="screen.props" />
            <Clicky
              :anim="model.snapshot.mascot.anim"
              :mode="view.mode"
              :press-seq="model.pressSeq"
              :left="mascotAt.left"
              :top="mascotAt.top"
            />
            <KeyRow :keys="model.snapshot.keys" @down="press" @press="(n, long) => key(n, long)" />
          </template>
          <Offline v-else-if="model.status !== 'pairing'" :status="model.status === 'online' ? 'connecting' : model.status" />
        </div>
      </div>
    </div>

    <Wheel
      :locked="view?.locked ?? false"
      :auto="view?.auto ?? true"
      :prev="near(-1)"
      :next="near(1)"
      @modes="debug = !debug"
      @enc="turn"
      @click="link?.send({ t: 'click', d: {} })"
    />

    <DebugPanel
      v-if="debug && view && online"
      :view="view"
      @go="(mode, screen) => link?.send({ t: 'goto', d: { mode, screen } })"
      @close="debug = false"
    />
    <Pairing v-if="model.status === 'pairing'" :error="pairingError" :busy="pairingBusy" @submit="(code) => pair({ code })" />
    <div v-if="asleep" class="blackout" @pointerdown.prevent="wake"></div>
  </div>
</template>
