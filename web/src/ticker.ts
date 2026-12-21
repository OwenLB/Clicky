// Une pulsation par seconde : les écrans qui affichent l'heure ou un compte à rebours en dépendent.
import { ref } from 'vue'

export const tick = ref(0)
setInterval(() => tick.value++, 1000)
