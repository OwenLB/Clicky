<script setup lang="ts">
// DEEP WORK · Minuteur : anneau segmenté, temps restant, séance en cours, tâche, ce qui est coupé.
import { computed } from 'vue'
import { clock, mmss, ringDash } from '../format'
import { agentNow, model } from '../store'
import { tick } from '../ticker'

const f = computed(() => model.snapshot!.focus)
const now = computed(() => (tick.value, agentNow()))

const off = computed(() => f.value.phase === 'off')
const elapsed = computed(() => (f.value.total > 0 ? 1 - f.value.left / f.value.total : 0))
const filled = computed(() => Math.round(elapsed.value * 20))

const label = computed(() => {
  if (off.value) return 'PRÊT'
  if (f.value.phase === 'break') return f.value.total >= 15 * 60 ? 'PAUSE LONGUE' : 'PAUSE'
  return `FOCUS ${f.value.cycle} / ${f.value.cycles}`
})
const status = computed(() => {
  if (off.value) return 'appuie sur Démarrer'
  if (f.value.paused) return 'en pause'
  return `${f.value.phase === 'work' ? 'pause' : 'reprise'} à ${clock(now.value + f.value.left * 1000, model.tzOff)}`
})
const RING_BG = Array.from({ length: 20 }, () => '3.75 1.25').join(' ')
</script>

<template>
  <svg style="position:absolute;left:270px;top:96px" width="260" height="260">
    <circle cx="130" cy="130" r="116" fill="none" stroke="#202020" stroke-width="14" pathLength="100" :stroke-dasharray="RING_BG" transform="rotate(-90 130 130)" />
    <circle
      cx="130" cy="130" r="116" fill="none" stroke="#FF7A2F" stroke-width="14" pathLength="100"
      :stroke-dasharray="ringDash(filled)" transform="rotate(-90 130 130)"
      style="filter:drop-shadow(0 0 5px rgba(255,122,47,.5))"
    />
  </svg>
  <div style="position:absolute;left:270px;top:96px;width:260px;height:260px;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:9px">
    <div class="num" style="font-size:54px;font-weight:700;line-height:1" :class="{ mu: off }">
      {{ off ? '25:00' : mmss(f.left) }}
    </div>
    <div class="mu" style="font-size:12px">{{ off ? 'une séance' : `sur ${mmss(f.total)}` }}</div>
    <div style="display:flex;gap:5px">
      <span
        v-for="i in f.cycles" :key="i"
        :style="{ width: '12px', height: '12px', background: !off && i <= f.cycle ? '#FF7A2F' : '#202020' }"
      ></span>
    </div>
    <div class="mu" style="font-size:11px;font-weight:600">{{ label }}</div>
  </div>

  <div class="pc card" style="left:590px;top:60px;width:186px;height:150px">
    <div class="lbl"><span>Tâche</span></div>
    <div v-if="f.task" style="font-size:15px;line-height:1.45;font-weight:600">{{ f.task }}</div>
    <div v-else class="mu" style="font-size:15px;line-height:1.45">Aucune tâche</div>
    <div class="mu" style="font-size:12px;margin-top:10px">{{ status }}</div>
  </div>

  <div class="pc card" style="left:590px;top:220px;width:186px;height:180px">
    <div class="lbl"><span>Coupé</span></div>
    <div v-for="c in f.cuts ?? []" :key="c.name" class="li">
      <span>{{ c.name }}</span>
      <span v-if="c.note" class="mu">{{ c.note }}</span>
      <span v-else class="or">✓</span>
    </div>
    <div class="mu" style="font-size:12px;margin-top:8px">{{ f.count }} séance{{ f.count > 1 ? 's' : '' }} aujourd'hui</div>
  </div>
</template>
