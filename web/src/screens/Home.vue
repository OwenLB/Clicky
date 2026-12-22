<script setup lang="ts">
// HOME · Accueil : heure, date, agenda du jour, rappels et météo (maquette docs/maquettes/ecrans.html).
import { computed } from 'vue'
import { clock, dateLabel, inLabel } from '../format'
import { agentNow, model } from '../store'
import { tick } from '../ticker'
import { t } from '../i18n'

const home = computed(() => model.snapshot!.home)
const sel = computed(() => model.snapshot!.view.sel)
const now = computed(() => (tick.value, agentNow()))

const events = computed(() => home.value.events.slice(0, 2))
const remaining = computed(() => home.value.tasks.filter((t) => !t.done).length)
const w = computed(() => home.value.weather)
</script>

<template>
  <div class="num" style="position:absolute;left:0;width:320px;top:64px;text-align:center;font-size:90px;font-weight:700;line-height:1">
    {{ clock(now, model.tzOff) }}
  </div>
  <div class="mu" style="position:absolute;left:0;width:320px;top:162px;text-align:center;font-size:14px;letter-spacing:2px;font-weight:600">
    {{ dateLabel(now, model.tzOff) }}
  </div>

  <div class="pc card" style="left:330px;top:60px;width:446px;height:98px">
    <div class="lbl"><span>{{ t('Agenda · aujourd’hui', 'Calendar · today') }}</span></div>
    <div v-if="events.length === 0" class="row mu"><span>{{ t('Rien de prévu', 'Nothing planned') }}</span></div>
    <div v-for="(e, i) in events" :key="e.start" class="row">
      <span>
        <span class="num" :class="i === 0 ? 'or' : 'mu'">{{ clock(e.start * 1000, model.tzOff) }}</span>&nbsp; {{ e.title }}
      </span>
      <span v-if="i === 0" class="mu" style="font-size:13px">{{ inLabel(e.start * 1000, now) }}</span>
    </div>
  </div>

  <div class="pc card" style="left:330px;top:168px;width:446px;height:160px">
    <div class="lbl">
      <span>{{ t('Tâches · Rappels', 'Tasks · Reminders') }}</span>
      <span v-if="home.tasksOk" class="num">{{ remaining }} {{ t(remaining > 1 ? 'restantes' : 'restante', 'left') }}</span>
    </div>
    <div v-if="!home.tasksOk" class="row mu"><span>{{ t('Rappels indisponibles', 'Reminders unavailable') }}</span></div>
    <div v-else-if="home.tasks.length === 0" class="row mu"><span>{{ t('Rien à faire', 'Nothing to do') }}</span></div>
    <div
      v-for="(t, i) in home.tasks.slice(0, 4)"
      :key="t.id"
      class="row"
      :class="{ sel: i === sel, mu: t.done }"
    >
      <span><span class="bx" :class="{ f: t.done }"></span><s v-if="t.done">{{ t.title }}</s><template v-else>{{ t.title }}</template></span>
    </div>
  </div>

  <div class="pc card" style="left:330px;top:338px;width:446px;height:62px">
    <div class="lbl" style="margin:0">
      <span>{{ t('Météo', 'Weather') }}<template v-if="w?.place"> · {{ w.place }}</template></span>
      <span v-if="w?.note" class="or">{{ w.note }}</span>
    </div>
    <div class="num" style="font-size:16px;margin-top:4px">
      <template v-if="w">{{ w.now }}° <span class="mu">↑{{ w.max }}° ↓{{ w.min }}°</span></template>
      <span v-else class="mu" style="font-size:13px">{{ t('Position inconnue : ouvre Clicky sur le PC', 'Location unknown: open Clicky on your PC') }}</span>
    </div>
  </div>
</template>
