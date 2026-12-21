<script setup lang="ts">
// Écrans secondaires de HOME (Agenda, Tâches) et de DEEP WORK (Bilan) : de simples listes de ce que l'agent envoie.
import { computed } from 'vue'
import { clock } from '../format'
import { model } from '../store'

const props = defineProps<{ kind: 'agenda' | 'tasks' | 'recap' }>()
const home = computed(() => model.snapshot!.home)
const focus = computed(() => model.snapshot!.focus)
const sel = computed(() => model.snapshot!.view.sel)
</script>

<template>
  <div class="pc card" style="left:210px;top:56px;width:566px;height:340px">
    <template v-if="props.kind === 'agenda'">
      <div class="lbl"><span>Agenda · prochains événements</span></div>
      <div v-if="home.events.length === 0" class="row mu"><span>Rien de prévu</span></div>
      <div v-for="(e, i) in home.events" :key="e.start" class="row" :class="{ sel: i === sel }">
        <span><span class="num or">{{ clock(e.start * 1000, model.tzOff) }}</span>&nbsp; {{ e.title }}</span>
      </div>
    </template>
    <template v-else-if="props.kind === 'tasks'">
      <div class="lbl"><span>Rappels</span><span class="num">{{ home.tasks.filter((t) => !t.done).length }} restantes</span></div>
      <div v-if="!home.tasksOk" class="row mu"><span>Rappels indisponibles</span></div>
      <div v-for="(t, i) in home.tasks" :key="t.id" class="row" :class="{ sel: i === sel, mu: t.done }">
        <span><span class="bx" :class="{ f: t.done }"></span><s v-if="t.done">{{ t.title }}</s><template v-else>{{ t.title }}</template></span>
      </div>
    </template>
    <template v-else>
      <div class="lbl"><span>Bilan du jour</span></div>
      <div class="pct">{{ focus.count }}<small>séance{{ focus.count > 1 ? 's' : '' }}</small></div>
      <div class="sub" style="margin-top:8px">≈ {{ focus.count * 25 }} min de concentration</div>
    </template>
  </div>
</template>
