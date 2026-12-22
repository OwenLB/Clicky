<script setup lang="ts">
// MUSIQUE · Lecture : pochette (entière, carrée ou 16/9), titre, artiste, album, et barre de durée.
import { computed, ref, watch } from 'vue'
import { mmss } from '../format'
import { model } from '../store'
import { t } from '../i18n'

const m = computed(() => model.snapshot!.media)
const cover = computed(() => (model.cover?.data ? `data:image/png;base64,${model.cover.data}` : null))

// Barre de durée : on la glisse, le saut part au relâchement.
const emit = defineEmits<{ seek: [pos: number]; source: [i: number] }>()
const drag = ref<number | null>(null)
let release: ReturnType<typeof setTimeout> | undefined
const pos = computed(() => drag.value ?? m.value?.pos ?? 0)
const percent = computed(() => (m.value && m.value.dur > 0 ? Math.min(100, (pos.value / m.value.dur) * 100) : 0))
const seekable = computed(() => m.value?.canSeek !== false && (m.value?.dur ?? 0) > 0)

function at(e: PointerEvent) {
  const box = (e.currentTarget as HTMLElement).getBoundingClientRect()
  return Math.round(Math.min(1, Math.max(0, (e.clientX - box.left) / box.width)) * m.value!.dur)
}
let dragging = false
function down(e: PointerEvent) {
  if (!seekable.value) return
  ;(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId)
  clearTimeout(release)
  dragging = true
  drag.value = at(e)
}
function move(e: PointerEvent) {
  if (dragging) drag.value = at(e)
}
function up(e: PointerEvent) {
  if (!dragging) return
  dragging = false
  drag.value = at(e)
  emit('seek', drag.value)
  // On garde la position visée le temps que le lecteur la confirme.
  release = setTimeout(() => (drag.value = null), 2000)
}
function cancel() {
  dragging = false
  drag.value = null
}
watch(() => m.value?.title, () => !dragging && (drag.value = null))
</script>

<template>
  <template v-if="m">
    <div class="art">
      <img v-if="cover" :src="cover" alt="" />
      <div v-else class="none">♪</div>
    </div>
    <div class="infos">
      <div class="lbl"><span>{{ m.playing ? t('En lecture', 'Playing') : t('En pause', 'Paused') }} · {{ m.src }}</span></div>
      <div class="title">{{ m.title }}</div>
      <div class="mu one artist">{{ m.artist }}</div>
      <div v-if="m.album" class="dm one" style="font-size:13px;margin-top:4px">{{ m.album }}</div>
    </div>
    <div style="position:absolute;left:220px;top:316px;width:556px">
      <div
        class="track" :class="{ fixed: !seekable }"
        @pointerdown.stop.prevent="down" @pointermove="move" @pointerup.stop="up" @pointercancel="cancel"
      >
        <div class="rail"><div class="fill" :style="{ width: percent + '%' }"></div></div>
        <div v-if="seekable" class="knob" :style="{ left: percent + '%' }"></div>
      </div>
      <div class="row num" style="font-size:12.5px"><span class="mu">{{ mmss(pos) }}</span><span class="mu">{{ mmss(m.dur) }}</span></div>
    </div>
    <div v-if="(m.sources?.length ?? 0) > 1" class="sources" @pointerdown.stop @pointerup.stop>
      <span class="dm">{{ t('Lecteurs', 'Players') }}</span>
      <button v-for="(name, i) in m.sources!.slice(0, 4)" :key="i" :class="{ on: i === m.source }" @click="emit('source', i)">{{ name }}</button>
    </div>
  </template>
  <div v-else class="pc card" style="left:210px;top:60px;width:566px;height:340px">
    <div class="mu" style="margin-top:140px;text-align:center">{{ t('Aucune musique', 'No music') }}</div>
    <div class="mu" style="font-size:12px;margin-top:8px;text-align:center">{{ t('Lance un morceau sur le PC (Spotify, navigateur…).', 'Play something on your PC (Spotify, browser…).') }}</div>
  </div>
</template>

<style scoped>
.art { position: absolute; left: 220px; top: 64px; width: 256px; height: 232px; display: flex; align-items: center; justify-content: center; }
.art img { max-width: 100%; max-height: 100%; clip-path: var(--px); }
.none { width: 232px; height: 232px; clip-path: var(--px); display: flex; align-items: center; justify-content: center; background: #202020; font-size: 64px; color: #484848; }
.infos { position: absolute; left: 496px; top: 100px; width: 284px; }
.title { font-size: 28px; font-weight: 800; line-height: 1.15; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.artist { font-size: 17px; margin-top: 6px; font-weight: 500; }
.track { position: relative; height: 30px; cursor: pointer; touch-action: none; transform: translateZ(0); }
.track.fixed { cursor: default; }
.rail { position: absolute; left: 0; right: 0; top: 11px; height: 8px; border-radius: 4px; background: #2c2c2c; overflow: hidden; }
.fill { height: 100%; background: #FF7A2F; }
.knob { position: absolute; top: 7px; width: 16px; height: 16px; margin-left: -8px; border-radius: 50%; background: #fff; pointer-events: none; }
.sources { position: absolute; left: 220px; top: 372px; width: 556px; display: flex; gap: 8px; align-items: center; font-size: 12px; font-weight: 600; }
.sources button { font: inherit; color: #9a9a9a; background: #1a1a1a; border: 2px solid #2c2c2c; border-radius: 6px; padding: 4px 12px; max-width: 130px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; cursor: pointer; }
.sources button.on { color: #FF7A2F; border-color: #FF7A2F; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
