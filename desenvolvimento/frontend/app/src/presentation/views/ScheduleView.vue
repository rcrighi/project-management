<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { EMPTY_COST, formatCurrency, type ProjectCost } from '@/domain/resources/Resource'
import { formatVariance, summarize } from '@/domain/schedules/Baseline'
import { formatBR, todayISO } from '@/domain/schedules/dates'
import { buildTimeline, ROW_HEIGHT, type Zoom } from '@/domain/schedules/GanttLayout'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import { formatDuration, formatPredecessors, parentNameOf, parseDuration, parsePredecessors, validatePercent } from '@/domain/schedules/ScheduleRules'
import { projectDayRules, taskCalendarLabel, type ProjectCalendar } from '@/domain/calendars/ProjectCalendar'
import { container } from '@/infrastructure/di/container'
import { IMPACT_SEVERITY_COLORS, openImpacts, topSeverity } from '@/domain/impacts/Impact'
import { useProjectResources } from '../composables/useProjectResources'
import ResourcePicker from '../components/ResourcePicker.vue'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import DuplicateDialog from '../components/DuplicateDialog.vue'
import CriticalPathDialog from '../components/CriticalPathDialog.vue'
import ImpactsDialog from '../components/ImpactsDialog.vue'
import GanttChart from '../components/GanttChart.vue'
import TaskDetails from '../components/TaskDetails.vue'
import ScheduleCalendar from '../components/ScheduleCalendar.vue'
import ScheduleInterchangePanel from '../components/ScheduleInterchangePanel.vue'
import { useImpactActions } from '../composables/useImpactActions'
import { useSchedule } from '../composables/useSchedule'
import { useScheduleImport, type ImportMode } from '../composables/useScheduleImport'
import type { ImportResult } from '@/domain/schedules/Interchange'
import { useTaskDetails } from '../composables/useTaskDetails'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const s = useSchedule(container, projectId)
const importer = useScheduleImport(container, projectId, s.schedule)
const interchangeOpen = ref(false)
async function runImport(result: ImportResult, mode: ImportMode) {
  s.error.value = ''
  await importer.run(result.tasks, mode)
  s.selectedId.value = null
}
const impacts = useImpactActions(container, projectId, (schedule) => { s.schedule.value = schedule })

// ---- cadastro da tarefa (duplo clique na lista ou na barra do Gantt) ----
const details = useTaskDetails(container, projectId, s, (id) => parentNameOf(s.tasks.value, id))
function openDetails(taskId: string) {
  s.selectedId.value = taskId
  details.open(taskId)
}
/** Duplo clique na linha abre o cadastro; botões da linha (expandir, impacto) continuam com a ação própria. */
function onRowDblClick(e: MouseEvent, t: ScheduleTask) {
  if ((e.target as HTMLElement).closest('button')) return
  openDetails(t.id)
}

// ---- colunas e painel redimensionáveis com o mouse ----
const COLS = [
  { key: 'id', label: 'ID', width: 34, min: 28 },
  { key: 'name', label: tl('Nome da tarefa'), width: 214, min: 100 },
  { key: 'dur', label: tl('Duração'), width: 76, min: 50 },
  { key: 'date', label: tl('Início'), width: 116, min: 90 },
  { key: 'fin', label: tl('Término'), width: 92, min: 70 },
  { key: 'pred', label: tl('Predecessoras'), width: 96, min: 60 },
  { key: 'res', label: tl('Recursos'), width: 92, min: 60 },
  { key: 'pct', label: '% Concl.', width: 52, min: 44 },
]
const WIDTHS_KEY = 'kronyx.schedule.colWidths'
function loadWidths(): number[] {
  try {
    const saved = JSON.parse(localStorage.getItem(WIDTHS_KEY) ?? 'null')
    if (Array.isArray(saved) && saved.length === COLS.length && saved.every((n) => Number.isFinite(n))) {
      return saved.map((n: number, i: number) => Math.max(COLS[i].min, n))
    }
  } catch { /* sem armazenamento: usa o padrão */ }
  return COLS.map((c) => c.width)
}
const colWidths = ref<number[]>(loadWidths())
const tableWidth = computed(() => colWidths.value.reduce((a, b) => a + b, 0))
const gridCols = computed(() => colWidths.value.map((w) => `${w}px`).join(' '))
const resizing = ref(false)

/** Arrasta a borda da coluna `i` (ou, com i = -1, a borda do painel, que ajusta a coluna Nome). */
function startResize(e: PointerEvent, i: number) {
  e.preventDefault()
  e.stopPropagation()
  const idx = i < 0 ? 1 : i
  const startX = e.pageX
  const startW = colWidths.value[idx]
  resizing.value = true
  const move = (ev: PointerEvent) => {
    const next = [...colWidths.value]
    next[idx] = Math.max(COLS[idx].min, Math.round(startW + ev.pageX - startX))
    colWidths.value = next
  }
  const up = () => {
    resizing.value = false
    window.removeEventListener('pointermove', move)
    window.removeEventListener('pointerup', up)
    try { localStorage.setItem(WIDTHS_KEY, JSON.stringify(colWidths.value)) } catch { /* ignora */ }
  }
  window.addEventListener('pointermove', move)
  window.addEventListener('pointerup', up)
}
function resetWidth(i: number) {
  const idx = i < 0 ? 1 : i
  const next = [...colWidths.value]
  next[idx] = COLS[idx].width
  colWidths.value = next
  try { localStorage.setItem(WIDTHS_KEY, JSON.stringify(next)) } catch { /* ignora */ }
}

