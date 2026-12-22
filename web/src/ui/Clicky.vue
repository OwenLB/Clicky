<script setup lang="ts">
// Clicky : un SVG animé par animation, joué par un <img> (net à toutes les tailles).
// L'animation d'appui se joue par-dessus à chaque appui sur une touche, puis on revient à l'animation de l'agent.
import { computed, ref, shallowRef, watch } from 'vue'
import type { Anim } from '../protocol/messages'
import { durationMs, loops, pressSprite, spriteFor, spriteUrl, type Outfit } from '../sprites'

const props = defineProps<{ anim: Anim; mode: Outfit; pressSeq: number; left: number; top: number }>()

const pressing = ref(false)
const nonce = ref(0)
let timer: ReturnType<typeof setTimeout> | undefined

const base = computed(() => spriteFor(props.anim, props.mode))
// L'appui se joue en entier dans la tenue du départ : la réponse de l'agent arrive en plein milieu.
const pressed = ref<Outfit>(props.mode)
const current = computed(() => (pressing.value ? pressSprite(pressed.value) : base.value))

// Une animation sans boucle (fête, appui) doit repartir du début à chaque fois : on recrée l'<img>.
watch(base, () => pressing.value || nonce.value++)
watch(
  () => props.pressSeq,
  () => {
    pressing.value = true
    pressed.value = props.mode
    nonce.value++
    clearTimeout(timer)
    timer = setTimeout(() => {
      pressing.value = false
      nonce.value++
    }, durationMs(pressSprite(pressed.value)))
  },
)

// L'appui se prépare dès que la tenue change : son dessin est déjà décodé quand le doigt se pose.
let ready: HTMLImageElement | undefined
watch(
  () => props.mode,
  (mode) => {
    ready = new Image()
    ready.src = spriteUrl(pressSprite(mode))
  },
  { immediate: true },
)

const key = computed(() => `${current.value}:${loops(current.value) ? 0 : nonce.value}`)

// L'ancien dessin reste en place tant que le nouveau n'est pas prêt : Clicky ne disparaît jamais entre deux tenues.
interface Layer { id: number; src: string; ready: boolean }
let nextId = 0
const layers = shallowRef<Layer[]>([])
watch(
  key,
  () => {
    // Un dessin encore invisible et déjà dépassé ne sert plus à rien.
    layers.value = [...layers.value.filter((l) => l.ready), { id: nextId++, src: spriteUrl(current.value), ready: false }]
  },
  { immediate: true },
)
async function loaded(id: number, e: Event) {
  await (e.target as HTMLImageElement).decode?.().catch(() => {})
  if (layers.value.some((l) => l.id === id)) layers.value = layers.value.filter((l) => l.id >= id).map((l) => (l.id === id ? { ...l, ready: true } : l))
}
</script>

<template>
  <img
    v-for="l in layers"
    :key="l.id"
    class="clicky"
    :src="l.src"
    :style="{ left: left + 'px', top: top + 'px', opacity: l.ready ? 1 : 0 }"
    width="128"
    height="128"
    alt=""
    draggable="false"
    @load="loaded(l.id, $event)"
  />
</template>
