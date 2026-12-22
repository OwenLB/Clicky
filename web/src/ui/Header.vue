<script setup lang="ts">
import type { View } from '../protocol/messages'
import { t } from '../i18n'

defineProps<{ view: View }>()
// Les points sont touchables : chacun mène à son écran.
defineEmits<{ screen: [i: number] }>()
</script>

<template>
  <div class="hd">
    <div class="mode">{{ view.name }}</div>
    <div class="hr">
      <span v-if="view.locked" class="pc chip" :title="t('AUTO verrouillé', 'AUTO locked')">
        <svg width="12" height="14" viewBox="0 0 12 14" shape-rendering="crispEdges" :aria-label="t('verrouillé', 'locked')">
          <path d="M3 6V4a3 3 0 0 1 6 0v2" fill="none" stroke="#FF7A2F" stroke-width="2" />
          <rect x="1" y="6" width="10" height="8" fill="#FF7A2F" />
        </svg>
      </span>
      <span v-for="(c, i) in view.chips" :key="i" class="pc chip" :class="{ o: c.accent }">
        <span v-if="c.pulse" class="pulse"></span>
        <span>{{ c.text }}</span>
      </span>
    </div>
  </div>
  <div class="dots">
    <button v-for="i in view.n" :key="i" :aria-label="t('Écran ', 'Screen ') + i" @pointerdown.stop @click="$emit('screen', i - 1)">
      <b :class="{ on: i - 1 === view.i }"></b>
    </button>
    <span>{{ view.title }}</span>
  </div>
</template>
