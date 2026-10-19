import { addDays, isWeekend } from '../schedules/dates'
import type { ScheduleTask } from '../schedules/Schedule'
import { formatCurrency, type ProjectCost } from './Resource'
import { L, LF } from '../shared/Localization'

const taskCostMap = (cost: ProjectCost) => new Map(cost.tasks.map((t) => [t.taskId, t]))
const pct = (n: number) => `${n.toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`

// ---------- custo por fase e por recurso ----------

export interface CostShare { key: string; label: string; cost: number; executed: number; share: number }

const withShares = (rows: Omit<CostShare, 'share'>[]): CostShare[] => {
  const total = rows.reduce((s, r) => s + r.cost, 0)
  return rows.map((r) => ({ ...r, share: total > 0 ? (r.cost / total) * 100 : 0 })).sort((a, b) => b.cost - a.cost)
}

/** Custo por fase: cada tarefa de primeiro nível agrupa o custo das tarefas abaixo dela. */
export function costByPhase(tasks: ScheduleTask[], cost: ProjectCost): CostShare[] {
  const costs = taskCostMap(cost)
  const groups: Omit<CostShare, 'share'>[] = []
  let current: Omit<CostShare, 'share'> | null = null
  for (const t of tasks) {
    if (t.level === 0) {
      current = { key: t.id, label: t.name, cost: 0, executed: 0 }
      groups.push(current)
    }
    const c = costs.get(t.id)
    if (current && c && !t.isSummary) { current.cost += c.cost; current.executed += c.executedCost }
  }
  if (cost.otherCost > 0) groups.push({ key: 'other-costs', label: 'Outros custos (Capex/Opex)', cost: cost.otherCost, executed: cost.otherIncurred })
  return withShares(groups.filter((g) => g.cost > 0))
}

export function costByResource(cost: ProjectCost): CostShare[] {
  return withShares(cost.resources.filter((r) => r.cost > 0).map((r) => ({ key: r.resourceId, label: r.name, cost: r.cost, executed: r.executedCost })))
}

// ---------- curva S (custo acumulado previsto pelo cronograma) ----------

export interface CurvePoint { date: string; value: number }

/** Custo acumulado por dia útil: o custo de cada tarefa é distribuído igualmente entre os dias úteis dela. */
export function costCurve(tasks: ScheduleTask[], cost: ProjectCost): CurvePoint[] {
  const costs = taskCostMap(cost)
  const perDay = new Map<string, number>()
  for (const t of tasks) {
    const c = costs.get(t.id)
    if (t.isSummary || !c || c.cost <= 0) continue
    const days: string[] = []
    for (let d = t.start; d <= t.finish; d = addDays(d, 1)) if (!isWeekend(d)) days.push(d)
    if (!days.length) days.push(t.start)
    for (const d of days) perDay.set(d, (perDay.get(d) ?? 0) + c.cost / days.length)
  }
  // Outros custos (Capex/Opex) entram na curva na data em que ocorrem.
  for (const e of cost.expenses ?? []) if (e.total > 0) perDay.set(e.date, (perDay.get(e.date) ?? 0) + e.total)
  const dates = [...perDay.keys()].sort()
  if (!dates.length) return []
  let acc = 0
  const points: CurvePoint[] = [{ date: addDays(dates[0], -1), value: 0 }]
  for (const d of dates) { acc += perDay.get(d)!; points.push({ date: d, value: acc }) }
  return points
}

/** Custo previsto acumulado até a data (interpolando entre os pontos da curva). */
export function plannedCostUntil(curve: CurvePoint[], date: string): number {
  if (!curve.length || date < curve[0].date) return 0
  const last = curve[curve.length - 1]
  if (date >= last.date) return last.value
  let value = 0
  for (const p of curve) { if (p.date > date) break; value = p.value }
  return value
}

// ---------- retorno do investimento ----------

export interface Investment {
  estimated: number
  planned: number
  returnValue: number
  executed: number
  /** Retorno − estimado. */
  gain: number | null
  roiPercent: number | null
  /** Quanto retorna para cada R$ 1 de custo estimado. */
  benefitCost: number | null
  /** Ganho ÷ retorno. */
  marginPercent: number | null
  /** Cenário em que todo o valor planejado é gasto. */
  gainAtBudget: number | null
  roiAtBudgetPercent: number | null
  /** Folga do orçamento (planejado − estimado); null sem valor planejado. */
  variance: number | null
  budgetUsedPercent: number | null
  /** Parte do estimado já executada, em %. */
  executedPercent: number | null
}

