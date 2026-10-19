<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed } from 'vue'
import { analyzeInvestment, costByPhase, costByResource, costCurve, costEvolution, financialFindings, plannedCostUntil, type Tone } from '@/domain/resources/CostAnalysis'
import { formatCurrency, type ProjectCost } from '@/domain/resources/Resource'
import CostEvolutionChart from './CostEvolutionChart.vue'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
const { tr, tl } = useI18n()

const props = defineProps<{ cost: ProjectCost; tasks: ScheduleTask[]; today: string }>()
const emit = defineEmits<{ 'manage-expenses': [] }>()
const split = (part: number, whole: number) => (whole > 0 ? (part / whole) * 100 : 0)

const inv = computed(() => analyzeInvestment(props.cost))
const findings = computed(() => financialFindings(props.cost, props.tasks, props.today))
const phases = computed(() => costByPhase(props.tasks, props.cost))
const resources = computed(() => costByResource(props.cost))
const curve = computed(() => costCurve(props.tasks, props.cost))
const evolution = computed(() => costEvolution(props.tasks, props.cost))
const plannedNow = computed(() => plannedCostUntil(curve.value, props.today))

const pct = (n: number | null, digits = 1) => (n === null ? '—' : `${n.toLocaleString(locale.value, { maximumFractionDigits: digits })}%`)
const signed = (n: number) => `${n > 0 ? '+' : n < 0 ? '−' : ''}${formatCurrency(Math.abs(n))}`
const over = computed(() => inv.value.variance !== null && inv.value.variance < 0)

// ---- barras comparativas (planejado × estimado × executado × retorno) ----
const bars = computed(() => {
  const i = inv.value
  const rows = [
    { key: 'planned', label: tl('Planejado'), value: i.planned, color: '#8d8782', hint: tl('Valor esperado a ser gasto (cadastro do projeto)') },
    { key: 'estimated', label: tl('Estimado'), value: i.estimated, color: over.value ? '#c9302c' : '#6e3f75', hint: tl('Calculado pelo cronograma: recursos × duração') },
    { key: 'executed', label: tl('Executado'), value: i.executed, color: '#2e9e6b', hint: tl('Estimado × % concluído de cada atividade') },
    { key: 'return', label: tl('Retorno'), value: i.returnValue, color: '#e8a013', hint: tl('Valor de retorno esperado (cadastro do projeto)') },
  ]
  const max = Math.max(1, ...rows.map((r) => r.value))
  return rows.filter((r) => r.value > 0 || r.key === 'estimated').map((r) => ({ ...r, width: (r.value / max) * 100 }))
})

const TONE_ICON: Record<Tone, string> = { good: 'M5 12l5 5 9-10', warn: 'M12 9v4M12 17h.01', bad: 'M18 6 6 18M6 6l12 12', info: 'M12 8h.01M11 12h1v5h1' }
</script>