// ---- custo estimado (recursos cadastrados × duração das tarefas) ----
const cost = ref<ProjectCost>(EMPTY_COST)
async function loadCost() {
  try {
    const c = await container.getProjectCost.execute(projectId)
    cost.value = typeof c?.totalCost === 'number' ? c : EMPTY_COST
  } catch { /* o custo é informativo: falha não bloqueia o cronograma */ }
}
const { registered, load: loadResources, quickCreate: quickCreateResource } = useProjectResources(container, projectId)
watch(() => s.schedule.value, (v) => { if (v) { void loadCost(); void loadResources() } })
const costTitle = computed(() => {
  const lines = cost.value.resources.map((r) => `${r.name}: ${r.hours} h × ${formatCurrency(r.hourlyRate)} = ${formatCurrency(r.cost)}`)
  if (cost.value.otherCost > 0) lines.push(tr('schedule.outrosCustosCapexOpexN', { n: formatCurrency(cost.value.otherCost), n2: formatCurrency(cost.value.laborCost) }))
  if (cost.value.unregisteredNames.length) lines.push(tr('schedule.unregisteredOutOfCost', { names: cost.value.unregisteredNames.join(', ') }))
  return lines.join('\n') || tl('Cadastre recursos e informe-os nas tarefas para estimar o custo.')
})

const zoom = ref<Zoom>('day')
const mode = ref<'gantt' | 'calendar'>('gantt')
const today = todayISO()
const scrollEl = ref<HTMLElement>()
const confirmDelete = ref(false)
const duplicateOpen = ref(false)

// ---- baseline e caminho crítico ----
const showBaseline = ref(true)
const showCritical = ref(false)
const criticalOpen = ref(false)
/** Vai até a tarefa no cronograma (expandindo os resumos recolhidos, se for preciso). */
function showTask(id: string) {
  criticalOpen.value = false
  mode.value = 'gantt'
  s.selectedId.value = id
  if (!s.visible.value.some((t) => t.id === id)) s.collapsed.value = new Set()
}
const confirmBaseline = ref(false)
const hasBaseline = computed(() => !!s.schedule.value?.hasBaseline)
const baselineInfo = computed(() => (s.schedule.value ? summarize(s.schedule.value) : null))
const saveBaseline = async () => {
  confirmBaseline.value = false
  if (await s.saveBaseline()) showBaseline.value = true
}
/** Com baseline existente, pede confirmação antes de substituí-la. */
const askSaveBaseline = () => (hasBaseline.value ? (confirmBaseline.value = true) : saveBaseline())

// ---- calendários: o cronograma usa o calendário padrão do projeto e, nas tarefas com recursos que têm calendário individual, o deles ----
const calendars = ref<ProjectCalendar[]>([])
const dayRules = computed(() => projectDayRules(calendars.value))
async function loadCalendars() {
  try {
    const list = await container.listCalendars.execute(projectId)
    calendars.value = Array.isArray(list) ? list : []
  } catch { /* sem calendários: vale segunda a sexta */ }
}
const calendarLabel = (t: ScheduleTask) => taskCalendarLabel(t.resourceNames, registered.value, calendars.value)

const timeline = computed(() => buildTimeline(s.visible.value, zoom.value, today, dayRules.value))
const projectName = computed(() => s.schedule.value?.projectName ?? '')
const hasSelection = computed(() => s.selected.value !== null)

// ---- impactos (motivo de atraso) ----
const impactTaskId = ref<string | null>(null)
const impactTask = computed(() => s.tasks.value.find((t) => t.id === impactTaskId.value) ?? null)
const canAddImpact = computed(() => !!s.selected.value && !s.selected.value.isSummary)
const openImpactsOf = (t: ScheduleTask) => openImpacts(t.impacts)
const flagColor = (t: ScheduleTask) => IMPACT_SEVERITY_COLORS[topSeverity(openImpactsOf(t)) ?? 'Medium']
const openImpactsDialog = (t: ScheduleTask) => { impacts.error.value = ''; impactTaskId.value = t.id }
const allCollapsible = computed(() => s.tasks.value.filter((t) => t.isSummary))

const zooms: { value: Zoom; label: string }[] = [
  { value: 'day', label: tl('Dia') }, { value: 'week', label: tl('Semana') }, { value: 'month', label: tl('Mês') },
]

const run = async (fn: () => Promise<unknown>) => { try { await fn() } catch (e) { s.reject(e) } }

