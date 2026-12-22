<script setup lang="ts">
// PC · Vue d'ensemble : CPU et GPU (charge, température, courbe), mémoire, ventilateurs.
import { computed } from 'vue'
import { model } from '../store'
import { num, t } from '../i18n'

const hw = computed(() => model.snapshot!.hw)
const W = 246
const H = 40

/** Courbe en escalier sur 60 points ; tant que l'historique est court, elle pousse depuis la droite. */
function path(values: number[] | null | undefined): string {
  if (!values?.length) return ''
  const step = W / 59
  const first = 60 - values.length
  return values
    .map((v, i) => {
      const x = Math.round((first + i) * step)
      const y = Math.round(H - 1 - (Math.min(100, Math.max(0, v)) / 100) * (H - 2))
      return i ? `H${x} V${y}` : `M${x} ${y}`
    })
    .join(' ')
}

const short = (name: string | null | undefined) =>
  (name ?? '').replace(/^(AMD|Intel|NVIDIA)\s+/i, '').replace(/^(Radeon|GeForce)\s+/i, '').replace(/\s+\d+-Core Processor$/i, '')
const chips = computed(() => [
  { label: 'CPU', name: short(hw.value.cpuName), load: hw.value.cpu.load, temp: hw.value.cpu.temp, hist: hw.value.cpuHist, x: 210 },
  { label: 'GPU', name: short(hw.value.gpuName), load: hw.value.gpu.load, temp: hw.value.gpu.temp, hist: hw.value.gpuHist, x: 498 },
])

const go = (mb: number) => num(mb / 1024)
const memories = computed(() => [
  { label: 'RAM', used: hw.value.ram.used, max: hw.value.ram.max, x: 210 },
  { label: 'VRAM', used: hw.value.gpu.vram, max: hw.value.gpu.vramMax, x: 498 },
])

// « AMD Radeon RX 7800 XT · GPU Fan » → « GPU » ; « Carte mère · Fan #2 » → « Fan #2 ».
const fans = computed(() =>
  (hw.value.fans ?? []).slice(0, 4).map((f) => ({ ...f, short: /GPU Fan/i.test(f.name) ? 'GPU' : f.name.split(' · ').pop()! })),
)
const up = computed(() => (hw.value.up == null ? '' : `${t('allumé', 'up')} ${Math.floor(hw.value.up / 60)} h ${String(hw.value.up % 60).padStart(2, '0')}`))
</script>

<template>
  <div v-for="c in chips" :key="c.label" class="pc card" :style="{ left: c.x + 'px', top: '56px', width: '278px', height: '146px' }">
    <div class="lbl"><span class="one">{{ c.label }}<template v-if="c.name"> · {{ c.name }}</template></span></div>
    <div style="display:flex;justify-content:space-between;align-items:baseline">
      <span class="pct" style="font-size:36px">{{ c.load ?? '—' }}<small>%</small></span>
      <span class="num" style="font-size:22px">{{ c.temp != null ? c.temp + '°' : '—°' }}</span>
    </div>
    <svg :width="W" :height="H" shape-rendering="crispEdges" style="display:block;margin-top:8px">
      <path :d="path(c.hist)" fill="none" stroke="#FF7A2F" stroke-width="2" />
    </svg>
  </div>

  <div v-for="m in memories" :key="m.label" class="pc card" :style="{ left: m.x + 'px', top: '212px', width: '278px', height: '74px' }">
    <div class="lbl">
      <span>{{ m.label }}</span>
      <span class="num">{{ m.used != null && m.max ? go(m.used) + ' / ' + go(m.max) + t(' Go', ' GB') : '—' }}</span>
    </div>
    <div class="seg"><div v-for="i in 20" :key="i" :class="{ on: m.used != null && m.max && i <= Math.round((m.used / m.max) * 20) }"></div></div>
  </div>

  <div class="pc card" style="left:210px;top:296px;width:566px;height:104px">
    <div class="lbl"><span>{{ t('Ventilateurs · tr/min', 'Fans · rpm') }}</span><span><b v-if="hw.rec != null" style="color:#F84848">● REC · </b>{{ up }} · {{ t('courbes sur', 'graph over') }} {{ hw.range ?? 1 }} min</span></div>
    <div v-if="fans.length" style="display:grid;grid-template-columns:repeat(4,1fr);gap:8px;margin-top:6px">
      <div v-for="f in fans" :key="f.id" style="min-width:0">
        <div class="mu one" style="font-size:11px;font-weight:600">{{ f.short }}</div>
        <div class="num" style="font-size:19px;font-weight:700">{{ f.rpm === 0 ? t('arrêt', 'off') : num(f.rpm) }}</div>
      </div>
    </div>
    <div v-else class="mu" style="font-size:13px;margin-top:8px">{{ t('Aucun ventilateur lisible', 'No readable fan') }}</div>
  </div>
</template>

<style scoped>
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