<template>
  <section class="fa" :aria-label="tr('financialAnalysis.analiseDeCustoERetorno')" data-test="finance">
    <header class="fa-head">
      <h2>{{ tr('financialAnalysis.custoERetornoDoInvestimento') }}</h2>
      <span class="fa-sub">{{ tr('financialAnalysis.estimadoPeloCronogramaRecursosDuraca') }}</span>
    </header>

    <div class="fa-kpis">
      <article class="fa-kpi" :title="tr('financialAnalysis.valorEsperadoASerGasto')">
        <span>{{ tr('financialAnalysis.valorPlanejado') }}</span><b data-test="fin-planned">{{ inv.planned > 0 ? formatCurrency(inv.planned) : '—' }}</b>
      </article>
      <article class="fa-kpi" :title="tr('financialAnalysis.calculadoPeloCronogramaRecursosDurac')">
        <span>{{ tr('financialAnalysis.valorEstimado') }}</span><b data-test="fin-estimated">{{ formatCurrency(inv.estimated) }}</b>
        <small v-if="inv.budgetUsedPercent !== null" :class="{ 'is-bad': over }" data-test="fin-used">{{ tr('financialAnalysis.nDoPlanejado', { n: pct(inv.budgetUsedPercent) }) }}</small>
      </article>
      <article class="fa-kpi" :title="tr('financialAnalysis.estimadoConcluidoDeCadaAtividade')">
        <span>{{ tr('financialAnalysis.executado') }}</span><b data-test="fin-executed">{{ formatCurrency(inv.executed) }}</b>
        <small v-if="inv.executedPercent !== null">{{ tr('financialAnalysis.nDoEstimado', { n: pct(inv.executedPercent) }) }}</small>
      </article>
      <article v-if="inv.variance !== null" class="fa-kpi" :class="over ? 'is-bad' : 'is-good'" :title="tr('financialAnalysis.planejadoEstimado')">
        <span>{{ over ? tl('Estouro do orçamento') : tl('Folga do orçamento') }}</span><b data-test="fin-variance">{{ signed(inv.variance) }}</b>
      </article>
      <article class="fa-kpi" :title="tr('financialAnalysis.valorDeRetornoEsperadoInformado')">
        <span>{{ tr('financialAnalysis.valorDeRetorno') }}</span><b data-test="fin-return">{{ inv.returnValue > 0 ? formatCurrency(inv.returnValue) : '—' }}</b>
      </article>
      <article v-if="inv.gain !== null" class="fa-kpi" :class="inv.gain >= 0 ? 'is-good' : 'is-bad'" :title="tr('financialAnalysis.retornoValorEstimado')">
        <span>{{ tr('financialAnalysis.ganhoComOProjeto') }}</span><b data-test="fin-gain">{{ signed(inv.gain) }}</b>
        <small v-if="inv.roiPercent !== null" data-test="fin-roi">{{ tr('financialAnalysis.roiN', { n: pct(inv.roiPercent) }) }}</small>
      </article>
    </div>

    <div class="fa-grid">
      <section class="fa-card">
        <h3>{{ tr('financialAnalysis.planejadoEstimadoRetorno') }}</h3>
        <ul class="fa-bars" data-test="fin-bars">
          <li v-for="b in bars" :key="b.key" :title="b.hint">
            <span class="fa-bar-label">{{ b.label }}</span>
            <span class="fa-track"><i :style="{ width: `${b.width}%`, background: b.color }" /></span>
            <b>{{ formatCurrency(b.value) }}</b>
          </li>
        </ul>
      </section>

      <section class="fa-card">
        <h3>{{ tr('financialAnalysis.leituraAutomatica') }}</h3>
        <ul class="fa-findings" data-test="fin-findings">
          <li v-for="(f, i) in findings" :key="i" :class="`is-${f.tone}`">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path :d="TONE_ICON[f.tone]" /></svg>
            <span>{{ f.text }}</span>
          </li>
        </ul>
      </section>
    </div>

    <section class="fa-card">
      <h3>{{ tr('financialAnalysis.retornoDoInvestimento') }}</h3>
      <div v-if="inv.returnValue > 0" class="fa-roi" data-test="fin-roi-panel">
        <table class="fa-table">
          <thead><tr><th>{{ tr('financialAnalysis.cenario') }}</th><th>{{ tr('financialAnalysis.custo') }}</th><th>{{ tr('financialAnalysis.retorno') }}</th><th>{{ tr('financialAnalysis.ganho') }}</th><th>ROI</th></tr></thead>
          <tbody>
            <tr data-test="roi-estimated">
              <th>{{ tr('financialAnalysis.custoEstimadoCronograma') }}</th><td>{{ formatCurrency(inv.estimated) }}</td><td>{{ formatCurrency(inv.returnValue) }}</td>
              <td :class="(inv.gain ?? 0) >= 0 ? 'pos' : 'neg'">{{ signed(inv.gain ?? 0) }}</td><td>{{ pct(inv.roiPercent) }}</td>
            </tr>
            <tr v-if="inv.planned > 0" data-test="roi-budget">
              <th>{{ tr('financialAnalysis.orcamentoTodoGastoPlanejado') }}</th><td>{{ formatCurrency(inv.planned) }}</td><td>{{ formatCurrency(inv.returnValue) }}</td>
              <td :class="(inv.gainAtBudget ?? 0) >= 0 ? 'pos' : 'neg'">{{ signed(inv.gainAtBudget ?? 0) }}</td><td>{{ pct(inv.roiAtBudgetPercent) }}</td>
            </tr>
          </tbody>
        </table>
        <dl class="fa-ratios">
          <div :title="tr('financialAnalysis.quantoRetornaParaCadaR')"><dt>{{ tr('financialAnalysis.retornoPorR1Investido') }}</dt><dd data-test="fin-benefit">{{ inv.benefitCost !== null ? formatCurrency(inv.benefitCost) : '—' }}</dd></div>
          <div :title="tr('financialAnalysis.ganhoRetornoEsperado')"><dt>{{ tr('financialAnalysis.margemDoProjeto') }}</dt><dd>{{ pct(inv.marginPercent) }}</dd></div>
          <div :title="tr('financialAnalysis.quantoOProjetoPodeCustar')"><dt>{{ tr('financialAnalysis.custoMaximoParaNaoTer') }}</dt><dd>{{ formatCurrency(inv.returnValue) }}</dd></div>
        </dl>
      </div>
      <p v-else class="fa-empty" data-test="roi-empty">{{ tr('financialAnalysis.informeOValorDeRetorno') }}</p>
    </section>

    <section class="fa-card">
      <h3>{{ tr('financialAnalysis.evolucaoDosCustosPlanejadoEstimado') }}
        <small v-if="plannedNow > 0" data-test="fin-planned-now">{{ tr('financialAnalysis.previstoAteHojeNExecutado', { n: formatCurrency(plannedNow), n2: formatCurrency(inv.executed) }) }}</small>
      </h3>
      <CostEvolutionChart v-if="evolution.length" :points="evolution" :today="today" :executed="inv.executed" data-test="fin-curve" />
      <p v-else class="fa-empty">{{ tr('financialAnalysis.vinculeRecursosAsTarefasDo') }}</p>
    </section>

    <section class="fa-card" data-test="fin-composition">
      <h3>{{ tr('financialAnalysis.composicaoDoCusto') }}
        <button type="button" class="fa-link" data-test="manage-expenses" @click="emit('manage-expenses')">{{ cost.otherCost > 0 ? tl('Gerenciar outros custos') : tl('Adicionar outros custos') }}</button>
      </h3>
      <div v-if="cost.otherCost > 0" class="fa-comp">
        <div class="fa-comp-row">
          <span class="fa-comp-label">{{ tr('financialAnalysis.maoDeObraOutrosCustos') }}</span>
          <span class="fa-stack"><i class="c-labor" :style="{ width: `${split(cost.laborCost, cost.totalCost)}%` }" /><i class="c-other" :style="{ width: `${split(cost.otherCost, cost.totalCost)}%` }" /></span>
          <small><b class="k k--labor" />{{ tr('financialAnalysis.maoDeObraN', { n: formatCurrency(cost.laborCost) }) }} <b class="k k--other" />{{ tr('financialAnalysis.outrosN', { n: formatCurrency(cost.otherCost) }) }}</small>
        </div>
        <div class="fa-comp-row">
          <span class="fa-comp-label">{{ tr('financialAnalysis.capexOpex') }}</span>
          <span class="fa-stack"><i class="c-capex" :style="{ width: `${split(cost.capex, cost.otherCost)}%` }" /><i class="c-opex" :style="{ width: `${split(cost.opex, cost.otherCost)}%` }" /></span>
          <small data-test="comp-capex-opex"><b class="k k--capex" />{{ tr('financialAnalysis.capexN', { n: formatCurrency(cost.capex) }) }} <b class="k k--opex" />{{ tr('financialAnalysis.opexN', { n: formatCurrency(cost.opex) }) }}</small>
        </div>
        <div class="fa-comp-row">
          <span class="fa-comp-label">{{ tr('financialAnalysis.fixosVariaveis') }}</span>
          <span class="fa-stack"><i class="c-fixed" :style="{ width: `${split(cost.fixedCost, cost.otherCost)}%` }" /><i class="c-var" :style="{ width: `${split(cost.variableCost, cost.otherCost)}%` }" /></span>
          <small data-test="comp-fixed-variable"><b class="k k--fixed" />{{ tr('financialAnalysis.fixosN', { n: formatCurrency(cost.fixedCost) }) }} <b class="k k--var" />{{ tr('financialAnalysis.variaveisN', { n: formatCurrency(cost.variableCost) }) }}</small>
        </div>
        <div v-if="cost.recurringMonthly > 0" class="fa-comp-row" data-test="comp-recurring">
          <span class="fa-comp-label">{{ tr('financialAnalysis.custosRecorrentes') }}</span>
          <b class="fa-rec">{{ formatCurrency(cost.recurringMonthly) }} <small>{{ tr('financialAnalysis.mes') }}</small></b>
          <small>{{ tr('financialAnalysis.nPorAnoContinuamApos', { n: formatCurrency(cost.recurringMonthly * 12) }) }}</small>
        </div>
      </div>
      <p v-else class="fa-empty" data-test="comp-empty">{{ tr('financialAnalysis.soAMaoDeObra') }}</p>
    </section>

    <div class="fa-grid">
      <section class="fa-card">
        <h3>{{ tr('financialAnalysis.custoPorFase') }}</h3>
        <ul v-if="phases.length" class="fa-bars fa-bars--share" data-test="fin-phases">
          <li v-for="p in phases" :key="p.key" :title="`Executado: ${formatCurrency(p.executed)}`">
            <span class="fa-bar-label">{{ p.label }}</span>
            <span class="fa-track"><i :style="{ width: `${p.share}%`, background: '#8a52a3' }" /><i class="done" :style="{ width: `${p.cost > 0 ? (p.executed / p.cost) * p.share : 0}%` }" /></span>
            <b>{{ formatCurrency(p.cost) }}<small>{{ pct(p.share, 0) }}</small></b>
          </li>
        </ul>
        <p v-else class="fa-empty">{{ tr('financialAnalysis.nenhumaFaseComCusto') }}</p>
      </section>
      <section class="fa-card">
        <h3>{{ tr('financialAnalysis.custoPorRecurso') }}</h3>
        <ul v-if="resources.length" class="fa-bars fa-bars--share" data-test="fin-resources">
          <li v-for="r in resources" :key="r.key" :title="`Executado: ${formatCurrency(r.executed)}`">
            <span class="fa-bar-label">{{ r.label }}</span>
            <span class="fa-track"><i :style="{ width: `${r.share}%`, background: '#d6a45c' }" /><i class="done" :style="{ width: `${r.cost > 0 ? (r.executed / r.cost) * r.share : 0}%` }" /></span>
            <b>{{ formatCurrency(r.cost) }}<small>{{ pct(r.share, 0) }}</small></b>
          </li>
        </ul>
        <p v-else class="fa-empty">{{ tr('financialAnalysis.nenhumRecursoComCustoInforme') }}</p>
      </section>
    </div>
  </section>
