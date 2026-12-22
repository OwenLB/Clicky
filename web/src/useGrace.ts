// Liaison coupée un instant (retour dans l'application, Wi-Fi qui hoquette) : le dernier écran reste affiché
// le temps de se reconnecter, au lieu de céder la place à « connexion à l'agent… ».
import { onScopeDispose, ref, watch, type Ref } from 'vue'

export const GRACE_MS = 3_000

/** Vrai pendant les 3 s qui suivent la perte de `linked`. */
export function useGrace(linked: Ref<boolean>): Ref<boolean> {
  const held = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined
  watch(
    linked,
    (now, before) => {
      clearTimeout(timer)
      held.value = !now && before
      if (held.value) timer = setTimeout(() => (held.value = false), GRACE_MS)
    },
    { flush: 'sync' }, // avant tout rendu : aucun passage par l'écran de connexion
  )
  onScopeDispose(() => clearTimeout(timer))
  return held
}
