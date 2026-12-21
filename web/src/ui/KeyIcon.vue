<script lang="ts">
export type IconName = 'prev' | 'play' | 'pause' | 'next' | 'shuffle'
</script>

<script setup lang="ts">
defineProps<{ name: IconName }>()
const PATHS: Record<IconName, string> = {
  prev: 'M6 5h2v14H6zM20 5v14L9 12z',
  play: 'M7 4l13 8-13 8z',
  pause: 'M6 5h4v14H6zM14 5h4v14h-4z',
  next: 'M16 5h2v14h-2zM4 5l11 7-11 7z',
  shuffle: 'M16 3h5v5h-2V6.4l-4.3 4.3-1.4-1.4L17.6 5H16zM3 6.4L4.4 5l5.3 5.3-1.4 1.4zM19 16h2v5h-5v-2h1.6l-4.3-4.3 1.4-1.4 4.3 4.3zM3 17.6L17.6 3 19 4.4 4.4 19z',
}
</script>

<template>
  <svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor" aria-hidden="true"><path :d="PATHS[name]" /></svg>
</template>