// ---- edição das células (cada edição é salva e o cronograma inteiro é recalculado) ----
const value = (e: Event) => (e.target as HTMLInputElement).value
const commitName = (t: ScheduleTask, e: Event) => value(e).trim() !== t.name && run(() => s.updateTask(t, { name: value(e) }))
const commitDuration = (t: ScheduleTask, e: Event) => run(async () => {
  const days = parseDuration(value(e))
  if (days !== t.durationDays) await s.updateTask(t, { durationDays: days })
  else s.resync() // normaliza o texto exibido ("5" → "5 dias")
})
const commitStart = (t: ScheduleTask, e: Event) => run(async () => {
  const v = value(e)
  if (!v) return s.reject(new Error(tl('Informe a data de início.')))
  if (v !== t.start) await s.updateTask(t, { start: v })
})
const commitPercent = (t: ScheduleTask, e: Event) => run(async () => {
  const pct = validatePercent(Number(value(e)))
  if (pct !== t.percentComplete) await s.updateTask(t, { percentComplete: pct })
})
const commitResourceNames = (t: ScheduleTask, names: string) => run(() => s.updateTask(t, { resourceNames: names }))
const commitPredecessors = (t: ScheduleTask, e: Event) => run(async () => {
  const preds = parsePredecessors(value(e), s.tasks.value, t.id)
  if (formatPredecessors(t.predecessors) !== formatPredecessors(preds.map((d) => ({ ...d, rowNumber: s.tasks.value.find((x) => x.id === d.taskId)!.rowNumber })))) {
    await s.updateTask(t, { predecessors: preds })
  } else s.resync()
})

// ---- barra de ferramentas ----
const act = (fn: (t: ScheduleTask) => Promise<unknown>) => s.selected.value && fn(s.selected.value)
const addTask = () => s.addTask(1)
const addMilestone = () => s.addTask(0, tl('Novo marco'))
async function duplicateSelected(payload: { shiftDays: number }) {
  if (await act((t) => s.duplicateTask(t, payload.shiftDays))) duplicateOpen.value = false
}
async function removeSelected() {
  confirmDelete.value = false
  await act(s.deleteTask)
}

function collapseAll(collapse: boolean) {
  s.collapsed.value = new Set(collapse ? allCollapsible.value.map((t) => t.id) : [])
}

async function goToToday() {
  await nextTick()
  const el = scrollEl.value
  if (!el) return
  const x = (new Date(today).getTime() - new Date(timeline.value.start).getTime()) / 86_400_000 * timeline.value.pixelsPerDay
  el.scrollTo?.({ left: Math.max(0, x - el.clientWidth / 3), behavior: 'smooth' })
}

async function setZoom(z: Zoom) {
  zoom.value = z
  await goToToday()
}

watch(mode, (m) => { if (m === 'gantt') void goToToday() })

/** Link vindo de um aviso de menção (?task=id): abre o cadastro da tarefa, onde está o diário. */
function openTaskFromLink() {
  const id = route.query.task
  if (typeof id === 'string' && s.tasks.value.some((t) => t.id === id)) openDetails(id)
}
watch(() => route.query.task, openTaskFromLink)

