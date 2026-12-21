<script setup lang="ts">
// Sans nouvelles de l'agent (ou avant la première connexion) : Clicky s'endort et le dit.
import { computed } from 'vue'
import { spriteUrl } from '../sprites'

const props = defineProps<{ status: 'connecting' | 'offline' | 'rejected' }>()
const text = computed(() =>
  props.status === 'rejected' ? 'téléphone non reconnu' : props.status === 'connecting' ? 'connexion à l\'agent…' : 'agent déconnecté',
)
</script>

<template>
  <div class="overlay">
    <img :src="spriteUrl('sleep')" width="128" height="128" style="image-rendering:pixelated" alt="" draggable="false" />
    <span class="pc chip" style="position:relative"><span>{{ text }}</span></span>
  </div>
</template>
