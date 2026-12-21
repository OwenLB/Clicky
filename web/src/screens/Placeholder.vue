<script setup lang="ts">
// Les modules dont l'écran n'est pas encore construit : l'agent les expose déjà dans le carrousel.
import { computed } from 'vue'
import { model } from '../store'

const view = computed(() => model.snapshot!.view)
const WHEN: Record<string, string> = { dev: 'jalon 3', pc: 'jalon 4', music: 'jalon 4', game: 'jalon 4', discord: 'jalon 5' }
</script>

<template>
  <div class="pc card" style="left:210px;top:56px;width:566px;height:340px;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px">
    <div class="big">{{ view.name }} · {{ view.title }}</div>
    <div class="sub">Écran prévu au {{ WHEN[view.mode] ?? 'prochain jalon' }}</div>
  </div>
</template>
