// Appairage : l'agent donne un QR code (jeton à usage unique, dans l'adresse : ?otp=…) et un code à 6 chiffres.
// On l'échange contre un jeton de session, gardé sur le téléphone.

const KEY = 'clicky.token'

export const tokenStorage = {
  get: (): string | null => localStorage.getItem(KEY),
  set: (t: string): void => localStorage.setItem(KEY, t),
  clear: (): void => localStorage.removeItem(KEY),
}

export type RedeemResult = { ok: true; token: string } | { ok: false; reason: 'refused' | 'locked' | 'network' }

export async function redeem(secret: { otp: string } | { code: string }, fetcher: typeof fetch = fetch): Promise<RedeemResult> {
  try {
    const r = await fetcher('/api/pair', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify(secret),
    })
    if (r.status === 429) return { ok: false, reason: 'locked' }
    if (!r.ok) return { ok: false, reason: 'refused' }
    const body = (await r.json()) as { token?: string }
    return body.token ? { ok: true, token: body.token } : { ok: false, reason: 'refused' }
  } catch {
    return { ok: false, reason: 'network' }
  }
}

/** Récupère le jeton du QR code dans l'adresse et l'en retire (il ne doit pas rester dans l'historique). */
export function takeOtpFromUrl(loc: Location = location, hist: History = history): string | null {
  const url = new URL(loc.href)
  const otp = url.searchParams.get('otp')
  if (otp) {
    url.searchParams.delete('otp')
    hist.replaceState(null, '', url.pathname + url.search + url.hash)
  }
  return otp
}
