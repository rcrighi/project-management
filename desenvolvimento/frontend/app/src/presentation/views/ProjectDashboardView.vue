<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { HEALTH_LABELS, type AssigneeLoad, type ProjectHealth, type TaskHealth, type TaskInsight } from '@/domain/insights/ProjectAnalytics'
import { formatBR, todayISO } from '@/domain/schedules/dates'
import { initials } from '@/domain/boards/Board'
import { IMPACT_CATEGORY_LABELS, impactReasonLabel, IMPACT_SEVERITY_COLORS, IMPACT_SEVERITY_LABELS, openImpacts, type TaskImpact } from '@/domain/impacts/Impact'
import { profitOutlook } from '@/domain/resources/CostAnalysis'
import { EMPTY_COST, formatCurrency, hasFinancialData, type ProjectCost } from '@/domain/resources/Resource'
import { container } from '@/infrastructure/di/container'
import FinancialAnalysis from '../components/FinancialAnalysis.vue'
import ImpactsDialog from '../components/ImpactsDialog.vue'
import DonutChart, { type DonutSegment } from '../components/DonutChart.vue'
import EvolutionChart from '../components/EvolutionChart.vue'
import RadialGauge from '../components/RadialGauge.vue'
import { useImpactActions } from '../composables/useImpactActions'
import { useProjectInsights } from '../composables/useProjectInsights'
import AppShell from '../layouts/AppShell.vue'
const { tr, trn, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const { insights, loading, error, updatedAt, load } = useProjectInsights(container, projectId)

const a = computed(() => insights.value?.analytics ?? null)

// ---- financeiro: planejado × estimado (cronograma) × executado, e o ganho sobre o retorno ----
const cost = ref<ProjectCost>(EMPTY_COST)
async function loadCost() {
  try {
    const c = await container.getProjectCost.execute(projectId)
    cost.value = typeof c?.totalCost === 'number' ? c : EMPTY_COST
  } catch { /* informativo: não bloqueia o dashboard */ }
}
const showFinance = computed(() => hasFinancialData(cost.value))
const outlook = computed(() => profitOutlook(cost.value))
const OUTLOOK_LABELS = { profit: tl('Lucro previsto'), loss: tl('Prejuízo previsto'), breakeven: tl('Resultado neutro') } as const
const outlookValue = computed(() => {
  const o = outlook.value
  if (!o || o.kind === 'breakeven') return ''
  return `${o.amount > 0 ? '+' : '−'}${formatCurrency(Math.abs(o.amount))}`
})
const outlookTitle = computed(() => {
  const o = outlook.value
  if (!o) return ''
  const roi = o.roiPercent !== null ? ` · ROI ${o.roiPercent.toLocaleString(locale.value, { maximumFractionDigits: 1 })}%` : ''
  const over = o.overBudget > 0 ? tr('projectDashboard.orcamentoEstouradoEmN', { n: formatCurrency(o.overBudget) }) : ''
  return tr('projectDashboard.valorDeRetornoNCusto', { n: formatCurrency(cost.value.returnValue), n2: formatCurrency(cost.value.totalCost), roi, over })
})

// ---- impactos (motivo de atraso) ----
const impacts = useImpactActions(container, projectId, () => load())
const impactTaskId = ref<string | null>(null)
const impactTask = computed(() => insights.value?.schedule.tasks.find((t) => t.id === impactTaskId.value) ?? null)
const openImpactsDialog = (taskId: string) => { impacts.error.value = ''; impactTaskId.value = taskId }
const openOf = (list: TaskImpact[]) => openImpacts(list)
const maxCategory = computed(() => Math.max(1, ...(a.value?.impactSummary.byCategory ?? []).map((c) => c.open)))
const projectName = computed(() => insights.value?.schedule.projectName ?? '')

const HEALTH_COLORS: Record<ProjectHealth, string> = {
  healthy: '#2e9e6b', attention: '#e8a013', risk: '#e05a2b', late: '#c9302c', done: '#6e3f75', empty: '#8d8782',
}
const BUCKETS: { key: TaskHealth; label: string; color: string; hint: string }[] = [
  { key: 'done', label: tl('Concluídas'), color: '#6e3f75', hint: tl('100% concluídas') },
  { key: 'onTrack', label: tl('No prazo'), color: '#2e9e6b', hint: tl('Em andamento dentro do ritmo planejado') },
  { key: 'notStarted', label: 'A iniciar', color: '#b8b2ab', hint: tl('Ainda não chegou a data de início') },
  { key: 'risk', label: tl('Em risco'), color: '#e8a013', hint: tl('Podem atrasar: ritmo baixo, prazo próximo ou predecessora atrasada') },
  { key: 'overdue', label: tl('Atrasadas'), color: '#c9302c', hint: tl('O prazo venceu e não estão concluídas') },
]
const bucketColor = (h: TaskHealth) => BUCKETS.find((b) => b.key === h)!.color

const color = computed(() => HEALTH_COLORS[a.value?.health ?? 'empty'])
const donut = computed<DonutSegment[]>(() => (a.value ? BUCKETS.map((b) => ({ key: b.key, label: b.label, value: a.value!.counts[b.key], color: b.color })) : []))

const gapText = computed(() => {
  if (!a.value) return ''
  const pts = Math.round(Math.abs(a.value.gap))
  if (pts === 0) return tl('Exatamente no plano')
  return a.value.gap > 0 ? tr('projectDashboard.ptsPtsAbaixoDoPlano', { pts }) : tr('projectDashboard.ptsPtsAcimaDoPlano', { pts })
})

const forecastChip = computed(() => {
  const f = a.value?.forecast
  if (!f || !f.finish) return null
  if (f.delayWorkdays > 0) return { text: tr('projectDashboard.delayworkdaysDiasUteisDeAtraso', { delayWorkdays: f.delayWorkdays }), tone: 'bad' }
  if (f.delayWorkdays < 0) return { text: tr('projectDashboard.nDiasUteisAntesDo', { n: Math.abs(f.delayWorkdays) }), tone: 'good' }
  return { text: tl('No prazo'), tone: 'good' }
})

const deadlineText = computed(() => {
  if (!a.value || a.value.daysToFinish === null) return '—'
  if (a.value.health === 'done') return tl('Projeto entregue')
  if (a.value.daysToFinish < 0) return tr('projectDashboard.venceuHaNDias', { n: Math.abs(a.value.daysToFinish) })
  return tr('projectDashboard.workdaystofinishDiasUteis', { workdaysToFinish: a.value.workdaysToFinish })
})

const maxAssignee = computed(() => Math.max(1, ...(a.value?.byAssignee ?? []).map((r) => r.total)))
const maxColumn = computed(() => Math.max(1, ...(a.value?.byColumn ?? []).map((c) => c.count)))
const pct = (n: number, of: number) => `${(n / of) * 100}%`

const segments = (row: AssigneeLoad) => BUCKETS.map((b) => ({ ...b, count: row[b.key] })).filter((s) => s.count > 0)

const dueLabel = (i: TaskInsight) => formatBR(i.task.finish).slice(0, 5)
const goTo = (view: 'board' | 'cronograma') => router.push(`/projetos/${projectId}/${view}`)
const time = computed(() => (updatedAt.value ? updatedAt.value.toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit' }) : ''))

const reload = () => { void loadCost(); return load() }
onMounted(reload)
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="dash" data-test="project-dashboard">
      <header class="head">
        <button type="button" class="back" data-test="back" :aria-label="tr('common.voltarParaProjetos')" :title="tr('common.voltarParaProjetos')" @click="router.push('/projetos')">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>
        </button>
        <div class="title">
          <p class="eyebrow">{{ tr('projectDashboard.dashboardDoProjeto') }}</p>
          <h1 data-test="project-name">{{ projectName }}</h1>
        </div>
        <span v-if="time" class="stamp" data-test="stamp">{{ tr('projectDashboard.atualizadoAsTime', { time }) }}</span>
        <button type="button" class="refresh" data-test="refresh" :disabled="loading" :title="tr('projectDashboard.atualizar')" :aria-label="tr('projectDashboard.atualizarDashboard')" @click="reload">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" :class="{ spin: loading }"><path d="M3 12a9 9 0 0 1 15-6.7L21 8" /><path d="M21 3v5h-5" /><path d="M21 12a9 9 0 0 1-15 6.7L3 16" /><path d="M3 21v-5h5" /></svg>
        </button>
        <nav class="views" :aria-label="tr('common.visualizacao')">
          <button type="button" class="views-btn" data-test="to-board" @click="goTo('board')">{{ tr('common.board') }}</button>
          <button type="button" class="views-btn" data-test="to-schedule" @click="goTo('cronograma')">{{ tr('common.cronograma') }}</button>
          <button type="button" class="views-btn is-active" aria-current="page">{{ tr('common.dashboard') }}</button>
        </nav>
      </header>

      <p v-if="error" class="msg" role="alert" data-test="error">{{ error }}</p>
      <p v-if="loading && !insights" class="status" data-test="loading">{{ tr('projectDashboard.analisandoOProjeto') }}</p>

      <div v-else-if="a && !a.hasTasks" class="empty" data-test="empty">
        <svg width="42" height="42" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20V10" /><path d="M10 20V4" /><path d="M16 20v-7" /><path d="M22 20H2" /></svg>
        <h2>{{ tr('projectDashboard.semDadosParaAnalisar') }}</h2>
        <p>{{ tr('projectDashboard.oDashboardECalculadoA') }}</p>
        <button type="button" class="app-btn app-btn--primary" data-test="empty-schedule" @click="goTo('cronograma')">{{ tr('projectDashboard.abrirOCronograma') }}</button>
      </div>

      <template v-else-if="a">
        <!-- Resumo executivo -->
        <section class="hero" :class="[`hero--${a.health}`, { 'hero--loss': outlook?.kind === 'loss' }]" :style="{ '--hc': color }" data-test="hero">
          <RadialGauge :value="a.actualPercent" :planned="a.plannedPercent" :color="color" :label="tr('projectDashboard.concluido')" />
          <div class="hero-main">
            <div class="badges">
              <span class="badge" data-test="health-badge"><i class="pulse" />{{ HEALTH_LABELS[a.health] }}</span>
              <span v-if="outlook" class="badge badge--result" :class="`is-${outlook.kind}`" :title="outlookTitle" data-test="profit-badge">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path v-if="outlook.kind === 'loss'" d="M3 7l6 6 4-4 8 8M21 11v6h-6" /><path v-else-if="outlook.kind === 'profit'" d="M3 17l6-6 4 4 8-8M15 7h6v6" /><path v-else d="M4 12h16" /></svg>
                {{ OUTLOOK_LABELS[outlook.kind] }}{{ ' ' }}<b v-if="outlookValue" data-test="profit-value">{{ outlookValue }}</b>
              </span>
            </div>
            <p class="hero-msg" data-test="health-message">{{ a.message }}</p>
            <ul class="pills">
              <li :title="tr('projectDashboard.percentualEsperadoParaHojeSegundo')">{{ tr('common.planejado') }} <b data-test="planned">{{ Math.round(a.plannedPercent) }}%</b></li>
              <li>{{ tr('projectDashboard.real') }} <b data-test="actual">{{ Math.round(a.actualPercent) }}%</b></li>
              <li data-test="gap">{{ gapText }}</li>
              <li v-if="a.spi !== null" :title="tr('projectDashboard.indiceDeDesempenhoDePrazo')">IDP <b data-test="spi">{{ a.spi.toFixed(2) }}</b></li>
            </ul>
          </div>
          <dl class="hero-stats">
            <div><dt>{{ tr('projectDashboard.terminoPlanejado') }}</dt><dd data-test="planned-finish">{{ formatBR(a.finish) }}</dd></div>
            <div>
              <dt>{{ tr('projectDashboard.previsaoNoRitmoAtual') }}</dt>
              <dd data-test="forecast">{{ a.forecast.finish ? formatBR(a.forecast.finish) : '—' }}
                <small v-if="forecastChip" class="chip" :class="`chip--${forecastChip.tone}`">{{ forecastChip.text }}</small>
              </dd>
            </div>
            <div><dt>{{ tr('projectDashboard.prazoRestante') }}</dt><dd data-test="deadline">{{ deadlineText }}</dd></div>
          </dl>
        </section>

        <!-- Situação das tarefas -->
        <FinancialAnalysis v-if="showFinance && insights" :cost="cost" :tasks="insights.schedule.tasks" :today="todayISO()" @manage-expenses="router.push(`/projetos/${projectId}/custos`)" />

        <section class="kpis" :aria-label="tr('projectDashboard.situacaoDasTarefas')">
          <article v-for="b in BUCKETS" :key="b.key" class="kpi" :style="{ '--kc': b.color }" :title="b.hint" :data-test="`kpi-${b.key}`">
            <span class="kpi-dot" />
            <strong>{{ a.counts[b.key] }}</strong>
            <span>{{ b.label }}</span>
          </article>
        </section>

        <!-- Evolução + distribuição -->
        <div class="grid grid--2-1">
          <section class="card">
            <header class="card-head"><div><h2>{{ tr('projectDashboard.evolucaoDoProjeto') }}</h2><p>{{ tr('projectDashboard.progressoRealAcumuladoEmRelacao') }}</p></div></header>
            <EvolutionChart :planned="a.plannedCurve" :actual="a.actualSeries" :today="a.today" :forecast-finish="a.forecast.finish" :actual-color="color" />
          </section>
          <section class="card">
            <header class="card-head"><div><h2>{{ tr('projectDashboard.distribuicaoDasAtividades') }}</h2><p>{{ tr('projectDashboard.porSituacaoEmRelacaoAo') }}</p></div></header>
            <div class="donut-box">
              <DonutChart :segments="donut" center-label="tarefas" />
              <ul class="donut-legend">
                <li v-for="b in BUCKETS" :key="b.key" :title="b.hint"><i :style="{ background: b.color }" />{{ b.label }}<b>{{ a.counts[b.key] }}</b></li>
              </ul>
            </div>
          </section>
        </div>

        <!-- Atrasadas e em risco -->
        <div class="grid grid--1-1">
          <section class="card card--danger" data-test="overdue-card">
            <header class="card-head">
              <div><h2>{{ tr('projectDashboard.tarefasAtrasadas') }}</h2><p>{{ tr('projectDashboard.prazoVencidoEAindaNao') }}</p></div>
              <span class="count count--danger" data-test="overdue-count">{{ a.overdue.length }}</span>
            </header>
            <p v-if="!a.overdue.length" class="ok" data-test="overdue-none"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10" /></svg>{{ tr('projectDashboard.nenhumaTarefaAtrasada') }}</p>
            <ul v-else class="tasks">
              <li v-for="i in a.overdue" :key="i.task.id" class="task task--overdue" data-test="overdue-row">
                <div class="task-main">
                  <span class="task-id">#{{ i.task.rowNumber }}</span>
                  <strong>{{ i.task.name }}</strong>
                  <span class="late-chip">{{ trn('projectDashboard.daysLate', i.daysLate) }}</span>
                </div>
                <p class="task-meta">
                  <span v-if="i.parentName">{{ i.parentName }}</span>
                  <span>{{ i.assignees.length ? i.assignees.join(', ') : tl('Sem responsável') }}</span>
                  <span>{{ tr('projectDashboard.prazoN', { n: formatBR(i.task.finish) }) }}</span>
                  <span>{{ tr('projectDashboard.percentcompleteConcluido', { percentComplete: i.task.percentComplete }) }}</span>
                </p>
                <ul v-if="openOf(i.impacts).length" class="why" data-test="row-impacts">
                  <li v-for="m in openOf(i.impacts)" :key="m.id" :style="{ '--sev': IMPACT_SEVERITY_COLORS[m.severity] }" :title="`Severidade ${IMPACT_SEVERITY_LABELS[m.severity]}`">
                    <b>{{ impactReasonLabel(m) }}</b>{{ m.description }}<em v-if="m.delayDays">+{{ m.delayDays }}d</em>
                  </li>
                </ul>
                <p v-else-if="!i.impacts.length" class="why-none" data-test="no-reason">{{ tr('projectDashboard.semMotivoRegistradoParaEste') }}</p>
                <button type="button" class="why-btn" data-test="row-add-impact" @click="openImpactsDialog(i.task.id)">
                  {{ i.impacts.length ? tl('Gerenciar impactos') : tl('Registrar impacto') }}
                </button>
              </li>
            </ul>
          </section>

          <section class="card card--warn" data-test="risk-card">
            <header class="card-head">
              <div><h2>{{ tr('projectDashboard.tarefasEmRiscoDeAtraso') }}</h2><p>{{ tr('projectDashboard.aindaDentroDoPrazoMas') }}</p></div>
              <span class="count count--warn" data-test="risk-count">{{ a.atRisk.length }}</span>
            </header>
            <p v-if="!a.atRisk.length" class="ok" data-test="risk-none"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10" /></svg>{{ tr('projectDashboard.nenhumaTarefaEmRisco') }}</p>
            <ul v-else class="tasks">
              <li v-for="i in a.atRisk" :key="i.task.id" class="task task--risk" data-test="risk-row">
                <div class="task-main">
                  <span class="task-id">#{{ i.task.rowNumber }}</span>
                  <strong>{{ i.task.name }}</strong>
                  <span class="risk-chip">{{ tr('projectDashboard.prazoN', { n: dueLabel(i) }) }}</span>
                </div>
                <ul class="reasons"><li v-for="r in i.reasons" :key="r">{{ r }}</li></ul>
                <p class="task-meta">
                  <span v-if="i.parentName">{{ i.parentName }}</span>
                  <span>{{ i.assignees.length ? i.assignees.join(', ') : tl('Sem responsável') }}</span>
                  <span>{{ tr('projectDashboard.percentcompleteConcluido', { percentComplete: i.task.percentComplete }) }}</span>
                </p>
                <ul v-if="openOf(i.impacts).length" class="why" data-test="row-impacts">
                  <li v-for="m in openOf(i.impacts)" :key="m.id" :style="{ '--sev': IMPACT_SEVERITY_COLORS[m.severity] }" :title="`Severidade ${IMPACT_SEVERITY_LABELS[m.severity]}`">
                    <b>{{ impactReasonLabel(m) }}</b>{{ m.description }}<em v-if="m.delayDays">+{{ m.delayDays }}d</em>
                  </li>
                </ul>
                <button type="button" class="why-btn" data-test="row-add-impact" @click="openImpactsDialog(i.task.id)">
                  {{ i.impacts.length ? tl('Gerenciar impactos') : tl('Registrar impacto') }}
                </button>
              </li>
            </ul>
          </section>
        </div>

        <!-- Distribuição por pessoa e por fase -->
        <div class="grid grid--1-1">
          <section class="card">
            <header class="card-head"><div><h2>{{ tr('projectDashboard.cargaPorResponsavel') }}</h2><p>{{ tr('projectDashboard.quantidadeDeTarefasESituacao') }}</p></div></header>
            <ul class="bars" data-test="assignees">
              <li v-for="r in a.byAssignee" :key="r.name" class="bar-row" data-test="assignee-row">
                <span class="who"><span class="avatar" :class="{ 'avatar--none': r.name === tl('Sem responsável') }">{{ r.name === tl('Sem responsável') ? '?' : initials(r.name) }}</span>{{ r.name }}</span>
                <span class="stack" :style="{ width: pct(r.total, maxAssignee) }">
                  <i v-for="s in segments(r)" :key="s.key" :style="{ flexGrow: s.count, background: s.color }" :title="`${s.label}: ${s.count}`" />
                </span>
                <b class="n">{{ r.total }}</b>
              </li>
            </ul>
            <ul class="legend">
              <li v-for="b in BUCKETS" :key="b.key"><i :style="{ background: b.color }" />{{ b.label }}</li>
            </ul>
          </section>

          <section class="card">
            <header class="card-head"><div><h2>{{ tr('projectDashboard.progressoPorFase') }}</h2><p>{{ tr('projectDashboard.realPlanejadoEmCadaFase') }}</p></div></header>
            <ul class="phases" data-test="phases">
              <li v-for="p in a.byPhase" :key="p.id" class="phase" data-test="phase-row">
                <div class="phase-top">
                  <strong>{{ p.name }}</strong>
                  <span class="phase-pct">{{ p.actual }}%</span>
                </div>
                <div class="track" :title="`Real ${p.actual}% · Planejado ${p.planned}%`">
                  <span class="fill" :style="{ width: `${p.actual}%`, background: p.actual >= p.planned ? '#2e9e6b' : p.planned - p.actual > 15 ? '#e05a2b' : '#e8a013' }" />
                  <span class="plan" :style="{ left: `${p.planned}%` }" />
                </div>
                <p class="phase-meta">
                  {{ trn('projectDashboard.plannedTasks', p.total, { planned: p.planned }) }}
                  <span v-if="p.overdue" class="tag tag--bad">{{ p.overdue }} {{ p.overdue === 1 ? 'atrasada' : 'atrasadas' }}</span>
                  <span v-if="p.risk" class="tag tag--warn">{{ tr('projectDashboard.riskEmRisco', { risk: p.risk }) }}</span>
                </p>
              </li>
            </ul>
          </section>
        </div>

        <!-- Motivos de atraso + fluxo do board -->
        <div class="grid grid--2-1">
          <section class="card" data-test="reasons-card">
            <header class="card-head">
              <div><h2>{{ tr('projectDashboard.motivosDeAtraso') }}</h2><p>{{ tr('projectDashboard.impactosRegistradosNasAtividadesPor') }}</p></div>
              <span class="count count--danger" data-test="impacts-open-count" :title="tr('projectDashboard.impactosEmAberto')">{{ a.impactSummary.open }}</span>
            </header>
            <ul class="reason-stats">
              <li><b data-test="impacts-open">{{ a.impactSummary.open }}</b> {{ tr('projectDashboard.emAberto') }}</li>
              <li><b data-test="impacts-days">{{ a.impactSummary.delayDays }}</b> {{ tr('projectDashboard.diasDeAtrasoDeclarados') }}</li>
              <li><b data-test="impacts-resolved">{{ a.impactSummary.resolved }}</b> {{ tr('projectDashboard.resolvidos') }}</li>
              <li :class="{ 'is-bad': a.impactSummary.unexplainedOverdue.length }"><b data-test="impacts-unexplained">{{ a.impactSummary.unexplainedOverdue.length }}</b> {{ tr('projectDashboard.atrasadasSemMotivo') }}</li>
            </ul>
            <ul v-if="a.impactSummary.byCategory.length" class="bars" data-test="reasons">
              <li v-for="c in a.impactSummary.byCategory" :key="c.category" class="bar-row bar-row--wide" data-test="reason-row">
                <span class="who">{{ IMPACT_CATEGORY_LABELS[c.category] }}</span>
                <span class="solid"><i :style="{ width: pct(c.open, maxCategory), background: '#c9302c' }" /></span>
                <b class="n n--wide">{{ c.open }}<small v-if="c.delayDays"> · +{{ c.delayDays }}d</small></b>
              </li>
            </ul>
            <p v-else class="ok ok--muted" data-test="reasons-none">
              {{ tr('projectDashboard.nenhumImpactoEmAbertoRegistre') }}
            </p>
          </section>

          <section class="card">
            <header class="card-head"><div><h2>{{ tr('projectDashboard.fluxoDoBoard') }}</h2><p>{{ tr('projectDashboard.quantasAtividadesHaEmCada') }}</p></div></header>
            <ul class="bars" data-test="columns">
              <li v-for="c in a.byColumn" :key="c.column.id" class="bar-row" data-test="column-row">
                <span class="who"><i class="cdot" :style="{ background: c.column.color }" />{{ c.column.name }}</span>
                <span class="solid"><i :style="{ width: pct(c.count, maxColumn), background: c.column.color }" /></span>
                <b class="n">{{ c.count }}</b>
              </li>
            </ul>
          </section>
        </div>

        <section class="card">
          <header class="card-head"><div><h2>{{ tr('projectDashboard.proximasEntregas') }}</h2><p>{{ tr('projectDashboard.tarefasQueVencemNosProximos') }}</p></div></header>
          <p v-if="!a.upcoming.length" class="ok ok--muted" data-test="upcoming-none">{{ tr('projectDashboard.nenhumaEntregaPrevistaParaOs') }}</p>
          <ul v-else class="upcoming" data-test="upcoming">
            <li v-for="i in a.upcoming" :key="i.task.id" data-test="upcoming-row">
              <span class="date-badge"><b>{{ dueLabel(i) }}</b></span>
              <div class="up-main">
                <strong>{{ i.task.isMilestone ? '◆ ' : '' }}{{ i.task.name }}</strong>
                <span>{{ i.assignees.length ? i.assignees.join(', ') : tl('Sem responsável') }} · {{ i.task.percentComplete }}%</span>
              </div>
              <i class="status-dot" :style="{ background: bucketColor(i.health) }" :title="BUCKETS.find((b) => b.key === i.health)?.label" />
            </li>
          </ul>
        </section>
      </template>
    </section>

    <ImpactsDialog :open="impactTaskId !== null" :task="impactTask" :saving="impacts.saving.value" :error="impacts.error.value" @close="impactTaskId = null" @add="impacts.add" @update="impacts.update" @remove="impacts.remove" />
  </AppShell>
</template>

<style scoped>
.dash { display: flex; flex-direction: column; gap: 1rem; width: 100%; padding-bottom: 1rem; animation: dash-in 0.4s var(--ease); }
@keyframes dash-in { from { opacity: 0; transform: translateY(8px); } }

/* cabeçalho */
.head { display: flex; align-items: center; gap: 0.9rem; }
.back { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.5rem; height: 2.5rem; color: var(--c-primary); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 50%; box-shadow: var(--shadow-xs); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2); }
.back:hover { box-shadow: var(--shadow-md); transform: translateX(-2px); }
.back:focus-visible { outline: none; box-shadow: var(--ring); }
.title { flex: 1; min-width: 0; }
.eyebrow { margin: 0; font-size: 0.7rem; font-weight: 700; letter-spacing: 0.1em; text-transform: uppercase; color: var(--c-text-faint); }
.title h1 { margin: 0; overflow: hidden; font-size: 1.5rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.2; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.stamp { font-size: var(--fs-xs); color: var(--c-text-faint); }
.refresh { display: inline-flex; align-items: center; justify-content: center; width: 2.2rem; height: 2.2rem; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 50%; }
.refresh:hover:not(:disabled) { color: var(--c-primary); border-color: var(--c-primary-200); }
.refresh:disabled { cursor: wait; opacity: 0.6; }
.spin { animation: spin 0.9s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
.views { display: inline-flex; gap: 0.25rem; padding: 0.25rem; background: var(--t-track); border-radius: var(--radius-pill); }
.views-btn { padding: 0.4rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-pill); }
.views-btn:hover:not(.is-active) { color: var(--c-ink); background: #ffffff80; }
.views-btn.is-active { color: var(--c-primary); cursor: default; background: var(--c-surface); box-shadow: var(--shadow-sm); }
.msg { margin: 0; padding: 0.55rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.status { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.empty { display: flex; flex-direction: column; align-items: center; gap: 0.5rem; padding: 3.5rem 1.5rem; text-align: center; color: var(--c-text-muted); background: var(--c-surface); border: 1.5px dashed var(--c-border-strong); border-radius: var(--radius-lg); }
.empty h2 { margin: 0.4rem 0 0; font-size: 1.2rem; color: var(--c-ink); }
.empty p { max-width: 30rem; margin: 0 0 0.6rem; font-size: var(--fs-sm); }

/* hero */
.hero { --hc: #2e9e6b; position: relative; display: flex; flex-wrap: wrap; align-items: center; gap: 1.75rem 2rem; padding: 1.6rem 1.9rem; overflow: hidden; color: #fff; background: linear-gradient(120deg, #1b1620 0%, color-mix(in srgb, var(--hbg, var(--hc)) 38%, #1b1620) 100%); border-radius: 22px; box-shadow: 0 18px 40px -22px color-mix(in srgb, var(--hbg, var(--hc)) 70%, #000); }
.hero::before { content: ''; position: absolute; top: -45%; right: -8%; width: 28rem; height: 28rem; pointer-events: none; background: radial-gradient(circle, color-mix(in srgb, var(--hbg, var(--hc)) 45%, transparent) 0%, transparent 65%); }
.hero > * { position: relative; }
/* Prejuízo previsto: o painel troca o degradê para tons de vermelho (o selo de saúde mantém a cor da situação do andamento). */
.hero--loss { --hbg: #d23b35; }
.hero--loss::before { background: radial-gradient(circle, color-mix(in srgb, #ff5a4f 50%, transparent) 0%, transparent 65%); }
.hero-main { display: flex; flex: 1 1 22rem; flex-direction: column; align-items: flex-start; gap: 0.7rem; min-width: 0; }
.badge { display: inline-flex; align-items: center; gap: 0.55rem; padding: 0.35rem 0.95rem 0.35rem 0.8rem; font-size: 0.82rem; font-weight: 800; letter-spacing: 0.06em; text-transform: uppercase; color: #fff; background: color-mix(in srgb, var(--hc) 85%, #000 0%); border-radius: var(--radius-pill); box-shadow: 0 6px 18px -6px var(--hc); }
.badges { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.badge--result { gap: 0.45rem; cursor: help; letter-spacing: 0.04em; box-shadow: 0 6px 18px -8px #000; }
.badge--result b { margin-left: 0.15rem; font-variant-numeric: tabular-nums; letter-spacing: 0; }
.badge--result.is-profit { background: #1f8f5f; }
.badge--result.is-loss { background: #c9302c; }
.badge--result.is-breakeven { background: #6f6a64; }
.pulse { width: 0.55rem; height: 0.55rem; background: #fff; border-radius: 50%; animation: pulse 1.8s ease-out infinite; }
@keyframes pulse { 0% { box-shadow: 0 0 0 0 #ffffffaa; } 100% { box-shadow: 0 0 0 9px #ffffff00; } }
.hero-msg { margin: 0; max-width: 40rem; font-size: 1.05rem; font-weight: 500; line-height: 1.5; color: #f7f2ea; }
.pills { display: flex; flex-wrap: wrap; gap: 0.45rem; margin: 0; padding: 0; list-style: none; }
.pills li { padding: 0.25rem 0.75rem; font-size: var(--fs-xs); font-weight: 600; color: #ffffffd9; background: #ffffff1c; border: 1px solid #ffffff2a; border-radius: var(--radius-pill); backdrop-filter: blur(6px); }
.pills b { margin-left: 0.2rem; color: #fff; }
.hero-stats { display: flex; flex: 0 1 17rem; flex-direction: column; gap: 0.8rem; margin: 0; padding: 1rem 1.15rem; background: #ffffff14; border: 1px solid #ffffff22; border-radius: 16px; backdrop-filter: blur(8px); }
.hero-stats dt { font-size: 0.68rem; font-weight: 700; letter-spacing: 0.08em; text-transform: uppercase; color: #ffffffa6; }
.hero-stats dd { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; margin: 0.1rem 0 0; font-size: 1.05rem; font-weight: 700; font-variant-numeric: tabular-nums; }
.chip { padding: 0.1rem 0.55rem; font-size: 0.68rem; font-weight: 700; border-radius: var(--radius-pill); }
.chip--good { color: #0b3d27; background: #8be3b9; }
.chip--bad { color: #fff; background: #d6342d; }

/* KPIs */
.kpis { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 0.75rem; }
.kpi { --kc: #888; position: relative; display: flex; flex-direction: column; gap: 0.1rem; padding: 0.95rem 1.1rem; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 16px; box-shadow: var(--shadow-xs); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2); }
.kpi:hover { box-shadow: var(--shadow-md); transform: translateY(-2px); }
.kpi::after { content: ''; position: absolute; inset: 0 0 auto 0; height: 4px; background: var(--kc); }
.kpi-dot { position: absolute; top: 0.95rem; right: 1rem; width: 0.7rem; height: 0.7rem; background: var(--kc); border-radius: 50%; box-shadow: 0 0 0 5px color-mix(in srgb, var(--kc) 18%, transparent); }
.kpi strong { font-size: 2rem; font-weight: 800; line-height: 1.1; letter-spacing: -0.03em; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.kpi span:last-child { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }

/* cards e grades */
.grid { display: grid; gap: 1rem; }
.grid--2-1 { grid-template-columns: minmax(0, 2fr) minmax(0, 1fr); }
.grid--1-1 { grid-template-columns: repeat(2, minmax(0, 1fr)); }
.card { display: flex; flex-direction: column; gap: 1rem; min-width: 0; padding: 1.25rem 1.4rem 1.35rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: 0 1px 2px #1515150a, 0 12px 30px -22px #15151540; }
.card--danger { border-top: 4px solid #c9302c; }
.card--warn { border-top: 4px solid #e8a013; }
.card-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 1rem; }
.card-head h2 { margin: 0; font-size: 1.02rem; font-weight: 800; letter-spacing: -0.01em; color: var(--c-ink); }
.card-head p { margin: 0.1rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.count { display: inline-flex; flex: none; align-items: center; justify-content: center; min-width: 2rem; height: 2rem; padding: 0 0.6rem; font-size: 1rem; font-weight: 800; border-radius: var(--radius-pill); }
.count--danger { color: var(--t-bad-fg); background: var(--t-bad-bg); }
.count--warn { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.ok { display: flex; align-items: center; gap: 0.5rem; margin: 0; padding: 0.8rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--t-ok-fg); background: var(--t-ok-bg); border-radius: var(--radius-md); }
.ok--muted { color: var(--c-text-muted); background: var(--c-surface-2); }

/* rosca */
.donut-box { display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 1.2rem 1.6rem; }
.donut-legend { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; font-size: var(--fs-sm); color: var(--c-text); }
.donut-legend li { display: flex; align-items: center; gap: 0.55rem; min-width: 9.5rem; }
.donut-legend i { width: 0.75rem; height: 0.75rem; border-radius: 4px; }
.donut-legend b { margin-left: auto; font-variant-numeric: tabular-nums; color: var(--c-ink); }

/* listas de tarefas */
.tasks { display: flex; flex-direction: column; gap: 0.6rem; max-height: 34rem; margin: 0; padding: 0 0.2rem 0 0; overflow-y: auto; list-style: none; }
.task { padding: 0.7rem 0.9rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-left: 4px solid; border-radius: 12px; }
.task--overdue { border-left-color: #c9302c; background: #fff7f6; }
.task--risk { border-left-color: #e8a013; background: #fffaf0; }
.task-main { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem 0.6rem; }
.task-main strong { font-size: 0.92rem; color: var(--c-ink); }
.task-id { font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-faint); }
.why { display: flex; flex-direction: column; gap: 0.3rem; margin: 0.5rem 0 0; padding: 0; list-style: none; }
.why li { --sev: #888; padding: 0.35rem 0.6rem; font-size: var(--fs-xs); line-height: 1.4; color: var(--c-text); background: #ffffffb0; border-left: 3px solid var(--sev); border-radius: 8px; }
.why b { display: block; margin-bottom: 0.05rem; font-size: 0.68rem; letter-spacing: 0.03em; text-transform: uppercase; color: var(--c-text-muted); }
.why em { margin-left: 0.4rem; font-style: normal; font-weight: 800; color: var(--t-bad-fg); }
.why-none { margin: 0.5rem 0 0; padding: 0.35rem 0.6rem; font-size: var(--fs-xs); font-weight: 600; color: var(--t-warn-fg); background: var(--t-warn-bg); border-radius: 8px; }
.why-btn { margin: 0.5rem 0 0; padding: 0; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: none; }
.reason-stats { display: flex; flex-wrap: wrap; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.reason-stats li { display: flex; align-items: baseline; gap: 0.35rem; padding: 0.35rem 0.8rem; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); background: var(--c-surface-2); border-radius: var(--radius-pill); }
.reason-stats b { font-size: 1.05rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.reason-stats .is-bad { color: var(--t-bad-fg); background: var(--t-bad-bg); }
.reason-stats .is-bad b { color: var(--t-bad-fg); }
.bar-row.bar-row--wide { grid-template-columns: 15rem minmax(0, 1fr) 6.5rem; }
.n--wide { white-space: nowrap; }
.n--wide small { font-size: 0.7rem; font-weight: 600; color: var(--c-text-muted); }
.late-chip, .risk-chip { margin-left: auto; padding: 0.1rem 0.6rem; font-size: 0.68rem; font-weight: 700; border-radius: var(--radius-pill); }
.late-chip { color: #fff; background: #c9302c; }
.risk-chip { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.reasons { display: flex; flex-direction: column; gap: 0.15rem; margin: 0.4rem 0 0; padding: 0 0 0 1.1rem; font-size: var(--fs-xs); color: #6a4a00; }
.task-meta { display: flex; flex-wrap: wrap; gap: 0.2rem 0.9rem; margin: 0.4rem 0 0; font-size: 0.72rem; color: var(--c-text-muted); }

/* barras */
.bars { display: flex; flex-direction: column; gap: 0.7rem; margin: 0; padding: 0; list-style: none; }
.bar-row { display: grid; grid-template-columns: 10.5rem minmax(0, 1fr) 2rem; align-items: center; gap: 0.7rem; }
.who { display: flex; align-items: center; gap: 0.55rem; min-width: 0; overflow: hidden; font-size: var(--fs-sm); font-weight: 600; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text); }
.avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.7rem; height: 1.7rem; font-size: 0.62rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #6e3f75, #a672b3); border-radius: 50%; }
.avatar--none { color: var(--c-text-faint); background: var(--c-surface-3); }
.cdot { width: 0.7rem; height: 0.7rem; border-radius: 50%; }
.stack { display: flex; height: 0.85rem; min-width: 1.2rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); transition: width 0.6s var(--ease); }
.stack i { display: block; min-width: 4px; box-shadow: inset -2px 0 0 var(--c-surface); }
.solid { display: block; height: 0.85rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.solid i { display: block; height: 100%; min-width: 4px; border-radius: var(--radius-pill); transition: width 0.6s var(--ease); }
.n { font-size: var(--fs-sm); font-variant-numeric: tabular-nums; text-align: right; color: var(--c-ink); }
.legend { display: flex; flex-wrap: wrap; gap: 0.3rem 1rem; margin: 0; padding: 0.7rem 0 0; list-style: none; font-size: var(--fs-xs); color: var(--c-text-muted); border-top: 1px solid var(--c-surface-3); }
.legend li { display: inline-flex; align-items: center; gap: 0.4rem; }
.legend i { width: 0.65rem; height: 0.65rem; border-radius: 3px; }

/* fases */
.phases { display: flex; flex-direction: column; gap: 1rem; margin: 0; padding: 0; list-style: none; }
.phase-top { display: flex; align-items: baseline; justify-content: space-between; gap: 0.5rem; }
.phase-top strong { font-size: var(--fs-sm); color: var(--c-ink); }
.phase-pct { font-size: 1.05rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.track { position: relative; height: 0.7rem; margin: 0.35rem 0; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.fill { display: block; height: 100%; border-radius: var(--radius-pill); transition: width 0.7s var(--ease); }
.plan { position: absolute; top: -4px; bottom: -4px; width: 3px; margin-left: -1px; background: #151515; border-radius: 2px; }
.phase-meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.3rem 0.5rem; margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.tag { padding: 0.05rem 0.5rem; font-weight: 700; border-radius: var(--radius-pill); }
.tag--bad { color: var(--t-bad-fg); background: var(--t-bad-bg); }
.tag--warn { color: var(--t-warn-fg); background: var(--t-warn-bg); }

/* próximas entregas */
.upcoming { display: grid; grid-template-columns: repeat(auto-fill, minmax(21rem, 1fr)); gap: 0.5rem; max-height: 19rem; margin: 0; padding: 0 0.2rem 0 0; overflow-y: auto; list-style: none; }
.upcoming li { display: flex; align-items: center; gap: 0.8rem; padding: 0.55rem 0.7rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 12px; }
.date-badge { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 3.1rem; height: 2.4rem; font-size: 0.8rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 10px; }
.up-main { display: flex; flex: 1; flex-direction: column; min-width: 0; }
.up-main strong { overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.up-main span { font-size: 0.72rem; color: var(--c-text-muted); }
.status-dot { flex: none; width: 0.7rem; height: 0.7rem; border-radius: 50%; }

@media (max-width: 1100px) { .grid--2-1, .grid--1-1 { grid-template-columns: 1fr; } .kpis { grid-template-columns: repeat(3, minmax(0, 1fr)); } }
@media (max-width: 640px) { .bar-row.bar-row--wide { grid-template-columns: 8rem minmax(0, 1fr) 5.5rem; } .kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); } .head { flex-wrap: wrap; } .bar-row { grid-template-columns: 8rem minmax(0, 1fr) 2rem; } }
</style>
