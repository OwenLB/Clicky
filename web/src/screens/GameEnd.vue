<script setup lang="ts">
// JEU, après la partie : résultat, durée, KDA final et quelques moyennes.
import { computed } from 'vue'
import { mmss } from '../format'
import { model } from '../store'
import { num, t } from '../i18n'

const g = computed(() => (model.snapshot!.game?.over ? model.snapshot!.game : null))
const title = computed(() => (g.value?.result === 'win' ? t('Victoire', 'Victory') : g.value?.result === 'lose' ? t('Défaite', 'Defeat') : t('Partie terminée', 'Game over')))
const color = computed(() => (g.value?.result === 'win' ? '#48DC80' : g.value?.result === 'lose' ? '#F84848' : '#F0E8D8'))
const stats = computed(() => {
  const s = g.value!
  return [
    { label: 'KDA', value: num(((s.kills ?? 0) + (s.assists ?? 0)) / Math.max(1, s.deaths ?? 0)) },
    { label: t('Participation', 'Kill share'), value: s.participation != null ? s.participation + ' %' : '—' },
    { label: t('Sbires / min', 'CS / min'), value: s.time ? num((s.cs ?? 0) / (s.time / 60)) : '—' },
    { label: 'Vision', value: s.vision ?? 0 },
  ]
})
</script>

<template>
  <template v-if="g">
    <div class="pc card" style="left:210px;top:56px;width:566px;height:208px;text-align:center">
      <div class="lbl" style="justify-content:center"><span>{{ [g.champion, g.position].filter(Boolean).join(' · ') }} · {{ mmss(g.time ?? 0) }}</span></div>
      <div :style="{ color, fontSize: '38px', fontWeight: 800 }">{{ title }}</div>
      <div class="num" style="font-size:52px;font-weight:700;margin-top:6px">{{ g.kills }}<span class="dm">/</span><span class="mu">{{ g.deaths }}</span><span class="dm">/</span>{{ g.assists }}</div>
    </div>
    <div style="position:absolute;left:210px;top:276px;width:566px;display:grid;grid-template-columns:repeat(4,1fr);gap:10px">
      <div v-for="s in stats" :key="s.label" class="pc" style="position:relative;padding:12px 14px;height:124px">
        <div class="lbl"><span>{{ s.label }}</span></div>
        <div class="num" style="font-size:28px;font-weight:700;margin-top:14px">{{ s.value }}</div>
      </div>
    </div>
  </template>
  <div v-else class="pc card" style="left:210px;top:56px;width:566px;height:344px">
    <div class="mu" style="margin-top:150px;text-align:center">{{ t('Pas encore de partie terminée', 'No finished game yet') }}</div>
  </div>
</template>
