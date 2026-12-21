// Pour la démo : pas d'appairage, et la page ne garde pas l'écran allumé.
export const tokenStorage = { get: () => 'demo', set: () => {}, clear: () => {} }
export const redeem = async () => ({ ok: false as const, reason: 'network' as const })
export const takeOtpFromUrl = () => null
export function useWakeLock(): void {}
