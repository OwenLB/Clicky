<script setup lang="ts">
// Premier lancement : on saisit le code à 6 chiffres affiché par l'agent (http://127.0.0.1:7891/pair sur le PC).
// Le QR code, lui, ouvre l'adresse avec ?otp=… et se traite sans rien saisir.
import { ref } from 'vue'
import { t } from '../i18n'

defineProps<{ error: string; busy: boolean }>()
const emit = defineEmits<{ submit: [code: string] }>()
const code = ref('')

function submit() {
  if (/^\d{6}$/.test(code.value)) emit('submit', code.value)
}
</script>

<template>
  <div class="pairing">
    <form class="box" @submit.prevent="submit">
      <h1>{{ t('Appairer ce téléphone', 'Connect this phone') }}</h1>
      <p>{{ t('Sur le PC, ouvre Clicky depuis le menu Démarrer, ou l’adresse', 'On your PC, open Clicky from the Start menu, or go to') }} <b>http://127.0.0.1:7891/pair</b>. {{ t('Un code à 6 chiffres s’affiche.', 'A 6-digit code appears.') }}</p>
      <input v-model="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" placeholder="000000" :aria-label="t('Code d’appairage', 'Pairing code')" />
      <div class="error">{{ error }}</div>
      <button type="submit" :disabled="busy || code.length !== 6">{{ busy ? '…' : t('Appairer', 'Connect') }}</button>
    </form>
  </div>
</template>
