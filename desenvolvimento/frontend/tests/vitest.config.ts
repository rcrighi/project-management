import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'

const app = (p: string) => fileURLToPath(new URL(`../app/${p}`, import.meta.url))
const own = (p: string) => fileURLToPath(new URL(`./${p}`, import.meta.url))

// O código do app é testado a partir deste projeto; vue/vue-router são resolvidos
// daqui para que o app não precise ter node_modules instalado.
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: [
      { find: '@', replacement: app('src') },
      { find: /^vue$/, replacement: own('node_modules/vue/dist/vue.runtime.esm-bundler.js') },
      { find: /^vue-router$/, replacement: own('node_modules/vue-router') },
      // O Mermaid desenha SVG (precisa de layout real, que o jsdom não tem): nos testes entra um substituto.
      { find: /^mermaid$/, replacement: own('src/stubs/mermaid.ts') },
    ],
  },
  server: { fs: { allow: ['..'] } },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
  },
})
