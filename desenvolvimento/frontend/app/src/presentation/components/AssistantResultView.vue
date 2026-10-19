<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref } from 'vue'
import { actionInfo, type AssistantResult } from '@/domain/ai/Assistant'
import { providerInfo } from '@/domain/ai/AiAccount'
import { splitMarkdown } from '@/domain/ai/Markdown'
import MermaidDiagram from './MermaidDiagram.vue'
const { tr, trn, tl } = useI18n()

const props = defineProps<{ result: AssistantResult }>()
const parts = computed(() => splitMarkdown(props.result.content))
const info = computed(() => actionInfo(props.result.action))
const copied = ref(false)

async function copy() {
  try { await navigator.clipboard.writeText(props.result.content); copied.value = true; setTimeout(() => (copied.value = false), 1800) } catch { /* sem permissão */ }
}
function download() {
  const blob = new Blob([props.result.content], { type: 'text/markdown;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = `${info.value.title.toLowerCase().replace(/\s+/g, '-')}.md`
  a.click()
  URL.revokeObjectURL(url)
}
</script>

<template>
  <article class="ar" data-test="assistant-result">
    <header class="ar-head">
      <div class="ar-meta">
        <b>{{ info.title }}</b>
        <small>{{ providerInfo(result.provider).label }} · {{ result.model }} · {{ (result.durationMs / 1000).toFixed(1) }} s</small>
      </div>
      <div class="ar-actions">
        <button type="button" class="ar-btn" data-test="result-copy" @click="copy">{{ copied ? 'Copiado ✓' : tl('Copiar') }}</button>
        <button type="button" class="ar-btn" data-test="result-download" @click="download">{{ tr('assistantResult.baixarMd') }}</button>
      </div>
    </header>
    <p v-if="result.warning" class="ar-warn" role="status" data-test="result-warning">{{ result.warning }}</p>
    <div class="ar-body md" data-test="result-body">
      <template v-for="(part, i) in parts" :key="i">
        <!-- O HTML vem de renderMarkdown, que escapa todo o texto antes de aplicar a formatação. -->
        <div v-if="part.kind === 'html'" class="md-part" v-html="part.html" />
        <MermaidDiagram v-else :code="part.code" />
      </template>
    </div>
    <section v-if="result.repositories?.length" class="ar-sources" data-test="result-sources">
      <h3>{{ tr('assistantResult.fontesAnalisadas') }}</h3>
      <p>{{ tr('assistantResult.oQueFoiLidoDos') }}</p>
      <details v-for="r in result.repositories" :key="r.url" class="ar-source" :class="{ 'is-off': r.status !== 'Ok' }" data-test="result-source">
        <summary>
          <b>{{ r.name }}</b>
          <span v-if="r.status === 'Ok'">{{ tr('assistantResult.branch') }} <code>{{ r.branch }}</code> · {{ trn('assistantResult.filesSent', r.filesSent.length, { total: r.filesInRepository, more: r.treeTruncated ? '+' : '' }) }}<template v-if="r.secretsHidden">{{ ' ' + tr('assistantResult.secretshiddenSegredoSOcultadoS', { secretsHidden: r.secretsHidden }) }}</template></span>
          <span v-else class="ar-source-bad">{{ tr('assistantResult.naoLidoMessage', { message: r.message }) }}</span>
        </summary>
        <ul v-if="r.filesSent.length"><li v-for="f in r.filesSent" :key="f"><code>{{ f }}</code></li></ul>
        <p v-else-if="r.status === 'Ok'" class="ar-source-none">{{ tr('assistantResult.somenteAEstruturaOHistorico') }}</p>
      </details>
    </section>
    <footer class="ar-foot">{{ tr('assistantResult.geradoPorIaAPartir') }}</footer>
  </article>
</template>

<style scoped>
.ar { overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); animation: ar-in 0.3s var(--ease); }
@keyframes ar-in { from { opacity: 0; transform: translateY(8px); } to { opacity: 1; transform: none; } }
.ar-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.6rem; padding: 0.8rem 1.2rem; background: linear-gradient(135deg, var(--c-primary-50), transparent 80%); border-bottom: 1px solid var(--c-border); }
.ar-meta b { display: block; color: var(--c-primary); }
.ar-meta small { color: var(--c-text-faint); }
.ar-actions { display: flex; gap: 0.4rem; }
.ar-btn { padding: 0.3rem 0.85rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.ar-btn:hover { color: #fff; background: var(--c-primary); }
.ar-warn { margin: 0; padding: 0.55rem 1.2rem; font-size: var(--fs-sm); font-weight: 600; color: var(--t-warn-fg); background: var(--t-warn-bg); border-bottom: 1px solid var(--t-warn-bd); }
.ar-body { padding: 1.1rem 1.4rem 1.3rem; font-size: var(--fs-body); line-height: 1.65; color: var(--c-text); overflow-wrap: anywhere; }
.ar-foot { padding: 0.6rem 1.2rem; font-size: var(--fs-xs); color: var(--c-text-faint); background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
.md :deep(h2) { margin: 1.4rem 0 0.5rem; font-size: 1.15rem; font-weight: 800; color: var(--c-primary); }
.md > .md-part:first-child :deep(h2:first-child), .md > .md-part:first-child :deep(h3:first-child) { margin-top: 0; }
.md :deep(h3) { margin: 1.1rem 0 0.4rem; font-size: 1rem; font-weight: 800; color: var(--c-ink); }
.md :deep(h4), .md :deep(h5) { margin: 0.9rem 0 0.3rem; font-size: var(--fs-body); font-weight: 700; color: var(--c-ink); }
.md :deep(p) { margin: 0.4rem 0; }
.md :deep(ul), .md :deep(ol) { margin: 0.4rem 0; padding-left: 1.4rem; }
.md :deep(li) { margin: 0.2rem 0; }
.md :deep(code) { padding: 0.05rem 0.35rem; font-family: var(--font-mono); font-size: 0.88em; background: var(--c-surface-3); border-radius: 4px; }
.ar-sources { padding: 0.9rem 1.4rem 1rem; border-top: 1px solid var(--c-border); background: var(--c-surface-2); }
.ar-sources h3 { margin: 0; font-size: 0.78rem; font-weight: 800; letter-spacing: 0.07em; text-transform: uppercase; color: var(--c-text-muted); }
.ar-sources > p { margin: 0.15rem 0 0.6rem; font-size: var(--fs-xs); color: var(--c-text-faint); }
.ar-source { margin-top: 0.4rem; padding: 0.45rem 0.8rem; font-size: var(--fs-sm); background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.ar-source.is-off { border-style: dashed; }
.ar-source summary { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.2rem 0.7rem; cursor: pointer; }
.ar-source summary span { font-size: var(--fs-xs); color: var(--c-text-muted); }
.ar-source-bad { color: var(--c-danger) !important; }
.ar-source ul { display: flex; flex-wrap: wrap; gap: 0.3rem 0.5rem; margin: 0.5rem 0 0.2rem; padding: 0; list-style: none; }
.ar-source li code { padding: 0.05rem 0.45rem; font-family: var(--font-mono); font-size: 0.74rem; background: var(--c-surface-3); border-radius: 6px; }
.ar-source-none { margin: 0.4rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.md :deep(pre.md-code) { position: relative; margin: 0.7rem 0; padding: 0.8rem 1rem; overflow-x: auto; font-size: 0.85rem; line-height: 1.5; color: #e9e3f0; background: #1f1826; border-radius: var(--radius-md); }
.md :deep(pre.md-code[data-lang])::before { content: attr(data-lang); position: absolute; top: 0.3rem; right: 0.6rem; font-family: var(--font-mono); font-size: 0.66rem; letter-spacing: 0.06em; text-transform: uppercase; color: #ffffff80; }
.md :deep(pre.md-code code) { padding: 0; font-size: inherit; color: inherit; white-space: pre; background: none; }
.md :deep(hr) { margin: 1rem 0; border: 0; border-top: 1px solid var(--c-border); }
.md :deep(.md-table) { margin: 0.7rem 0; overflow-x: auto; border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.md :deep(table) { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
.md :deep(th) { padding: 0.5rem 0.7rem; text-align: left; white-space: nowrap; color: var(--c-primary); background: var(--c-primary-50); }
.md :deep(td) { padding: 0.5rem 0.7rem; vertical-align: top; border-top: 1px solid var(--c-border); }
@media (prefers-reduced-motion: reduce) { .ar { animation: none; } }
</style>
