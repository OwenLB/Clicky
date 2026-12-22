<script setup lang="ts">
// DISCORD · Vocal : serveur et salon, membres (ordre fixe), contour allumé pour qui parle, icônes muet et sourdine.
import { computed, ref, watch } from 'vue'
import { model } from '../store'
import { t } from '../i18n'

const d = computed(() => model.snapshot!.discord)

// La molette fait défiler d'une ligne par cran ; le doigt aussi (le navigateur annule alors le balayage).
const list = ref<HTMLElement | null>(null)
watch(
  () => model.snapshot!.view.sel,
  (sel) => list.value?.scrollTo({ top: sel * 70, behavior: 'smooth' }),
)
</script>

<template>
  <template v-if="d">
    <div class="pc card head">
      <template v-if="d.channel">
        <img v-if="d.icon" class="av" :src="d.icon" alt="" referrerpolicy="no-referrer" />
        <div v-else class="av">{{ (d.server ?? d.channel).charAt(0).toUpperCase() }}</div>
        <div class="who">
          <div class="one server">{{ d.server ?? t('Appel privé', 'Private call') }}</div>
          <div class="one mu channel">{{ d.channel }}</div>
        </div>
        <div class="count"><span class="num">{{ d.members.length }}</span><span class="mu"> {{ t('en vocal', 'in voice') }}</span></div>
      </template>
      <div v-else class="mu">{{ t('Tu n’es dans aucun salon', 'You are not in a channel') }}</div>
    </div>
    <div ref="list" class="members">
      <div v-for="m in d.members" :key="m.name + (m.avatar ?? '')" class="pc tile member" :class="{ o: m.speaking }">
        <img v-if="m.avatar" class="av" :src="m.avatar" alt="" referrerpolicy="no-referrer" />
        <div v-else class="av">{{ m.name.charAt(0).toUpperCase() }}</div>
        <div class="who one">{{ m.name }}</div>
        <div class="icons">
          <svg v-if="m.mute || m.deaf" viewBox="0 0 24 24" :aria-label="t('micro coupé', 'muted')">
            <rect x="9" y="3" width="6" height="11" rx="3" /><path d="M5 11a7 7 0 0 0 14 0M12 18v3M4 4l16 16" />
          </svg>
          <svg v-if="m.deaf" viewBox="0 0 24 24" :aria-label="t('sourdine', 'deafened')">
            <path d="M4 17v-4a8 8 0 0 1 16 0v4M4 14h3v6H4zM17 14h3v6h-3zM4 4l16 16" />
          </svg>
        </div>
      </div>
    </div>
  </template>
  <div v-else class="pc card" style="left:210px;top:56px;width:566px;height:344px">
    <div class="mu" style="margin-top:130px;text-align:center">{{ t('Discord non connecté', 'Discord not connected') }}</div>
    <div class="mu" style="font-size:12px;margin-top:8px;text-align:center">{{ t('Ouvre Discord. Première fois : guide sur github.com/OwenLB/Clicky.', 'Open Discord. First time: see the guide on github.com/OwenLB/Clicky.') }}</div>
  </div>
</template>

<style scoped>
.head { left: 210px; top: 56px; width: 566px; height: 58px; display: flex; align-items: center; gap: 12px; padding: 8px 13px; }
.server { font-size: 17px; font-weight: 700; line-height: 21px; }
.channel { font-size: 12.5px; }
.count { margin-left: auto; font-size: 13px; white-space: nowrap; }
.members { position: absolute; left: 210px; top: 122px; width: 566px; height: 278px; overflow-y: auto; touch-action: pan-y; scrollbar-width: none;
  display: grid; grid-template-columns: 1fr 1fr; grid-auto-rows: 62px; gap: 8px; align-content: start; }
.member { height: 62px; padding: 8px 12px; gap: 12px; }
.member .av { width: 44px; height: 44px; font-size: 20px; flex: none; }
.member .who { font-size: 17px; }
.icons { margin-left: auto; display: flex; gap: 6px; }
.icons svg { width: 20px; height: 20px; fill: none; stroke: #F84848; stroke-width: 2; stroke-linecap: round; }
img.av { object-fit: cover; }
.who { min-width: 0; font-size: 15px; font-weight: 600; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
