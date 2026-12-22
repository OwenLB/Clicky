<script setup lang="ts">
// Clicky : un SVG animé par animation, joué par un <img> (net à toutes les tailles).
// L'animation d'appui se joue par-dessus à chaque appui sur une touche, puis on revient à l'animation de l'agent.
import { computed, ref, watch } from 'vue'
import type { Anim } from '../protocol/messages'
import { durationMs, loops, pressSprite, spriteFor, spriteUrl, type Outfit } from '../sprites'

const props = defineProps<{ anim: Anim; mode: Outfit; pressSeq: number; left: number; top: number }>()

const pressing = ref(false)
const nonce = ref(0)
let timer: ReturnType<typeof setTimeout> | undefined

const base = computed(() => spriteFor(props.anim, props.mode))
const current = computed(() => (pressing.value ? pressSprite(props.mode) : base.value))

// Une animation sans boucle (fête, appui) doit repartir du début à chaque fois : on recrée l'<img>.
watch(base, () => nonce.value++)
watch(
  () => props.pressSeq,
  () => {
    pressing.value = true
    nonce.value++
    clearTimeout(timer)
    timer = setTimeout(() => {
      pressing.value = false
      nonce.value++
    }, durationMs(pressSprite(props.mode)))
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
</script>

<template>
  <img
    :key="key"
    class="clicky"
    :src="spriteUrl(current)"
    :style="{ left: left + 'px', top: top + 'px' }"
    width="128"
    height="128"
    alt=""
    draggable="false"
  />
</template>
