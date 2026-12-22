<script setup lang="ts">
// Champ select : phase et temps, puis seulement ce que ce mode propose (adversaires, bans, banc). Aucun pseudo, aucun conseil.
import { computed } from 'vue'
import { model } from '../store'
import { t } from '../i18n'

const d = computed(() => model.snapshot!.game!.draft!)
const title = computed(() => {
  if (d.value.yourTurn) return d.value.phase === 'ban' ? t('À toi de bannir', 'Your turn to ban') : t('À toi de choisir', 'Your turn to pick')
  return { plan: t('Préparation', 'Planning'), ban: 'Bans', pick: t('Choix', 'Picks'), final: t('Finalisation', 'Finalising'), load: t('Chargement…', 'Loading…') }[d.value.phase]
})
const slots = <T,>(list: T[], n: number) => Array.from({ length: n }, (_, i) => list[i])
const teams = computed(() => [
  { label: t('Ton équipe', 'Your team'), list: d.value.allies },
  ...(d.value.enemies.length ? [{ label: t('En face', 'Enemy team'), list: d.value.enemies }] : []),
])
const bans = computed(() =>
  [
    { label: t('Vos bans', 'Your bans'), list: d.value.bans, n: d.value.banSlots ?? 0 },
    { label: t('Leurs bans', 'Their bans'), list: d.value.enemyBans, n: d.value.enemyBanSlots ?? 0 },
  ].filter((b) => b.n > 0),
)
const icon = (id: number) => '/lol/champion/' + id + '.png'
</script>

<template>
  <div class="pc card" :class="{ o: d.yourTurn }" style="left:210px;top:56px;width:566px;height:58px;display:flex;align-items:center;justify-content:space-between">
    <div>
      <div style="font-size:22px;font-weight:800" :class="{ or: d.yourTurn }">{{ title }}</div>
      <div v-if="d.position" class="mu" style="font-size:12px">{{ t('Ton poste :', 'Your role:') }} {{ d.position }}</div>
    </div>
    <div v-if="d.phase !== 'load'" class="num" style="font-size:34px;font-weight:700">{{ d.left }}</div>
  </div>

  <div class="teams" :style="{ gridTemplateColumns: teams.length > 1 ? '1fr 1fr' : '1fr' }">
    <div v-for="team in teams" :key="team.label">
      <div class="lbl"><span>{{ team.label }}</span></div>
      <div v-for="(c, i) in team.list" :key="i" class="champ" :class="{ me: c?.me, hover: c && c.id > 0 && !c.locked }">
        <div class="face"><img v-if="c && c.id > 0" :key="c.id" :src="icon(c.id)" alt="" @error="($event.target as HTMLImageElement).style.display = 'none'" /></div>
        <span class="one">{{ c?.name || '—' }}</span>
        <small class="dm">{{ c?.position ?? '' }}</small>
      </div>
    </div>
  </div>

  <div v-if="bans.length" class="bans">
    <div v-for="b in bans" :key="b.label" class="row">
      <span class="mu">{{ b.label }}</span>
      <div v-for="(c, i) in slots(b.list, b.n)" :key="i" class="face ban" :title="c?.name">
        <template v-if="c"><span>{{ c.name.slice(0, 3) }}</span><img :key="c.id" :src="icon(c.id)" alt="" @error="($event.target as HTMLImageElement).style.display = 'none'" /></template>
      </div>
    </div>
  </div>
  <div v-if="d.bench" class="bans">
    <div class="row">
      <span class="mu">{{ t('Banc', 'Bench') }}</span>
      <div v-for="c in d.bench.slice(0, 10)" :key="c.id" class="face ban color" :title="c.name">
        <span>{{ c.name.slice(0, 3) }}</span><img :src="icon(c.id)" alt="" @error="($event.target as HTMLImageElement).style.display = 'none'" />
      </div>
      <span v-if="!d.bench.length" class="dm">{{ t('vide', 'empty') }}</span>
    </div>
    <div v-if="d.rerolls != null" class="row"><span class="mu">{{ t('Relances', 'Rerolls') }}</span><b class="num">{{ d.rerolls }}</b></div>
  </div>
</template>

<style scoped>
.teams { position: absolute; left: 210px; top: 120px; width: 566px; display: grid; gap: 10px; }
.champ { display: flex; align-items: center; gap: 9px; height: 40px; padding: 0 8px; margin-bottom: 3px; background: #101010; border: 2px solid #282828; font-size: 14px; font-weight: 600; min-width: 0; }
.champ.me { border-color: #FF7A2F; background: #181008; }
.champ.hover .one, .champ.hover img { opacity: .5; }
.champ small { margin-left: auto; font-size: 11px; }
.face { width: 30px; height: 30px; background: #202020; flex: none; overflow: hidden; font-size: 9px; }
.face img { width: 100%; height: 100%; object-fit: cover; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.bans { position: absolute; left: 210px; top: 364px; width: 566px; display: flex; justify-content: space-between; font-size: 11px; font-weight: 600; }
.bans .row { display: flex; align-items: center; gap: 4px; padding: 0; }
.bans .row span { margin-right: 4px; }
.ban span { position: absolute; margin: 0; padding: 11px 4px; color: #A0A0A0; }
.ban img { position: relative; }
.ban.color { filter: none; }
.ban { position: relative; width: 34px; height: 34px; filter: grayscale(1); border: 1px solid #383838; }
</style>
