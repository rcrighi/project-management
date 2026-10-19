<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { formatBR } from '@/domain/schedules/dates'
import {
  buildExport, csvTemplate, detectFormat, FORMAT_LABELS, IMPORT_ACCEPT, parseImport, summarizeImport,
  type ExportFormat, type ImportResult,
} from '@/domain/schedules/Interchange'
import type { Schedule } from '@/domain/schedules/Schedule'
import { formatDuration } from '@/domain/schedules/ScheduleRules'
import type { ImportMode, useScheduleImport } from '../composables/useScheduleImport'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; schedule: Schedule | null; importer: ReturnType<typeof useScheduleImport> }>()
const emit = defineEmits<{ close: []; import: [result: ImportResult, mode: ImportMode] }>()

const tab = ref<'export' | 'import'>('export')
const exported = ref<ExportFormat | null>(null)
const exportError = ref('')

const taskCount = computed(() => props.schedule?.tasks.length ?? 0)

const FORMATS: { id: ExportFormat; title: string; text: string; exts: string; tone: string; glyph: string }[] = [
  { id: 'msproject', title: 'MS Project', text: tl('XML do Project com hierarquia, predecessoras (FS, SS, FF, SF), defasagens, recursos e % concluído. Abre no MS Project, ProjectLibre e similares.'), exts: '.xml', tone: 'var(--tone-green)', glyph: 'P' },
  { id: 'xlsx', title: 'Excel', text: tl('Planilha formatada com todas as colunas do cronograma, pronta para filtros, tabelas dinâmicas e gráficos.'), exts: '.xlsx', tone: 'var(--tone-blue)', glyph: 'X' },
  { id: 'csv', title: 'CSV', text: tl('Texto separado por ponto e vírgula, com acentuação correta no Excel em português. Ideal para integrar com outros sistemas.'), exts: '.csv', tone: 'var(--tone-amber)', glyph: 'C' },
  { id: 'ics', title: 'iCalendar', text: tl('Um evento de dia inteiro por tarefa, para ver o cronograma no Google Agenda, Outlook ou Apple Calendar.'), exts: '.ics', tone: 'var(--tone-rose)', glyph: 'i' },
]

