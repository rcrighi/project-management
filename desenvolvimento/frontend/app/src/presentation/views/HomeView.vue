<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { container } from '@/infrastructure/di/container'
import { HEALTH_LABELS, type ProjectHealth } from '@/domain/insights/ProjectAnalytics'
import { IMPACT_CATEGORY_LABELS } from '@/domain/impacts/Impact'
import { formatBR } from '@/domain/schedules/dates'
import { PROJECT_STATUS_LABELS } from '@/domain/projects/Project'
import CountUp from '../components/CountUp.vue'
import DonutChart, { type DonutSegment } from '../components/DonutChart.vue'
import RadialGauge from '../components/RadialGauge.vue'
import { usePortfolio } from '../composables/usePortfolio'
import AppShell from '../layouts/AppShell.vue'
const { tr, trn, tl } = useI18n()

const router = useRouter()
const { overview: o, loading, loaded, error, updatedAt, refresh, startAutoRefresh } = usePortfolio(container)
onMounted(() => { void refresh(); startAutoRefresh() })

const HEALTH_COLORS: Record<ProjectHealth, string> = {
  healthy: '#2e9e6b', attention: '#e8a013', risk: '#e05a2b', late: '#c9302c', done: '#6e3f75', empty: '#8d8782',
}
const HEALTH_ORDER: ProjectHealth[] = ['late', 'risk', 'attention', 'healthy', 'done', 'empty']