</template>

<style scoped>
.fa { display: flex; flex-direction: column; gap: 1rem; }
.fa-head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.25rem 1rem; }
.fa-head h2 { margin: 0; font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; color: var(--c-ink); }
.fa-sub { font-size: var(--fs-xs); color: var(--c-text-muted); }
.fa-kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(10.5rem, 1fr)); gap: 0.75rem; }
.fa-kpi { display: flex; flex-direction: column; gap: 0.2rem; padding: 0.85rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 16px; box-shadow: var(--shadow-xs); }
.fa-kpi span { font-size: 0.68rem; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--c-text-muted); }
.fa-kpi b { font-size: 1.15rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.fa-kpi small { font-size: 0.74rem; color: var(--c-text-muted); }
.fa-kpi small.is-bad { font-weight: 700; color: var(--c-danger); }
.fa-kpi.is-good { background: linear-gradient(135deg, var(--c-success-bg), var(--c-surface)); border-color: var(--t-ok-bd); }
.fa-kpi.is-good b { color: var(--c-success); }
.fa-kpi.is-bad { background: linear-gradient(135deg, var(--c-danger-bg), var(--c-surface)); border-color: var(--c-danger-border); }
.fa-kpi.is-bad b { color: var(--c-danger); }

.fa-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(20rem, 1fr)); gap: 1rem; }
.fa-card { min-width: 0; padding: 1.1rem 1.25rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 18px; box-shadow: var(--shadow-xs); }
.fa-card h3 { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.2rem 0.8rem; margin: 0 0 0.9rem; font-size: 0.95rem; font-weight: 800; color: var(--c-ink); }
.fa-card h3 small { font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.fa-link { padding: 0; margin-left: auto; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: none; border: none; }
.fa-link:hover { text-decoration: underline; }
.fa-comp { display: flex; flex-direction: column; gap: 0.85rem; }
.fa-comp-row { display: grid; grid-template-columns: minmax(8rem, 12rem) 1fr; align-items: center; gap: 0.3rem 1rem; }
.fa-comp-label { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.fa-comp-row small { grid-column: 2; font-size: var(--fs-xs); color: var(--c-text-muted); font-variant-numeric: tabular-nums; }
.fa-stack { display: flex; height: 0.7rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.fa-stack i { display: block; height: 100%; }
.c-labor { background: #6e3f75; } .c-other { background: #d6a45c; } .c-capex { background: #4d6fc0; } .c-opex { background: #c9962f; } .c-fixed { background: #7b4a86; } .c-var { background: #1798b5; }
.fa-rec { font-size: 1.05rem; font-weight: 800; font-variant-numeric: tabular-nums; color: #0b6a80; }
.fa-rec small { font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.k { display: inline-block; width: 0.55rem; height: 0.55rem; margin-right: 0.3rem; border-radius: 50%; }
.k--labor { background: #6e3f75; } .k--other { background: #d6a45c; } .k--capex { background: #4d6fc0; } .k--opex { background: #c9962f; } .k--fixed { background: #7b4a86; } .k--var { background: #1798b5; }
@media (max-width: 560px) { .fa-comp-row { grid-template-columns: 1fr; } .fa-comp-row small { grid-column: 1; } }
.fa-empty { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }

.fa-bars { display: flex; flex-direction: column; gap: 0.65rem; margin: 0; padding: 0; list-style: none; }
.fa-bars li { display: grid; grid-template-columns: minmax(5.5rem, 8rem) 1fr auto; align-items: center; gap: 0.75rem; font-size: var(--fs-sm); }
.fa-bar-label { overflow: hidden; font-weight: 600; text-overflow: ellipsis; white-space: nowrap; color: var(--c-text); }
.fa-track { position: relative; display: block; height: 0.75rem; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.fa-track i { position: absolute; top: 0; bottom: 0; left: 0; border-radius: var(--radius-pill); transition: width 0.4s var(--ease); }
.fa-track i.done { background: #ffffff59; border-radius: var(--radius-pill); }
.fa-bars b { min-width: 6.5rem; font-weight: 800; text-align: right; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.fa-bars b small { margin-left: 0.4rem; font-weight: 600; color: var(--c-text-muted); }

.fa-findings { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.fa-findings li { display: flex; gap: 0.6rem; padding: 0.55rem 0.75rem; font-size: var(--fs-sm); line-height: 1.4; border-radius: 12px; }
.fa-findings svg { flex: none; margin-top: 0.15rem; }
.fa-findings .is-good { color: var(--c-success); background: var(--c-success-bg); }
.fa-findings .is-warn { color: var(--t-warn-fg); background: var(--t-warn-bg); }
.fa-findings .is-bad { color: var(--c-danger); background: var(--c-danger-bg); }
.fa-findings .is-info { color: var(--c-text-muted); background: var(--c-surface-2); }
.fa-findings li span { color: var(--c-text); }

.fa-roi { display: flex; flex-direction: column; gap: 1rem; }
.fa-table { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); font-variant-numeric: tabular-nums; }
.fa-table th, .fa-table td { padding: 0.55rem 0.75rem; text-align: right; border-bottom: 1px solid var(--c-border); }
.fa-table thead th { font-size: 0.7rem; letter-spacing: 0.05em; text-transform: uppercase; color: var(--c-text-muted); }
.fa-table tbody th { font-weight: 600; text-align: left; color: var(--c-text); }
.fa-table thead th:first-child { text-align: left; }
.fa-table .pos { font-weight: 800; color: var(--c-success); }
.fa-table .neg { font-weight: 800; color: var(--c-danger); }
.fa-ratios { display: grid; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); gap: 0.75rem; margin: 0; }
.fa-ratios div { padding: 0.7rem 0.9rem; background: var(--c-surface-2); border-radius: 12px; }
.fa-ratios dt { font-size: 0.68rem; font-weight: 700; letter-spacing: 0.05em; text-transform: uppercase; color: var(--c-text-muted); }
.fa-ratios dd { margin: 0.15rem 0 0; font-size: 1.05rem; font-weight: 800; font-variant-numeric: tabular-nums; color: var(--c-ink); }

@media (max-width: 560px) { .fa-bars li { grid-template-columns: 1fr auto; } .fa-track { grid-column: 1 / -1; order: 3; } }
</style>