function download(name: string, mime: string, data: string | Uint8Array) {
  const url = URL.createObjectURL(new Blob([data as BlobPart], { type: mime }))
  const a = document.createElement('a')
  a.href = url
  a.download = name
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

function exportAs(format: ExportFormat) {
  if (!props.schedule) return
  exportError.value = ''
  try {
    const file = buildExport(format, props.schedule)
    download(file.filename, file.mime, file.data)
    exported.value = format
  } catch (e) {
    exportError.value = e instanceof Error ? e.message : tl('Não foi possível gerar o arquivo.')
  }
}

// ---- importação ----
const result = ref<ImportResult | null>(null)
const fileName = ref('')
const parseError = ref('')
const parsing = ref(false)
const dragging = ref(false)
const mode = ref<ImportMode>('append')
const fileInput = ref<HTMLInputElement>()

async function pick(file: File | undefined) {
  if (!file) return
  parseError.value = ''
  result.value = null
  fileName.value = file.name
  parsing.value = true
  props.importer.reset()
  try {
    detectFormat(file.name)
    if (file.size > 15 * 1024 * 1024) throw new Error(tl('O arquivo é grande demais (limite de 15 MB).'))
    result.value = await parseImport(file.name, new Uint8Array(await file.arrayBuffer()))
  } catch (e) {
    parseError.value = e instanceof Error ? e.message : tl('Não foi possível ler o arquivo.')
  } finally {
    parsing.value = false
  }
}
const onDrop = (e: DragEvent) => { dragging.value = false; void pick(e.dataTransfer?.files?.[0]) }
const onFile = (e: Event) => { const el = e.target as HTMLInputElement; void pick(el.files?.[0]); el.value = '' }

function clearFile() {
  result.value = null
  fileName.value = ''
  parseError.value = ''
  props.importer.reset()
}

const summary = computed(() => (result.value ? summarizeImport(result.value.tasks) : null))
const previewRows = computed(() => (result.value?.tasks ?? []).slice(0, 200))
const progress = computed(() => (props.importer.total.value ? Math.min(100, Math.round((props.importer.done.value / props.importer.total.value) * 100)) : 0))
const hasExisting = computed(() => taskCount.value > 0)
const confirmReplace = ref(false)

function start() {
  if (!result.value) return
  if (mode.value === 'replace' && hasExisting.value && !confirmReplace.value) { confirmReplace.value = true; return }
  confirmReplace.value = false
  emit('import', result.value, mode.value)
}
watch(mode, () => { confirmReplace.value = false })

function downloadTemplate() {
  download('modelo-cronograma.csv', 'text/csv;charset=utf-8', csvTemplate())
}

function requestClose() {
  if (!props.importer.running.value) emit('close')
}
function onKey(e: KeyboardEvent) { if (e.key === 'Escape') requestClose() }
watch(() => props.open, (o) => {
  if (o) window.addEventListener('keydown', onKey)
  else window.removeEventListener('keydown', onKey)
  if (o) { exported.value = null; exportError.value = ''; confirmReplace.value = false; if (!props.importer.running.value && props.importer.finished.value) { clearFile() } }
}, { immediate: true })
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="ix-backdrop" data-test="interchange-panel" @click.self="requestClose">
      <div class="ix" role="dialog" aria-modal="true" :aria-label="tr('scheduleInterchangePanel.importarEExportarCronograma')">
        <header class="ix-head">
          <div>
            <p class="ix-eyebrow">{{ tr('scheduleInterchangePanel.intercambioDeDados') }}</p>
            <h2>{{ tr('scheduleInterchangePanel.importarEExportar') }}</h2>
            <p class="ix-sub">{{ tr('scheduleInterchangePanel.tragaCronogramasDeOutrasFerramentas') }}</p>
          </div>
          <button type="button" class="ix-x" :aria-label="tr('common.fechar')" data-test="interchange-close" :disabled="importer.running.value" @click="requestClose">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
          <div class="ix-tabs" role="tablist">
            <button type="button" role="tab" class="ix-tab" :class="{ 'is-on': tab === 'export' }" :aria-selected="tab === 'export'" data-test="tab-export" @click="tab = 'export'">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 15V3" /><path d="m7 8 5-5 5 5" /><path d="M5 21h14" /></svg>{{ tr('scheduleInterchangePanel.exportar') }}
            </button>
            <button type="button" role="tab" class="ix-tab" :class="{ 'is-on': tab === 'import' }" :aria-selected="tab === 'import'" data-test="tab-import" @click="tab = 'import'">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12" /><path d="m7 10 5 5 5-5" /><path d="M5 21h14" /></svg>{{ tr('scheduleInterchangePanel.importar') }}
            </button>
          </div>
        </header>

        <!-- EXPORTAR -->
        <section v-if="tab === 'export'" class="ix-body" data-test="export-pane">
          <p class="ix-strip">
            <strong>{{ taskCount }}</strong> {{ taskCount === 1 ? 'tarefa' : 'tarefas' }}
            <template v-if="schedule?.start"> · {{ formatBR(schedule.start) }} a {{ formatBR(schedule.finish) }}</template>
            {{ tr('scheduleInterchangePanel.escolhaOFormatoDoArquivo') }}
          </p>
          <div class="ix-grid">
            <article v-for="f in FORMATS" :key="f.id" class="fmt" :class="{ 'is-done': exported === f.id }" :style="{ '--tone': f.tone }">
              <span class="fmt-badge" aria-hidden="true">{{ f.glyph }}</span>
              <div class="fmt-main">
                <h3>{{ f.title }} <code>{{ f.exts }}</code></h3>
                <p>{{ f.text }}</p>
              </div>
              <button type="button" class="fmt-btn" :data-test="`export-${f.id}`" :disabled="!taskCount" @click="exportAs(f.id)">
                <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12" /><path d="m7 10 5 5 5-5" /><path d="M5 21h14" /></svg>
                {{ exported === f.id ? tl('Baixado — baixar de novo') : tl('Baixar') }}
              </button>
            </article>
          </div>
          <p v-if="exportError" class="ix-alert ix-alert--bad" role="alert">{{ exportError }}</p>
          <p v-else-if="exported" class="ix-alert ix-alert--ok" role="status" data-test="export-done">{{ tr('scheduleInterchangePanel.arquivoNGeradoConfiraA', { n: FORMAT_LABELS[exported] }) }}</p>
          <p v-if="!taskCount" class="ix-note">{{ tr('scheduleInterchangePanel.adicioneTarefasAoCronogramaPara') }}</p>
          <p class="ix-note">{{ tr('scheduleInterchangePanel.oFormatoBinario') }} <strong>{{ tr('scheduleInterchangePanel.mpp') }}</strong> {{ tr('scheduleInterchangePanel.eProprietarioExportamosO') }} <strong>{{ tr('scheduleInterchangePanel.xmlDoProject') }}</strong>{{ tr('scheduleInterchangePanel.queOMsProjectAbre') }}</p>
        </section>

        <!-- IMPORTAR -->
        <section v-else class="ix-body" data-test="import-pane">
          <!-- concluída -->
          <div v-if="importer.finished.value" class="done" data-test="import-done">
            <span class="done-ic"><svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5" /></svg></span>
            <h3>{{ tr('scheduleInterchangePanel.importacaoConcluida') }}</h3>
            <p><strong>{{ result?.tasks.length }}</strong> {{ mode === 'replace' ? tr('scheduleInterchange.importedReplace') : tr('scheduleInterchange.importedAppend') }}</p>
            <ul v-if="importer.warnings.value.length" class="ix-warns" data-test="import-run-warnings">
              <li v-for="(w, i) in importer.warnings.value" :key="i">{{ w }}</li>
            </ul>
            <div class="ix-actions"><button type="button" class="ix-btn ix-btn--primary" data-test="import-close" @click="emit('close')">{{ tr('scheduleInterchangePanel.verCronograma') }}</button></div>
          </div>

          <!-- em andamento -->
          <div v-else-if="importer.running.value" class="run" data-test="import-running">
            <h3>{{ tr('scheduleInterchangePanel.importando') }}</h3>
            <p class="run-stage">{{ importer.stage.value || tl('Preparando') }}</p>
            <div class="bar" role="progressbar" :aria-valuenow="progress" aria-valuemin="0" aria-valuemax="100"><i :style="{ width: `${progress}%` }" /></div>
            <p class="run-pct">{{ progress }}%</p>
            <button type="button" class="ix-btn" data-test="import-cancel" @click="importer.cancel()">{{ tr('common.cancelar') }}</button>
          </div>

          <template v-else>
            <p v-if="importer.error.value" class="ix-alert ix-alert--bad" role="alert" data-test="import-error">{{ tr('scheduleInterchangePanel.valueAsTarefasJaCriadas', { value: importer.error.value }) }}</p>

            <!-- escolher arquivo -->
            <div v-if="!result" class="drop" :class="{ 'is-over': dragging, 'is-busy': parsing }" data-test="dropzone"
              @dragover.prevent="dragging = true" @dragleave="dragging = false" @drop.prevent="onDrop"
            >
              <span class="drop-ic"><svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z" /><path d="M14 3v5h5" /><path d="M12 17v-6" /><path d="m9.5 13.5 2.5-2.5 2.5 2.5" /></svg></span>
              <h3>{{ parsing ? 'Lendo o arquivo…' : tl('Arraste o arquivo aqui') }}</h3>
              <p>{{ tr('scheduleInterchangePanel.ou') }}</p>
              <button type="button" class="ix-btn ix-btn--primary" data-test="pick-file" :disabled="parsing" @click="fileInput?.click()">{{ tr('scheduleInterchangePanel.escolherArquivo') }}</button>
              <input ref="fileInput" type="file" class="sr" :accept="IMPORT_ACCEPT" data-test="file-input" @change="onFile">
              <ul class="chips" :aria-label="tr('scheduleInterchangePanel.formatosAceitos')">
                <li>{{ tr('scheduleInterchangePanel.msProject') }} <code>{{ tr('scheduleInterchangePanel.xml') }}</code></li><li>{{ tr('scheduleInterchangePanel.excel') }} <code>{{ tr('scheduleInterchangePanel.xlsx') }}</code></li><li>CSV <code>{{ tr('scheduleInterchangePanel.csv') }}</code></li><li>{{ tr('scheduleInterchangePanel.icalendar') }} <code>{{ tr('scheduleInterchangePanel.ics') }}</code></li>
              </ul>
              <button type="button" class="ix-link" data-test="download-template" @click="downloadTemplate">{{ tr('scheduleInterchangePanel.baixarModeloCsv') }}</button>
            </div>
            <p v-if="parseError" class="ix-alert ix-alert--bad" role="alert" data-test="parse-error">{{ parseError }}</p>

            <!-- pré-visualização -->
            <template v-if="result && summary">
              <div class="file">
                <span class="file-name" :title="fileName">{{ fileName }}</span>
                <span class="file-fmt">{{ FORMAT_LABELS[result.format] }}</span>
                <button type="button" class="ix-link" data-test="change-file" @click="clearFile">{{ tr('scheduleInterchangePanel.trocarArquivo') }}</button>
              </div>
              <dl class="kpis">
                <div><dt>{{ tr('common.tarefas2') }}</dt><dd data-test="kpi-total">{{ summary.total }}</dd></div>
                <div><dt>{{ tr('scheduleInterchangePanel.fases') }}</dt><dd>{{ summary.phases }}</dd></div>
                <div><dt>{{ tr('scheduleInterchangePanel.marcos') }}</dt><dd>{{ summary.milestones }}</dd></div>
                <div><dt>{{ tr('scheduleInterchangePanel.comPredecessoras') }}</dt><dd>{{ summary.withDependencies }}</dd></div>
              </dl>
              <ul v-if="result.warnings.length" class="ix-warns" data-test="parse-warnings">
                <li v-for="(w, i) in result.warnings.slice(0, 6)" :key="i">{{ w }}</li>
                <li v-if="result.warnings.length > 6">{{ tr('scheduleInterchangePanel.eMaisNAvisoS', { n: result.warnings.length - 6 }) }}</li>
              </ul>

              <div class="modes" role="radiogroup" :aria-label="tr('scheduleInterchangePanel.comoImportar')">
                <label class="mode" :class="{ 'is-on': mode === 'append' }">
                  <input v-model="mode" type="radio" value="append" data-test="mode-append"><strong>{{ tr('scheduleInterchangePanel.adicionarAoFinal') }}</strong><span>{{ tr('scheduleInterchangePanel.mantemAsTarefasAtuaisE') }}</span>
                </label>
                <label class="mode mode--warn" :class="{ 'is-on': mode === 'replace' }">
                  <input v-model="mode" type="radio" value="replace" data-test="mode-replace"><strong>{{ tr('scheduleInterchangePanel.substituirOCronograma') }}</strong><span>{{ tr('scheduleInterchangePanel.removeAsTarefasAtuaisTaskcount', { taskCount }) }}</span>
                </label>
              </div>

              <div class="prev">
                <table data-test="preview">
                  <thead><tr><th>#</th><th>{{ tr('scheduleInterchangePanel.tarefa') }}</th><th>{{ tr('common.duracao') }}</th><th>{{ tr('scheduleInterchangePanel.inicio') }}</th><th>{{ tr('scheduleInterchangePanel.predec') }}</th><th>{{ tr('common.recursos') }}</th></tr></thead>
                  <tbody>
                    <tr v-for="(t, i) in previewRows" :key="i" :class="{ 'is-phase': summary.isSummary(i) }">
                      <td>{{ i + 1 }}</td>
                      <td :style="{ paddingLeft: `${t.level * 16 + 10}px` }"><span v-if="t.isMilestone" class="dia" />{{ t.name }}</td>
                      <td>{{ summary.isSummary(i) ? '—' : formatDuration(t.durationDays) }}</td>
                      <td>{{ t.start ? formatBR(t.start) : '—' }}</td>
                      <td>{{ t.predecessors.map((p) => p.row).join('; ') || '—' }}</td>
                      <td>{{ t.resourceNames || '—' }}</td>
                    </tr>
                  </tbody>
                </table>
                <p v-if="result.tasks.length > previewRows.length" class="prev-more">{{ tr('scheduleInterchangePanel.mostrandoAsPrimeirasLengthDe', { length: previewRows.length, length2: result.tasks.length }) }}</p>
              </div>
              <p class="ix-note">{{ tr('scheduleInterchangePanel.tarefasSemDataDeInicio') }}</p>

              <div class="ix-actions">
                <template v-if="confirmReplace">
                  <span class="ix-confirm">{{ tr('scheduleInterchangePanel.istoApagaraAsTaskcountTarefas', { taskCount }) }}</span>
                  <button type="button" class="ix-btn" data-test="replace-cancel" @click="confirmReplace = false">{{ tr('scheduleInterchangePanel.voltar') }}</button>
                  <button type="button" class="ix-btn ix-btn--danger" data-test="replace-confirm" @click="start">{{ tr('scheduleInterchangePanel.substituirEImportar') }}</button>
                </template>
                <button v-else type="button" class="ix-btn ix-btn--primary" data-test="import-start" @click="start">{{ tr('scheduleInterchangePanel.importarTotalTarefas', { total: summary.total }) }}</button>
              </div>
            </template>
          </template>
        </section>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.ix-backdrop { --tone-green: #2f7d4f; --tone-blue: #2f6bb5; --tone-amber: #b9770e; --tone-rose: #b83a63; position: fixed; inset: 0; z-index: 70; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151599; backdrop-filter: blur(4px); }
.ix { display: flex; flex-direction: column; width: min(52rem, 100%); max-height: 92vh; overflow: hidden; background: var(--c-canvas); border-radius: 18px; box-shadow: var(--shadow-lg); }
.ix-head { position: relative; display: grid; gap: 1rem; padding: 1.25rem 1.5rem 0; color: #fff; background: linear-gradient(135deg, #151515 0%, #43234a 55%, #6e3f75 140%); }
.ix-eyebrow { margin: 0; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.1em; text-transform: uppercase; color: #ffffffa0; }
.ix-head h2 { margin: 0.1rem 0 0; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; }
.ix-sub { margin: 0.2rem 0 0; font-size: var(--fs-sm); color: #ffffffc0; }
.ix-x { position: absolute; top: 1rem; right: 1rem; display: grid; place-items: center; width: 34px; height: 34px; color: #fff; cursor: pointer; background: #ffffff1f; border: 0; border-radius: 50%; }
.ix-x:hover:not(:disabled) { background: #ffffff38; }
.ix-x:disabled { opacity: 0.4; cursor: not-allowed; }
.ix-tabs { display: flex; gap: 0.25rem; }
.ix-tab { display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.6rem 1.1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #ffffffb8; cursor: pointer; background: transparent; border: 0; border-radius: 12px 12px 0 0; transition: all var(--dur-1) var(--ease); }
.ix-tab:hover { color: #fff; background: #ffffff14; }
.ix-tab.is-on { color: var(--c-primary); background: var(--c-canvas); }

.ix-body { flex: 1; min-height: 0; padding: 1.25rem 1.5rem 1.5rem; overflow: auto; }
.ix-strip { margin: 0 0 1rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ix-strip strong { color: var(--c-ink); }
.ix-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.85rem; }
.fmt { --tone: var(--c-primary); display: grid; grid-template-columns: auto 1fr; gap: 0.75rem 0.9rem; align-content: start; padding: 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 14px; box-shadow: var(--shadow-xs); transition: transform var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease); }
.fmt:hover { transform: translateY(-2px); border-color: color-mix(in srgb, var(--tone) 45%, var(--c-border)); box-shadow: 0 12px 24px -16px var(--tone); }
.fmt.is-done { border-color: var(--tone); }
.fmt-badge { display: grid; place-items: center; width: 42px; height: 42px; font-size: 1.15rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, color-mix(in srgb, var(--tone) 70%, #fff), var(--tone)); border-radius: 12px; box-shadow: 0 6px 12px -6px var(--tone); }
.fmt h3 { margin: 0; font-size: 1rem; font-weight: 800; color: var(--c-ink); }
.fmt h3 code, .chips code { margin-left: 0.3rem; padding: 0.05rem 0.4rem; font-size: 0.7rem; font-weight: 700; color: var(--tone, var(--c-primary)); background: color-mix(in srgb, var(--tone, var(--c-primary)) 12%, transparent); border-radius: var(--radius-pill); }
.fmt p { margin: 0.25rem 0 0; font-size: var(--fs-xs); line-height: 1.45; color: var(--c-text-muted); }
.fmt-btn { grid-column: 1 / -1; display: inline-flex; align-items: center; justify-content: center; gap: 0.4rem; padding: 0.5rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--tone); cursor: pointer; background: color-mix(in srgb, var(--tone) 10%, transparent); border: 1px solid color-mix(in srgb, var(--tone) 30%, transparent); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.fmt-btn:hover:not(:disabled) { color: #fff; background: var(--tone); }
.fmt-btn:disabled { opacity: 0.45; cursor: not-allowed; }

.ix-note { margin: 0.9rem 0 0; font-size: var(--fs-xs); line-height: 1.5; color: var(--c-text-faint); }
.ix-alert { margin: 0.9rem 0 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; border-radius: var(--radius-sm); }
.ix-alert--bad { color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); }
.ix-alert--ok { color: var(--t-ok-fg); background: #e6f4ea; border: 1px solid #b7dfc4; }
.ix-warns { margin: 0.75rem 0 0; padding: 0.6rem 0.9rem 0.6rem 1.6rem; font-size: var(--fs-xs); color: var(--t-warn-fg); background: var(--t-warn-bg); border: 1px solid #f0d9b5; border-radius: var(--radius-sm); }

.ix-btn { padding: 0.55rem 1.1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.ix-btn:hover:not(:disabled) { border-color: var(--c-primary); color: var(--c-primary); }
.ix-btn:disabled { opacity: 0.5; cursor: not-allowed; }
.ix-btn--primary { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; box-shadow: 0 8px 16px -8px #6e3f75b0; }
.ix-btn--primary:hover:not(:disabled) { color: #fff; filter: brightness(1.08); transform: translateY(-1px); }
.ix-btn--danger { color: #fff; background: var(--c-danger); border-color: transparent; }
.ix-btn--danger:hover:not(:disabled) { color: #fff; filter: brightness(1.08); }
.ix-link { padding: 0; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: 0; }
.ix-actions { display: flex; flex-wrap: wrap; align-items: center; justify-content: flex-end; gap: 0.6rem; margin-top: 1rem; }
.ix-confirm { margin-right: auto; font-size: var(--fs-sm); font-weight: 700; color: var(--c-danger); }
.sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }

.drop { display: flex; flex-direction: column; align-items: center; gap: 0.5rem; padding: 2.2rem 1rem 1.5rem; text-align: center; background: var(--c-surface); border: 2px dashed var(--c-border-strong); border-radius: 16px; transition: all var(--dur-1) var(--ease); }
.drop.is-over { background: var(--c-primary-50); border-color: var(--c-primary); transform: scale(1.01); }
.drop.is-busy { opacity: 0.7; }
.drop-ic { display: grid; place-items: center; width: 64px; height: 64px; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; }
.drop h3 { margin: 0.3rem 0 0; font-size: 1.1rem; color: var(--c-ink); }
.drop p { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.chips { display: flex; flex-wrap: wrap; justify-content: center; gap: 0.4rem; margin: 0.8rem 0 0; padding: 0; list-style: none; }
.chips li { padding: 0.25rem 0.7rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill); }

.file { display: flex; align-items: center; gap: 0.7rem; padding: 0.6rem 0.9rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; }
.file-name { flex: 1; min-width: 0; overflow: hidden; font-weight: 700; color: var(--c-ink); text-overflow: ellipsis; white-space: nowrap; }
.file-fmt { padding: 0.15rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); background: var(--c-primary-50); border-radius: var(--radius-pill); }
.kpis { display: grid; grid-template-columns: repeat(4, 1fr); gap: 0.6rem; margin: 0.75rem 0 0; }
.kpis > div { padding: 0.6rem 0.8rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; }
.kpis dt { font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.kpis dd { margin: 0; font-size: 1.4rem; font-weight: 800; color: var(--c-ink); }
.modes { display: grid; grid-template-columns: 1fr 1fr; gap: 0.6rem; margin-top: 0.75rem; }
.mode { position: relative; display: grid; gap: 0.15rem; padding: 0.7rem 0.9rem 0.7rem 2.2rem; cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; transition: all var(--dur-1) var(--ease); }
.mode input { position: absolute; top: 0.9rem; left: 0.85rem; accent-color: var(--c-primary); }
.mode strong { font-size: var(--fs-sm); color: var(--c-ink); }
.mode span { font-size: var(--fs-xs); color: var(--c-text-muted); }
.mode.is-on { background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: var(--ring); }
.mode--warn.is-on { background: var(--c-danger-bg); border-color: var(--c-danger); box-shadow: none; }
.prev { max-height: 15rem; margin-top: 0.75rem; overflow: auto; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; }
.prev table { width: 100%; font-size: var(--fs-xs); border-collapse: collapse; }
.prev th { position: sticky; top: 0; padding: 0.45rem 0.6rem; font-weight: 700; text-align: left; color: #fff; background: #43234a; }
.prev td { padding: 0.35rem 0.6rem; white-space: nowrap; border-bottom: 1px solid var(--c-border); }
.prev tr.is-phase td { font-weight: 800; background: var(--c-surface-2); }
.prev td:first-child { color: var(--c-text-faint); }
.dia { display: inline-block; width: 8px; height: 8px; margin-right: 6px; background: #c65d3b; transform: rotate(45deg); }
.prev-more { margin: 0; padding: 0.4rem 0.7rem; font-size: var(--fs-xs); color: var(--c-text-muted); }

.run, .done { display: flex; flex-direction: column; align-items: center; gap: 0.5rem; padding: 2rem 1rem; text-align: center; }
.run h3, .done h3 { margin: 0; font-size: 1.25rem; color: var(--c-ink); }
.run-stage, .done p { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.run-pct { margin: 0; font-size: 1.6rem; font-weight: 800; color: var(--c-primary); }
.bar { width: min(26rem, 100%); height: 10px; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.bar i { display: block; height: 100%; background: linear-gradient(90deg, #8a52a3, var(--c-primary)); border-radius: inherit; transition: width var(--dur-2, 0.25s) var(--ease); }
.done-ic { display: grid; place-items: center; width: 64px; height: 64px; color: #fff; background: linear-gradient(135deg, #52b27a, #2f7d4f); border-radius: 50%; box-shadow: 0 10px 20px -10px #2f7d4f; }
.done .ix-warns { align-self: stretch; text-align: left; }

@media (max-width: 640px) {
  .ix-grid, .modes { grid-template-columns: 1fr; }
  .kpis { grid-template-columns: repeat(2, 1fr); }
  .ix-head, .ix-body { padding-inline: 1rem; }
}
</style>
