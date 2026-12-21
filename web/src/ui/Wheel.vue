<script setup lang="ts">
// La molette virtuelle, à droite de l'écran. Glisser = tourner, toucher = clic, appui long puis glisser = maintenir + tourner.
import { computed, ref } from 'vue'
import { LONG_PRESS_MS, NOTCH_PX, WheelGesture } from '../input/wheel'

const props = defineProps<{ locked: boolean; auto: boolean; prev?: string; next?: string }>()
const emit = defineEmits<{ enc: [delta: number, hold: boolean]; click: []; modes: [] }>()

// Sur PC : la molette de la souris vaut un cran (Maj = maintenir + tourner).
function onScroll(e: WheelEvent) {
  const delta = Math.sign(e.deltaY || e.deltaX)
  if (delta === 0) return
  spin.value += delta * NOTCH_PX
  emit('enc', delta, e.shiftKey)
}

const gesture = new WheelGesture()
const down = ref(false)
const hold = ref(false)
const spin = ref(0)
let holdTimer: ReturnType<typeof setTimeout> | undefined

function dispatch(events: ReturnType<WheelGesture['move']>) {
  for (const e of events) {
    if (e.type === 'enc') {
      spin.value += e.delta * NOTCH_PX
      emit('enc', e.delta, e.hold)
    } else {
      emit('click')
    }
  }
}

function onDown(e: PointerEvent) {
  ;(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId)
  gesture.down(e.clientY, performance.now())
  down.value = true
  holdTimer = setTimeout(() => {
    hold.value = gesture.armHold()
  }, LONG_PRESS_MS)
}

function onMove(e: PointerEvent) {
  if (!gesture.isActive) return
  dispatch(gesture.move(e.clientY))
}

function onUp() {
  clearTimeout(holdTimer)
  dispatch(gesture.up(performance.now()))
  down.value = false
  hold.value = false
}

function onCancel() {
  clearTimeout(holdTimer)
  gesture.cancel()
  down.value = false
  hold.value = false
}

const state = computed(() => (props.locked ? 'VERROUILLÉ' : props.auto ? 'AUTO' : 'MANUEL'))
</script>

<template>
  <div class="wheelcol">
    <div class="wheel-state" :class="{ locked }">MOLETTE<b>{{ state }}</b></div>
    <button class="wheel-btn" @click="emit('modes')">MODES</button>
    <div v-if="prev" class="wheel-near">▲<br />{{ prev }}</div>
    <div
      class="wheel"
      :class="{ down, hold }"
      :style="{ '--spin': spin + 'px' }"
      @pointerdown.prevent="onDown"
      @pointermove="onMove"
      @pointerup="onUp"
      @pointercancel="onCancel"
      @wheel.prevent="onScroll"
    >
      <div class="ridges"></div>
    </div>
    <div v-if="next" class="wheel-near">{{ next }}<br />▼</div>
    <div class="wheel-hint">clic : verrou<br />long : régler</div>
  </div>
</template>