export function analyzeInvestment(c: ProjectCost): Investment {
  const estimated = c.totalCost
  const hasReturn = c.returnValue > 0
  const hasPlan = c.plannedValue > 0
  return {
    estimated, planned: c.plannedValue, returnValue: c.returnValue, executed: c.executedCost,
    gain: hasReturn ? c.returnValue - estimated : null,
    roiPercent: hasReturn && estimated > 0 ? ((c.returnValue - estimated) / estimated) * 100 : null,
    benefitCost: hasReturn && estimated > 0 ? c.returnValue / estimated : null,
    marginPercent: hasReturn ? ((c.returnValue - estimated) / c.returnValue) * 100 : null,
    gainAtBudget: hasReturn && hasPlan ? c.returnValue - c.plannedValue : null,
    roiAtBudgetPercent: hasReturn && hasPlan ? ((c.returnValue - c.plannedValue) / c.plannedValue) * 100 : null,
    variance: hasPlan ? c.plannedValue - estimated : null,
    budgetUsedPercent: hasPlan ? (estimated / c.plannedValue) * 100 : null,
    executedPercent: estimated > 0 ? (c.executedCost / estimated) * 100 : null,
  }
}

// ---------- leitura automática ----------

export type Tone = 'good' | 'warn' | 'bad' | 'info'
export interface Finding { tone: Tone; text: string }

export function financialFindings(c: ProjectCost, tasks: ScheduleTask[], today: string): Finding[] {
  const inv = analyzeInvestment(c)
  const out: Finding[] = []

  if (inv.variance === null) out.push({ tone: 'info', text: L('Informe o valor planejado no cadastro do projeto para acompanhar o orçamento.') })
  else if (inv.variance < 0) out.push({ tone: 'bad', text: LF('O custo estimado ultrapassa o valor planejado em {n} ({n2} acima).', { n: formatCurrency(-inv.variance), n2: pct(inv.budgetUsedPercent! - 100) }) })
  else if (inv.budgetUsedPercent! >= 90) out.push({ tone: 'warn', text: LF('O custo estimado já consome {n} do valor planejado; restam {n2} de folga.', { n: pct(inv.budgetUsedPercent!), n2: formatCurrency(inv.variance) }) })
  else out.push({ tone: 'good', text: LF('Dentro do orçamento: o custo estimado usa {n} do planejado, com folga de {n2}.', { n: pct(inv.budgetUsedPercent!), n2: formatCurrency(inv.variance) }) })

  if (inv.gain === null) out.push({ tone: 'info', text: L('Informe o valor de retorno no cadastro do projeto para calcular o ganho e o ROI.') })
  else if (inv.gain < 0) out.push({ tone: 'bad', text: LF('O custo estimado supera o retorno esperado: o projeto geraria prejuízo de {n}.', { n: formatCurrency(-inv.gain) }) })
  else if (inv.roiPercent !== null && inv.roiPercent < 20) out.push({ tone: 'warn', text: LF('Retorno positivo, porém baixo: ROI de {n} sobre o custo estimado.', { n: pct(inv.roiPercent) }) })
  else if (inv.benefitCost !== null) out.push({ tone: 'good', text: LF('Cada R$ 1,00 investido retorna {n}: ganho de {n2} (ROI {n3}).', { n: formatCurrency(inv.benefitCost), n2: formatCurrency(inv.gain), n3: pct(inv.roiPercent!) }) })
  else out.push({ tone: 'good', text: LF('Ganho esperado de {n}.', { n: formatCurrency(inv.gain) }) })

  if (inv.gainAtBudget !== null && inv.gainAtBudget < 0 && (inv.gain ?? 0) >= 0) {
    out.push({ tone: 'warn', text: LF('Se todo o valor planejado for gasto, o ganho fica negativo ({n}).', { n: formatCurrency(inv.gainAtBudget) }) })
  }

  const curve = costCurve(tasks, c)
  const plannedNow = plannedCostUntil(curve, today)
  if (plannedNow > 0 && c.totalCost > 0) {
    const ratio = c.executedCost / plannedNow
    if (ratio < 0.9) out.push({ tone: 'warn', text: LF('Execução abaixo do previsto até hoje: {n} executados para {n2} previstos ({n3}).', { n: formatCurrency(c.executedCost), n2: formatCurrency(plannedNow), n3: pct(ratio * 100) }) })
    else out.push({ tone: 'good', text: LF('Execução em linha com o previsto até hoje: {n} executados para {n2} previstos.', { n: formatCurrency(c.executedCost), n2: formatCurrency(plannedNow) }) })
  }

  if (c.otherCost > 0 && c.totalCost > 0) {
    out.push({ tone: 'info', text: LF('Outros custos somam {n} ({n2} do custo): Capex {n3} e Opex {n4}; fixos {n5} e variáveis {n6}.', { n: formatCurrency(c.otherCost), n2: pct((c.otherCost / c.totalCost) * 100), n3: formatCurrency(c.capex), n4: formatCurrency(c.opex), n5: formatCurrency(c.fixedCost), n6: formatCurrency(c.variableCost) }) })
  }

  if (c.recurringMonthly > 0) {
    out.push({ tone: 'info', text: LF('Custos recorrentes equivalem a {n} por mês ({n2} por ano) e continuam após a implantação; o custo estimado conta uma ocorrência de cada.', { n: formatCurrency(c.recurringMonthly), n2: formatCurrency(c.recurringMonthly * 12) }) })
  }

  const noRate = c.resources.filter((r) => r.hourlyRate <= 0).length
  if (noRate) out.push({ tone: 'warn', text: LF('{noRate} recurso(s) sem valor por hora: o custo está subestimado. Ajuste em Recursos do projeto.', { noRate }) })
  const unassigned = tasks.filter((t) => !t.isSummary && !t.isMilestone && !t.resourceNames.trim()).length
  if (unassigned) out.push({ tone: 'info', text: LF('{unassigned} tarefa(s) sem recurso vinculado não entram no custo.', { unassigned }) })
  return out
}

