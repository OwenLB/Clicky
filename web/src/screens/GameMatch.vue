<script setup lang="ts">
// JEU : un seul écran qui suit la partie — champ select, chargement, chiffres en jeu, puis bilan.
import { computed } from 'vue'
import { mmss } from '../format'
import { model } from '../store'
import GameDraft from './GameDraft.vue'
import GameEnd from './GameEnd.vue'
import { num, t } from '../i18n'

const g = computed(() => model.snapshot!.game)
const talking = computed(() => (model.snapshot!.discord?.members ?? []).filter((m) => m.speaking).map((m) => m.name))
const kda = computed(() => num(((g.value?.kills ?? 0) + (g.value?.assists ?? 0)) / Math.max(1, g.value?.deaths ?? 0)))
const perMin = computed(() => (g.value?.time ? num((g.value.cs ?? 0) / (g.value.time / 60)) : '—'))
const lead = computed(() => {
  const d = (g.value?.teamKills ?? 0) - (g.value?.enemyKills ?? 0)
  return d > 0 ? t('Alliés en tête', 'Your team leads') : d < 0 ? t('Adversaires en tête', 'Enemy team leads') : t('Égalité', 'Even')
})
const stats = computed(() => [
  { label: t('Sbires', 'CS'), value: g.value?.cs ?? 0, sub: perMin.value + ' / min' },
  { label: t('Or', 'Gold'), value: num(g.value?.gold ?? 0), sub: t('à dépenser', 'to spend') },
  { label: 'Vision', value: g.value?.vision ?? 0, sub: 'score' },
])
</script>

<template>
  <GameDraft v-if="g?.draft" />
  <GameEnd v-else-if="g?.over" />
  <template v-else-if="g">
    <div class="pc card" style="left:210px;top:56px;width:300px;height:150px">
      <div class="lbl"><span>{{ [g.champion, g.position, t('niv. ', 'lvl ') + g.level].filter(Boolean).join(' · ') }}</span></div>
      <div class="num score">{{ g.kills }}<span class="dm">/</span><span class="mu">{{ g.deaths }}</span><span class="dm">/</span>{{ g.assists }}</div>
      <div class="mu" style="font-size:12.5px;margin-top:6px">KDA <span class="num">{{ kda }}</span><template v-if="g.participation != null"> · {{ t('participation', 'kill share') }} <span class="num">{{ g.participation }} %</span></template></div>
    </div>
    <div class="pc card" style="left:520px;top:56px;width:256px;height:150px">
      <div class="lbl"><span>{{ t('Score équipes', 'Team score') }}</span><span class="num">{{ mmss(g.time ?? 0) }}</span></div>
      <div class="num score"><span class="or">{{ g.teamKills }}</span> <span class="dm">–</span> {{ g.enemyKills }}</div>
      <div class="mu" style="font-size:12.5px;margin-top:6px">{{ lead }}</div>
    </div>
    <div style="position:absolute;left:210px;top:216px;width:566px;display:grid;grid-template-columns:repeat(3,1fr);gap:10px">
      <div v-for="s in stats" :key="s.label" class="pc" style="position:relative;padding:12px 15px;height:104px">
        <div class="lbl"><span>{{ s.label }}</span></div>
        <div class="num" style="font-size:28px;font-weight:700">{{ s.value }}</div>
        <div class="mu" style="font-size:12px">{{ s.sub }}</div>
      </div>
    </div>
    <div class="pc card" style="left:210px;top:332px;width:566px;height:68px;display:flex;flex-direction:column;justify-content:center;gap:5px">
      <div v-if="g.event" style="font-size:14px"><span class="num or">{{ mmss(g.eventAt ?? 0) }}</span>&nbsp; {{ g.event }}</div>
      <div v-else class="mu" style="font-size:14px">{{ t('Rien pour l’instant', 'Nothing yet') }}</div>
      <div v-if="talking.length" class="mu one" style="font-size:12px">🔊 {{ talking.join(', ') }}</div>
    </div>
  </template>
  <div v-else class="pc card" style="left:210px;top:56px;width:566px;height:344px">
    <div class="mu" style="margin-top:140px;text-align:center">{{ t('Aucune partie en cours', 'No game running') }}</div>
    <div class="mu" style="font-size:12px;margin-top:8px;text-align:center">{{ t('L’écran s’affiche tout seul dès la champ select de League of Legends.', 'This screen shows up on its own from League of Legends champ select.') }}</div>
  </div>
</template>

<style scoped>
.score { font-size: 50px; font-weight: 700; line-height: 1.1; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
