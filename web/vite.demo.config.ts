// La démo de la page de présentation (site/) : npm run demo.
// Vraie application, faux agent (demo/). Tout tient dans site/app/index.html ; sprites et polices sont partagés avec la page.
import vue from '@vitejs/plugin-vue'
import { copyFileSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'

const at = (p: string) => fileURLToPath(new URL(p, import.meta.url))
const STILLS = ['idle', 'think', 'alert', 'celebrate', 'sleep', ...['home', 'deep', 'ready', 'break', 'dev', 'discord', 'mute', 'deaf', 'game', 'music', 'chill', 'pc'].map((m) => `mode_${m}`)]

export default defineConfig({
  publicDir: false,
  plugins: [
    vue(),
    {
      name: 'clicky-demo',
      closeBundle() {
        const js = readFileSync(at('../site/app/demo.js'), 'utf8').replaceAll('</script', '<\\/script')
        const css = readFileSync(at('../site/app/demo.css'), 'utf8')
        writeFileSync(at('../site/app/index.html'), `<!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Clicky, démo</title>
<style>${css}</style></head>
<body><div id="app"></div><script>${js}</script></body></html>
`)
        rmSync(at('../site/app/demo.js'))
        rmSync(at('../site/app/demo.css'))
        // Images fixes de la page, pour qui a demandé moins d'animations.
        mkdirSync(at('../site/clicky'), { recursive: true })
        for (const n of STILLS) copyFileSync(at(`../firmware/assets/sprites/png/frames/${n}_0.png`), at(`../site/clicky/${n}.png`))
        copyFileSync(at('public/favicon.png'), at('../site/favicon.png'))
      },
    },
  ],
  resolve: {
    alias: [
      { find: './link/AgentLink', replacement: at('demo/AgentLink.ts') },
      { find: './link/pairing', replacement: at('demo/stubs.ts') },
      { find: './useWakeLock', replacement: at('demo/stubs.ts') },
    ],
  },
  experimental: { renderBuiltUrl: (file) => '../' + file },
  build: {
    target: 'es2022',
    outDir: at('../site'),
    emptyOutDir: false,
    assetsInlineLimit: 0,
    cssCodeSplit: false,
    modulePreload: false,
    rollupOptions: {
      input: at('demo/main.ts'),
      output: {
        format: 'iife',
        entryFileNames: 'app/demo.js',
        assetFileNames: (a) => {
          const n = a.names[0] ?? ''
          return n.endsWith('.css') ? 'app/demo.css' : n.endsWith('.svg') ? 'clicky/[name][extname]' : 'fonts/[name][extname]'
        },
      },
    },
  },
})
