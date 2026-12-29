<script setup lang="ts">
// DEV · Session : action en cours, ta demande, contexte et quotas, plan, fichiers modifiés.
import { computed } from 'vue'
import { agentNow, model } from '../store'
import { tick } from '../ticker'
import { gaugeColor, tokens } from '../format'

const dev = computed(() => model.snapshot!.dev)
const c = computed(() => dev.value.current)
const now = computed(() => (tick.value, agentNow()))
const minutes = computed(() => (c.value ? Math.max(0, Math.round((now.value / 1000 - c.value.since) / 60)) : 0))

// En direct : l'action en cours, ou la dernière faite pendant que Claude réfléchit.
const STATES = { idle: 'en attente', thinking: 'réfléchit', tool: 'en cours', waiting: 'attend ton accord', done: 'terminé', error: 'erreur' }
const actions = computed(() => (c.value?.history ?? []).filter((h) => h.text !== 'Nouvelle demande' && h.text !== 'Terminé'))
// Réponses pas encore vues : la plus récente prend la place de l'action en cours.
const done = computed(() => dev.value.done?.[0])
const others = computed(() => (dev.value.done ?? []).slice(1).map((d) => d.project))
const ago = computed(() => {
  const min = Math.floor((now.value / 1000 - (done.value?.at ?? 0)) / 60)
  return min < 1 ? "à l'instant" : min < 60 ? `il y a ${min} min` : `il y a ${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')}`
})
// « Nouvelle demande » avant toute action : rien à montrer de la demande précédente.
const fresh = computed(() => c.value?.history[0]?.text === 'Nouvelle demande')
const headline = computed(() => (fresh.value ? 'Réfléchit…' : (actions.value[0]?.text ?? c.value?.action ?? '—')))
const recent = computed(() => actions.value.slice(fresh.value ? 0 : 1).slice(0, 3))

function resetIn(ts: number): string {
  const min = Math.max(0, Math.round((ts - now.value / 1000) / 60))
  if (min >= 1440) return `reset dans ${Math.round(min / 1440)} j`
  return min >= 60 ? `reset dans ${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')}` : `reset dans ${min} min`
}
const used = (left?: number | null) => (left == null ? undefined : 100 - left)
const quotas = computed(() => [
  { x: 210, title: 'Session 5 h utilisée', color: '#48DC80', value: used(dev.value.r5?.left), note: dev.value.r5 ? resetIn(dev.value.r5.reset) : '' },
  { x: 498, title: 'Semaine utilisée', color: '#B58CFF', value: used(dev.value.r7?.left), note: dev.value.r7 ? resetIn(dev.value.r7.reset) : '' },
])

const context = computed(() => {
  const { ctx, ctxTok, ctxMax, ctxRead, cacheUntil } = dev.value
  const min = cacheUntil != null ? Math.round((cacheUntil - now.value / 1000) / 60) : null
  const lines: string[] = []
  if (ctxTok != null && ctxMax != null) lines.push(`${tokens(ctxTok)} / ${tokens(ctxMax)} · ${tokens(ctxMax - ctxTok)} libres`)
  const cache: string[] = []
  if (ctxRead != null) cache.push(`${tokens(ctxRead)} relus du cache`)
  if (min != null) cache.push(min > 0 ? `gardé ${min} min` : 'cache expiré')
  if (cache.length) lines.push(cache.join(' · '))
  return { value: used(ctx), lines }
})

const filesFrom = computed(() => Math.min(model.snapshot!.view.sel, Math.max(0, (c.value?.files.length ?? 0) - 3)))
</script>

<template>
  <div class="pc card" style="left:210px;top:60px;width:566px;height:162px">
    <template v-if="done">
      <div class="lbl"><span class="one">{{ done.project }} · <span class="or">{{ done.error ? "s'est arrêté sur une erreur" : 'a fini' }}</span></span><span class="num">{{ ago }}</span></div>
      <div class="reply" :class="{ short: others.length }">{{ done.text ?? 'Réponse prête dans le terminal.' }}</div>
      <div v-if="others.length" class="mu past one">A fini aussi : {{ others.join(', ') }}</div>
    </template>
    <template v-else-if="c">
      <div class="lbl"><span>{{ c.project }} · <span class="or">{{ c.state === 'waiting' && model.snapshot!.ask ? 'attend ta réponse' : STATES[c.state] }}</span></span><span class="num">{{ minutes }} min · {{ c.actions }} actions</span></div>
      <div class="live">{{ headline }}</div>
      <div v-for="h in recent" :key="h.ts + h.text" class="mu past one">✓ {{ h.text }}</div>
    </template>
    <div v-else class="mu" style="margin-top:50px">Aucune session Claude Code. Les hooks sont-ils installés ? (hooks/README.md)</div>
  </div>

  <div v-for="g in quotas" :key="g.title" class="pc card" :style="{ left: g.x + 'px', top: '228px', width: '278px', height: '88px', padding: '8px 13px' }">
    <div class="lbl"><span>{{ g.title }}</span><span>{{ g.note }}</span></div>
    <div class="pct" :style="{ color: gaugeColor(g.value, '#F0E8D8') }">{{ g.value ?? '—' }}<small v-if="g.value != null">%</small></div>
    <div class="seg" :style="{ marginTop: '6px', '--c': gaugeColor(g.value, g.color) }"><div v-for="i in 12" :key="i" :class="{ on: i <= Math.round(((g.value ?? 0) / 100) * 12) }"></div></div>
  </div>

  <div class="pc card" style="left:210px;top:322px;width:278px;height:80px;padding:8px 13px">
    <div class="lbl"><span>Contexte utilisé</span><b class="num" :style="{ color: gaugeColor(context.value, '#4CC9F0') }">{{ context.value != null ? context.value + ' %' : '—' }}</b></div>
    <div class="seg small" :style="{ '--c': gaugeColor(context.value, '#4CC9F0') }"><div v-for="i in 12" :key="i" :class="{ on: i <= Math.round(((context.value ?? 0) / 100) * 12) }"></div></div>
    <div v-for="line in context.lines" :key="line" class="mu tiny one">{{ line }}</div>
  </div>

  <div class="pc card" style="left:498px;top:322px;width:278px;height:80px;padding:8px 13px">
    <div class="lbl"><span>Fichiers modifiés</span><span v-if="dev.add != null" class="num">+{{ dev.add }} −{{ dev.del ?? 0 }}</span></div>
    <div v-for="(f, i) in (c?.files ?? []).slice(filesFrom, filesFrom + 3)" :key="i" class="kv">
      <span class="one">{{ f.name }}</span><span><span class="or">+{{ f.add }}</span> <span class="mu">−{{ f.del }}</span></span>
    </div>
    <div v-if="!c?.files.length" class="mu kv">Aucun depuis le démarrage de l'agent</div>
  </div>
</template>

<style scoped>
.seg div.on { background: var(--c); box-shadow: 0 0 6px var(--c); }
.live { font-size: 28px; font-weight: 700; line-height: 32px; margin: 2px 0 4px; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.reply { font-size: 17px; font-weight: 500; line-height: 23px; display: -webkit-box; -webkit-line-clamp: 5; -webkit-box-orient: vertical; overflow: hidden; }
.reply.short { -webkit-line-clamp: 4; margin-bottom: 3px; }
.past { font-size: 12.5px; line-height: 17px; }
.kv { display: flex; justify-content: space-between; font-size: 12px; line-height: 15px; gap: 8px; }
.seg.small div { height: 6px; }
.tiny { font-size: 11px; line-height: 14px; margin-top: 3px; }
.tiny + .tiny { margin-top: 0; }
.one { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
