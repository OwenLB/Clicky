<script setup lang="ts">
// Premier lancement : on saisit le code à 6 chiffres affiché par l'agent (https://127.0.0.1:7893/pair sur le PC).
// Le QR code, lui, ouvre l'adresse avec ?otp=… et se traite sans rien saisir.
import { ref } from 'vue'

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
      <h1>Appairer ce téléphone</h1>
      <p>Sur le PC, ouvre <b>https://127.0.0.1:7893/pair</b> : un code à 6 chiffres s'affiche (valable 2 minutes).</p>
      <input v-model="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" placeholder="000000" aria-label="Code d'appairage" />
      <div class="error">{{ error }}</div>
      <button type="submit" :disabled="busy || code.length !== 6">{{ busy ? '…' : 'Appairer' }}</button>
    </form>
  </div>
</template>
