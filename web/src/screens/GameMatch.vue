<script setup lang="ts">
// JEU : un seul écran qui suit la partie — champ select, chargement, chiffres en jeu, puis bilan.
import { computed } from 'vue'
import { mmss } from '../format'
import { model } from '../store'
import GameDraft from './GameDraft.vue'
import GameEnd from './GameEnd.vue'

const g = computed(() => model.snapshot!.game)
const talking = computed(() => (model.snapshot!.discord?.members ?? []).filter((m) => m.speaking).map((m) => m.name))
const fr = (n: number) => n.toLocaleString('fr-FR', { maximumFractionDigits: 1 })
const kda = computed(() => fr(((g.value?.kills ?? 0) + (g.value?.assists ?? 0)) / Math.max(1, g.value?.deaths ?? 0)))
const perMin = computed(() => (g.value?.time ? fr((g.value.cs ?? 0) / (g.value.time / 60)) : '—'))
const lead = computed(() => {
  const d = (g.value?.teamKills ?? 0) - (g.value?.enemyKills ?? 0)
  return d > 0 ? 'Alliés en tête' : d < 0 ? 'Adversaires en tête' : 'Égalité'
})
const stats = computed(() => [
  { label: 'Sbires', value: g.value?.cs ?? 0, sub: perMin.value + ' / min' },
  { label: 'Or', value: (g.value?.gold ?? 0).toLocaleString('fr-FR'), sub: 'à dépenser' },
  { label: 'Vision', value: g.value?.vision ?? 0, sub: 'score' },
])
</script>

<template>
  <GameDraft v-if="g?.draft" />
  <GameEnd v-else-if="g?.over" />
  <template v-else-if="g">
    <div class="pc card" style="left:210px;top:56px;width:300px;height:150px">
      <div class="lbl"><span>{{ [g.champion, g.position, 'niv. ' + g.level].filter(Boolean).join(' · ') }}</span></div>
      <div class="num score">{{ g.kills }}<span class="dm">/</span><span class="mu">{{ g.deaths }}</span><span class="dm">/</span>{{ g.assists }}</div>
      <div class="mu" style="font-size:12.5px;margin-top:6px">KDA <span class="num">{{ kda }}</span><template v-if="g.participation != null"> · participation <span class="num">{{ g.participation }} %</span></template></div>
    </div>
    <div class="pc card" style="left:520px;top:56px;width:256px;height:150px">
      <div class="lbl"><span>Score équipes</span><span class="num">{{ mmss(g.time ?? 0) }}</span></div>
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
      <div v-else class="mu" style="font-size:14px">Rien pour l'instant</div>
      <div v-if="talking.length" class="mu one" style="font-size:12px">🔊 {{ talking.join(', ') }}</div>
    </div>
  </template>
  <div v-else class="pc card" style="left:210px;top:56px;width:566px;height:344px">
    <div class="mu" style="margin-top:140px;text-align:center">Aucune partie en cours</div>
    <div class="mu" style="font-size:12px;margin-top:8px;text-align:center">L'écran s'affiche tout seul dès la champ select de League of Legends.</div>
  </div>
</template>

<style scoped>
.score { font-size: 50px; font-weight: 700; line-height: 1.1; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
