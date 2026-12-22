<script setup lang="ts">
// Les 4 touches (keycaps) et la case qui dit ce que règle un glissement ▲▼. Toucher = appui ; plus de 600 ms = appui long.
import { ref } from 'vue'
import type { Keys } from '../protocol/messages'
import KeyIcon, { type IconName } from './KeyIcon.vue'
import type { Tone } from './tone'
import { t } from '../i18n'

// `strict` : les premières touches (Autoriser, Refuser) ne pardonnent pas un doigt qui glisse.
// `tones` colore une touche selon l'état qu'elle bascule (micro ouvert ou coupé, par exemple).
const props = defineProps<{ keys: Keys; tones?: (Tone | undefined)[]; icons?: IconName[]; strict?: number }>()
const emit = defineEmits<{ down: [n: number]; press: [n: number, long: boolean] }>()

const LONG_MS = 600
const MOVE_MAX = 12

const down = ref<number | null>(null)
let start = { x: 0, y: 0, t: 0 }

function onDown(n: number, e: PointerEvent) {
  if (props.tones?.[n - 1] === 'off') return
  down.value = n
  start = { x: e.clientX, y: e.clientY, t: performance.now() }
  ;(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId)
  emit('down', n) // retour visuel immédiat (Clicky joue Appui) ; l'envoi se fait au relâchement
}

function onUp(n: number, e: PointerEvent) {
  if (down.value !== n) return
  down.value = null
  const box = (e.currentTarget as HTMLElement).getBoundingClientRect()
  const kept = n <= (props.strict ?? 0)
    ? Math.hypot(e.clientX - start.x, e.clientY - start.y) <= MOVE_MAX
    : e.clientX >= box.left && e.clientX <= box.right && e.clientY >= box.top && e.clientY <= box.bottom
  if (kept) emit('press', n, performance.now() - start.t >= LONG_MS)
}

function onCancel() {
  down.value = null
}
</script>

<template>
  <div class="kb" @pointerdown.stop @pointerup.stop>
    <div
      v-for="(label, i) in props.keys.labels"
      :key="i"
      class="k"
      :class="[{ o: props.keys.primary === i + 1 && !props.tones?.[i], down: down === i + 1 }, props.tones?.[i]]"
      @pointerdown.prevent="onDown(i + 1, $event)"
      @pointerup="onUp(i + 1, $event)"
      @pointercancel="onCancel"
    >
      <i>{{ i + 1 }}</i><KeyIcon v-if="props.icons?.[i]" :name="props.icons[i]!" /><span style="text-transform: uppercase">{{ label }}</span>
    </div>
    <div class="k m">
      <i>{{ t('GLISSER ▲▼', 'SWIPE ▲▼') }}</i><span style="text-transform: uppercase">{{ props.keys.hold ?? '' }}</span>
    </div>
  </div>
</template>