// ---------- evolução no tempo: planejado × estimado × save esperado ----------

export interface EvolutionPoint {
  date: string
  /** Valor planejado acumulado: o orçamento distribuído com o mesmo ritmo do custo previsto pelo cronograma. */
  planned: number
  /** Custo estimado acumulado pelo cronograma (recursos × duração). */
  estimated: number
  /** Save (retorno) esperado acumulado: cresce em linha reta ao longo dos dias úteis do cronograma até o valor de retorno. */
  saving: number
}

export function costEvolution(tasks: ScheduleTask[], cost: ProjectCost): EvolutionPoint[] {
  const curve = costCurve(tasks, cost)
  if (curve.length < 2) return []
  const total = curve[curve.length - 1].value
  const last = curve.length - 1
  return curve.map((p, i) => ({
    date: p.date,
    estimated: p.value,
    planned: cost.plannedValue > 0 && total > 0 ? (p.value / total) * cost.plannedValue : 0,
    saving: cost.returnValue > 0 ? (i / last) * cost.returnValue : 0,
  }))
}

/**
 * Ponto de equilíbrio: a data a partir da qual o save esperado acumulado se mantém igual ou acima do custo
 * estimado acumulado. Nulo quando o retorno total não cobre o custo total.
 */
export function breakEvenDate(points: EvolutionPoint[]): string | null {
  const end = points[points.length - 1]
  if (!end || end.saving <= 0 || end.saving < end.estimated) return null
  let lastBelow = -1
  points.forEach((p, i) => { if (p.estimated > p.saving) lastBelow = i })
  return points[Math.min(points.length - 1, lastBelow + 1)].date
}

// ---------- resultado previsto: lucro ou prejuízo ----------

export type OutlookKind = 'profit' | 'loss' | 'breakeven'

export interface ProfitOutlook {
  kind: OutlookKind
  /** Retorno − custo estimado (positivo = lucro, negativo = prejuízo). */
  amount: number
  roiPercent: number | null
  /** Parte do orçamento estourada, quando o custo estimado passa do planejado. */
  overBudget: number
}

/** Lucro ou prejuízo previsto: valor de retorno menos o custo estimado pelo cronograma. Nulo sem valor de retorno. */
export function profitOutlook(c: ProjectCost): ProfitOutlook | null {
  if (c.returnValue <= 0) return null
  const amount = c.returnValue - c.totalCost
  return {
    kind: Math.abs(amount) < 0.5 ? 'breakeven' : amount > 0 ? 'profit' : 'loss',
    amount,
    roiPercent: c.totalCost > 0 ? (amount / c.totalCost) * 100 : null,
    overBudget: c.plannedValue > 0 && c.totalCost > c.plannedValue ? c.totalCost - c.plannedValue : 0,
  }
}
