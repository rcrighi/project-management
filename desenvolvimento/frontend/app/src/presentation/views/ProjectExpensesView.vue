<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import {
  BEHAVIOR_LABELS, NATURE_LABELS, RECURRENCE_LABELS, STATUS_LABELS, share,
  type Expense, type ExpenseBehavior, type ExpenseInput, type ExpenseNature, type ExpenseStatus,
} from '@/domain/expenses/Expense'
import { formatCurrency } from '@/domain/resources/Resource'
import { formatBR } from '@/domain/schedules/dates'
import { container } from '@/infrastructure/di/container'
import ConfirmDialog from '../components/ConfirmDialog.vue'
import ExpenseModal from '../components/ExpenseModal.vue'
import { useExpenses } from '../composables/useExpenses'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const x = useExpenses(container, projectId)

const modal = ref(false)
const editing = ref<Expense | null>(null)
const deleting = ref<Expense | null>(null)
const modalError = ref('')

const s = computed(() => x.data.value.summary)
const hasAny = computed(() => x.items.value.length > 0)
const go = (view: string) => router.push(`/projetos/${projectId}/${view}`)

const natureOptions: (ExpenseNature | 'all')[] = ['all', 'Capex', 'Opex']
const behaviorOptions: (ExpenseBehavior | 'all')[] = ['all', 'Fixed', 'Variable']
const statusOptions: (ExpenseStatus | 'all')[] = ['all', 'Planned', 'Incurred']
const recurrenceOptions = ['all', 'recurring', 'once'] as const
const RECUR_FILTER_LABELS: Record<string, string> = { recurring: tl('Recorrentes'), once: tl('Únicos') }
const label = (v: string, map: Record<string, string>) => (v === 'all' ? tl('Todos') : map[v])

const openNew = () => { editing.value = null; modalError.value = ''; x.error.value = ''; modal.value = true }
const openEdit = (e: Expense) => { editing.value = e; modalError.value = ''; x.error.value = ''; modal.value = true }

async function save(input: ExpenseInput) {
  modalError.value = ''
  if (await x.save(editing.value?.id ?? null, input)) modal.value = false
  else modalError.value = x.error.value
}

async function confirmDelete() {
  if (deleting.value) await x.remove(deleting.value)
  deleting.value = null
}

const qty = (e: Expense) => `${e.quantity.toLocaleString(locale.value, { maximumFractionDigits: 4 })}${e.unit ? ` ${e.unit}` : ''}`
const resetFilters = () => { x.filter.value = { search: '', nature: 'all', behavior: 'all', status: 'all', recurrence: 'all' } }
const usedOfPlanned = computed(() => (x.cost.value.plannedValue > 0 ? (x.cost.value.totalCost / x.cost.value.plannedValue) * 100 : null))

