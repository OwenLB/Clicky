<script setup lang="ts">
// DEV · Autorisation : la demande, son risque, la commande en entier (au doigt ou à la molette pour défiler).
import { computed, ref, watch } from 'vue'
import { agentNow, model } from '../store'
import { tick } from '../ticker'
import { gaugeColor } from '../format'
import { t } from '../i18n'

const p = computed(() => model.snapshot!.perm)
const dev = computed(() => model.snapshot!.dev)
const left = computed(() => (tick.value, p.value ? Math.max(0, Math.round(p.value.expires - agentNow() / 1000)) : 0))
const countdown = computed(() =>
  left.value < 60 ? `${left.value} s` : `${Math.floor(left.value / 60)} min ${String(left.value % 60).padStart(2, '0')}`,
)
const RISK = { low: ['faible', 1, 'low'], mid: ['moyen', 2, 'medium'], high: ['élevé', 3, 'high'] } as const

const code = ref<HTMLElement | null>(null)
const more = ref(false)
function checkMore() {
  const el = code.value
  more.value = !!el && el.scrollTop + el.clientHeight < el.scrollHeight - 2
}
// Seulement quand la molette bouge ou que la carte change : sinon chaque message ramènerait le défilement fait au doigt.
watch(
  [code, () => p.value?.id, () => p.value?.open, () => model.snapshot!.view.sel],
  () => {
    if (code.value) code.value.scrollTop = model.snapshot!.view.sel * 18
    checkMore()
  },
  { flush: 'post', immediate: true },
)
</script>

<template>
  <template v-if="p">
    <div class="pc o card" :style="{ left: '210px', top: '60px', width: '566px', height: p.open ? '340px' : '246px' }">
      <div class="lbl">
        <span class="or">{{ p.project }} · {{ t('Claude demande', 'Claude asks') }} ({{ p.tool }})<template v-if="p.q > 1"> · {{ p.q }} {{ t('en attente', 'waiting') }}</template></span>
        <span>{{ t('Risque ' + RISK[p.risk][0], RISK[p.risk][2] + ' risk') }}
          <span v-for="i in 3" :key="i" :class="i <= RISK[p.risk][1] ? 'or' : 'dm'">■</span>
        </span>
      </div>
      <div class="big summary">{{ p.summary }}</div>
      <div v-if="!p.open" class="impact"><div v-for="i in p.impact" :key="i"><span :class="p.risk === 'low' ? 'or' : 'mu'">●</span> {{ i }}</div></div>
      <div v-if="p.cmd" ref="code" class="code mono" @scroll="checkMore" :style="{ height: p.open ? '230px' : '90px' }">{{ p.cmd }}</div>
      <div class="mu" style="font-size:11px;margin-top:4px">
        <span v-if="more" class="or">{{ t('▼ la commande continue (glisse) · ', '▼ more below (swipe) · ') }}</span>{{ t('retour au terminal dans', 'back to the terminal in') }} {{ countdown }}
      </div>
    </div>

    <template v-if="!p.open">
      <div class="pc card" style="left:210px;top:316px;width:278px;height:84px">
        <div class="lbl"><span>{{ t('Déjà accepté', 'Already allowed') }}</span><span>{{ t('cette session', 'this session') }}</span></div>
        <div v-for="a in (p.accepted ?? []).slice(-2)" :key="a.text" class="li m"><span class="one">{{ a.text }}</span><span class="mu">×{{ a.count }}</span></div>
        <div v-if="!p.accepted?.length" class="mu li">{{ t('Rien pour l’instant', 'Nothing yet') }}</div>
      </div>
      <div class="pc card" style="left:498px;top:316px;width:278px;height:84px">
        <div class="lbl"><span>{{ t('Utilisation', 'Usage') }}</span></div>
        <div class="li"><span>Session <b class="num" :style="{ color: gaugeColor(dev.r5 ? 100 - dev.r5.left : undefined, '#48DC80') }">{{ dev.r5 ? 100 - dev.r5.left + ' %' : '—' }}</b></span><span>{{ t('Semaine', 'Week') }} <b class="num" :style="{ color: gaugeColor(dev.r7 ? 100 - dev.r7.left : undefined, '#B58CFF') }">{{ dev.r7 ? 100 - dev.r7.left + ' %' : '—' }}</b></span></div>
        <div class="li"><span>{{ t('Contexte', 'Context') }} <b class="num" :style="{ color: gaugeColor(dev.ctx != null ? 100 - dev.ctx : undefined, '#4CC9F0') }">{{ dev.ctx != null ? 100 - dev.ctx + ' %' : '—' }}</b></span><span class="mu">{{ dev.model }}</span></div>
      </div>
    </template>
  </template>

  <div v-else class="pc card" style="left:210px;top:60px;width:566px;height:340px">
    <div class="mu" style="margin-top:150px;text-align:center">{{ t('Aucune demande en attente', 'No request waiting') }}</div>
  </div>
</template>

<style scoped>
.summary { font-size: 22px; margin: 2px 0 10px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.impact { display: grid; grid-template-columns: 1fr 1fr; gap: 3px 16px; font-size: 13px; margin-bottom: 8px; }
.code { white-space: pre-wrap; word-break: break-all; overflow: hidden auto; touch-action: pan-y; scrollbar-width: none; line-height: 18px; box-sizing: content-box; padding-top: 6px; padding-bottom: 6px; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; max-width: 210px; }
</style>
