<script setup lang="ts">
// DEV · Question : Claude propose un choix, une touche par option. Toucher une option revient à appuyer sur sa touche.
import { computed } from 'vue'
import { SWIPE_MIN_PX } from '../input/swipe'
import { model } from '../store'

const a = computed(() => model.snapshot!.ask)
const options = computed(() => a.value?.options.slice(0, 4) ?? [])

// `down` avant `key` : la réponse vise la question affichée au moment où le doigt se pose.
const emit = defineEmits<{ down: []; key: [n: number] }>()
let start = { x: 0, y: 0 }
function down(e: PointerEvent) {
  start = { x: e.clientX, y: e.clientY }
  if (!a.value?.terminal) emit('down')
}
function up(n: number, e: PointerEvent) {
  if (!a.value?.terminal && Math.hypot(e.clientX - start.x, e.clientY - start.y) < SWIPE_MIN_PX) emit('key', n)
}
</script>

<template>
  <div v-if="a" class="pc o card" style="left:210px;top:60px;width:566px;height:342px;display:flex;flex-direction:column">
    <div class="lbl">
      <span class="or one">{{ a.project }} · Claude te demande<template v-if="a.header"> · {{ a.header }}</template></span>
      <span class="num">
        <template v-if="a.n > 1">question {{ a.i + 1 }} / {{ a.n }}</template><template v-if="a.q > 1"> · {{ a.q }} en attente</template>
      </span>
    </div>
    <div class="question">{{ a.question }}</div>
    <div class="options">
      <div v-for="(o, i) in options" :key="a.id + i" class="option" :class="{ off: a.terminal }" @pointerdown="down" @pointerup="up(i + 1, $event)">
        <b class="num">{{ a.terminal ? '·' : i + 1 }}</b>
        <div><div class="one name">{{ o.label }}</div><div v-if="o.desc" class="one mu desc">{{ o.desc }}</div></div>
      </div>
    </div>
    <div class="mu foot">
      <template v-if="a.terminal">Plusieurs choix possibles : <span class="or">réponds dans le terminal</span></template>
      <template v-else>Une autre réponse ? Le terminal attend aussi.</template>
    </div>
  </div>

  <div v-else class="pc card" style="left:210px;top:60px;width:566px;height:340px">
    <div class="mu" style="margin-top:150px;text-align:center">Aucune question en attente</div>
  </div>
</template>

<style scoped>
.question { font-size: 21px; font-weight: 700; line-height: 25px; margin-bottom: 11px; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.options { display: grid; gap: 6px; grid-auto-rows: minmax(0, 66px); align-content: start; flex: 1; min-height: 0; }
.option { display: flex; align-items: center; gap: 13px; box-sizing: border-box; padding: 0 13px; background: #202020; clip-path: var(--px); cursor: pointer; }
.option > b { color: var(--or); font-size: 17px; }
.option > div { min-width: 0; }
.option.off { cursor: default; }
.name { font-size: 15.5px; font-weight: 600; line-height: 19px; }
.desc { font-size: 12.5px; line-height: 16px; }
.foot { font-size: 12px; margin-top: 6px; }
.one { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