onMounted(x.load)
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="ex" data-test="expenses">
      <header class="ex-head">
        <button type="button" class="app-btn app-btn--outline ex-back" data-test="back" @click="router.push('/projetos')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>{{ tr('common.projetos') }}
        </button>
        <div class="ex-title">
          <h1>{{ tr('projectExpenses.custosDoProjeto') }}</h1>
          <p>{{ tr('projectExpenses.capexEOpexFixosE') }}</p>
        </div>
        <nav class="ex-nav" :aria-label="tr('common.visualizacao')">
          <button type="button" class="ex-nav-btn" data-test="to-schedule" @click="go('cronograma')">{{ tr('common.cronograma') }}</button>
          <button type="button" class="ex-nav-btn" data-test="to-resources" @click="go('recursos')">{{ tr('common.recursos') }}</button>
          <button type="button" class="ex-nav-btn" data-test="to-dashboard" @click="go('dashboard')">{{ tr('common.dashboard') }}</button>
        </nav>
        <button type="button" class="app-btn app-btn--primary" data-test="add-expense" @click="openNew">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>{{ tr('projectExpenses.novoCusto') }}
        </button>
      </header>

      <p v-if="x.error.value && !modal" class="ex-msg" role="alert" data-test="error">{{ x.error.value }}</p>
      <p v-if="x.loading.value" class="ex-status" data-test="loading">{{ tr('projectExpenses.carregandoCustos') }}</p>

      <template v-else>
        <section class="ex-kpis" :aria-label="tr('projectExpenses.resumoDosCustos')" data-test="kpis">
          <article class="kpi kpi--total">
            <span class="kpi-label">{{ tr('projectExpenses.outrosCustos') }}</span>
            <b class="kpi-big" data-test="sum-total">{{ formatCurrency(s.total) }}</b>
            <small>{{ s.count }} {{ s.count === 1 ? 'custo' : 'custos' }}</small>
            <div v-if="x.cost.value.totalCost > 0" class="kpi-project" data-test="project-cost">
              <span>{{ tr('projectExpenses.custoEstimadoDoProjeto') }} <b>{{ formatCurrency(x.cost.value.totalCost) }}</b></span>
              <span>{{ tr('projectExpenses.maoDeObraNOutros', { n: formatCurrency(x.cost.value.laborCost), n2: formatCurrency(x.cost.value.otherCost) }) }}</span>
              <span v-if="usedOfPlanned !== null" :class="{ 'is-over': usedOfPlanned > 100 }">{{ tr('projectExpenses.nDoValorPlanejado', { n: usedOfPlanned.toLocaleString(locale, { maximumFractionDigits: 1 }) }) }}</span>
            </div>
          </article>

          <article class="kpi">
            <span class="kpi-label">{{ tr('common.tipo') }}</span>
            <div class="stack" role="img" :aria-label="`Capex ${formatCurrency(s.capex)}, Opex ${formatCurrency(s.opex)}`">
              <i class="stack-capex" :style="{ width: `${share(s.capex, s.total)}%` }" /><i class="stack-opex" :style="{ width: `${share(s.opex, s.total)}%` }" />
            </div>
            <ul class="legend">
              <li><i class="dot dot--capex" />{{ tr('projectExpenses.capex') }} <b data-test="sum-capex">{{ formatCurrency(s.capex) }}</b></li>
              <li><i class="dot dot--opex" />{{ tr('projectExpenses.opex') }} <b data-test="sum-opex">{{ formatCurrency(s.opex) }}</b></li>
            </ul>
          </article>

          <article class="kpi">
            <span class="kpi-label">{{ tr('projectExpenses.comportamento') }}</span>
            <div class="stack" role="img" :aria-label="`Fixo ${formatCurrency(s.fixed)}, variável ${formatCurrency(s.variable)}`">
              <i class="stack-fixed" :style="{ width: `${share(s.fixed, s.total)}%` }" /><i class="stack-var" :style="{ width: `${share(s.variable, s.total)}%` }" />
            </div>
            <ul class="legend">
              <li><i class="dot dot--fixed" />{{ tr('projectExpenses.fixo') }} <b data-test="sum-fixed">{{ formatCurrency(s.fixed) }}</b></li>
              <li><i class="dot dot--var" />{{ tr('projectExpenses.variavel') }} <b data-test="sum-variable">{{ formatCurrency(s.variable) }}</b></li>
            </ul>
          </article>

          <article class="kpi kpi--rec" data-test="kpi-recurring">
            <span class="kpi-label">{{ tr('projectExpenses.recorrentes') }}</span>
            <b class="kpi-mid" data-test="sum-recurring-month">{{ formatCurrency(s.recurringMonthly) }}<small> {{ tr('projectExpenses.mes') }}</small></b>
            <ul class="legend">
              <li>{{ tr('projectExpenses.porAno') }} <b data-test="sum-recurring-year">{{ formatCurrency(s.recurringMonthly * 12) }}</b></li>
              <li>{{ s.recurringCount }} {{ s.recurringCount === 1 ? tl('custo recorrente') : tl('custos recorrentes') }}</li>
            </ul>
          </article>

          <article class="kpi">
            <span class="kpi-label">{{ tr('common.situacao') }}</span>
            <div class="stack" role="img" :aria-label="`Realizado ${formatCurrency(s.incurred)}, previsto ${formatCurrency(s.planned)}`">
              <i class="stack-done" :style="{ width: `${share(s.incurred, s.total)}%` }" /><i class="stack-plan" :style="{ width: `${share(s.planned, s.total)}%` }" />
            </div>
            <ul class="legend">
              <li><i class="dot dot--done" />{{ tr('projectExpenses.realizado') }} <b data-test="sum-incurred">{{ formatCurrency(s.incurred) }}</b></li>
              <li><i class="dot dot--plan" />{{ tr('projectExpenses.previsto') }} <b data-test="sum-planned">{{ formatCurrency(s.planned) }}</b></li>
            </ul>
          </article>
        </section>

        <div v-if="hasAny" class="ex-toolbar" data-test="toolbar">
          <label class="search">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
            <input v-model="x.filter.value.search" type="search" :placeholder="tr('projectExpenses.buscarPorDescricaoObservacaoOu')" :aria-label="tr('projectExpenses.buscarCustos')" data-test="expense-search" />
          </label>
          <div class="seg" role="group" :aria-label="tr('projectExpenses.filtrarPorTipo')">
            <button v-for="o in natureOptions" :key="o" type="button" class="seg-btn" :class="{ on: x.filter.value.nature === o }" :data-test="`f-nature-${o}`" @click="x.filter.value.nature = o">{{ label(o, NATURE_LABELS) }}</button>
          </div>
          <div class="seg" role="group" :aria-label="tr('projectExpenses.filtrarPorComportamento')">
            <button v-for="o in behaviorOptions" :key="o" type="button" class="seg-btn" :class="{ on: x.filter.value.behavior === o }" :data-test="`f-behavior-${o}`" @click="x.filter.value.behavior = o">{{ label(o, BEHAVIOR_LABELS) }}</button>
          </div>
          <div class="seg" role="group" :aria-label="tr('projectExpenses.filtrarPorRecorrencia')">
            <button v-for="o in recurrenceOptions" :key="o" type="button" class="seg-btn" :class="{ on: x.filter.value.recurrence === o }" :data-test="`f-recurrence-${o}`" @click="x.filter.value.recurrence = o">{{ o === 'all' ? tl('Todos') : RECUR_FILTER_LABELS[o] }}</button>
          </div>
          <div class="seg" role="group" :aria-label="tr('projectExpenses.filtrarPorSituacao')">
            <button v-for="o in statusOptions" :key="o" type="button" class="seg-btn" :class="{ on: x.filter.value.status === o }" :data-test="`f-status-${o}`" @click="x.filter.value.status = o">{{ label(o, STATUS_LABELS) }}</button>
          </div>
        </div>

        <ul v-if="x.visible.value.length" class="ex-list" data-test="expense-list">
          <li v-for="e in x.visible.value" :key="e.id" class="row" :class="`row--${e.nature.toLowerCase()}`" data-test="expense-row">
            <div class="row-main">
              <b class="row-name">{{ e.name }}</b>
              <span class="row-meta">
                <span class="tag" :class="`tag--${e.nature.toLowerCase()}`" data-test="tag-nature">{{ NATURE_LABELS[e.nature] }}</span>
                <span class="tag tag--behavior" data-test="tag-behavior">{{ BEHAVIOR_LABELS[e.behavior] }}</span>
                <span v-if="e.isRecurring && e.recurrence" class="tag tag--rec" :title="tr('projectExpenses.equivaleANPorMes', { n: formatCurrency(e.monthlyEquivalent) })" data-test="tag-recurrence">↻ {{ RECURRENCE_LABELS[e.recurrence] }}</span>
                <span class="row-date">{{ formatBR(e.date) }}</span>
              </span>
              <small v-if="e.notes" class="row-notes">{{ e.notes }}</small>
            </div>
            <div class="row-calc">
              <span v-if="e.behavior === 'Variable'" class="row-formula" data-test="formula">{{ qty(e) }} × {{ formatCurrency(e.unitValue) }}</span>
              <span v-else class="row-formula">{{ tr('projectExpenses.valorFixo') }}</span>
              <small v-if="e.isRecurring" class="row-month" data-test="row-monthly">{{ tr('projectExpenses.nMes', { n: formatCurrency(e.monthlyEquivalent) }) }}</small>
              <b class="row-total" data-test="row-total">{{ formatCurrency(e.total) }}</b>
            </div>
            <button type="button" class="status" :class="e.status === 'Incurred' ? 'status--done' : 'status--plan'" :title="e.status === 'Incurred' ? tl('Realizado — clique para voltar a previsto') : tl('Previsto — clique para marcar como realizado')" :disabled="x.saving.value" data-test="toggle-status" @click="x.toggleStatus(e)">
              <i />{{ STATUS_LABELS[e.status] }}
            </button>
            <span class="row-actions">
              <button type="button" class="icon-btn" :title="tr('common.editar')" :aria-label="tr('projectExpenses.editarCusto')" data-test="edit-expense" @click="openEdit(e)">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
              </button>
              <button type="button" class="icon-btn icon-btn--danger" :title="tr('common.excluir')" :aria-label="tr('projectExpenses.excluirCusto')" data-test="delete-expense" @click="deleting = e">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
              </button>
            </span>
          </li>
        </ul>

        <div v-if="hasAny && x.filtered.value" class="ex-foot" data-test="filter-total">
          <span>{{ tr('projectExpenses.lengthDeLength2CustosTotal', { length: x.visible.value.length, length2: x.items.value.length }) }} <b>{{ formatCurrency(x.visibleTotal.value) }}</b></span>
          <button type="button" class="link" @click="resetFilters">{{ tr('projectExpenses.limparFiltros') }}</button>
        </div>

        <div v-if="hasAny && !x.visible.value.length" class="ex-empty" data-test="no-match">
          <b>{{ tr('projectExpenses.nenhumCustoEncontrado') }}</b>
          <span>{{ tr('projectExpenses.ajusteABuscaOuOs') }}</span>
          <button type="button" class="link" @click="resetFilters">{{ tr('projectExpenses.limparFiltros') }}</button>
        </div>

        <div v-if="!hasAny" class="ex-empty ex-empty--first" data-test="empty">
          <span class="ex-empty-ico" aria-hidden="true">
            <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 1v22" /><path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6" /></svg>
          </span>
          <b>{{ tr('projectExpenses.nenhumCustoCadastrado') }}</b>
          <span>{{ tr('projectExpenses.cadastreEquipamentosLicencasHospedag') }}</span>
          <button type="button" class="app-btn app-btn--primary" data-test="empty-add" @click="openNew">{{ tr('projectExpenses.adicionarOPrimeiroCusto') }}</button>
        </div>
      </template>
    </section>

    <ExpenseModal :open="modal" :expense="editing" :error="modalError" :saving="x.saving.value" @close="modal = false" @save="save" />
    <ConfirmDialog :open="deleting !== null" :message="tr('projectExpenses.excluirOCustoQuotName', { name: deleting?.name })" detail="Esta ação não pode ser desfeita." :busy="x.saving.value" @cancel="deleting = null" @confirm="confirmDelete" />
  </AppShell>
