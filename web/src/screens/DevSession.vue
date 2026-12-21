<script setup lang="ts">
// DEV · Session : action en cours, ta demande, contexte et quotas, plan, fichiers modifiés.
import { computed } from 'vue'
import { agentNow, model } from '../store'
import { tick } from '../ticker'

const dev = computed(() => model.snapshot!.dev)
const c = computed(() => dev.value.current)
const now = computed(() => (tick.value, agentNow()))
const minutes = computed(() => (c.value ? Math.max(0, Math.round((now.value / 1000 - c.value.since) / 60)) : 0))

const STATES = { idle: 'En attente', thinking: 'Réfléchit', tool: '', waiting: 'Attend ton accord', done: 'Terminé', error: 'Erreur' }
const headline = computed(() => (c.value ? (c.value.state === 'tool' ? c.value.action : STATES[c.value.state]) : ''))

function resetIn(ts: number): string {
  const min = Math.max(0, Math.round((ts - now.value / 1000) / 60))
  if (min >= 1440) return `reset dans ${Math.round(min / 1440)} j`
  return min >= 60 ? `reset dans ${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')}` : `reset dans ${min} min`
}
const gauges = computed(() => [
  { x: 210, title: 'Contexte libre', value: dev.value.ctx, note: '' },
  { x: 402, title: 'Session 5 h', value: dev.value.r5?.left, note: dev.value.r5 ? resetIn(dev.value.r5.reset) : '' },
  { x: 594, title: 'Semaine', value: dev.value.r7?.left, note: dev.value.r7 ? resetIn(dev.value.r7.reset) : '' },
])
const planFrom = computed(() => {
  const plan = c.value?.plan ?? []
  const active = plan.findIndex((s) => s.status === 'in_progress')
  return Math.max(0, Math.min(active - 1, plan.length - 4))
})
const MARK: Record<string, string> = { completed: '✓', in_progress: '►' }
</script>

<template>
  <div class="pc card" style="left:210px;top:60px;width:566px;height:90px">
    <template v-if="c">
      <div class="lbl"><span>{{ c.project }} · en ce moment</span><span class="num">{{ minutes }} min · {{ c.actions }} actions</span></div>
      <div class="big one">{{ headline }}</div>
      <div v-if="c.prompt" class="sub one" style="margin-top:6px">« {{ c.prompt }} »</div>
    </template>
    <div v-else class="mu" style="margin-top:20px">Aucune session Claude Code. Les hooks sont-ils installés ? (hooks/README.md)</div>
  </div>

  <div v-for="g in gauges" :key="g.title" class="pc card" :style="{ left: g.x + 'px', top: '160px', width: '182px', height: '96px' }">
    <div class="lbl"><span>{{ g.title }}</span></div>
    <div class="pct">{{ g.value ?? '—' }}<small v-if="g.value != null">%</small></div>
    <div class="seg" style="margin-top:7px"><div v-for="i in 12" :key="i" :class="{ on: i <= Math.round(((g.value ?? 0) / 100) * 12) }"></div></div>
    <div class="mu" style="font-size:10.5px;margin-top:4px">{{ g.note }}</div>
  </div>

  <div class="pc card" style="left:210px;top:266px;width:278px;height:134px">
    <div class="lbl"><span>Plan</span><span v-if="c?.plan.length" class="num">{{ c.plan.filter((s) => s.status === 'completed').length }} / {{ c.plan.length }}</span></div>
    <div v-for="(s, i) in (c?.plan ?? []).slice(planFrom, planFrom + 4)" :key="i" class="li one" :class="{ mu: s.status === 'completed', or: s.status === 'in_progress' }">
      {{ MARK[s.status] ?? '○' }} {{ s.text }}
    </div>
    <div v-if="!c?.plan.length" class="mu li">Pas de plan</div>
  </div>

  <div class="pc card" style="left:498px;top:266px;width:278px;height:134px">
    <div class="lbl"><span>Fichiers modifiés</span><span v-if="dev.add != null" class="num">+{{ dev.add }} −{{ dev.del ?? 0 }}</span></div>
    <div v-for="(f, i) in (c?.files ?? []).slice(Math.min(model.snapshot!.view.sel, Math.max(0, (c?.files.length ?? 0) - 4))).slice(0, 4)" :key="i" class="li m">
      <span class="one">{{ f.name }}</span><span><span class="or">+{{ f.add }}</span> <span class="mu">−{{ f.del }}</span></span>
    </div>
  </div>
</template>

<style scoped>
.one { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
