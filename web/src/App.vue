<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { AgentLink } from './link/AgentLink'
import { redeem, takeOtpFromUrl, tokenStorage } from './link/pairing'
import { SCREENS, screensOf, type Mode } from './protocol/messages'
import { SwipeGesture } from './input/swipe'
import { mascotPosition, screenFor } from './screens'
import { outfitFor, warmSprites } from './sprites'
import { model, predict, receive } from './store'
import Clicky from './ui/Clicky.vue'
import Header from './ui/Header.vue'
import type { IconName } from './ui/KeyIcon.vue'
import KeyRow from './ui/KeyRow.vue'
import Offline from './ui/Offline.vue'
import NavRail from './ui/NavRail.vue'
import Pairing from './ui/Pairing.vue'
import { useGrace } from './useGrace'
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
    onSent: predict,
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

// ── Entrées : tout part vers l'agent, qui décide (un changement d'écran s'affiche d'avance, voir store.ts) ───────────────────────────
const view = computed(() => model.snapshot?.view)
const screen = computed(() => (view.value ? screenFor(view.value) : null))
const mascotAt = computed(() => (screen.value ? mascotPosition(screen.value.column) : { left: 0, top: 0 }))
const linked = computed(() => model.status === 'online' && model.snapshot !== null)
const held = useGrace(linked)
const online = computed(() => model.status !== 'pairing' && model.snapshot !== null && (linked.value || held.value))
const outfit = computed(() => (model.snapshot ? outfitFor(model.snapshot) : 'home'))
// DISCORD · Vocal : les touches Micro et Sourdine prennent la couleur de leur état.
const tones = computed(() => {
  const d = model.snapshot?.discord
  // PC : une touche sans action est grisée.
  // Pendant un enregistrement, la touche 3 (Arrêter) est rouge.
  if (view.value?.mode === 'pc' || view.value?.mode === 'game') return model.snapshot?.keys.labels.map((l) => (l === '—' ? ('off' as const) : l === 'Arrêter' ? ('cut' as const) : undefined))
  // Question : une touche sans option est grisée.
  if (view.value?.screen === 'ask') return model.snapshot?.keys.labels.map((l) => (l === '—' ? ('off' as const) : undefined))
  // MUSIQUE : ce que le lecteur n'accepte pas est grisé ; aléatoire actif, la touche 4 passe au vert.
  if (view.value?.mode === 'music') {
    const m = model.snapshot?.media
    const off = (can: boolean | null | undefined) => (!m || can === false ? 'off' : undefined)
    return [off(m?.canPrev), off(true), off(m?.canNext), off(m?.canShuffle) ?? (m?.shuffle ? 'ok' : undefined)] as const
  }
  if (view.value?.mode !== 'discord' || view.value.screen !== 'voice' || !d) return undefined
  return [d.mute ? 'cut' : 'ok', d.deaf ? 'cut' : 'ok'] as const
})
// Une fois connecté, les dessins de Clicky se chargent en fond : plus rien à télécharger au moment d'un geste.
watch(linked, (on) => on && void warmSprites())
const asleep = computed(() => online.value && model.snapshot!.power.on === false)

function wake() {
  link?.send({ t: 'wake', d: {} })
}
// La carte visée est celle affichée au moment où le doigt se pose : si elle change avant le relâchement, rien ne part.
let aimed: { perm?: string; ask?: string } | null = null
function key(n: number, long: boolean) {
  const card = aimed
  aimed = null
  if (card?.perm && n <= 2) {
    if (card.perm === model.snapshot?.perm?.id) link?.send({ t: 'perm.answer', d: { id: card.perm, decision: n === 1 ? 'allow' : 'deny' } })
    return
  }
  if (card?.ask) {
    const ask = model.snapshot?.ask
    if (card.ask !== ask?.id) return
    if (!ask.terminal && n <= ask.options.length) return link?.send({ t: 'ask.answer', d: { id: ask.id, n } })
  }
  link?.send({ t: 'key', d: { n, long } })
}
function turn(delta: number, hold: boolean) {
  link?.send({ t: 'enc', d: { delta, hold } })
}
function press() {
  if (!view.value) return
  const { screen } = view.value
  aimed = screen === 'perm' ? { perm: model.snapshot?.perm?.id } : screen === 'ask' ? { ask: model.snapshot?.ask?.id } : null
  model.pressMode = view.value.mode
  model.pressSeq++
}

