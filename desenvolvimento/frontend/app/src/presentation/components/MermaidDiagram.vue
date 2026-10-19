<script setup lang="ts">
import { useI18n } from '../i18n'
import { onBeforeUnmount, ref, watch } from 'vue'
const { tr, tl } = useI18n()

const props = defineProps<{ code: string }>()

const svg = ref('')
const error = ref('')
const loading = ref(true)
const showSource = ref(false)
const copied = ref(false)

type Mermaid = typeof import('mermaid').default
let mermaidPromise: Promise<Mermaid> | undefined
let seq = 0
let alive = true
onBeforeUnmount(() => { alive = false })

/** O Mermaid é grande: só é baixado quando existe um diagrama para desenhar. */
function loadMermaid(): Promise<Mermaid> {
  mermaidPromise ??= import('mermaid').then((m) => {
    m.default.initialize({
      startOnLoad: false,
      // 'strict' sanitiza os rótulos e desativa cliques/HTML: o texto do diagrama vem da IA e pode ter sido influenciado pelo conteúdo do repositório.
      securityLevel: 'strict',
      theme: 'base',
      fontFamily: 'inherit',
      themeVariables: {
        primaryColor: '#f3e8f6', primaryBorderColor: '#6e3f75', primaryTextColor: '#2b1531', lineColor: '#8d8782',
        secondaryColor: '#e8f1fb', tertiaryColor: '#fdf3d6', fontSize: '14px',
      },
      flowchart: { useMaxWidth: true, htmlLabels: true },
    })
    return m.default
  })
  return mermaidPromise
}

async function draw() {
  loading.value = true
  error.value = ''
  svg.value = ''
  const id = `kronyx-mermaid-${++seq}-${Math.random().toString(36).slice(2, 8)}`
  try {
    const mermaid = await loadMermaid()
    const out = await mermaid.render(id, props.code)
    if (alive) svg.value = out.svg
  } catch (e) {
    if (alive) error.value = e instanceof Error ? e.message.split('\n')[0] : tl('Sintaxe de diagrama inválida.')
    document.getElementById(`d${id}`)?.remove() // o Mermaid deixa um elemento de erro solto no documento
    document.getElementById(id)?.remove()
  } finally {
    if (alive) loading.value = false
  }
}

watch(() => props.code, draw, { immediate: true })

async function copy() {
  try { await navigator.clipboard.writeText(props.code); copied.value = true; setTimeout(() => (copied.value = false), 1800) } catch { /* sem permissão */ }
}

function download() {
  const blob = new Blob([svg.value], { type: 'image/svg+xml;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'diagrama.svg'
  a.click()
  URL.revokeObjectURL(url)
}
</script>

<template>
  <figure class="mmd" :class="{ 'is-error': !!error }" data-test="mermaid">
    <figcaption class="mmd-bar">
      <span class="mmd-tag"><svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="3" width="7" height="7" rx="1" /><rect x="14" y="14" width="7" height="7" rx="1" /><path d="M10 6.5h4a3 3 0 0 1 3 3V14" /></svg>{{ tr('mermaidDiagram.diagrama') }}</span>
      <span class="mmd-actions">
        <button type="button" class="mmd-btn" data-test="mermaid-toggle" :aria-pressed="showSource" @click="showSource = !showSource">{{ showSource ? tl('Ocultar código') : tl('Ver código') }}</button>
        <button type="button" class="mmd-btn" data-test="mermaid-copy" @click="copy">{{ copied ? 'Copiado ✓' : tl('Copiar código') }}</button>
        <button v-if="svg" type="button" class="mmd-btn" data-test="mermaid-download" @click="download">{{ tr('mermaidDiagram.baixarSvg') }}</button>
      </span>
    </figcaption>

    <div v-if="loading" class="mmd-loading" data-test="mermaid-loading" role="status" :aria-label="tr('mermaidDiagram.desenhandoODiagrama')"><i /><i /><i /></div>
    <!-- O SVG é gerado pelo Mermaid em modo 'strict' (rótulos sanitizados, sem scripts nem cliques). -->
    <div v-else-if="svg" class="mmd-canvas" data-test="mermaid-svg" v-html="svg" />
    <p v-else-if="error" class="mmd-error" role="alert" data-test="mermaid-error">{{ tr('mermaidDiagram.naoFoiPossivelDesenharO', { error }) }}</p>

    <pre v-if="showSource || error" class="mmd-source" data-test="mermaid-source"><code>{{ code }}</code></pre>
  </figure>
</template>

<style scoped>
.mmd { margin: 0.9rem 0; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.mmd.is-error { border-color: var(--c-danger-border); }
.mmd-bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.4rem; padding: 0.4rem 0.8rem; background: linear-gradient(135deg, var(--c-primary-50), transparent); border-bottom: 1px solid var(--c-border); }
.mmd-tag { display: inline-flex; align-items: center; gap: 0.4rem; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.mmd-actions { display: inline-flex; flex-wrap: wrap; gap: 0.35rem; }
.mmd-btn { padding: 0.2rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.mmd-btn:hover, .mmd-btn[aria-pressed='true'] { color: #fff; background: var(--c-primary); }
.mmd-canvas { padding: 1rem; overflow-x: auto; text-align: center; }
.mmd-canvas :deep(svg) { max-width: 100%; height: auto; }
.mmd-loading { display: grid; gap: 0.5rem; padding: 1rem; }
.mmd-loading i { display: block; height: 1.1rem; border-radius: 8px; background: linear-gradient(90deg, var(--c-surface-3), var(--c-surface-2), var(--c-surface-3)); background-size: 200% 100%; animation: mmd-shimmer 1.2s linear infinite; }
.mmd-loading i:nth-child(2) { width: 70%; } .mmd-loading i:nth-child(3) { width: 45%; }
@keyframes mmd-shimmer { to { background-position: -200% 0; } }
.mmd-error { margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); }
.mmd-source { margin: 0; padding: 0.8rem 1rem; overflow-x: auto; font-size: 0.82rem; line-height: 1.5; color: #e9e3f0; background: #1f1826; }
.mmd-source code { font-family: var(--font-mono); white-space: pre; }
@media (prefers-reduced-motion: reduce) { .mmd-loading i { animation: none; } }
</style>
