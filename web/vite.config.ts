import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vitest/config'

// En développement, Vite sert l'interface et relaie /ws et /api vers l'agent (certificat mkcert de confiance
// côté PC ; `secure: false` évite d'exiger que Node connaisse l'autorité).
const agent = process.env.CLICKY_AGENT ?? 'https://127.0.0.1:7893'

export default defineConfig({
  plugins: [vue()],
  server: {
    host: true,
    fs: { allow: ['..'] }, // les sprites vivent dans ../firmware/assets/sprites
    proxy: {
      '/ws': { target: agent, ws: true, secure: false },
      '/api': { target: agent, secure: false },
    },
  },
  build: { target: 'es2022', chunkSizeWarningLimit: 800 },
  test: { include: ['tests/**/*.test.ts'], setupFiles: ['tests/setup.ts'] },
})
