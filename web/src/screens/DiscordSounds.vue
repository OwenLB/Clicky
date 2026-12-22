<script setup lang="ts">
// DISCORD · Soundboard : les 4 sons de la page (touches 1 à 4), celui en cours, et qui est en vocal.
import { computed } from 'vue'
import { SWIPE_MIN_PX } from '../input/swipe'
import { model } from '../store'
import { t } from '../i18n'

const s = computed(() => model.snapshot!.sounds)
const members = computed(() => model.snapshot!.discord?.members ?? [])
const empty = computed(() => s.value.names.every((n) => !n))

// Toucher une case joue son son, comme la touche du même numéro. Un balayage ne joue rien.
const emit = defineEmits<{ key: [n: number] }>()
let start = { x: 0, y: 0 }
const down = (e: PointerEvent) => (start = { x: e.clientX, y: e.clientY })
function up(n: number, e: PointerEvent) {
  if (Math.hypot(e.clientX - start.x, e.clientY - start.y) < SWIPE_MIN_PX) emit('key', n)
}
</script>

<template>
  <div class="top">
    <span class="mu">{{ t('En vocal', 'In voice') }}</span>
    <template v-for="m in members.slice(0, 12)" :key="m.name">
      <img v-if="m.avatar" class="av mini" :class="{ talk: m.speaking }" :src="m.avatar" alt="" referrerpolicy="no-referrer" />
      <div v-else class="av mini" :class="{ talk: m.speaking }">{{ m.name.charAt(0).toUpperCase() }}</div>
    </template>
    <span v-if="!members.length" class="mu">{{ t('personne', 'nobody') }}</span>
  </div>

  <div v-if="empty" class="pc card" style="left:210px;top:100px;width:566px;height:262px">
    <div style="margin-top:80px;text-align:center">{{ t('Aucun son', 'No sounds') }}</div>
    <div class="mu" style="font-size:12.5px;margin-top:8px;text-align:center">{{ t('Mets des fichiers mp3 ou wav dans', 'Put mp3 or wav files in') }} %LOCALAPPDATA%\Clicky\sons</div>
  </div>
  <div v-else class="grid">
    <div
      v-for="(name, i) in s.names" :key="i" class="pc snd" :class="{ o: name && name === s.playing }"
      @pointerdown="down" @pointerup="name && up(i + 1, $event)"
    >
      <div :class="name && name === s.playing ? 'or' : 'dm'" style="font-size:11px;font-weight:600">
        {{ t('Touche', 'Key') }} {{ i + 1 }}<template v-if="name && name === s.playing"> · {{ t('en cours', 'playing') }}</template>
      </div>
      <div class="label" :class="{ dm: !name }">{{ name || '—' }}</div>
    </div>
  </div>

  <div class="foot">
    <span class="mu">Page <span class="num">{{ s.page + 1 }}</span> / <span class="num">{{ s.pages }}</span> · {{ t('glisse', 'swipe') }} ▲▼</span>
    <span :class="s.note ? 'or' : 'mu'">{{ s.note ?? t('Envoyé dans le vocal', 'Sent to voice chat') }}</span>
  </div>
</template>

<style scoped>
.top { position: absolute; left: 210px; top: 58px; width: 566px; display: flex; gap: 7px; align-items: center; font-size: 12px; font-weight: 600; }
.mini { width: 28px; height: 28px; font-size: 13px; object-fit: cover; }
.mini.talk { outline: 3px solid #FF7A2F; outline-offset: -3px; }
.grid { position: absolute; left: 210px; top: 98px; width: 566px; height: 266px; display: grid; grid-template-columns: 1fr 1fr; grid-template-rows: 1fr 1fr; gap: 10px; }
.snd { cursor: pointer; position: relative; padding: 12px 15px; display: flex; flex-direction: column; justify-content: center; gap: 8px; min-width: 0; }
.snd:active { transform: translateY(3px); }
.label { font-size: 22px; font-weight: 700; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.foot { position: absolute; left: 210px; top: 376px; width: 566px; display: flex; justify-content: space-between; font-size: 13px; }
</style>
