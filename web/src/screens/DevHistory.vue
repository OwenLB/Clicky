<script setup lang="ts">
// DEV · Historique : les dernières actions de la session, la plus récente en haut.
import { computed } from 'vue'
import { clock } from '../format'
import { model } from '../store'

const history = computed(() => model.snapshot!.dev.current?.history ?? [])
const from = computed(() => Math.max(0, Math.min(model.snapshot!.view.sel, history.value.length - 11)))
</script>

<template>
  <div class="pc card" style="left:210px;top:60px;width:566px;height:340px">
    <div class="lbl"><span>Historique</span><span>{{ model.snapshot!.dev.current?.project }}</span></div>
    <div v-for="(h, i) in history.slice(from, from + 11)" :key="from + i" class="li">
      <span class="one">{{ h.text }}</span><span class="num mu">{{ clock(h.ts * 1000, model.tzOff) }}</span>
    </div>
    <div v-if="!history.length" class="mu li">Rien pour l'instant</div>
  </div>
</template>

<style scoped>
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 460px; }
</style>
