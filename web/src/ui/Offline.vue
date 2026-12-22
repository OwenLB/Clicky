<script setup lang="ts">
// Sans nouvelles de l'agent (ou avant la première connexion) : Clicky s'endort et le dit.
import { computed } from 'vue'
import { spriteUrl } from '../sprites'
import { t } from '../i18n'

const props = defineProps<{ status: 'connecting' | 'offline' | 'rejected' }>()
const text = computed(() =>
  props.status === 'rejected' ? t('téléphone non reconnu', 'phone not recognised') : props.status === 'connecting' ? t('connexion à l\'agent…', 'connecting to your PC…') : t('agent déconnecté', 'PC disconnected'),
)
</script>

<template>
  <div class="overlay">
    <img :src="spriteUrl('sleep')" width="128" height="128" style="image-rendering:pixelated" alt="" draggable="false" />
    <span class="pc chip" style="position:relative"><span>{{ text }}</span></span>
  </div>
</template>
