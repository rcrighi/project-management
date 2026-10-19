import { DomainError } from '../shared/DomainError'
import { L } from '../shared/Localization'

export const HOURS_PER_DAY = 8
export const MAX_HOURLY_RATE = 1_000_000

export interface Resource {
  id: string
  name: string
  role: string
  /** Custo por hora de trabalho. */
  hourlyRate: number
}

export interface ResourceInput {
  name: string
  role: string
  hourlyRate: number
}

export interface TaskCost { taskId: string; hours: number; cost: number; executedCost: number }
export interface ResourceCost { resourceId: string; name: string; hourlyRate: number; hours: number; cost: number; executedCost: number }

/** Custo estimado do projeto: duração (dias úteis) × 8 h × valor/hora de cada recurso citado na tarefa. */
export interface ProjectCost {
  totalCost: number
  totalHours: number
  /** Parte do custo estimado já executada (custo de cada tarefa × % concluído + outros custos já realizados). */
  executedCost: number
  /** Custo estimado = mão de obra (recursos × duração) + outros custos (Capex/Opex). */
  laborCost: number
  otherCost: number
  otherIncurred: number
  capex: number
  opex: number
  fixedCost: number
  variableCost: number
  /** Custo mensal equivalente dos custos variáveis recorrentes (cada custo no total conta uma ocorrência). */
  recurringMonthly: number
  /** Valor planejado (orçamento) e valor de retorno do cadastro do projeto. */
  plannedValue: number
  returnValue: number
  tasks: TaskCost[]
  resources: ResourceCost[]
  /** Nomes citados nas tarefas que não existem no cadastro (ficam fora do custo). */
  unregisteredNames: string[]
  /** Outros custos do projeto, com a data (para a curva de custo). */
  expenses: ExpenseCostItem[]
}

export interface ExpenseCostItem { id: string; name: string; nature: 'Capex' | 'Opex'; behavior: 'Fixed' | 'Variable'; date: string; incurred: boolean; total: number; recurrence: 'Weekly' | 'Monthly' | 'Quarterly' | 'Semiannual' | 'Annual' | null; monthlyEquivalent: number }

export const EMPTY_COST: ProjectCost = { totalCost: 0, totalHours: 0, executedCost: 0, laborCost: 0, otherCost: 0, otherIncurred: 0, capex: 0, opex: 0, fixedCost: 0, variableCost: 0, recurringMonthly: 0, plannedValue: 0, returnValue: 0, tasks: [], resources: [], unregisteredNames: [], expenses: [] }

/** Indicadores financeiros do projeto: planejado × estimado (cronograma) × executado, e o ganho sobre o retorno. */
export interface FinancialSummary {
  planned: number
  estimated: number
  executed: number
  returnValue: number
  /** Planejado − estimado: positivo = dentro do orçamento; negativo = estouro. */
  variance: number
  /** Quanto do valor planejado o custo estimado consome (null sem valor planejado). */
  budgetUsedPercent: number | null
  /** Retorno − estimado: ganho do projeto (null sem valor de retorno). */
  gain: number | null
  /** Ganho ÷ custo estimado (null sem retorno ou sem custo). */
  roiPercent: number | null
}

export function financialSummary(c: ProjectCost): FinancialSummary {
  const planned = c.plannedValue
  const estimated = c.totalCost
  return {
    planned, estimated, executed: c.executedCost, returnValue: c.returnValue,
    variance: planned - estimated,
    budgetUsedPercent: planned > 0 ? (estimated / planned) * 100 : null,
    gain: c.returnValue > 0 ? c.returnValue - estimated : null,
    roiPercent: c.returnValue > 0 && estimated > 0 ? ((c.returnValue - estimated) / estimated) * 100 : null,
  }
}

export const hasFinancialData = (c: ProjectCost) => c.plannedValue > 0 || c.returnValue > 0 || c.totalCost > 0

/** Valida e normaliza os dados do recurso antes de enviá-los à API. */
export function validateResource(input: ResourceInput): ResourceInput {
  const name = (input.name ?? '').trim()
  if (!name) throw new DomainError(L('O nome do recurso é obrigatório.'))
  if (name.length > 100) throw new DomainError(L('O nome deve ter no máximo 100 caracteres.'))
  if (/[,;]/.test(name)) throw new DomainError(L('O nome não pode conter vírgula ou ponto e vírgula.'))
  const role = (input.role ?? '').trim()
  if (role.length > 100) throw new DomainError(L('A função deve ter no máximo 100 caracteres.'))
  const rate = Number(input.hourlyRate)
  if (!Number.isFinite(rate) || rate < 0 || rate > MAX_HOURLY_RATE) throw new DomainError(L('Informe um valor por hora entre 0 e 1.000.000.'))
  return { name, role, hourlyRate: Math.round(rate * 100) / 100 }
}

/** Nomes de recursos de uma tarefa ("Ana, Bia; Caio"), sem repetições. */
export function splitResourceNames(text: string): string[] {
  const seen = new Set<string>()
  return (text ?? '').split(/[,;]/).map((n) => n.trim()).filter((n) => {
    const key = n.toLowerCase()
    if (!n || seen.has(key)) return false
    seen.add(key)
    return true
  })
}

export const joinResourceNames = (names: string[]) => names.join(', ')

const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
export const formatCurrency = (value: number) => brl.format(Number.isFinite(value) ? value : 0)

/** Aceita "1.234,56", "1234,56" ou "1234.56". */
export function parseMoney(text: string): number {
  const t = text.trim().replace(/[^\d.,-]/g, '')
  if (!t) return NaN
  const normalized = t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t
  return Number(normalized)
}
