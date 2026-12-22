<script setup lang="ts">
// PC · Refroidissement : les températures lisibles et les ventilateurs (tr/min et consigne).
import { computed } from 'vue'
import { model } from '../store'
import { num, probe, t } from '../i18n'

const hw = computed(() => model.snapshot!.hw)
const temps = computed(() => (hw.value.temps ?? []).slice(0, 6))
const fans = computed(() =>
  (hw.value.fans ?? []).slice(0, 4).map((f) => ({ ...f, short: /GPU Fan/i.test(f.name) ? 'GPU' : f.name.split(' · ').pop()! })),
)
// Rouge au seuil d'alerte (propre à chaque sonde), orange à moins de 10° de lui.
const color = (c: number, limit = 90) => (c >= limit ? '#F84848' : c >= limit - 10 ? '#FF7A2F' : '#F0E8D8')
const time = (s: number) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`
</script>

<template>
  <div class="pc card" style="left:210px;top:56px;width:278px;height:344px">
    <div class="lbl"><span>{{ t('Températures', 'Temperatures') }}</span></div>
    <div v-for="x in temps" :key="x.name" style="margin:4px 0 12px">
      <div class="li" style="padding:0 0 5px">
        <span>{{ probe(x.name) }}</span>
        <span class="num" :style="{ color: x.c != null ? color(x.c, x.limit ?? undefined) : '#A0A0A0' }">{{ x.c != null ? x.c + '°' : t('illisible', 'unreadable') }}</span>
      </div>
      <div class="bar"><div :style="{ width: Math.min(100, x.c ?? 0) + '%', background: color(x.c ?? 0, x.limit ?? undefined) }"></div></div>
    </div>
  </div>

  <div class="pc card" style="left:498px;top:56px;width:278px;height:344px">
    <div class="lbl"><span>{{ t('Ventilateurs', 'Fans') }}</span></div>
    <div v-for="f in fans" :key="f.id" style="margin:6px 0 16px">
      <div class="li" style="padding:0 0 4px">
        <span class="one">{{ f.short }}</span>
        <span v-if="f.pct != null" class="mu num">{{ f.pct }} %</span>
      </div>
      <div v-if="f.rpm > 0" class="num" style="font-size:19px;font-weight:700">{{ num(f.rpm) }} <span class="mu" style="font-size:11px;font-weight:400">{{ t('tr/min', 'rpm') }}</span></div>
      <div v-else>
        <div class="num" style="font-size:19px;font-weight:700">{{ t('à l’arrêt', 'stopped') }}</div>
        <div class="mu" style="font-size:11.5px;margin-top:2px">{{ t('Normal au repos : ils démarrent quand ça chauffe.', 'Normal when idle: they start when it heats up.') }}</div>
      </div>
    </div>
    <div v-if="!fans.length" class="mu" style="font-size:13px">{{ t('Aucun ventilateur lisible', 'No readable fan') }}</div>
    <div class="record">
      <div class="lbl"><span>{{ t('Enregistrement', 'Recording') }}</span></div>
      <div v-if="hw.rec != null" style="color:#F84848;font-weight:700">● {{ t('En cours', 'Running') }} · <span class="num">{{ time(hw.rec) }}</span></div>
      <div v-else-if="hw.lastRecord" style="font-size:12.5px">{{ hw.lastRecord }}</div>
      <div v-else class="mu" style="font-size:12.5px">{{ t('Touche 3 pour enregistrer les performances.', 'Key 3 records performance.') }}</div>
    </div>
  </div>
</template>

<style scoped>
.bar { height: 8px; border-radius: 4px; background: #2c2c2c; overflow: hidden; }
.bar div { height: 100%; }
.record { position: absolute; left: 15px; right: 15px; bottom: 14px; }
.one { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
</style>
