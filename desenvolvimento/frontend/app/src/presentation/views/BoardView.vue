<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted, reactive, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  allAssignees, buildCards, delayRisk, buildPhaseCards, emptyFilters, filterCards, groupByColumn, initials, lastChildId, parentOptions, type BoardCard, type BoardMode,
} from '@/domain/boards/Board'
import type { ColumnDraft } from '@/domain/boards/BoardRules'
import { IMPACT_SEVERITY_COLORS } from '@/domain/impacts/Impact'
import { formatBR, todayISO } from '@/domain/schedules/dates'
import { container } from '@/infrastructure/di/container'
import BoardSettingsDialog from '../components/BoardSettingsDialog.vue'
import { useProjectResources } from '../composables/useProjectResources'
import TaskDetails from '../components/TaskDetails.vue'
import { useTaskDetails } from '../composables/useTaskDetails'
import { useSchedule } from '../composables/useSchedule'
import AppShell from '../layouts/AppShell.vue'
const { tr, trn, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const s = useSchedule(container, projectId)

const filters = reactive(emptyFilters())
const columns = computed(() => s.schedule.value?.columns ?? [])
const mode = ref<BoardMode>('tasks')
const isPhases = computed(() => mode.value === 'phases')
const allCards = computed(() => (isPhases.value ? buildPhaseCards(s.tasks.value, columns.value) : buildCards(s.tasks.value)))
const cards = computed(() => filterCards(allCards.value, filters))
const byColumn = computed(() => groupByColumn(cards.value, columns.value))
const cardCounts = computed(() => Object.fromEntries(Object.entries(groupByColumn(allCards.value, columns.value)).map(([id, list]) => [id, list.length])))
const parents = computed(() => parentOptions(s.tasks.value))
const assignees = computed(() => allAssignees(allCards.value))
const hasFilters = computed(() => !!(filters.search || filters.parentId || filters.assignee))
const clearFilters = () => Object.assign(filters, emptyFilters())

// ---- novo item (coluna New) ----
const newTitle = ref('')
const adding = ref(false)
async function addItem() {
  const title = newTitle.value.trim()
  if (!title) { adding.value = false; return }
  const afterTaskId = filters.parentId
    ? lastChildId(s.tasks.value, filters.parentId)
    : [...s.tasks.value].reverse().find((t) => t.level === 0)?.id ?? null
  if (await s.addTask(1, title, afterTaskId)) newTitle.value = ''
}

// ---- arrastar e soltar entre colunas ----
const dragId = ref<string | null>(null)
const overColumn = ref<string | null>(null)
const onDragStart = (e: DragEvent, card: BoardCard) => {
  if (card.isPhase) return e.preventDefault()
  dragId.value = card.id
  e.dataTransfer?.setData('text/plain', card.id)
  if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move'
}
async function onDrop(columnId: string) {
  overColumn.value = null
  if (isPhases.value) { dragId.value = null; return }
  const task = s.tasks.value.find((t) => t.id === dragId.value)
  dragId.value = null
  if (task) await s.setColumn(task, columnId)
}

// ---- detalhes do item ----
const details = useTaskDetails(container, projectId, s, (id) => allCards.value.find((c) => c.id === id)?.parentName ?? null)
const openCard = (card: BoardCard) => details.open(card.id)

const shortDate = (iso: string) => formatBR(iso).slice(0, 5)

// ---- visual: resumo do andamento, atraso e anel de progresso ----
const today = todayISO()
const total = computed(() => cards.value.length)
const countOf = (columnId: string) => byColumn.value[columnId]?.length ?? 0
const share = (columnId: string) => (total.value ? (countOf(columnId) / total.value) * 100 : 0)
const overLimit = (columnId: string, limit: number | null) => limit !== null && countOf(columnId) > limit
const donePercent = computed(() => (total.value ? Math.round(cards.value.reduce((sum, c) => sum + c.percentComplete, 0) / total.value) : 0))
const riskOf = (c: BoardCard) => delayRisk(c, today)
const isOverdue = (c: BoardCard) => c.percentComplete < 100 && c.finish < today
const RING = 2 * Math.PI * 8
const dash = (pct: number) => `${(RING * pct) / 100} ${RING}`
const shownAssignees = (c: BoardCard) => c.assignees.slice(0, 3)

// ---- configuração das colunas ----
const settingsOpen = ref(false)
const settingsError = ref('')
const openSettings = () => { settingsError.value = ''; settingsOpen.value = true }
async function saveSettings(drafts: ColumnDraft[], reassign: Record<string, string>) {
  settingsError.value = ''
  if (await s.configureBoard(drafts, reassign)) settingsOpen.value = false
  else settingsError.value = s.error.value
}

const { registered, load: loadResources, quickCreate: quickCreateResource } = useProjectResources(container, projectId)
onMounted(async () => {
  void loadResources()
  await s.load()
})
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="board" data-test="board">
      <header class="board-head">
        <button type="button" class="back" data-test="back" :aria-label="tr('common.voltarParaProjetos')" :title="tr('common.voltarParaProjetos')" @click="router.push('/projetos')">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>
        </button>
        <div class="board-title">
          <p class="eyebrow">{{ tr('common.projeto') }}</p>
          <h1><span data-test="project-name">{{ s.schedule.value?.projectName }}</span></h1>
        </div>
        <button type="button" class="gear" data-test="board-settings-open" :title="tr('board.configurarColunas')" :aria-label="tr('board.configurarColunasDoBoard')" @click="openSettings">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3" /><path d="M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z" /></svg>
          <span>{{ tr('board.colunas') }}</span>
        </button>
        <div class="mode" role="group" :aria-label="tr('board.tipoDeItem')" data-test="mode">
          <button type="button" class="mode-btn" :class="{ 'is-active': !isPhases }" :aria-pressed="!isPhases" data-test="mode-tasks" @click="mode = 'tasks'">{{ tr('common.tarefas2') }}</button>
          <button type="button" class="mode-btn" :class="{ 'is-active': isPhases }" :aria-pressed="isPhases" data-test="mode-phases" @click="mode = 'phases'">{{ tr('board.fasesDoProjeto') }}</button>
        </div>
        <nav class="views" :aria-label="tr('common.visualizacao')">
          <button type="button" class="views-btn is-active" aria-current="page">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="5" height="18" rx="1.5" /><rect x="10" y="3" width="5" height="12" rx="1.5" /><rect x="17" y="3" width="4" height="8" rx="1.5" /></svg>{{ tr('common.board') }}
          </button>
          <button type="button" class="views-btn" data-test="to-schedule" @click="router.push(`/projetos/${projectId}/cronograma`)">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 5h8" /><path d="M7 12h10" /><path d="M13 19h8" /><path d="M3 3v18" /></svg>{{ tr('common.cronograma') }}
          </button>
          <button type="button" class="views-btn" data-test="to-dashboard" @click="router.push(`/projetos/${projectId}/dashboard`)">
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20V10" /><path d="M10 20V4" /><path d="M16 20v-7" /><path d="M22 20H2" /></svg>{{ tr('common.dashboard') }}
          </button>
        </nav>
      </header>

      <div class="overview" v-if="s.schedule.value">
        <div class="overview-main">
          <div class="overview-top">
            <span class="overview-pct">{{ donePercent }}<small>%</small></span>
            <span class="overview-label">{{ tr('board.doneLabel') }} · {{ total }} {{ trn(isPhases ? 'board.phase' : 'board.item', total) }}</span>
          </div>
          <div class="stack" role="img" :aria-label="tr('board.distribution', { list: columns.map((c) => `${c.name} ${countOf(c.id)}`).join(', ') })">
            <span v-for="c in columns" :key="c.id" class="stack-seg" :style="{ width: `${share(c.id)}%`, background: c.color }" :title="`${c.name}: ${countOf(c.id)}`" />
          </div>
        </div>
        <ul class="legend">
          <li v-for="c in columns" :key="c.id"><i class="dot" :style="{ background: c.color }" />{{ c.name }} <b>{{ countOf(c.id) }}</b></li>
        </ul>
      </div>

      <div class="board-filters">
        <label class="search">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="11" cy="11" r="7" /><path d="M20 20l-3.5-3.5" /></svg>
          <input v-model="filters.search" data-test="search" :placeholder="tr('board.buscarPorTituloIdOu')" :aria-label="tr('board.filtrarItens')" />
        </label>
        <select v-model="filters.parentId" data-test="filter-parent" class="pill-select" :aria-label="tr('board.itemPai')">
          <option :value="null">{{ tr('board.todosOsItensPai') }}</option>
          <option v-for="p in parents" :key="p.id" :value="p.id">{{ p.label }}</option>
        </select>
        <select v-model="filters.assignee" data-test="filter-assignee" class="pill-select" :aria-label="tr('common.responsavel')">
          <option :value="null">{{ tr('board.todosOsResponsaveis') }}</option>
          <option v-for="a in assignees" :key="a" :value="a">{{ a }}</option>
        </select>
        <button v-if="hasFilters" type="button" class="clear" data-test="clear-filters" @click="clearFilters">
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>{{ tr('board.limparFiltros') }}
        </button>
        <span class="board-count" data-test="count">{{ cards.length }} {{ isPhases ? (cards.length === 1 ? 'fase' : 'fases') : (cards.length === 1 ? 'item' : 'itens') }}</span>
      </div>

      <p v-if="s.error.value" class="board-msg" role="alert" data-test="error">{{ s.error.value }}</p>
      <p v-if="s.loadError.value" class="board-msg" role="alert" data-test="load-error">{{ s.loadError.value }}</p>
      <p v-if="s.loading.value" class="board-status" data-test="loading">{{ tr('board.carregandoBoard') }}</p>

      <div v-else-if="s.schedule.value" class="columns" :style="{ '--cols': columns.length }">
        <section
          v-for="(col, index) in columns" :key="col.id" class="col" :class="{ 'is-over': overColumn === col.id }"
          :style="{ '--accent': col.color }" :data-test="`col-${col.name}`"
          @dragover.prevent="overColumn = col.id" @dragleave="overColumn = null" @drop.prevent="onDrop(col.id)"
        >
          <header class="col-head">
            <i class="dot" :style="{ background: col.color }" />
            <h2 :title="col.name">{{ col.name }}</h2>
            <span class="col-count" :class="{ 'is-over-limit': overLimit(col.id, col.wipLimit) }" data-test="col-count" :title="col.wipLimit ? tr('board.limiteDeWiplimitItens', { wipLimit: col.wipLimit }) : undefined">
              {{ countOf(col.id) }}<template v-if="col.wipLimit">/{{ col.wipLimit }}</template>
            </span>
          </header>

          <div v-if="index === 0 && !isPhases" class="new-item">
            <button v-if="!adding" type="button" class="new-btn" data-test="new-item" @click="adding = true">
              <span class="new-plus"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg></span>
              {{ tr('board.newItem') }}
            </button>
            <input v-else v-model="newTitle" class="new-input" data-test="new-input" :placeholder="tr('board.tituloDoItemEEnter')" autofocus @keydown.enter.prevent="addItem" @keydown.esc="adding = false; newTitle = ''" @blur="newTitle.trim() || (adding = false)" />
          </div>

          <div class="col-body">
            <article
              v-for="card in byColumn[col.id]" :key="card.id" class="card"
              :draggable="!card.isPhase" :class="{ 'has-risk': !card.isPhase && !isOverdue(card) && !!riskOf(card), 'has-late': card.isPhase && card.lateCount > 0, 'has-risk-phase': card.isPhase && !card.lateCount && card.riskCount > 0, 'is-phase': card.isPhase, 'is-dragging': dragId === card.id, 'is-milestone': card.isMilestone, 'is-overdue': isOverdue(card) }"
              tabindex="0" data-test="card" @dragstart="onDragStart($event, card)" @dragend="dragId = null; overColumn = null"
              @click="openCard(card)" @keydown.enter="openCard(card)"
            >
              <div class="card-top">
                <span class="kind" :class="{ 'is-ms': card.isMilestone, 'is-phase': card.isPhase }">
                  <svg v-if="card.isPhase" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V7z" /></svg>
                  <svg v-else-if="card.isMilestone" width="12" height="12" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2l10 10-10 10L2 12z" /></svg>
                  <svg v-else width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10" /></svg>
                  {{ card.isPhase ? tl('Fase') : card.isMilestone ? tl('Marco') : tl('Tarefa') }} #{{ card.rowNumber }}
                </span>
                <span v-if="card.openImpacts" class="impact-badge" :style="{ '--sev': IMPACT_SEVERITY_COLORS[card.impactSeverity ?? 'Medium'] }" :title="tr('board.openimpactsImpactoSEmAberto', { openImpacts: card.openImpacts })" data-test="card-impact">
                  <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ card.openImpacts }}
                </span>
                <span v-if="card.isPhase && card.lateCount" class="phase-alert" :title="trn('board.phaseLate', card.lateCount)" data-test="phase-late">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ card.lateCount }} {{ card.lateCount === 1 ? 'atrasada' : 'atrasadas' }}
                </span>
                <span v-if="card.isPhase && card.riskCount" class="risk" :class="card.lateCount ? 'risk--after' : 'risk--first'" data-test="phase-risk" :title="trn('board.phaseRisk', card.riskCount)">
                  <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ tr('board.riskcountEmRisco', { riskCount: card.riskCount }) }}
                </span>
                <span v-if="!card.isPhase && isOverdue(card)" class="late" :title="tr('board.prazoVencido')">{{ tr('board.atrasado') }}</span>
                <span v-else-if="!card.isPhase && riskOf(card)" class="risk" data-test="card-risk" :title="tr('board.riscoDeAtrasoNDo', { n: riskOf(card)!.expectedPercent, percentComplete: card.percentComplete, n2: riskOf(card)!.gap })">
                  <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ tr('board.risco') }}
                </span>
                <span v-else-if="!card.isPhase || !(card.lateCount || card.riskCount)" class="effort" :title="tr('board.durationdaysDiaSUteis', { durationDays: card.durationDays })">{{ card.durationDays }}d</span>
              </div>

              <h3 class="card-title" data-test="card-title">{{ card.title }}</h3>

              <p v-if="card.isPhase" class="phase-count" data-test="phase-count">{{ trn('board.phaseTasksDone', card.taskCount, { done: card.doneCount }) }}</p>

              <p v-if="card.parentName" class="tag" :title="card.parentName">
                <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V7z" /></svg>
                <span>{{ card.parentName }}</span>
              </p>

              <div class="card-foot">
                <div class="people" :title="card.assignees.join(', ') || tl('Sem responsável')">
                  <template v-if="card.assignees.length">
                    <span v-for="a in shownAssignees(card)" :key="a" class="avatar">{{ initials(a) }}</span>
                    <span v-if="card.assignees.length > 3" class="avatar avatar--more">+{{ card.assignees.length - 3 }}</span>
                    <span class="who-name">{{ card.assignees[0] }}</span>
                  </template>
                  <template v-else><span class="avatar avatar--none">
                    <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="4" /><path d="M4 21a8 8 0 0 1 16 0" /></svg>
                  </span><span class="who-name who-name--none">{{ tr('board.semResponsavel') }}</span></template>
                </div>
                <span class="date" :class="{ 'is-late': isOverdue(card) }">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="5" width="18" height="16" rx="2" /><path d="M3 10h18" /><path d="M8 3v4" /><path d="M16 3v4" /></svg>
                  {{ shortDate(card.finish) }}
                </span>
                <svg class="ring" width="22" height="22" viewBox="0 0 22 22" role="img" :aria-label="tr('board.percentcompleteConcluido', { percentComplete: card.percentComplete })">
                  <title>{{ tr('board.percentcompleteConcluido', { percentComplete: card.percentComplete }) }}</title>
                  <circle cx="11" cy="11" r="8" class="ring-track" />
                  <circle v-if="card.percentComplete > 0" cx="11" cy="11" r="8" class="ring-fill" :stroke-dasharray="dash(card.percentComplete)" transform="rotate(-90 11 11)" />
                </svg>
              </div>
            </article>

            <div v-if="!byColumn[col.id]?.length" class="col-empty">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="16" rx="3" /><path d="M8 10h8" /><path d="M8 14h5" /></svg>
              <span>{{ tr('board.nenhumItem') }}</span>
              <small v-if="!isPhases">{{ tr('board.arrasteUmCardParaCa') }}</small>
            </div>
          </div>
        </section>
      </div>
    </section>

    <TaskDetails :d="details" :columns="columns" :saving="s.saving.value" :resource-options="registered" :quick-create-resource="quickCreateResource" @manage-resources="router.push(`/projetos/${projectId}/recursos`)" />
    <BoardSettingsDialog :open="settingsOpen" :columns="columns" :card-counts="cardCounts" :error="settingsError" :saving="s.saving.value" @close="settingsOpen = false" @save="saveSettings" />
  </AppShell>
