<script setup lang="ts">
import type { Mode, View } from '../protocol/messages'

defineProps<{ view: View }>()
// Les points sont touchables : chacun mène à son écran.
// Une puce peut l'être aussi : « Claude a fini » ouvre DEV.
defineEmits<{ screen: [i: number]; go: [mode: Mode, screen: string] }>()
</script>

<template>
  <div class="hd">
    <div class="mode">{{ view.name }}</div>
    <div class="hr">
      <span v-if="view.locked" class="pc chip" title="AUTO verrouillé">
        <svg width="12" height="14" viewBox="0 0 12 14" shape-rendering="crispEdges" aria-label="verrouillé">
          <path d="M3 6V4a3 3 0 0 1 6 0v2" fill="none" stroke="#FF7A2F" stroke-width="2" />
          <rect x="1" y="6" width="10" height="8" fill="#FF7A2F" />
        </svg>
      </span>
      <component
        :is="c.go ? 'button' : 'span'" v-for="(c, i) in view.chips" :key="i" class="pc chip" :class="{ o: c.accent, go: c.go }"
        @pointerdown="c.go && $event.stopPropagation()" @click="c.go && $emit('go', c.go.mode, c.go.screen)"
      >
        <span v-if="c.pulse" class="pulse"></span>
        <span>{{ c.text }}</span>
      </component>
    </div>
  </div>
  <div class="dots">
    <button v-for="i in view.n" :key="i" :aria-label="'Écran ' + i" @pointerdown.stop @click="$emit('screen', i - 1)">
      <b :class="{ on: i - 1 === view.i }"></b>
    </button>
    <span>{{ view.title }}</span>
  </div>
</template>