onMounted(async () => {
  void loadResources()
  void loadCalendars()
  await s.load()
  openTaskFromLink()
  await goToToday()
})
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="sched" data-test="schedule">
      <header class="sched-head">
        <button type="button" class="app-btn app-btn--outline sched-back" data-test="back" @click="router.push('/projetos')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>
          {{ tr('common.projetos') }}
        </button>
        <div class="sched-title">
          <h1>{{ tr('common.cronograma') }}</h1>
          <p data-test="project-name">{{ projectName }}</p>
          <button v-if="dayRules.name" type="button" class="cal-chip" data-test="calendar-chip" :title="tr('schedule.calendarioPadraoDoProjetoAbrir')" @click="router.push({ path: `/projetos/${projectId}/recursos`, query: { aba: 'calendarios' } })">
            <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></svg>
            {{ dayRules.name }}
          </button>
        </div>
        <nav class="views" :aria-label="tr('common.visualizacao')">
          <button type="button" class="views-btn" data-test="to-board" @click="router.push(`/projetos/${projectId}/board`)">{{ tr('common.board') }}</button>
          <button type="button" class="views-btn is-active" aria-current="page">{{ tr('common.cronograma') }}</button>
          <button type="button" class="views-btn" data-test="to-dashboard" @click="router.push(`/projetos/${projectId}/dashboard`)">{{ tr('common.dashboard') }}</button>
        </nav>
      </header>

      <div class="sched-toolbar" role="toolbar" :aria-label="tr('schedule.ferramentasDoCronograma')">
        <button type="button" class="tool" data-test="add-task" :disabled="s.saving.value" @click="addTask">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>{{ tr('schedule.tarefa') }}
        </button>
        <button type="button" class="tool" data-test="add-milestone" :disabled="s.saving.value" @click="addMilestone">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3l9 9-9 9-9-9z" /></svg>{{ tr('schedule.marco') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool" :title="tr('schedule.recuarTarefaTornaSubtarefa')" data-test="indent" :disabled="!hasSelection || s.saving.value" @click="act(s.indent)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M11 12h10" /><path d="M11 18h10" /><path d="M3 9l3 3-3 3" /></svg>{{ tr('schedule.recuar') }}
        </button>
        <button type="button" class="tool" :title="tr('schedule.avancarTarefaSobeUmNivel')" data-test="outdent" :disabled="!hasSelection || s.saving.value" @click="act(s.outdent)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M11 12h10" /><path d="M11 18h10" /><path d="M6 9l-3 3 3 3" /></svg>{{ tr('schedule.avancar') }}
        </button>
        <button type="button" class="tool" data-test="move-up" :disabled="!hasSelection || s.saving.value" @click="act((t) => s.move(t, 'Up'))">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 19V5" /><path d="M5 12l7-7 7 7" /></svg>{{ tr('schedule.subir') }}
        </button>
        <button type="button" class="tool" data-test="move-down" :disabled="!hasSelection || s.saving.value" @click="act((t) => s.move(t, 'Down'))">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M19 12l-7 7-7-7" /></svg>{{ tr('schedule.descer') }}
        </button>
        <button type="button" class="tool" :title="tr('schedule.duplicaATarefaESuas')" data-test="duplicate-task" :disabled="!hasSelection || s.saving.value" @click="s.error.value = ''; duplicateOpen = true">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="9" width="12" height="12" rx="2" /><path d="M5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1" /></svg>{{ tr('common.duplicar') }}
        </button>
        <button type="button" class="tool tool--danger" data-test="delete-task" :disabled="!hasSelection || s.saving.value" @click="confirmDelete = true">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>{{ tr('common.excluir') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool tool--impact" :title="tr('schedule.registrarOMotivoDeUm')" data-test="open-impacts" :disabled="!canAddImpact" @click="openImpactsDialog(s.selected.value!)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ tr('schedule.impacto') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool" :title="tr('schedule.congelaAsDatasAtuaisComo')" data-test="save-baseline" :disabled="!s.tasks.value.length || s.saving.value" @click="askSaveBaseline">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z" /><path d="M17 21v-8H7v8" /><path d="M7 3v5h8" /></svg>{{ tr('schedule.salvarBaseline') }}
        </button>
        <button type="button" class="tool" :class="{ 'is-on': showBaseline && hasBaseline }" :aria-pressed="showBaseline" :title="tr('schedule.mostrarOcultarABaselineBarra')" data-test="toggle-baseline" :disabled="!hasBaseline" @click="showBaseline = !showBaseline">{{ tr('schedule.baseline') }}</button>
        <button type="button" class="tool" :title="tr('schedule.removeABaselineDoProjeto')" data-test="clear-baseline" :disabled="!hasBaseline || s.saving.value" @click="s.clearBaseline()">{{ tr('common.limpar') }}</button>
        <button type="button" class="tool tool--critical" :class="{ 'is-on': showCritical }" :aria-pressed="showCritical" :title="tr('schedule.abreOCaminhoCriticoPor')" data-test="toggle-critical" :disabled="!s.tasks.value.length" @click="criticalOpen = true">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M13 2 3 14h9l-1 8 10-12h-9l1-8z" /></svg>{{ tr('schedule.caminhoCritico') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool" :title="tr('schedule.cadastroDeRecursosDesteProjeto')" data-test="open-resources" @click="router.push(`/projetos/${projectId}/recursos`)">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 2 2 7l10 5 10-5-10-5z" /><path d="m2 17 10 5 10-5" /><path d="m2 12 10 5 10-5" /></svg>{{ tr('common.recursos') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool tool--io" :title="tr('schedule.importarEExportarMsProject')" data-test="open-interchange" :disabled="!s.schedule.value" @click="interchangeOpen = true">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M7 4v13" /><path d="m3 13 4 4 4-4" /><path d="M17 20V7" /><path d="m13 11 4-4 4 4" /></svg>{{ tr('schedule.importarExportar') }}
        </button>
        <span class="tool-sep" />
        <button type="button" class="tool" data-test="collapse-all" :disabled="!allCollapsible.length" @click="collapseAll(true)">{{ tr('schedule.recolherTudo') }}</button>
        <button type="button" class="tool" data-test="expand-all" :disabled="!allCollapsible.length" @click="collapseAll(false)">{{ tr('schedule.expandirTudo') }}</button>
        <span class="tool-grow" />
        <div class="zoom" role="group" :aria-label="tr('schedule.modoDeExibicao')">
          <button type="button" class="zoom-btn" :class="{ 'is-active': mode === 'gantt' }" data-test="mode-gantt" @click="mode = 'gantt'">{{ tr('schedule.gantt') }}</button>
          <button type="button" class="zoom-btn" :class="{ 'is-active': mode === 'calendar' }" data-test="mode-calendar" @click="mode = 'calendar'">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" style="vertical-align: -2px; margin-right: 4px"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M3 9h18M8 2v4M16 2v4" /></svg>{{ tr('schedule.calendario') }}
          </button>
        </div>
        <div v-if="mode === 'gantt'" class="zoom" role="group" :aria-label="tr('schedule.escalaDeTempo')">
          <button v-for="z in zooms" :key="z.value" type="button" class="zoom-btn" :class="{ 'is-active': zoom === z.value }" :data-test="`zoom-${z.value}`" @click="setZoom(z.value)">{{ z.label }}</button>
        </div>
        <button v-if="mode === 'gantt'" type="button" class="tool" data-test="today" @click="goToToday">{{ tr('common.hoje') }}</button>
      </div>

      <p v-if="s.error.value" class="sched-msg sched-msg--erro" role="alert" data-test="error">{{ s.error.value }}</p>
      <p v-if="s.loadError.value" class="sched-msg sched-msg--erro" role="alert" data-test="load-error">{{ s.loadError.value }}</p>
      <p v-if="s.loading.value" class="sched-status" data-test="loading">{{ tr('schedule.carregandoCronograma') }}</p>

      <ScheduleCalendar v-else-if="s.schedule.value && mode === 'calendar'" :tasks="s.tasks.value" :today="today" :selected-id="s.selectedId.value" :is-off="dayRules.isOff" @select="s.selectedId.value = $event" />

      <div v-else-if="s.schedule.value" ref="scrollEl" class="sched-scroll" :class="{ 'is-resizing': resizing }">
        <div class="sched-grid">
          <div class="sched-table" :style="{ width: `${tableWidth}px`, '--cols': gridCols }" data-test="task-table">
            <i class="panel-grip" role="separator" aria-orientation="vertical" :aria-label="tr('schedule.redimensionarPainelDeTarefas')" data-test="grip-panel" :title="tr('schedule.arrasteParaAjustarALargura')" @pointerdown="startResize($event, -1)" @dblclick="resetWidth(-1)" />
            <div class="sched-thead">
              <span v-for="(c, i) in COLS" :key="c.key" :class="`c-${c.key}`">
                {{ c.label }}
                <i class="col-grip" role="separator" aria-orientation="vertical" :aria-label="tr('schedule.redimensionarColunaLabel', { label: c.label })" :data-test="`grip-${c.key}`" :title="tr('schedule.arrasteParaAjustarDuploClique')" @pointerdown="startResize($event, i)" @dblclick.stop="resetWidth(i)" />
              </span>
            </div>

            <div
              v-for="t in s.visible.value" :key="`${t.id}-${s.revision.value}`" class="sched-row"
              :class="{ 'is-selected': t.id === s.selectedId.value, 'is-summary': t.isSummary }" :style="{ height: `${ROW_HEIGHT}px` }"
              data-test="task-row" :title="tr('schedule.duploCliqueParaAbrirO')" @click="s.selectedId.value = t.id" @dblclick="onRowDblClick($event, t)"
            >
              <span class="c-id">{{ t.rowNumber }}</span>
              <span class="c-name" :style="{ paddingLeft: `${t.level * 18 + 6}px` }">
                <button v-if="t.isSummary" type="button" class="twisty" :title="s.collapsed.value.has(t.id) ? tl('Expandir') : tl('Recolher')" data-test="twisty" @click.stop="s.toggleCollapse(t)">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" :style="{ transform: s.collapsed.value.has(t.id) ? 'rotate(0)' : 'rotate(90deg)' }"><path d="M9 18l6-6-6-6" /></svg>
                </button>
                <span v-else-if="t.isMilestone" class="diamond" :title="tr('schedule.marco')" />
                <span v-else class="twisty-spacer" />
                <input class="cell cell--name" data-test="cell-name" :value="t.name" :title="`${t.wbs} — ${t.name}`" @change="commitName(t, $event)" />
                <button v-if="openImpactsOf(t).length" type="button" class="impact-flag" :style="{ '--sev': flagColor(t) }" :title="tr('schedule.nImpactoSEmAberto', { n: openImpactsOf(t).length })" data-test="impact-flag" @click.stop="openImpactsDialog(t)">
                  <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ openImpactsOf(t).length }}
                </button>
              </span>
              <span class="c-dur"><input class="cell" data-test="cell-duration" :value="formatDuration(t.durationDays)" :disabled="t.isSummary" @change="commitDuration(t, $event)" /></span>
              <span class="c-date"><input class="cell" type="date" data-test="cell-start" :value="t.start" :disabled="t.isSummary" @change="commitStart(t, $event)" /></span>
              <span class="c-fin cell-ro" data-test="cell-finish">{{ formatBR(t.finish) }}</span>
              <span class="c-pred"><input class="cell" data-test="cell-pred" :value="formatPredecessors(t.predecessors)" :disabled="t.isSummary" :placeholder="t.isSummary ? '' : 'ex.: 2; 3SS+1d'" @change="commitPredecessors(t, $event)" /></span>
              <span class="c-res"><ResourcePicker :model-value="t.resourceNames" :options="registered" :quick-create="quickCreateResource" @commit="commitResourceNames(t, $event)" @manage="router.push(`/projetos/${projectId}/recursos`)" /></span>
              <span class="c-pct"><input class="cell cell--num" type="number" min="0" max="100" data-test="cell-percent" :value="t.percentComplete" :disabled="t.isSummary" @change="commitPercent(t, $event)" /></span>
            </div>

            <div v-if="!s.tasks.value.length" class="sched-empty" data-test="empty">
              <p>{{ tr('schedule.esteProjetoAindaNaoTem') }}</p>
              <button type="button" class="app-btn app-btn--primary" data-test="empty-add" @click="addTask">{{ tr('schedule.adicionarPrimeiraTarefa') }}</button>
            </div>
          </div>

          <GanttChart :tasks="s.visible.value" :timeline="timeline" :selected-id="s.selectedId.value" :today="today" :show-baseline="showBaseline" :show-critical="showCritical" :calendar-label="calendarLabel" @select="s.selectedId.value = $event" @open="openDetails" />
        </div>
      </div>

      <footer v-if="s.schedule.value" class="sched-foot" data-test="summary">
        <span><strong>{{ s.tasks.value.length }}</strong> {{ tr('common.tarefas') }}</span>
        <span>{{ tr('schedule.inicio') }} <strong>{{ formatBR(s.schedule.value.start) || '—' }}</strong></span>
        <span>{{ tr('schedule.termino') }} <strong>{{ formatBR(s.schedule.value.finish) || '—' }}</strong></span>
        <span>{{ tr('schedule.concluido') }} <strong>{{ s.schedule.value.percentComplete }}%</strong></span>
        <span v-if="showCritical && baselineInfo" class="cost-chip cost-chip--crit" :title="tr('schedule.tarefasSemFolgaNoCaminho')" data-test="critical-count">{{ tr('schedule.criticas') }} <strong>{{ baselineInfo.criticalTasks }}</strong></span>
        <span v-if="hasBaseline && showBaseline && baselineInfo" class="cost-chip" :class="(baselineInfo.finishVariance ?? 0) > 0 ? 'is-over' : 'cost-chip--ok'" :title="tr('schedule.latetasksTarefaSComTermino', { lateTasks: baselineInfo.lateTasks })" data-test="baseline-variance">{{ tr('schedule.terminoVsBaseline') }} <strong>{{ formatVariance(baselineInfo.finishVariance) }}</strong></span>
        <span class="cost-chip" :title="costTitle" data-test="cost">{{ tr('schedule.custoEstimado') }} <strong>{{ formatCurrency(cost.totalCost) }}</strong></span>
        <span v-if="cost.plannedValue > 0" class="cost-chip" :class="{ 'is-over': cost.totalCost > cost.plannedValue }" :title="cost.totalCost > cost.plannedValue ? tl('O custo estimado ultrapassa o valor planejado') : tl('Valor planejado no cadastro do projeto')" data-test="planned-value">{{ tr('schedule.planejado') }} <strong>{{ formatCurrency(cost.plannedValue) }}</strong></span>
        <RouterLink v-if="cost.unregisteredNames.length" :to="`/projetos/${projectId}/recursos`" class="cost-warn" data-test="cost-warn" :title="tr('schedule.unregistered', { names: cost.unregisteredNames.join(', ') })">{{ tr('schedule.lengthRecursoSSemCadastro', { length: cost.unregisteredNames.length }) }}</RouterLink>
        <span class="sched-hint">{{ tr('schedule.datasCalculadasAutomaticamenteEmDias') }}</span>
      </footer>
    </section>

    <TaskDetails :d="details" :columns="s.schedule.value?.columns ?? []" :saving="s.saving.value" :resource-options="registered" :quick-create-resource="quickCreateResource" @manage-resources="router.push(`/projetos/${projectId}/recursos`)" />
    <ImpactsDialog :open="impactTaskId !== null" :task="impactTask" :saving="impacts.saving.value" :error="impacts.error.value" @close="impactTaskId = null" @add="impacts.add" @update="impacts.update" @remove="impacts.remove" />
    <ConfirmDialog
      :open="confirmDelete" :message="tr('schedule.excluirATarefaQuotName', { name: s.selected.value?.name })"
      :detail="s.selected.value?.isSummary ? tl('As subtarefas também serão excluídas.') : tl('Esta ação não pode ser desfeita.')"
      @cancel="confirmDelete = false" @confirm="removeSelected"
    />
    <DuplicateDialog
      :open="duplicateOpen" :title="tr('schedule.duplicarTarefa')" :error="s.error.value" :busy="s.saving.value"
      :description="s.selected.value?.isSummary ? tl('Copia a tarefa-resumo com todas as subtarefas, logo abaixo da original. O andamento da cópia começa zerado.') : tl('Copia a tarefa logo abaixo da original. O andamento da cópia começa zerado.')"
      @cancel="duplicateOpen = false" @confirm="duplicateSelected"
    />
    <ScheduleInterchangePanel :open="interchangeOpen" :schedule="s.schedule.value" :importer="importer" @close="interchangeOpen = false" @import="runImport" />
    <CriticalPathDialog :open="criticalOpen" :schedule="s.schedule.value" :highlighted="showCritical" @close="criticalOpen = false" @select="showTask" @highlight="showCritical = $event" />
    <ConfirmDialog
      :open="confirmBaseline" :title="tr('schedule.substituirBaseline')" confirm-label="Substituir" message="Já existe uma baseline salva neste projeto."
      detail="Ela será substituída pelas datas atuais do cronograma." :busy="s.saving.value"
      @cancel="confirmBaseline = false" @confirm="saveBaseline"
    />
  </AppShell>