const icons = computed((): IconName[] | undefined =>
  view.value?.mode === 'music' ? ['prev', model.snapshot?.media?.playing ? 'pause' : 'play', 'next', 'shuffle'] : undefined,
)

// Ce que les écrans font au toucher : cases du soundboard, barre de durée et choix du lecteur.
const screenEvents = computed((): Record<string, (n: number) => void> => {
  if (view.value?.mode === 'discord' && view.value.screen === 'sounds') return { key: (n) => { press(); key(n, false) } }
  if (view.value?.screen === 'ask') return { down: press, key: (n) => key(n, false) }
  if (view.value?.mode === 'music') return {
    seek: (pos) => link?.send({ t: 'media.seek', d: { pos } }),
    source: (i) => link?.send({ t: 'media.source', d: { i } }),
  }
  return {}
})

// Le nouvel écran glisse depuis le côté d'où il vient, pour qu'on voie où l'on va.
const ORDER = (Object.keys(SCREENS) as Mode[]).flatMap((mode) => SCREENS[mode].map((s) => `${mode}/${s}`))
const slide = ref('')
const screenKey = computed(() => (view.value ? `${view.value.mode}/${view.value.screen}` : ''))
watch(screenKey, (next, previous) => {
  slide.value = !previous ? '' : ORDER.indexOf(next) > ORDER.indexOf(previous) ? 'from-right' : 'from-left'
})

// Les écrans derrière les points de l'en-tête : la carte affichée compte même si sa demande vient de disparaître.
const dots = computed(() => (view.value ? SCREENS[view.value.mode].filter((s) => s === view.value!.screen || screensOf(view.value!.mode, model.snapshot).includes(s)) : []))

function go(mode: Mode, screen: string) {
  link?.send({ t: 'goto', d: { mode, screen } })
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

function onVisible() {
  if (document.visibilityState === 'visible') link?.resume()
}
onMounted(() => document.addEventListener('visibilitychange', onVisible))
onBeforeUnmount(() => document.removeEventListener('visibilitychange', onVisible))

const swipe = new SwipeGesture()
function swipeDown(e: PointerEvent) { swipe.down(e.clientX, e.clientY, performance.now()) }
function swipeMove(e: PointerEvent) {
  const s = swipe.move(e.clientX, e.clientY, performance.now())
  if (s) turn(s.delta, s.hold)
}
function swipeUp(e: PointerEvent) {
  const s = swipe.up(e.clientX, e.clientY, performance.now())
  if (s) turn(s.delta, s.hold)
}
</script>

<template>
  <div class="app" :class="{ waiting: online && !linked }" :style="safeStyle">
    <div ref="box" class="stagebox">
      <div
        class="stagewrap"
        :style="{ width: 800 * scale + 'px', height: 480 * scale + 'px' }"
        @pointerdown="swipeDown"
        @pointermove="swipeMove"
        @pointerup="swipeUp"
        @pointercancel="swipe.cancel()"
      >
        <div class="scr" :style="{ transform: `scale(${scale})` }">
          <template v-if="online && view && screen && model.snapshot">
            <Header :view="view" @screen="(i) => go(view!.mode, dots[i]!)" @go="go" />
            <div v-if="model.snapshot.hw.alert" class="hot">⚠ {{ model.snapshot.hw.alert }}</div>
            <div :key="screenKey" class="page" :class="slide">
              <component :is="screen.component" v-bind="screen.props" v-on="screenEvents" />
            </div>
            <Clicky
              :anim="model.snapshot.mascot.anim"
              :mode="outfit"
              :press-seq="model.pressSeq"
              :left="mascotAt.left"
              :top="mascotAt.top"
            />
            <KeyRow :keys="model.snapshot.keys" :tones="tones ? [...tones] : undefined" :icons="icons" :strict="view.screen === 'perm' ? 2 : view.screen === 'ask' ? 4 : 0" @down="press" @press="(n, long) => key(n, long)" />
          </template>
          <Offline v-else-if="model.status !== 'pairing'" :status="model.status === 'online' ? 'connecting' : model.status" />
        </div>
      </div>
    </div>

    <NavRail :view="view" :perm="!!model.snapshot?.perm" :ask="!!model.snapshot?.ask" @go="go" @lock="link?.send({ t: 'click', d: {} })" />
    <Pairing v-if="model.status === 'pairing'" :error="pairingError" :busy="pairingBusy" @submit="(code) => pair({ code })" />
    <div v-if="asleep" class="blackout" @pointerdown.prevent="wake"></div>
  </div>
</template>
