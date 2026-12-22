<script setup lang="ts">
// Écrans secondaires de HOME (Agenda, Tâches) : de simples listes de ce que l'agent envoie.
import { computed } from 'vue'
import { clock } from '../format'
import { model } from '../store'
import { t } from '../i18n'

const props = defineProps<{ kind: 'agenda' | 'tasks' }>()
const home = computed(() => model.snapshot!.home)
const sel = computed(() => model.snapshot!.view.sel)
</script>

<template>
  <div class="pc card" style="left:210px;top:56px;width:566px;height:340px">
    <template v-if="props.kind === 'agenda'">
      <div class="lbl"><span>{{ t('Agenda · prochains événements', 'Calendar · next events') }}</span></div>
      <div v-if="home.events.length === 0" class="row mu"><span>{{ t('Rien de prévu', 'Nothing planned') }}</span></div>
      <div v-for="(e, i) in home.events" :key="e.start" class="row" :class="{ sel: i === sel }">
        <span><span class="num or">{{ clock(e.start * 1000, model.tzOff) }}</span>&nbsp; {{ e.title }}</span>
      </div>
    </template>
    <template v-else>
      <div class="lbl"><span>{{ t('Rappels', 'Reminders') }}</span><span class="num">{{ home.tasks.filter((t) => !t.done).length }} {{ t('restantes', 'left') }}</span></div>
      <div v-if="!home.tasksOk" class="row mu"><span>{{ t('Rappels indisponibles', 'Reminders unavailable') }}</span></div>
      <div v-for="(t, i) in home.tasks" :key="t.id" class="row" :class="{ sel: i === sel, mu: t.done }">
        <span><span class="bx" :class="{ f: t.done }"></span><s v-if="t.done">{{ t.title }}</s><template v-else>{{ t.title }}</template></span>
      </div>
    </template>
  </div>
</template>
