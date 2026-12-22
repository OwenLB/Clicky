// Joue le téléphone et le navigateur du PC contre un Clicky installé. Lancé par verifier.ps1, sous Windows.
import assert from 'node:assert/strict'
import http from 'node:http'
import https from 'node:https'
import os from 'node:os'
import { X509Certificate } from 'node:crypto'

const PC = 'http://127.0.0.1:7891', SETUP = 'http://127.0.0.1:7894'
const step = async (name, f) => { const r = await f(); console.log('ok  ' + name); return r }
const text = async (url, o) => { const r = await fetch(url, o); return { status: r.status, body: await r.text(), type: r.headers.get('content-type') } }

async function alive() {
  for (let i = 0; i < 60; i++) {
    try { if ((await text(PC + '/alive')).body === 'Clicky') return } catch { /* pas encore */ }
    await new Promise((r) => setTimeout(r, 500))
  }
  throw new Error("l'agent ne répond pas")
}
/** Une requête HTTPS où seul le certificat de Clicky est de confiance. */
const phone = (ca, host, path, { method = 'GET', body } = {}) => new Promise((resolve, reject) => {
  const q = https.request({ host: '127.0.0.1', port: 7893, path, method, ca, servername: host, headers: { host, 'content-type': 'application/json' } },
    (r) => { let s = ''; r.on('data', (c) => (s += c)); r.on('end', () => resolve({ status: r.statusCode, body: s })) })
  q.on('error', reject)
  q.end(body)
})
/** fetch interdit de choisir l'en-tête Host. */
const asHost = (host) => new Promise((resolve, reject) => http.get(PC + '/pair', { headers: { host } }, (r) => { r.resume(); resolve(r.statusCode) }).on('error', reject))

await step("l'agent démarre", alive)
await step("l'installation du téléphone est fermée au départ", async () => assert.equal((await text(SETUP + '/')).status, 403))
const page = await step('la page du PC, dans la langue de Windows', async () => {
  const { body } = await text(PC + '/pair')
  assert.match(body, /Connect a phone to Clicky/)
  return body
})
const code = /class="code">(\d{6})</.exec(page)[1]
await step('un autre site ne lit pas la page', async () => assert.equal(await asHost('ailleurs.example'), 404))
await step('la page qui guide le téléphone', async () => {
  const { status, body } = await text(SETUP + '/', { headers: { 'user-agent': 'iPhone' } })
  assert.equal(status, 200)
  assert.match(body, /Certificate Trust Settings/)
})
const ca = await step('le certificat, avec la même empreinte que sur le PC', async () => {
  const r = await fetch(SETUP + '/clicky.crt')
  assert.equal(r.headers.get('content-type'), 'application/x-x509-ca-cert')
  const cert = new X509Certificate(Buffer.from(await r.arrayBuffer()))
  assert.ok(page.replaceAll(' ', '').includes(cert.fingerprint256.replaceAll(':', '')))
  return cert.toString()
})
const host = os.hostname().toLowerCase() + '.local'
await step(`l'application en HTTPS de confiance, sur ${host}`, async () => assert.match((await phone(ca, host, '/')).body, /<div id="app">/))
await step('un autre nom est refusé', () => assert.rejects(phone(ca, 'example.com', '/')))
await step('la page du PC reste invisible du téléphone', async () => assert.equal((await phone(ca, host, '/settings')).status, 404))
await step('le code relie le téléphone', async () => assert.ok(JSON.parse((await phone(ca, host, '/api/pair', { method: 'POST', body: JSON.stringify({ code }) })).body).token))
await step('sans ville choisie, elle suit la position du PC', async () => assert.match(page, /placeholder="(Automatic|Automatique)"/))
await step('un formulaire venu d\'ailleurs est refusé', async () => assert.equal((await text(PC + '/settings', { method: 'POST', body: new URLSearchParams({ lang: 'fr' }), headers: { origin: 'https://ailleurs.example' } })).status, 403))
await step('la ville et la langue, puis le redémarrage', async () => {
  const r = await text(PC + '/settings', { method: 'POST', body: new URLSearchParams({ city: 'Lyon', lang: 'fr' }), headers: { origin: PC } })
  assert.equal(r.status, 200, r.body)
  assert.match(r.body, /restarting/)
  await new Promise((f) => setTimeout(f, 3000))
  await alive()
  const { body } = await text(PC + '/pair')
  assert.match(body, /Relier un téléphone à Clicky/)
  assert.match(body, /value="Lyon"/)
  assert.match(body, /Téléphones reliés : 1/)
})
await step("même certificat après le redémarrage", async () => assert.equal((await phone(ca, host, '/')).status, 200))
await step('quitter', async () => {
  assert.match((await text(PC + '/quit', { method: 'POST', headers: { origin: PC } })).body, /Clicky est arrêté/)
  await new Promise((f) => setTimeout(f, 4000))
  await assert.rejects(text(PC + '/alive'))
})