</template>

<style scoped>
.sched { display: flex; flex-direction: column; gap: 0.75rem; max-width: 100%; height: var(--view-h, calc(100vh - 10rem)); min-height: 28rem; }
.sched-head { display: flex; align-items: center; gap: 1rem; }
.sched-title { flex: 1; }
.cal-chip { display: inline-flex; align-items: center; gap: 0.4rem; margin-top: 0.25rem; padding: 0.15rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 600; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.cal-chip:hover { border-color: var(--c-primary); }
.cal-chip:focus-visible { outline: none; box-shadow: var(--ring); }
.views { display: inline-flex; overflow: hidden; border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.views-btn { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: none; border-right: 1px solid var(--c-border-strong); }
.views-btn:last-child { border-right: none; }
.views-btn.is-active { color: var(--c-primary); background-color: var(--c-primary-50); cursor: default; }
.sched-title h1 { margin: 0; font-size: var(--fs-display); font-weight: 800; letter-spacing: -0.02em; color: var(--c-ink); line-height: 1.2; }
.sched-title p { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.sched-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.35rem; padding: 0.4rem 0.5rem; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); box-shadow: var(--shadow-xs); }
.tool { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.4rem 0.7rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); cursor: pointer; background: none; border: 1px solid transparent; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.tool:hover:not(:disabled) { color: var(--c-primary); background-color: var(--c-primary-50); }
.tool:focus-visible { outline: none; box-shadow: var(--ring); }
.tool:disabled { cursor: not-allowed; opacity: 0.4; }
.tool.is-on { color: var(--c-primary); background-color: var(--c-primary-50); border-color: var(--c-primary-200, var(--c-border-strong)); }
.tool--critical.is-on { color: var(--t-bad-fg); background-color: var(--t-bad-bg); border-color: var(--t-bad-bd); }
.tool--io:hover:not(:disabled) { color: #2f6bb5; background-color: #e6eefa; }
.tool--impact:hover:not(:disabled) { color: var(--t-bad-fg); background-color: var(--t-bad-bg); }
.impact-flag { --sev: #e8a013; display: inline-flex; flex: none; align-items: center; gap: 0.2rem; margin-right: 0.3rem; padding: 0.1rem 0.4rem; font: inherit; font-size: 0.66rem; font-weight: 800; color: #fff; cursor: pointer; background: var(--sev); border: none; border-radius: var(--radius-pill); }
.impact-flag:hover { filter: brightness(0.92); }
.tool--danger:hover:not(:disabled) { color: var(--c-danger); background-color: var(--c-danger-bg); }
.tool-sep { width: 1px; height: 1.4rem; margin: 0 0.25rem; background-color: var(--c-border); }
.tool-grow { flex: 1; }
.zoom { display: inline-flex; overflow: hidden; border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.zoom-btn { padding: 0.35rem 0.8rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: none; border-right: 1px solid var(--c-border-strong); }
.zoom-btn:last-child { border-right: none; }
.zoom-btn.is-active { color: var(--c-primary); background-color: var(--c-primary-50); }
.sched-msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; border-radius: var(--radius-sm); }
.sched-msg--erro { color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); }
.sched-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.sched-scroll { position: relative; flex: 1; min-height: 0; overflow: auto; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); box-shadow: var(--shadow-sm); }
.sched-grid { display: flex; min-width: max-content; min-height: 100%; }

.sched-table { position: sticky; left: 0; z-index: 3; flex: none; background-color: var(--c-surface); border-right: 2px solid var(--c-border-strong); }
.sched-thead, .sched-row { display: grid; grid-template-columns: var(--cols); align-items: center; }
.sched-thead { position: sticky; top: 0; z-index: 2; height: 48px; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); text-transform: uppercase; letter-spacing: 0.03em; background-color: var(--c-surface); border-bottom: 1px solid var(--c-border-strong); }
.sched-thead > span { position: relative; padding: 0 0.4rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.sched-row { box-sizing: border-box; border-bottom: 1px solid var(--c-border); cursor: default; }
.sched-row:nth-child(even) { background-color: var(--c-surface-2); }
.sched-row.is-selected { background-color: #6e3f7514; box-shadow: inset 3px 0 0 var(--c-primary); }
.sched-row.is-summary .cell--name { font-weight: 800; color: var(--c-ink); }
.c-id { padding: 0 0.4rem; font-size: var(--fs-xs); text-align: center; color: var(--c-text-faint); }
.c-name { display: flex; align-items: center; gap: 0.25rem; min-width: 0; }
.c-fin.cell-ro { padding: 0 0.5rem; font-size: var(--fs-sm); color: var(--c-text); }
.cell { box-sizing: border-box; width: 100%; height: 30px; padding: 0 0.4rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: transparent; border: 1px solid transparent; border-radius: var(--radius-xs); }
.cell:hover:not(:disabled) { border-color: var(--c-border-strong); background-color: var(--c-surface); }
.cell:focus { border-color: var(--c-primary); background-color: var(--c-surface); box-shadow: var(--ring); outline: none; }
.cell:disabled { color: var(--c-text); cursor: default; }
.cell--num { text-align: right; padding-right: 0.2rem; }
.cell--name { min-width: 0; }
input[type='date'].cell { padding: 0 0.2rem; font-size: 0.8rem; }
.twisty, .twisty-spacer { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 18px; height: 18px; padding: 0; color: var(--c-text-muted); background: none; border: none; }
.twisty { cursor: pointer; border-radius: 4px; }
.twisty:hover { background-color: var(--c-surface-3); }
.twisty svg { transition: transform var(--dur-1) var(--ease); }
.diamond { flex: none; width: 9px; height: 9px; margin: 0 4.5px; background-color: #c65d3b; transform: rotate(45deg); }
.sched-empty { padding: 2rem 1rem; text-align: center; color: var(--c-text-muted); }
.sched-foot { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1.5rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.sched-foot strong { color: var(--c-ink); }
.sched-hint { margin-left: auto; font-size: var(--fs-xs); color: var(--c-text-faint); }

/* ---- Visual moderno ---- */
.sched { gap: 1rem; }
.sched-head { padding: 0.9rem 1.25rem; background: radial-gradient(120% 220% at 0% 0%, #6e3f7524 0%, transparent 55%), linear-gradient(135deg, var(--c-surface), var(--c-surface-2)); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.sched-back { border-radius: var(--radius-pill); }
.sched-title h1 { font-size: 1.5rem; background: linear-gradient(90deg, var(--c-ink), var(--c-primary)); -webkit-background-clip: text; background-clip: text; -webkit-text-fill-color: transparent; }
.sched-title p { font-weight: 600; }
.views { padding: 3px; background: var(--c-surface-3); border: 0; border-radius: var(--radius-pill); }
.views-btn { border: 0; border-radius: var(--radius-pill); background: transparent; transition: all var(--dur-1) var(--ease); }
.views-btn:not(.is-active):hover { color: var(--c-primary); }
.views-btn.is-active { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 6px 14px -6px #6e3f75b0; }

.sched-toolbar { gap: 0.3rem; padding: 0.5rem 0.6rem; background: color-mix(in srgb, var(--c-surface) 82%, transparent); backdrop-filter: blur(10px); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.tool { border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.tool:hover:not(:disabled) { transform: translateY(-1px); box-shadow: 0 6px 14px -8px #6e3f75a0; }
.tool-sep { background: linear-gradient(180deg, transparent, var(--c-border-strong), transparent); }
.zoom { padding: 3px; background: var(--c-surface-3); border: 0; border-radius: var(--radius-pill); }
.zoom-btn { border: 0; border-radius: var(--radius-pill); background: transparent; transition: all var(--dur-1) var(--ease); }
.zoom-btn.is-active { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-xs); }

.sched-scroll { border-radius: var(--radius-lg); box-shadow: var(--shadow-md); }
.sched-table { border-right: 1px solid var(--c-border-strong); box-shadow: 8px 0 18px -14px #15151555; }
.sched-thead { color: #fff; letter-spacing: 0.05em; background: linear-gradient(135deg, #5a2f66, #43234a 70%); border-bottom: 0; }
.sched-row { transition: background-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.sched-row:nth-child(even) { background-color: transparent; }
.sched-row:hover { background-color: var(--c-primary-50); }
.sched-row.is-selected { background: linear-gradient(90deg, #6e3f7524, #6e3f7508); box-shadow: inset 4px 0 0 var(--c-primary); }
.sched-row.is-summary { background-color: var(--c-surface-2); }
.sched-row.is-summary:hover { background-color: var(--c-primary-50); }
.cell { border-radius: var(--radius-sm); }
.cell:hover:not(:disabled) { background-color: var(--c-surface); border-color: var(--c-primary-200); }
.diamond { background: linear-gradient(135deg, #e8845f, #c65d3b); box-shadow: 0 2px 6px -1px #c65d3b99; }
.impact-flag { box-shadow: 0 3px 8px -3px var(--sev); }
.sched-empty { padding: 3rem 1rem; }

.sched-foot { gap: 0.5rem; padding: 0.4rem 0; }
.sched-foot > span:not(.sched-hint) { padding: 0.3rem 0.85rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); box-shadow: var(--shadow-xs); }

/* ---- Responsivo ---- */
.sched-head { flex-wrap: wrap; }
@media (max-width: 900px) {
  .sched-head { padding: 0.75rem 1rem; }
  .sched-title { order: -1; flex: 1 1 60%; }
  .views { order: 3; width: 100%; justify-content: center; }
  .tool-grow { display: none; }
  .sched-toolbar { overflow-x: auto; flex-wrap: nowrap; }
  .tool, .zoom { flex: none; white-space: nowrap; }
  .sched-hint { margin-left: 0; width: 100%; }
}
@media (max-width: 560px) { .tool { padding: 0.4rem 0.55rem; } .sched-back { padding-inline: 0.7rem; } }
.cell:disabled { pointer-events: none; } /* o duplo clique em campos bloqueados chega à linha */
.sched-row { user-select: none; }
.sched-row .cell { user-select: text; }
.col-grip { position: absolute; top: 0; right: 0; bottom: 0; z-index: 1; width: 8px; cursor: col-resize; touch-action: none; }
.col-grip::after { content: ''; position: absolute; top: 25%; right: 3px; bottom: 25%; width: 2px; border-radius: 2px; background: #ffffff55; }
.col-grip:hover::after { background: #fff; }
.panel-grip { position: absolute; top: 0; right: -4px; bottom: 0; z-index: 4; width: 8px; cursor: col-resize; touch-action: none; }
.panel-grip:hover { background: linear-gradient(90deg, transparent 3px, var(--c-primary) 3px, var(--c-primary) 5px, transparent 5px); }
.sched-scroll.is-resizing { cursor: col-resize; user-select: none; }
.sched-scroll.is-resizing .panel-grip { background: linear-gradient(90deg, transparent 3px, var(--c-primary) 3px, var(--c-primary) 5px, transparent 5px); }
.cost-chip { cursor: help; }
.sched-foot > .cost-chip { color: var(--c-primary); }
.sched-foot > .cost-chip.is-over { color: var(--c-danger); border-color: var(--c-danger-border); background: var(--c-danger-bg); }
.sched-foot > .cost-chip--crit { color: var(--t-bad-fg); }
.sched-foot > .cost-chip--ok { color: var(--t-ok-fg); }
.cost-warn { padding: 0.3rem 0.85rem; font-size: var(--fs-xs); font-weight: 700; color: var(--t-warn-fg); text-decoration: none; background: var(--t-warn-bg); border-radius: var(--radius-pill); }
</style>