</template>

<style scoped>
.ex { display: flex; flex-direction: column; gap: 1rem; max-width: 100%; }
.ex-head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1rem; padding: 0.9rem 1.25rem; background: radial-gradient(120% 220% at 0% 0%, #6e3f7524 0%, transparent 55%), linear-gradient(135deg, var(--c-surface), var(--c-surface-2)); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.ex-back { border-radius: var(--radius-pill); }
.ex-title { flex: 1 1 14rem; min-width: 0; }
.ex-title h1 { margin: 0; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.2; background: linear-gradient(90deg, var(--c-ink), var(--c-primary)); -webkit-background-clip: text; background-clip: text; -webkit-text-fill-color: transparent; }
.ex-title p { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ex-nav { display: inline-flex; padding: 3px; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.ex-nav-btn { padding: 0.4rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.ex-nav-btn:hover { color: var(--c-primary); background: var(--c-surface); }
.ex-msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.ex-status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }

.ex-kpis { display: grid; grid-template-columns: 1.3fr repeat(4, 1fr); gap: 0.85rem; }
.kpi { display: flex; flex-direction: column; gap: 0.5rem; min-width: 0; padding: 1rem 1.15rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 18px; box-shadow: var(--shadow-xs); }
.kpi-label { font-size: 0.68rem; font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-muted); }
.kpi--total { color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 60%, #a672b3 130%); border-color: transparent; box-shadow: 0 18px 36px -22px #6e3f75; }
.kpi--total .kpi-label, .kpi--total small { color: #ffffffbf; }
.kpi-big { font-size: 1.7rem; font-weight: 800; letter-spacing: -0.02em; font-variant-numeric: tabular-nums; }
.kpi-mid { font-size: 1.3rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.kpi-mid small { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }
.kpi--rec { border-top: 3px solid #1798b5; }
.tag--rec { color: #0b6a80; background: #def2f7; }
.row-month { font-size: var(--fs-xs); font-weight: 700; color: #0b6a80; font-variant-numeric: tabular-nums; }
.kpi-project { display: flex; flex-direction: column; gap: 0.15rem; margin-top: 0.3rem; padding-top: 0.6rem; font-size: 0.74rem; color: #ffffffd9; border-top: 1px solid #ffffff2e; }
.kpi-project b { color: #fff; }
.kpi-project .is-over { font-weight: 800; color: #ffc9c4; }
.stack { display: flex; height: 0.7rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.stack i { display: block; height: 100%; transition: width 0.4s var(--ease); }
.stack-capex { background: linear-gradient(90deg, #3f5fae, #5d7fd0); }
.stack-opex { background: linear-gradient(90deg, #b8860b, #d6a45c); }
.stack-fixed { background: linear-gradient(90deg, #6e3f75, #8a52a3); }
.stack-var { background: linear-gradient(90deg, #0e7490, #22a6c4); }
.stack-done { background: linear-gradient(90deg, #1f8f5f, #2e9e6b); }
.stack-plan { background: repeating-linear-gradient(135deg, #cfc8bf 0 4px, #e3ddd3 4px 8px); }
.legend { display: flex; flex-direction: column; gap: 0.25rem; margin: 0; padding: 0; list-style: none; font-size: var(--fs-sm); color: var(--c-text-muted); }
.legend li { display: flex; align-items: center; gap: 0.5rem; }
.legend b { margin-left: auto; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.dot { width: 0.6rem; height: 0.6rem; border-radius: 50%; }
.dot--capex { background: #4d6fc0; } .dot--opex { background: #c9962f; } .dot--fixed { background: #7b4a86; } .dot--var { background: #1798b5; } .dot--done { background: #2e9e6b; } .dot--plan { background: #cfc8bf; }

.ex-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; padding: 0.5rem 0.6rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.search { display: flex; flex: 1 1 16rem; align-items: center; gap: 0.5rem; padding: 0 0.8rem; color: var(--c-text-faint); background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill); }
.search:focus-within { color: var(--c-primary); border-color: var(--c-primary); box-shadow: var(--ring); }
.search input { flex: 1; min-width: 0; height: 2.2rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: transparent; border: none; outline: none; }
.seg { display: inline-flex; padding: 3px; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.seg-btn { padding: 0.32rem 0.75rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.seg-btn.on { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-xs); }
.seg-btn:focus-visible { outline: none; box-shadow: var(--ring); }

.ex-list { display: flex; flex-direction: column; gap: 0.6rem; margin: 0; padding: 0; list-style: none; }
.row { --rc: #6e3f75; display: grid; grid-template-columns: minmax(0, 1fr) auto auto auto; align-items: center; gap: 0.75rem 1.25rem; padding: 0.85rem 1rem 0.85rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 4px solid var(--rc); border-radius: 16px; box-shadow: var(--shadow-xs); transition: transform var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.row:hover { transform: translateY(-1px); box-shadow: var(--shadow-md); }
.row--capex { --rc: #4d6fc0; } .row--opex { --rc: #c9962f; }
.row-main { display: flex; flex-direction: column; gap: 0.3rem; min-width: 0; }
.row-name { overflow: hidden; font-size: var(--fs-base); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.row-meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.tag { padding: 0.12rem 0.55rem; font-size: 0.68rem; font-weight: 800; letter-spacing: 0.05em; text-transform: uppercase; border-radius: var(--radius-pill); }
.tag--capex { color: #2f4a93; background: #e6ecf9; } .tag--opex { color: #8a5f08; background: #fbf0d9; } .tag--behavior { color: var(--c-text-muted); background: var(--c-surface-3); }
.row-date { font-size: var(--fs-xs); color: var(--c-text-muted); }
.row-notes { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: var(--fs-xs); color: var(--c-text-faint); }
.row-calc { display: flex; flex-direction: column; align-items: flex-end; gap: 0.1rem; text-align: right; }
.row-formula { font-size: var(--fs-xs); color: var(--c-text-muted); font-variant-numeric: tabular-nums; }
.row-total { font-size: 1.1rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.status { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.3rem 0.75rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; cursor: pointer; border: 1px solid transparent; border-radius: var(--radius-pill); transition: filter var(--dur-1) var(--ease); }
.status i { width: 0.5rem; height: 0.5rem; border-radius: 50%; background: currentColor; }
.status--done { color: var(--c-success); background: var(--c-success-bg); } .status--plan { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.status:hover:not(:disabled) { filter: brightness(0.95); }
.status:focus-visible { outline: none; box-shadow: var(--ring); }
.row-actions { display: flex; gap: 0.4rem; }
.icon-btn { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid var(--c-primary-200); border-radius: var(--radius-xs); }
.icon-btn:hover { background: var(--c-primary-50); border-color: var(--c-primary-600); }
.icon-btn--danger { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.icon-btn--danger:hover { color: var(--c-danger); background: var(--c-danger-bg); border-color: var(--c-danger); }
.icon-btn:focus-visible { outline: none; box-shadow: var(--ring); }

.ex-foot { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; padding: 0 0.3rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ex-foot b { color: var(--c-ink); }
.link { padding: 0; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-primary); cursor: pointer; background: none; border: none; }
.link:hover { text-decoration: underline; }
.ex-empty { display: flex; flex-direction: column; align-items: center; gap: 0.4rem; padding: 2rem 1rem; text-align: center; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface); border: 1px dashed var(--c-border-strong); border-radius: 18px; }
.ex-empty b { font-size: 1.05rem; color: var(--c-ink); }
.ex-empty--first { padding: 3rem 1rem; background: radial-gradient(60% 120% at 50% 0%, #6e3f7512, transparent 70%), var(--c-surface); }
.ex-empty-ico { display: inline-flex; align-items: center; justify-content: center; width: 4rem; height: 4rem; margin-bottom: 0.3rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 8px #6e3f7510; }

@media (max-width: 1200px) { .ex-kpis { grid-template-columns: repeat(2, 1fr); } .kpi--total { grid-column: 1 / -1; } }
@media (max-width: 1000px) { .ex-kpis { grid-template-columns: 1fr 1fr; } .kpi--total { grid-column: 1 / -1; } }
@media (max-width: 720px) {
  .row { grid-template-columns: minmax(0, 1fr) auto; }
  .row-calc { align-items: flex-start; text-align: left; }
  .ex-kpis { grid-template-columns: 1fr; }
}
</style>
