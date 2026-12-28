// @vitest-environment happy-dom
// La page de présentation et ses pages d'usage : de quoi être trouvées, et aucun lien interne cassé.
import { existsSync, readFileSync, statSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

const site = resolve(__dirname, '../../site')
const read = (p: string) => readFileSync(resolve(site, p), 'utf8')
const urls = [...read('sitemap.xml').matchAll(/<loc>(.*?)<\/loc>/g)].map((m) => new URL(m[1]!))
const fileOf = (path: string) => {
  const f = resolve(site, '.' + path)
  return existsSync(f) && statSync(f).isDirectory() ? resolve(f, 'index.html') : f
}
const page = (path: string) => new DOMParser().parseFromString(readFileSync(fileOf(path), 'utf8'), 'text/html')
const meta = (d: Document, key: string) => d.querySelector(`meta[name="${key}"], meta[property="${key}"]`)?.getAttribute('content') ?? ''

describe('référencement', () => {
  it.each(urls.map((u) => u.pathname))('%s', (path) => {
    const d = page(path)
    const url = urls[0]!.origin + path
    expect(d.title.length).toBeLessThanOrEqual(65)
    expect(meta(d, 'description').length).toBeGreaterThan(70)
    expect(meta(d, 'description').length).toBeLessThanOrEqual(160)
    expect(d.querySelectorAll('h1')).toHaveLength(1)
    expect(d.querySelector('link[rel=canonical]')?.getAttribute('href')).toBe(url)
    expect(meta(d, 'og:url')).toBe(url)
    expect(existsSync(fileOf(new URL(meta(d, 'og:image')).pathname))).toBe(true)
    for (const s of d.querySelectorAll('script[type="application/ld+json"]')) JSON.parse(s.textContent!)
    for (const e of d.querySelectorAll('a[href], img[src], link[rel=stylesheet], iframe[src]')) {
      const to = new URL(e.getAttribute('href') ?? e.getAttribute('src')!, url)
      if (to.origin !== urls[0]!.origin) continue
      expect(existsSync(fileOf(to.pathname)), to.pathname).toBe(true)
      if (to.hash && !to.pathname.startsWith('/app/')) expect(page(to.pathname).getElementById(to.hash.slice(1)), to.href).not.toBeNull()
    }
  })

  it('chaque page a son titre et sa description, et robots.txt donne le plan du site', () => {
    const all = urls.map((u) => page(u.pathname))
    expect(new Set(all.map((d) => d.title)).size).toBe(urls.length)
    expect(new Set(all.map((d) => meta(d, 'description'))).size).toBe(urls.length)
    expect(read('robots.txt')).toContain(`Sitemap: ${urls[0]!.origin}/sitemap.xml`)
  })
})

describe('installation', () => {
  it('les commandes de la page sont celles du README', () => {
    const readme = readFileSync(resolve(site, '../README.md'), 'utf8').replaceAll('\r\n', '\n')
    const blocks = [...page('/').querySelectorAll('.path pre')].map((e) => e.textContent!)
    expect(blocks.length).toBeGreaterThan(0)
    for (const b of blocks) expect(readme).toContain('```powershell\n' + b.replaceAll('\r\n', '\n') + '\n```')
  })
})
