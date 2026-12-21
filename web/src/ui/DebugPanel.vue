<script setup lang="ts">
// Débogage : aller directement à un écran, sans tourner la molette.
import type { Mode, View } from '../protocol/messages'
import { CAROUSEL, MODE_NAMES } from '../screens/catalog'

defineProps<{ view: View }>()
const emit = defineEmits<{ go: [mode: Mode, screen: string]; close: [] }>()

const modes = Object.keys(MODE_NAMES) as Mode[]
</script>

<template>
  <div class="debug" @pointerdown.self="emit('close')">
    <div class="debug-box">
      <div v-for="m in modes" :key="m" class="debug-row">
        <b>{{ MODE_NAMES[m] }}</b>
        <button
          v-for="e in CAROUSEL.filter((c) => c.mode === m)"
          :key="e.screen"
          :class="{ on: view.mode === m && view.screen === e.screen }"
          @click="emit('go', m, e.screen); emit('close')"
        >{{ e.title }}</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.debug { position: fixed; inset: 0; z-index: 40; background: rgba(0, 0, 0, .8); display: flex; align-items: center; justify-content: center; }
.debug-box { background: #101010; border: 2px solid #282828; padding: 14px; max-height: 92%; overflow: auto; }
.debug-row { display: flex; align-items: center; gap: 6px; padding: 3px 0; }
.debug-row b { width: 90px; font-size: 12px; color: #A0A0A0; }
button { background: #202020; color: #F0E8D8; border: 0; padding: 8px 10px; font: 600 12px system-ui, sans-serif; cursor: pointer; }
button.on { background: #FF7A2F; color: #000; }
</style>