</template>

<style scoped>
.board { display: flex; flex-direction: column; gap: 0.9rem; height: var(--view-h, calc(100vh - 10rem)); min-height: 30rem; }

/* cabeçalho */
.board-head { display: flex; align-items: center; gap: 0.9rem; }
.back { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.5rem; height: 2.5rem; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 50%; box-shadow: var(--shadow-xs); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease); }
.back:hover { box-shadow: var(--shadow-md); transform: translateX(-2px); }
.back:focus-visible { outline: none; box-shadow: var(--ring); }
.board-title { flex: 1; min-width: 0; }
.eyebrow { margin: 0; font-size: 0.7rem; font-weight: 700; letter-spacing: 0.1em; text-transform: uppercase; color: var(--c-text-faint); }
.board-title h1 { margin: 0; overflow: hidden; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.2; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.mode { display: inline-flex; gap: 0.25rem; padding: 0.25rem; background: var(--t-track); border-radius: var(--radius-pill); }
.mode-btn { padding: 0.4rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-pill); transition: background-color var(--dur-1), color var(--dur-1); }
.mode-btn:hover:not(.is-active) { color: var(--c-ink); background: #ffffff80; }
.mode-btn.is-active { color: var(--c-primary); cursor: default; background: var(--c-surface); box-shadow: var(--shadow-sm); }
.mode-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.card.is-phase { cursor: pointer; }
.kind.is-phase { color: var(--c-primary); background: var(--c-primary-50); }
.card.has-late { border-color: var(--c-danger-border); box-shadow: 0 0 0 1px var(--c-danger-border), 0 6px 18px -8px #d1343855; }
.phase-alert { display: inline-flex; align-items: center; gap: 0.3rem; margin-left: auto; padding: 0.1rem 0.55rem 0.1rem 0.45rem; font-size: 0.66rem; font-weight: 800; letter-spacing: 0.02em; color: #fff; background: var(--c-danger-solid); border-radius: var(--radius-pill); animation: phase-pulse 2s ease-in-out infinite; }
@keyframes phase-pulse { 0%, 100% { box-shadow: 0 0 0 0 #d1343870; } 50% { box-shadow: 0 0 0 5px #d1343800; } }
@media (prefers-reduced-motion: reduce) { .phase-alert { animation: none; } }
.risk { display: inline-flex; align-items: center; gap: 0.25rem; padding: 0.1rem 0.55rem 0.1rem 0.45rem; font-size: 0.66rem; font-weight: 800; letter-spacing: 0.03em; text-transform: uppercase; color: #5c4200; background: #ffc928; border-radius: var(--radius-pill); }
.risk--after { margin-left: 0.35rem; }
.risk--first { margin-left: auto; }
.card.has-risk-phase { border-color: var(--t-warn-bd); box-shadow: 0 0 0 1px #f0d27a, 0 6px 18px -8px #ffc92866; }
.impact-badge + .risk { margin-left: 0.35rem; }
.card.has-risk { border-color: var(--t-warn-bd); box-shadow: 0 0 0 1px #f0d27a, 0 6px 18px -8px #ffc92866; }
.phase-count { margin: 0; font-size: 0.72rem; font-weight: 600; color: var(--c-text-muted); }
.views { display: inline-flex; gap: 0.25rem; padding: 0.25rem; background: var(--t-track); border-radius: var(--radius-pill); }
.views-btn { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.4rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-pill); transition: background-color var(--dur-1), color var(--dur-1); }
.views-btn:hover:not(.is-active) { color: var(--c-ink); background: #ffffff80; }
.views-btn.is-active { color: var(--c-primary); cursor: default; background: var(--c-surface); box-shadow: var(--shadow-sm); }

/* resumo do andamento */
.overview { display: flex; align-items: center; gap: 1.5rem; padding: 0.85rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.overview-main { flex: 1; min-width: 0; }
.overview-top { display: flex; align-items: baseline; gap: 0.6rem; margin-bottom: 0.5rem; }
.overview-pct { font-size: 1.6rem; font-weight: 800; letter-spacing: -0.03em; line-height: 1; color: var(--c-ink); }
.overview-pct small { margin-left: 1px; font-size: 0.9rem; color: var(--c-text-muted); }
.overview-label { font-size: var(--fs-sm); color: var(--c-text-muted); }
.stack { display: flex; height: 8px; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.stack-seg { display: block; height: 100%; transition: width 0.35s var(--ease); }
.stack-seg + .stack-seg { box-shadow: -2px 0 0 var(--c-surface); }
.legend { display: flex; flex: none; flex-wrap: wrap; gap: 0.4rem 1.1rem; margin: 0; padding: 0; list-style: none; font-size: var(--fs-sm); color: var(--c-text-muted); }
.legend li { display: inline-flex; align-items: center; gap: 0.4rem; }
.legend b { color: var(--c-ink); font-variant-numeric: tabular-nums; }

/* filtros */
.board-filters { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; }
.search { display: flex; flex: 1 1 18rem; align-items: center; gap: 0.55rem; max-width: 26rem; padding: 0 0.95rem; color: var(--c-text-faint); background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); box-shadow: var(--shadow-xs); transition: border-color var(--dur-1), box-shadow var(--dur-1); }
.search:focus-within { color: var(--c-primary); border-color: var(--c-primary); box-shadow: var(--ring); }
.search input { flex: 1; min-width: 0; padding: 0.55rem 0; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: none; border: none; outline: none; }
.pill-select { width: auto; max-width: 16rem; padding: 0.5rem 2rem 0.5rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); cursor: pointer; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); box-shadow: var(--shadow-xs); appearance: none; background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='14' height='14' viewBox='0 0 24 24' fill='none' stroke='%236a7178' stroke-width='2.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M6 9l6 6 6-6'/%3E%3C/svg%3E"); background-repeat: no-repeat; background-position: right 0.7rem center; }
.pill-select:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.clear { display: inline-flex; align-items: center; gap: 0.3rem; padding: 0.4rem 0.8rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: none; border-radius: var(--radius-pill); }
.clear:hover { background: #ebdff0; }
.board-count { margin-left: auto; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }
.board-msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background-color: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.board-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }

/* colunas */
.columns { display: grid; flex: 1; grid-template-columns: repeat(var(--cols, 4), minmax(16rem, 1fr)); gap: 0.9rem; min-height: 0; padding-bottom: 0.25rem; overflow-x: auto; }
.col { --accent: #b2b2b2; position: relative; display: flex; flex-direction: column; min-height: 0; overflow: hidden; background: color-mix(in srgb, var(--accent) 7%, #fbf9f6); border: 1px solid color-mix(in srgb, var(--accent) 18%, var(--c-border)); border-radius: var(--radius-lg); transition: background-color var(--dur-2), border-color var(--dur-2), box-shadow var(--dur-2); }
.col::before { content: ''; position: absolute; inset: 0 0 auto 0; height: 3px; background: var(--accent); }
.col.is-over { background: color-mix(in srgb, var(--accent) 14%, #fff); border-color: var(--accent); box-shadow: 0 0 0 3px color-mix(in srgb, var(--accent) 25%, transparent); }
.col-head { display: flex; align-items: center; gap: 0.5rem; padding: 0.95rem 1rem 0.55rem; }
.col-head h2 { min-width: 0; margin: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 0.82rem; font-weight: 800; letter-spacing: 0.06em; text-transform: uppercase; color: var(--c-ink); }
.col-count { min-width: 1.35rem; padding: 0.05rem 0.45rem; font-size: var(--fs-xs); font-weight: 800; text-align: center; font-variant-numeric: tabular-nums; color: color-mix(in srgb, var(--accent) 70%, #151515); background: color-mix(in srgb, var(--accent) 18%, #fff); border-radius: var(--radius-pill); }
.col-count.is-over-limit { color: #fff; background: var(--c-danger-solid); }
.gear { display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.5rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-pill); box-shadow: var(--shadow-xs); transition: all var(--dur-1); }
.gear:hover { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.gear:focus-visible { outline: none; box-shadow: var(--ring); }
.dot { display: inline-block; flex: none; width: 0.6rem; height: 0.6rem; border-radius: 50%; box-shadow: 0 0 0 3px color-mix(in srgb, currentColor 0%, transparent); }
.new-item { padding: 0 0.7rem 0.5rem; }
.new-btn { display: flex; align-items: center; gap: 0.55rem; width: 100%; padding: 0.5rem 0.65rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1.5px dashed color-mix(in srgb, var(--c-text-faint) 55%, transparent); border-radius: var(--radius-md); transition: all var(--dur-1); }
.new-plus { display: inline-flex; align-items: center; justify-content: center; width: 1.3rem; height: 1.3rem; color: #fff; background: var(--c-primary); border-radius: 50%; }
.new-btn:hover { color: var(--c-primary); background: #ffffffa0; border-color: var(--c-primary); }
.new-input { box-sizing: border-box; width: 100%; padding: 0.6rem 0.8rem; font: inherit; font-size: var(--fs-sm); background: var(--c-surface); border: 1px solid var(--c-primary); border-radius: var(--radius-md); outline: none; box-shadow: var(--ring); }
.col-body { display: flex; flex: 1; flex-direction: column; gap: 0.6rem; min-height: 0; padding: 0.3rem 0.7rem 0.9rem; overflow-y: auto; }
.col-empty { display: flex; flex-direction: column; align-items: center; gap: 0.2rem; margin-top: 0.4rem; padding: 1.6rem 1rem; color: var(--c-text-faint); text-align: center; border: 1.5px dashed color-mix(in srgb, var(--accent) 35%, var(--c-border)); border-radius: var(--radius-md); }
.col-empty span { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }
.col-empty small { font-size: var(--fs-xs); }

/* cartões */
.card { display: flex; flex-direction: column; gap: 0.5rem; padding: 0.8rem 0.9rem 0.75rem; cursor: grab; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: 0 1px 2px #1515150d, 0 2px 6px -2px #15151510; transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease), border-color var(--dur-2); }
.card:hover { border-color: color-mix(in srgb, var(--c-primary) 45%, var(--c-border)); box-shadow: 0 10px 24px -10px #6e3f7550; transform: translateY(-2px); }
.card:focus-visible { outline: none; box-shadow: var(--ring); }
.card:active { cursor: grabbing; }
.card.is-dragging { opacity: 0.5; transform: rotate(2deg) scale(0.98); box-shadow: var(--shadow-lg); }
.card-top { display: flex; align-items: center; justify-content: space-between; gap: 0.5rem; }
.kind { display: inline-flex; align-items: center; gap: 0.35rem; padding: 0.12rem 0.55rem 0.12rem 0.4rem; font-size: 0.68rem; font-weight: 700; color: #8a6d00; background: #fdf3c4; border-radius: var(--radius-pill); }
.kind.is-ms { color: #9c3f21; background: #fbe3da; }
.impact-badge { --sev: #e8a013; display: inline-flex; align-items: center; gap: 0.25rem; margin-left: auto; padding: 0.1rem 0.5rem; font-size: 0.68rem; font-weight: 800; color: #fff; background: var(--sev); border-radius: var(--radius-pill); }
.impact-badge + .late, .impact-badge + .effort { margin-left: 0.35rem; }
.effort { padding: 0.1rem 0.45rem; font-size: 0.68rem; font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.late { padding: 0.1rem 0.5rem; font-size: 0.66rem; font-weight: 800; letter-spacing: 0.03em; text-transform: uppercase; color: #fff; background: var(--c-danger-solid); border-radius: var(--radius-pill); }
.card-title { margin: 0; font-size: 0.92rem; font-weight: 700; line-height: 1.35; letter-spacing: -0.005em; color: var(--c-ink); }
.tag { display: inline-flex; align-items: center; gap: 0.35rem; align-self: flex-start; max-width: 100%; margin: 0; padding: 0.15rem 0.6rem 0.15rem 0.45rem; font-size: 0.7rem; font-weight: 600; color: var(--c-primary); background: var(--c-primary-50); border-radius: var(--radius-pill); }
.tag span { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.card-foot { display: flex; align-items: center; gap: 0.6rem; padding-top: 0.5rem; border-top: 1px solid var(--c-surface-3); }
.people { display: flex; flex: 1; align-items: center; min-width: 0; }
.avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.65rem; height: 1.65rem; font-size: 0.6rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #6e3f75, #a672b3); border: 2px solid var(--c-surface); border-radius: 50%; }
.avatar + .avatar { margin-left: -0.5rem; }
.avatar:nth-child(2) { background: linear-gradient(135deg, #c65d3b, #e6935f); }
.avatar:nth-child(3) { background: linear-gradient(135deg, #3f7a6e, #6fb3a0); }
.avatar--more { color: var(--c-text-muted); background: var(--c-surface-3) !important; }
.avatar--none { color: var(--c-text-faint); background: var(--c-surface-3) !important; border-style: dashed; border-color: var(--c-border-strong); }
.who-name { margin-left: 0.45rem; overflow: hidden; font-size: var(--fs-xs); font-weight: 600; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text); }
.who-name--none { margin-left: 0.4rem; font-weight: 500; color: var(--c-text-faint); }
.date { display: inline-flex; flex: none; align-items: center; gap: 0.3rem; font-size: 0.7rem; font-weight: 600; font-variant-numeric: tabular-nums; color: var(--c-text-muted); }
.date.is-late { color: var(--c-danger); }
.ring { flex: none; }
.ring-track { fill: none; stroke: var(--c-surface-3); stroke-width: 3; }
.ring-fill { fill: none; stroke: var(--c-primary); stroke-width: 3; stroke-linecap: round; transition: stroke-dasharray 0.4s var(--ease); }
@media (max-width: 900px) { .overview { flex-direction: column; align-items: stretch; gap: 0.75rem; } }

/* ---- Responsivo ---- */
.board-head { flex-wrap: wrap; }
@media (max-width: 700px) {
  .views { width: 100%; justify-content: center; }
  .search { max-width: none; flex-basis: 100%; }
  .pill-select { max-width: none; flex: 1 1 8rem; }
  .board-count { margin-left: 0; width: 100%; }
  .board-title h1 { font-size: 1.25rem; }
}
</style>
