<script setup lang="ts">
// La barre de navigation du téléphone : un toucher par module (retoucher le module affiché passe à son écran suivant),
// et le verrou, qui fige l'écran contre le mode AUTO.
import { computed } from 'vue'
import { SCREENS, type Mode, type View } from '../protocol/messages'
import { t } from '../i18n'

const props = defineProps<{ view?: View; perm: boolean }>()
const emit = defineEmits<{ go: [mode: Mode, screen: string]; lock: [] }>()

const MODES: { mode: Mode; label: string; en?: string; path: string }[] = [
  { mode: 'home', label: 'HOME', path: 'M12 3l9 8h-2v9h-5v-6h-4v6H5v-9H3z' },
  { mode: 'deep', label: 'DEEP', path: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zm0 2a7 7 0 1 1 0 14 7 7 0 0 1 0-14zm-1 2v6l4 3 1.200-1.600-3.200-2.400V7z' },
  { mode: 'dev', label: 'DEV', path: 'M8.400 6.600L3 12l5.400 5.400 1.400-1.400-4-4 4-4zm7.200 0L14.200 8l4 4-4 4 1.400 1.400L21 12z' },
  { mode: 'discord', label: 'VOCAL', en: 'VOICE', path: 'M12 2a3 3 0 0 0-3 3v6a3 3 0 0 0 6 0V5a3 3 0 0 0-3-3zM5 11a7 7 0 0 0 6 6.900V21h2v-3.100a7 7 0 0 0 6-6.900h-2a5 5 0 0 1-10 0z' },
  { mode: 'game', label: 'JEU', en: 'GAME', path: 'M7 7h10a5 5 0 0 1 4 8l-1 3h-3l-2-3H9l-2 3H4l-1-3a5 5 0 0 1 4-8zm0 2v2H5v2h2v2h2v-2h2v-2H9V9zm9 1a1.500 1.500 0 1 0 0 3 1.500 1.500 0 0 0 0-3z' },
  { mode: 'music', label: 'MUSIQUE', en: 'MUSIC', path: 'M9 3v11.200A3.500 3.500 0 1 0 11 17V7h6v5.200A3.500 3.500 0 1 0 19 15V3z' },
  { mode: 'pc', label: 'PC', path: 'M3 4h18v12h-8v2h3v2H8v-2h3v-2H3zm2 2v8h14V6z' },
]

const locked = computed(() => props.view?.locked ?? false)

function open(mode: Mode) {
  // « Autorisation » n'a rien à montrer sans demande en attente.
  const screens = SCREENS[mode].filter((s) => s !== 'perm' || props.perm)
  const current = props.view?.mode === mode ? screens.indexOf(props.view.screen) : -1
  emit('go', mode, screens[(current + 1) % screens.length]!)
}
</script>

<template>
  <nav class="rail-nav">
    <button class="lock" :class="{ on: locked }" :aria-pressed="locked" @click="emit('lock')">
      <svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor" aria-hidden="true">
        <path v-if="locked" d="M7 10V7a5 5 0 0 1 10 0v3h2v11H5V10zm2 0h6V7a3 3 0 0 0-6 0z" />
        <path v-else d="M7 7a5 5 0 0 1 9.600-2l-1.800.800A3 3 0 0 0 9 7v3h10v11H5V10h2z" />
      </svg>
      <span>{{ locked ? t('FIGÉ', 'LOCKED') : 'AUTO' }}</span>
    </button>
    <button v-for="m in MODES" :key="m.mode" :class="{ on: view?.mode === m.mode }" @click="open(m.mode)">
      <svg viewBox="0 0 24 24" width="18" height="18" fill="currentColor" aria-hidden="true"><path :d="m.path" /></svg>
      <span>{{ t(m.label, m.en ?? m.label) }}</span>
    </button>
  </nav>
</template>
