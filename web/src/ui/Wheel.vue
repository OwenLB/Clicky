<script setup lang="ts">
// La molette virtuelle, à droite de l'écran. Glisser = tourner, toucher = clic, appui long puis glisser = maintenir + tourner.
import { computed, ref } from 'vue'
import { LONG_PRESS_MS, NOTCH_PX, WheelGesture } from '../input/wheel'

const props = defineProps<{ locked: boolean; auto: boolean }>()
const emit = defineEmits<{ enc: [delta: number, hold: boolean]; click: [] }>()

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
    <div
      class="wheel"
      :class="{ down, hold }"
      :style="{ '--spin': spin + 'px' }"
      @pointerdown.prevent="onDown"
      @pointermove="onMove"
      @pointerup="onUp"
      @pointercancel="onCancel"
    >
      <div class="ridges"></div>
    </div>
    <div class="wheel-hint">▲▼ tourner<br />toucher = clic<br />long = maintenir</div>
  </div>
</template>
