<script setup lang="ts">
// DEV · Session : action en cours, ta demande, contexte et quotas, plan, fichiers modifiés.
import { computed } from 'vue'
import { agentNow, model } from '../store'
import { tick } from '../ticker'
import { gaugeColor, tokens } from '../format'
import { t } from '../i18n'

const dev = computed(() => model.snapshot!.dev)
const c = computed(() => dev.value.current)
const now = computed(() => (tick.value, agentNow()))
const minutes = computed(() => (c.value ? Math.max(0, Math.round((now.value / 1000 - c.value.since) / 60)) : 0))

// En direct : l'action en cours, ou la dernière faite pendant que Claude réfléchit.
const STATES = computed(() => ({
  idle: t('en attente', 'idle'), thinking: t('réfléchit', 'thinking'), tool: t('en cours', 'working'),
  waiting: t('attend ton accord', 'needs your OK'), done: t('terminé', 'done'), error: t('erreur', 'error'),
}))
const actions = computed(() => (c.value?.history ?? []).filter((h) => h.text !== t('Nouvelle demande', 'New request') && h.text !== t('Terminé', 'Done')))
// « Nouvelle demande » avant toute action : rien à montrer de la demande précédente.
const fresh = computed(() => c.value?.history[0]?.text === t('Nouvelle demande', 'New request'))
const headline = computed(() => (fresh.value ? t('Réfléchit…', 'Thinking…') : (actions.value[0]?.text ?? c.value?.action ?? '—')))
const recent = computed(() => actions.value.slice(fresh.value ? 0 : 1).slice(0, 3))

function resetIn(ts: number): string {
  const min = Math.max(0, Math.round((ts - now.value / 1000) / 60))
  if (min >= 1440) return t(`reset dans ${Math.round(min / 1440)} j`, `resets in ${Math.round(min / 1440)} d`)
  return min >= 60 ? `${t('reset dans', 'resets in')} ${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')}` : `${t('reset dans', 'resets in')} ${min} min`
}
const used = (left?: number | null) => (left == null ? undefined : 100 - left)
const quotas = computed(() => [
  { x: 210, title: t('Session 5 h utilisée', '5 h session used'), color: '#48DC80', value: used(dev.value.r5?.left), note: dev.value.r5 ? resetIn(dev.value.r5.reset) : '' },
  { x: 498, title: t('Semaine utilisée', 'Week used'), color: '#B58CFF', value: used(dev.value.r7?.left), note: dev.value.r7 ? resetIn(dev.value.r7.reset) : '' },
])

const context = computed(() => {
  const { ctx, ctxTok, ctxMax, ctxRead, cacheUntil } = dev.value
  const min = cacheUntil != null ? Math.round((cacheUntil - now.value / 1000) / 60) : null
  const lines: string[] = []
  if (ctxTok != null && ctxMax != null) lines.push(`${tokens(ctxTok)} / ${tokens(ctxMax)} · ${tokens(ctxMax - ctxTok)} ${t('libres', 'free')}`)
  const cache: string[] = []
  if (ctxRead != null) cache.push(`${tokens(ctxRead)} ${t('relus du cache', 'from cache')}`)
  if (min != null) cache.push(min > 0 ? `${t('gardé', 'kept')} ${min} min` : t('cache expiré', 'cache expired'))
  if (cache.length) lines.push(cache.join(' · '))
  return { value: used(ctx), lines }
})

const filesFrom = computed(() => Math.min(model.snapshot!.view.sel, Math.max(0, (c.value?.files.length ?? 0) - 3)))
</script>

<template>
  <div class="pc card" style="left:210px;top:60px;width:566px;height:162px">
    <template v-if="c">
      <div class="lbl"><span>{{ c.project }} · <span class="or">{{ STATES[c.state] }}</span></span><span class="num">{{ minutes }} min · {{ c.actions }} actions</span></div>
      <div class="live">{{ headline }}</div>
      <div v-for="h in recent" :key="h.ts + h.text" class="mu past one">✓ {{ h.text }}</div>
    </template>
    <div v-else class="mu" style="margin-top:50px">{{ t('Aucune session Claude Code. Menu Démarrer : « Connecter Claude Code » (ou hooks/README.md).', 'No Claude Code session. Start menu: “Connect Claude Code” (or hooks/README.md).') }}</div>
  </div>

  <div v-for="g in quotas" :key="g.title" class="pc card" :style="{ left: g.x + 'px', top: '228px', width: '278px', height: '88px', padding: '8px 13px' }">
    <div class="lbl"><span>{{ g.title }}</span><span>{{ g.note }}</span></div>
    <div class="pct" :style="{ color: gaugeColor(g.value, '#F0E8D8') }">{{ g.value ?? '—' }}<small v-if="g.value != null">%</small></div>
    <div class="seg" :style="{ marginTop: '6px', '--c': gaugeColor(g.value, g.color) }"><div v-for="i in 12" :key="i" :class="{ on: i <= Math.round(((g.value ?? 0) / 100) * 12) }"></div></div>
  </div>

  <div class="pc card" style="left:210px;top:322px;width:278px;height:80px;padding:8px 13px">
    <div class="lbl"><span>{{ t('Contexte utilisé', 'Context used') }}</span><b class="num" :style="{ color: gaugeColor(context.value, '#4CC9F0') }">{{ context.value != null ? context.value + ' %' : '—' }}</b></div>
    <div class="seg small" :style="{ '--c': gaugeColor(context.value, '#4CC9F0') }"><div v-for="i in 12" :key="i" :class="{ on: i <= Math.round(((context.value ?? 0) / 100) * 12) }"></div></div>
    <div v-for="line in context.lines" :key="line" class="mu tiny one">{{ line }}</div>
  </div>

  <div class="pc card" style="left:498px;top:322px;width:278px;height:80px;padding:8px 13px">
    <div class="lbl"><span>{{ t('Fichiers modifiés', 'Files changed') }}</span><span v-if="dev.add != null" class="num">+{{ dev.add }} −{{ dev.del ?? 0 }}</span></div>
    <div v-for="(f, i) in (c?.files ?? []).slice(filesFrom, filesFrom + 3)" :key="i" class="kv">
      <span class="one">{{ f.name }}</span><span><span class="or">+{{ f.add }}</span> <span class="mu">−{{ f.del }}</span></span>
    </div>
    <div v-if="!c?.files.length" class="mu kv">{{ t('Aucun depuis le démarrage de l’agent', 'None since Clicky started') }}</div>
  </div>
</template>

<style scoped>
.seg div.on { background: var(--c); box-shadow: 0 0 6px var(--c); }
.live { font-size: 28px; font-weight: 700; line-height: 32px; margin: 2px 0 4px; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.past { font-size: 12.5px; line-height: 17px; }
.kv { display: flex; justify-content: space-between; font-size: 12px; line-height: 15px; gap: 8px; }
.seg.small div { height: 6px; }
.tiny { font-size: 11px; line-height: 14px; margin-top: 3px; }
.tiny + .tiny { margin-top: 0; }
.one { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