const stamp = computed(() => (updatedAt.value ? updatedAt.value.toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit' }) : ''))
const color = computed(() => HEALTH_COLORS[o.value.health])
const hasProjects = computed(() => o.value.rows.length > 0)

const heroMessage = computed(() => {
  const v = o.value
  if (!hasProjects.value) return tl('Nenhum projeto com cronograma ainda. Cadastre projetos e tarefas para acompanhar o portfólio.')
  const pts = Math.round(Math.abs(v.gap))
  const trouble = v.healthCounts.late + v.healthCounts.risk
  const lead = pts === 0 ? tl('O portfólio está exatamente no plano') : v.gap > 0 ? tr('home.oPortfolioEstaPtsPts', { pts }) : tr('home.oPortfolioEstaPtsPts2', { pts })
  const tail = trouble > 0
    ? trn('home.needAction', trouble)
    : v.tasks.overdue > 0 ? trn('home.overdueTotal', v.tasks.overdue) : tl('Nenhum projeto crítico.')
  return `${lead}. ${tail}`
})

const gapChip = computed(() => {
  const pts = Math.round(o.value.gap)
  return pts > 0 ? { text: `−${pts} pts vs. plano`, tone: 'bad' } : { text: pts === 0 ? tl('No plano') : `+${Math.abs(pts)} pts vs. plano`, tone: 'good' }
})

const healthDonut = computed<DonutSegment[]>(() =>
  HEALTH_ORDER.map((h) => ({ key: h, label: HEALTH_LABELS[h], value: o.value.healthCounts[h], color: HEALTH_COLORS[h] })).filter((s) => s.value > 0),
)

const TASK_BUCKETS = [
  { key: 'done', label: tl('Concluídas'), color: '#6e3f75' },
  { key: 'inProgress', label: tl('No prazo'), color: '#2e9e6b' },
  { key: 'notStarted', label: 'A iniciar', color: '#b8b2ab' },
  { key: 'risk', label: tl('Em risco'), color: '#e8a013' },
  { key: 'overdue', label: tl('Atrasadas'), color: '#c9302c' },
] as const
const taskBar = computed(() => TASK_BUCKETS.map((b) => ({ ...b, value: o.value.tasks[b.key], pct: o.value.tasks.total ? (o.value.tasks[b.key] / o.value.tasks.total) * 100 : 0 })))

const maxImpact = computed(() => Math.max(1, ...o.value.impacts.byCategory.map((c) => c.open)))
const maxLoad = computed(() => Math.max(1, ...o.value.assignees.slice(0, 8).map((p) => p.open)))

// Filtros da tabela de projetos
const filter = ref<ProjectHealth | 'all'>('all')
const search = ref('')
const filters = computed(() => [
  { key: 'all' as const, label: tl('Todos'), count: o.value.rows.length, color: 'var(--c-primary)' },
  ...HEALTH_ORDER.filter((h) => o.value.healthCounts[h] > 0).map((h) => ({ key: h, label: HEALTH_LABELS[h], count: o.value.healthCounts[h], color: HEALTH_COLORS[h] })),
])
const rows = computed(() => {
  const q = search.value.trim().toLowerCase()
  return o.value.rows.filter((r) => (filter.value === 'all' || r.analytics.health === filter.value) && (!q || r.project.name.toLowerCase().includes(q) || (r.project.groupName ?? '').toLowerCase().includes(q)))
})
const toggleFilter = (key: ProjectHealth | 'all') => { filter.value = filter.value === key ? 'all' : key }

const open = (id: string) => router.push({ name: 'project-dashboard', params: { id } })
const nextFinishText = computed(() => {
  const n = o.value.nextFinish
  if (!n) return '—'
  return n.days === 0 ? tl('Hoje') : n.days === 1 ? tl('Amanhã') : `${n.days} dias`
})
const forecastText = (d: number) => (d > 0 ? tr('home.dDUteis', { d }) : d < 0 ? tr('home.dDUteis2', { d }) : tl('No prazo'))
const initials = (name: string) => name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('')
</script>

<template>
  <AppShell active-nav="inicio">
    <div class="ex">
      <header class="ex-head">
        <div>
          <h1 class="ex-title">{{ tr('home.painelExecutivo') }}</h1>
          <p class="ex-sub">
            {{ tr('home.visaoConsolidadaDoPortfolioDe') }}
            <span v-if="stamp" class="ex-live" data-test="stamp"><i class="live-dot" />{{ tr('home.atualizadoAsStampAtualizacaoAutomati', { stamp }) }}</span>
          </p>
        </div>
        <button class="btn-outline" data-test="refresh" :disabled="loading" @click="refresh">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" :class="{ spin: loading }"><path d="M3 12a9 9 0 0 1 15-6.7L21 8" /><path d="M21 3v5h-5" /><path d="M21 12a9 9 0 0 1-15 6.7L3 16" /><path d="M3 21v-5h5" /></svg>
          {{ loading ? 'Atualizando…' : tl('Atualizar') }}
        </button>
      </header>

      <p v-if="error" class="ex-error" role="alert" data-test="error">{{ error }}</p>

      <div v-if="!loaded && loading" class="ex-skeleton" aria-busy="true"><i /><i /><i /></div>

      <template v-else>
        <!-- Resumo executivo -->
        <section class="hero" :class="`hero--${o.health}`" :style="{ '--hc': color }" data-test="hero">
          <RadialGauge :value="o.actualPercent" :planned="hasProjects ? o.plannedPercent : null" :color="color" :size="176" :label="tr('home.concluido')" />
          <div class="hero-main">
            <span class="badge" data-test="health-badge"><i class="pulse" />{{ tr('home.portfolioN', { n: HEALTH_LABELS[o.health] }) }}</span>
            <p class="hero-msg" data-test="health-message">{{ heroMessage }}</p>
            <div v-if="hasProjects" class="chips">
              <span class="chip" :class="`chip--${gapChip.tone}`">{{ gapChip.text }}</span>
              <span class="chip">{{ tr('home.planejadoN', { n: Math.round(o.plannedPercent) }) }}</span>
              <span v-if="o.forecastDelayed" class="chip chip--bad">{{ trn('home.forecastDelayed', o.forecastDelayed) }}</span>
              <span v-if="o.unavailable.length" class="chip chip--bad" :title="o.unavailable.map((p) => p.name).join(', ')">{{ tr('home.lengthSemDados', { length: o.unavailable.length }) }}</span>
            </div>
          </div>
          <dl class="hero-stats">
            <div><dt>{{ tr('common.projetos') }}</dt><dd><CountUp :value="o.projectCount" /></dd></div>
            <div><dt>{{ tr('common.tarefas2') }}</dt><dd><CountUp :value="o.tasks.total" /></dd></div>
            <div><dt>{{ tr('home.proxEntrega') }}</dt><dd class="sm">{{ nextFinishText }}</dd></div>
          </dl>
        </section>

        <!-- KPIs -->
        <section class="kpis">
          <button class="kpi" style="--k: #2e9e6b" @click="filter = 'healthy'">
            <span class="kpi-label">{{ tr('home.projetosSaudaveis') }}</span>
            <strong class="kpi-value"><CountUp :value="o.healthCounts.healthy + o.healthCounts.done" /><small>/ {{ o.rows.length }}</small></strong>
            <span class="kpi-hint">{{ tr('home.doneConcluidos', { done: o.healthCounts.done }) }}</span>
          </button>
          <button class="kpi" style="--k: #e05a2b" @click="filter = 'risk'">
            <span class="kpi-label">{{ tr('home.emRiscoOuAtrasados') }}</span>
            <strong class="kpi-value"><CountUp :value="o.healthCounts.risk + o.healthCounts.late" /></strong>
            <span class="kpi-hint">{{ tr('home.attentionPedemAtencao', { attention: o.healthCounts.attention }) }}</span>
          </button>
          <div class="kpi" style="--k: #c9302c">
            <span class="kpi-label">{{ tr('home.tarefasAtrasadas') }}</span>
            <strong class="kpi-value"><CountUp :value="o.tasks.overdue" /></strong>
            <span class="kpi-hint">{{ tr('home.riskEmRisco', { risk: o.tasks.risk }) }}</span>
          </div>
          <div class="kpi" style="--k: #6e3f75">
            <span class="kpi-label">{{ tr('home.tarefasConcluidas') }}</span>
            <strong class="kpi-value"><CountUp :value="o.tasks.total ? (o.tasks.done / o.tasks.total) * 100 : 0" /><small>%</small></strong>
            <span class="kpi-hint">{{ tr('home.doneDeTotal', { done: o.tasks.done, total: o.tasks.total }) }}</span>
          </div>
          <div class="kpi" style="--k: #f0a13a">
            <span class="kpi-label">{{ tr('home.impactosAbertos') }}</span>
            <strong class="kpi-value"><CountUp :value="o.impacts.open" /></strong>
            <span class="kpi-hint">{{ tr('home.delaydaysDiasDeAtrasoDeclarados', { delayDays: o.impacts.delayDays }) }}</span>
          </div>
        </section>

        <!-- Análises -->
        <section class="grid3">
          <article class="card">
            <h2 class="card-title">{{ tr('home.saudeDosProjetos') }}</h2>
            <div v-if="hasProjects" class="donut-row">
              <DonutChart :segments="healthDonut" center-label="projetos" :size="160" />
              <ul class="legend">
                <li v-for="h in HEALTH_ORDER.filter((x) => o.healthCounts[x] > 0)" :key="h">
                  <button :class="{ on: filter === h }" @click="toggleFilter(h)"><i :style="{ background: HEALTH_COLORS[h] }" />{{ HEALTH_LABELS[h] }}<b>{{ o.healthCounts[h] }}</b></button>
                </li>
              </ul>
            </div>
            <p v-else class="empty">{{ tr('home.semProjetosParaAnalisar') }}</p>
          </article>

          <article class="card">
            <h2 class="card-title">{{ tr('home.tarefasDoPortfolio') }}</h2>
            <template v-if="o.tasks.total">
              <div class="stack" role="img" :aria-label="taskBar.map((b) => `${b.label} ${b.value}`).join(', ')">
                <span v-for="b in taskBar" :key="b.key" :style="{ width: `${b.pct}%`, background: b.color }" :title="`${b.label}: ${b.value}`" />
              </div>
              <ul class="bucket-list">
                <li v-for="b in taskBar" :key="b.key"><i :style="{ background: b.color }" />{{ b.label }}<b>{{ b.value }}</b></li>
              </ul>
            </template>
            <p v-else class="empty">{{ tr('home.nenhumaTarefaCadastrada') }}</p>
          </article>

          <article class="card">
            <h2 class="card-title">{{ tr('home.causasDeAtraso') }} <span class="tag">{{ tr('home.impactosAbertos2') }}</span></h2>
            <ul v-if="o.impacts.byCategory.length" class="bars">
              <li v-for="c in o.impacts.byCategory.slice(0, 5)" :key="c.category">
                <span class="bars-label">{{ IMPACT_CATEGORY_LABELS[c.category] }}</span>
                <span class="bars-track"><i :style="{ width: `${(c.open / maxImpact) * 100}%` }" /></span>
                <b>{{ c.open }}</b>
              </li>
            </ul>
            <p v-else class="empty">{{ tr('home.nenhumImpactoAberto') }}</p>
            <p v-if="o.impacts.unexplainedOverdue" class="note">{{ trn('home.unexplainedOverdue', o.impacts.unexplainedOverdue) }}</p>
          </article>
        </section>

        <!-- Tabela de projetos -->
        <section class="card card--flush" data-test="projects">
          <div class="table-head">
            <h2 class="card-title">{{ tr('home.portfolioDeProjetos') }}</h2>
            <div class="table-tools">
              <div class="pills">
                <button v-for="f in filters" :key="f.key" class="pill" :class="{ on: filter === f.key }" :style="{ '--p': f.color }" @click="filter = f.key">{{ f.label }} <b>{{ f.count }}</b></button>
              </div>
              <input v-model="search" class="app-field-input search" type="search" :placeholder="tr('home.buscarProjetoOuGrupo')" :aria-label="tr('home.buscarProjeto')" />
            </div>
          </div>
          <div class="table-wrap">
            <table v-if="rows.length" class="tbl">
              <thead><tr><th>{{ tr('common.projeto') }}</th><th>{{ tr('common.situacao') }}</th><th class="col-progress">{{ tr('home.progressoRealPlano') }}</th><th>{{ tr('home.previsao') }}</th><th>{{ tr('home.atrasadas') }}</th><th>{{ tr('home.emRisco') }}</th><th>{{ tr('home.termino') }}</th></tr></thead>
              <tbody>
                <tr v-for="r in rows" :key="r.project.id" tabindex="0" :data-test="`row-${r.project.id}`" @click="open(r.project.id)" @keydown.enter="open(r.project.id)">
                  <td>
                    <span class="pname">{{ r.project.name }}</span>
                    <span class="psub">{{ r.project.groupName ?? tl('Sem grupo') }} · {{ PROJECT_STATUS_LABELS[r.project.status] }}</span>
                  </td>
                  <td><span class="hb" :style="{ '--hc': HEALTH_COLORS[r.analytics.health] }"><i />{{ HEALTH_LABELS[r.analytics.health] }}</span></td>
                  <td class="col-progress">
                    <div class="prog" :title="`Real ${Math.round(r.analytics.actualPercent)}% · Planejado ${Math.round(r.analytics.plannedPercent)}%`">
                      <span class="prog-bar"><i :style="{ width: `${r.analytics.actualPercent}%`, background: HEALTH_COLORS[r.analytics.health] }" /><u :style="{ left: `${r.analytics.plannedPercent}%` }" /></span>
                      <b>{{ Math.round(r.analytics.actualPercent) }}%</b>
                    </div>
                  </td>
                  <td :class="{ bad: r.analytics.forecast.delayWorkdays > 0 }">{{ r.analytics.forecast.finish ? forecastText(r.analytics.forecast.delayWorkdays) : '—' }}</td>
                  <td><span :class="r.analytics.counts.overdue ? 'num num--bad' : 'num'">{{ r.analytics.counts.overdue }}</span></td>
                  <td><span :class="r.analytics.counts.risk ? 'num num--warn' : 'num'">{{ r.analytics.counts.risk }}</span></td>
                  <td>{{ formatBR(r.analytics.finish) || '—' }}</td>
                </tr>
              </tbody>
            </table>
            <p v-else class="empty">{{ hasProjects ? tl('Nenhum projeto corresponde ao filtro.') : tl('Nenhum projeto cadastrado.') }}</p>
          </div>
        </section>

        <!-- Ação -->
        <section class="grid3">
          <article class="card">
            <h2 class="card-title">{{ tr('home.atencaoImediata') }} <span class="tag tag--bad">{{ o.overdueTasks.length }}</span></h2>
            <ul v-if="o.overdueTasks.length" class="feed" data-test="overdue">
              <li v-for="t in o.overdueTasks.slice(0, 6)" :key="t.insight.task.id" @click="open(t.projectId)">
                <span class="feed-main"><b>{{ t.insight.task.name }}</b><small>{{ t.projectName }}</small></span>
                <span class="feed-side bad">{{ trn('common.days', t.insight.daysLate) }}</span>
              </li>
            </ul>
            <p v-else class="empty">{{ tr('home.nenhumaTarefaAtrasada') }}</p>
          </article>

          <article class="card">
            <h2 class="card-title">{{ tr('home.proximasEntregas') }} <span class="tag">{{ tr('home.14Dias') }}</span></h2>
            <ul v-if="o.upcomingTasks.length" class="feed">
              <li v-for="t in o.upcomingTasks.slice(0, 6)" :key="t.insight.task.id" @click="open(t.projectId)">
                <span class="feed-main"><b>{{ t.insight.task.name }}</b><small>{{ t.projectName }}</small></span>
                <span class="feed-side">{{ formatBR(t.insight.task.finish).slice(0, 5) }}</span>
              </li>
            </ul>
            <p v-else class="empty">{{ tr('home.semEntregasNosProximos14') }}</p>
          </article>

          <article class="card">
            <h2 class="card-title">{{ tr('home.cargaDaEquipe') }} <span class="tag">{{ tr('home.tarefasEmAberto') }}</span></h2>
            <ul v-if="o.assignees.length" class="team">
              <li v-for="p in o.assignees.slice(0, 8)" :key="p.name">
                <span class="avatar">{{ initials(p.name) }}</span>
                <span class="team-main">
                  <span class="team-name">{{ p.name }}<small v-if="p.overdue" class="bad">{{ tr('home.overdueAtrasadaN', { overdue: p.overdue, n: p.overdue > 1 ? 's' : '' }) }}</small></span>
                  <span class="bars-track"><i :class="{ hot: p.overdue > 0 }" :style="{ width: `${(p.open / maxLoad) * 100}%` }" /></span>
                </span>
                <b>{{ p.open }}</b>
              </li>
            </ul>
            <p v-else class="empty">{{ tr('home.nenhumResponsavelAtribuido') }}</p>
          </article>
        </section>
      </template>
    </div>
  </AppShell>
</template>

<style scoped>
.ex { display: flex; flex-direction: column; gap: var(--space-5); width: 100%; }
.ex-head { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: var(--space-4); }
.ex-title { margin: 0; font-size: var(--fs-display); font-weight: 800; letter-spacing: -0.02em; line-height: 1.25; color: var(--c-ink); }
.ex-sub { margin: 0.15rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.ex-live { display: inline-flex; align-items: center; gap: 0.4rem; margin-left: 0.5rem; color: var(--c-text-faint); }
.live-dot { width: 0.5rem; height: 0.5rem; color: #2e9e6b; background: #2e9e6b; border-radius: 50%; animation: pulse 2s ease-out infinite; }
.ex-error { margin: 0; padding: 0.75rem 1rem; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.btn-outline { display: inline-flex; align-items: center; gap: 0.5rem; padding: 0.55rem 1.1rem; font: inherit; font-weight: 600; color: var(--c-primary); cursor: pointer; background: transparent; border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: background-color var(--dur-1) var(--ease); }
.btn-outline:hover:not(:disabled) { background-color: var(--c-primary-50); }
.btn-outline:disabled { opacity: 0.7; cursor: wait; }
.spin { animation: spin 0.9s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
@keyframes pulse { 0% { box-shadow: 0 0 0 0 currentColor; } 70%, 100% { box-shadow: 0 0 0 7px transparent; } }
@keyframes rise { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: none; } }
@keyframes shimmer { 0% { background-position: 100% 50%; } 100% { background-position: 0 50%; } }

.ex-skeleton { display: grid; gap: var(--space-4); }
.ex-skeleton i { height: 9rem; border-radius: var(--radius-lg); background: linear-gradient(90deg, var(--c-surface-3) 25%, var(--c-surface-2) 37%, var(--c-surface-3) 63%); background-size: 400% 100%; animation: shimmer 1.3s ease-in-out infinite; }

/* Hero */
.hero { --hc: #6e3f75; display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-5) 2rem; padding: 1.75rem 2rem; color: #fff; background: radial-gradient(120% 140% at 0% 0%, color-mix(in srgb, var(--hc) 38%, #151515) 0%, #151515 62%); border-radius: var(--radius-lg); box-shadow: var(--shadow-md); animation: rise 0.5s var(--ease) both; }
.hero-main { flex: 1 1 320px; min-width: 0; }
.badge { display: inline-flex; align-items: center; gap: 0.5rem; padding: 0.3rem 0.8rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase; color: #fff; background: color-mix(in srgb, var(--hc) 35%, transparent); border: 1px solid color-mix(in srgb, var(--hc) 70%, transparent); border-radius: var(--radius-pill); }
.pulse { width: 0.55rem; height: 0.55rem; color: var(--hc); background: var(--hc); border-radius: 50%; animation: pulse 2s ease-out infinite; }
.hero-msg { margin: 0.8rem 0 0; font-size: 1.15rem; font-weight: 600; line-height: 1.45; }
.chips { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 1rem; }
.chip { padding: 0.25rem 0.7rem; font-size: var(--fs-xs); font-weight: 600; background: #ffffff1f; border-radius: var(--radius-pill); }
.chip--good { color: #8be0b4; }
.chip--bad { color: #ffb3a1; }
.hero-stats { display: flex; gap: 1.75rem; margin: 0; }
.hero-stats div { display: flex; flex-direction: column-reverse; gap: 0.1rem; }
.hero-stats dt { font-size: 0.7rem; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; opacity: 0.65; }
.hero-stats dd { margin: 0; font-size: 2rem; font-weight: 800; line-height: 1; letter-spacing: -0.03em; }
.hero-stats dd.sm { font-size: 1.35rem; padding-top: 0.35rem; }

/* KPIs */
.kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(190px, 1fr)); gap: var(--space-4); }
.kpi { position: relative; display: flex; flex-direction: column; gap: 0.1rem; padding: 1.1rem 1.25rem 1.1rem 1.4rem; overflow: hidden; font: inherit; color: inherit; text-align: left; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease), border-color var(--dur-2) var(--ease); animation: rise 0.5s var(--ease) both; }
.kpi:nth-child(2) { animation-delay: 0.05s; } .kpi:nth-child(3) { animation-delay: 0.1s; } .kpi:nth-child(4) { animation-delay: 0.15s; } .kpi:nth-child(5) { animation-delay: 0.2s; }
.kpi::before { content: ''; position: absolute; inset: 0 auto 0 0; width: 4px; background: var(--k); }
button.kpi { cursor: pointer; }
.kpi:hover { transform: translateY(-2px); border-color: var(--k); box-shadow: var(--shadow-md); }
.kpi-label { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }
.kpi-value { font-size: 2rem; font-weight: 800; line-height: 1.15; letter-spacing: -0.03em; color: var(--c-ink); }
.kpi-value small { margin-left: 0.25rem; font-size: 0.95rem; font-weight: 700; color: var(--c-text-faint); }
.kpi-hint { font-size: var(--fs-xs); color: var(--c-text-faint); }

/* Cards */
.grid3 { display: grid; grid-template-columns: repeat(3, 1fr); gap: var(--space-4); }
@media (max-width: 1100px) { .grid3 { grid-template-columns: 1fr; } }
.card { padding: 1.25rem 1.5rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); animation: rise 0.5s var(--ease) both; }
.card--flush { padding: 0; overflow: hidden; }
.card-title { display: flex; align-items: center; gap: 0.6rem; margin: 0 0 1rem; font-size: var(--fs-h2); font-weight: 700; color: var(--c-primary); }
.tag { padding: 0.15rem 0.55rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.tag--bad { color: var(--c-danger); background: var(--c-danger-bg); }
.empty { margin: 0; padding: 1.5rem 0.5rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.note { margin: 0.75rem 0 0; font-size: var(--fs-xs); color: var(--c-danger); }
.bad { color: var(--c-danger); }

.donut-row { display: flex; flex-wrap: wrap; align-items: center; gap: 1.25rem; }
.legend, .bucket-list, .bars, .feed, .team { margin: 0; padding: 0; list-style: none; }
.legend { flex: 1 1 130px; display: flex; flex-direction: column; gap: 0.15rem; }
.legend button { display: flex; align-items: center; gap: 0.5rem; width: 100%; padding: 0.3rem 0.5rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); text-align: left; cursor: pointer; background: none; border: 0; border-radius: var(--radius-sm); }
.legend button:hover, .legend button.on { background: var(--c-primary-50); }
.legend i, .bucket-list i { flex: none; width: 0.65rem; height: 0.65rem; border-radius: 3px; }
.legend b, .bucket-list b { margin-left: auto; color: var(--c-ink); }

.stack { display: flex; height: 0.9rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.stack span { height: 100%; transition: width 0.8s var(--ease); }
.stack span + span { margin-left: 2px; }
.bucket-list { display: grid; gap: 0.35rem; margin-top: 1rem; }
.bucket-list li { display: flex; align-items: center; gap: 0.5rem; font-size: var(--fs-sm); }

.bars { display: grid; gap: 0.7rem; }
.bars li { display: grid; grid-template-columns: minmax(0, 1.4fr) 1fr auto; align-items: center; gap: 0.75rem; font-size: var(--fs-sm); }
.bars-label { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.bars-track { display: block; height: 0.55rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.bars-track i { display: block; height: 100%; background: var(--c-primary); border-radius: inherit; transition: width 0.8s var(--ease); }
.bars-track i.hot { background: #c9302c; }

/* Tabela */
.table-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem 1rem; padding: 1.1rem 1.5rem; border-bottom: 1px solid var(--c-border); }
.table-head .card-title { margin: 0; }
.table-tools { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; }
.pills { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.pill { --p: var(--c-primary); padding: 0.25rem 0.75rem; font: inherit; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.pill b { margin-left: 0.2rem; }
.pill:hover { border-color: var(--p); color: var(--p); }
.pill.on { color: #fff; background: var(--p); border-color: var(--p); }
.search { width: 15rem; }
.table-wrap { overflow-x: auto; }
.tbl { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
.tbl th { padding: 0.65rem 1rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.05em; text-align: left; text-transform: uppercase; white-space: nowrap; color: var(--c-text-faint); background: var(--c-surface-2); }
.tbl td { padding: 0.8rem 1rem; vertical-align: middle; border-top: 1px solid var(--c-border); }
.tbl th:first-child, .tbl td:first-child { padding-left: 1.5rem; }
.tbl tbody tr { cursor: pointer; transition: background-color var(--dur-1) var(--ease); }
.tbl tbody tr:hover, .tbl tbody tr:focus-visible { background: var(--c-primary-50); outline: none; }
.pname { display: block; font-weight: 700; color: var(--c-ink); }
.psub { display: block; font-size: var(--fs-xs); color: var(--c-text-faint); }
.hb { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.2rem 0.6rem; font-size: var(--fs-xs); font-weight: 700; white-space: nowrap; color: var(--hc); background: color-mix(in srgb, var(--hc) 13%, transparent); border-radius: var(--radius-pill); }
.hb i { width: 0.45rem; height: 0.45rem; background: var(--hc); border-radius: 50%; }
.col-progress { min-width: 200px; }
.prog { display: flex; align-items: center; gap: 0.6rem; }
.prog b { width: 2.6rem; text-align: right; color: var(--c-ink); }
.prog-bar { position: relative; flex: 1; height: 0.6rem; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.prog-bar i { position: absolute; inset: 0 auto 0 0; border-radius: inherit; transition: width 0.9s var(--ease); }
.prog-bar u { position: absolute; top: -3px; bottom: -3px; width: 2px; margin-left: -1px; background: var(--c-ink); border-radius: 2px; }
.num { font-weight: 700; color: var(--c-text-faint); }
.num--bad { color: var(--c-danger); }
.num--warn { color: #b87a0b; }

/* Feeds */
.feed { display: flex; flex-direction: column; }
.feed li { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; padding: 0.6rem 0.5rem; margin: 0 -0.5rem; cursor: pointer; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.feed li:hover { background: var(--c-primary-50); }
.feed-main { display: flex; flex-direction: column; min-width: 0; }
.feed-main b { overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.feed-main small { font-size: var(--fs-xs); color: var(--c-text-faint); }
.feed-side { flex: none; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }

.team { display: grid; gap: 0.7rem; }
.team li { display: flex; align-items: center; gap: 0.75rem; }
.avatar { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2rem; height: 2rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; }
.team-main { flex: 1; display: flex; flex-direction: column; gap: 0.3rem; min-width: 0; }
.team-name { display: flex; justify-content: space-between; gap: 0.5rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-ink); }
.team-name small { font-size: var(--fs-xs); font-weight: 600; }
.team b { color: var(--c-ink); }

@media (prefers-reduced-motion: reduce) { .hero, .kpi, .card, .live-dot, .pulse { animation: none; } }

/* ---- Responsivo ---- */
@media (max-width: 1400px) and (min-width: 1101px) { .grid3 { grid-template-columns: repeat(2, 1fr); } .grid3 > :last-child:nth-child(odd) { grid-column: 1 / -1; } }
@media (max-width: 720px) {
  .hero { padding: 1.25rem; justify-content: center; text-align: center; }
  .chips { justify-content: center; }
  .hero-stats { width: 100%; justify-content: space-around; gap: 1rem; }
  .search { width: 100%; }
  .table-tools { width: 100%; }
  .card { padding: 1rem; }
  .table-head { padding: 1rem; }
  .ex-head .btn-outline { width: 100%; justify-content: center; }
}
</style>
