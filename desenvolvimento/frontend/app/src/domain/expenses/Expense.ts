import { DomainError } from '../shared/DomainError'
import { L, localized } from '../shared/Localization'

/** Capex = investimento (aquisição, implantação); Opex = custo operacional (licenças, hospedagem, suporte). */
export type ExpenseNature = 'Capex' | 'Opex'
/** Fixo = valor único; Variável = valor unitário × quantidade. */
export type ExpenseBehavior = 'Fixed' | 'Variable'
/** Frequência de um custo variável recorrente: cada ocorrência custa valor unitário × quantidade. */
export type ExpenseRecurrence = 'Weekly' | 'Monthly' | 'Quarterly' | 'Semiannual' | 'Annual'

export const RECURRENCES: ExpenseRecurrence[] = ['Weekly', 'Monthly', 'Quarterly', 'Semiannual', 'Annual']
export const RECURRENCE_LABELS: Record<ExpenseRecurrence, string> = {
  Weekly: 'Semanal', Monthly: 'Mensal', Quarterly: 'Trimestral', Semiannual: 'Semestral', Annual: 'Anual',
}
/** Quantas ocorrências por mês cada frequência representa. */
export const MONTHLY_FACTOR: Record<ExpenseRecurrence, number> = {
  Weekly: 52 / 12, Monthly: 1, Quarterly: 1 / 3, Semiannual: 1 / 6, Annual: 1 / 12,
}

/** Custo mensal equivalente de uma ocorrência recorrente. */
export const monthlyEquivalent = (total: number, recurrence: ExpenseRecurrence | null): number =>
  recurrence ? Math.round(total * MONTHLY_FACTOR[recurrence] * 100) / 100 : 0

/** Previsto ainda não ocorreu; Realizado já foi gasto (entra no executado do projeto). */
export type ExpenseStatus = 'Planned' | 'Incurred'

export const NATURE_LABELS: Record<ExpenseNature, string> = { Capex: 'Capex', Opex: 'Opex' }
export const NATURE_HINTS: Record<ExpenseNature, string> = localized({
  Capex: 'Investimento: compra de equipamento, implantação, desenvolvimento adquirido.',
  Opex: 'Operacional: licenças, hospedagem, suporte e outros gastos recorrentes.',
})
export const BEHAVIOR_LABELS: Record<ExpenseBehavior, string> = localized({ Fixed: 'Fixo', Variable: 'Variável' })
export const BEHAVIOR_HINTS: Record<ExpenseBehavior, string> = localized({
  Fixed: 'Valor único, que não muda com o uso.',
  Variable: 'Valor unitário × quantidade (muda com o volume).',
})
export const STATUS_LABELS: Record<ExpenseStatus, string> = localized({ Planned: 'Previsto', Incurred: 'Realizado' })

export interface ExpenseInput {
  name: string
  nature: ExpenseNature
  behavior: ExpenseBehavior
  /** Valor total (fixo) ou de uma unidade (variável). */
  unitValue: number
  quantity: number
  unit: string
  /** AAAA-MM-DD */
  date: string
  status: ExpenseStatus
  notes: string
  /** Só custos variáveis podem ser recorrentes. */
  isRecurring: boolean
  recurrence: ExpenseRecurrence | null
}

export interface Expense extends ExpenseInput {
  id: string
  /** Valor de uma ocorrência. */
  total: number
  createdAt: string
  /** Custo mensal equivalente (0 se não for recorrente). */
  monthlyEquivalent: number
}

export interface ExpenseSummary {
  total: number
  capex: number
  opex: number
  fixed: number
  variable: number
  incurred: number
  planned: number
  count: number
  /** Custo mensal equivalente dos custos recorrentes e quantos são. */
  recurringMonthly: number
  recurringCount: number
}

export interface ExpensesData {
  items: Expense[]
  summary: ExpenseSummary
}

export const EMPTY_EXPENSES: ExpensesData = {
  items: [],
  summary: { total: 0, capex: 0, opex: 0, fixed: 0, variable: 0, incurred: 0, planned: 0, count: 0, recurringMonthly: 0, recurringCount: 0 },
}

export const MAX_EXPENSE_VALUE = 1_000_000_000
export const MAX_EXPENSE_QUANTITY = 1_000_000

export const expenseTotal = (unitValue: number, quantity: number, behavior: ExpenseBehavior = 'Variable'): number =>
  Math.round(unitValue * (behavior === 'Fixed' ? 1 : quantity) * 100) / 100

/** Valida e normaliza o custo antes de enviá-lo à API (fixo sempre tem quantidade 1 e nenhuma unidade). */
export function validateExpense(input: ExpenseInput): ExpenseInput {
  const name = (input.name ?? '').trim()
  if (!name) throw new DomainError(L('A descrição do custo é obrigatória.'))
  if (name.length > 150) throw new DomainError(L('A descrição deve ter no máximo 150 caracteres.'))
  if (!['Capex', 'Opex'].includes(input.nature)) throw new DomainError(L('Escolha o tipo do custo: Capex ou Opex.'))
  if (!['Fixed', 'Variable'].includes(input.behavior)) throw new DomainError(L('Escolha se o custo é fixo ou variável.'))
  const unitValue = Number(input.unitValue)
  if (!Number.isFinite(unitValue) || unitValue < 0 || unitValue > MAX_EXPENSE_VALUE) throw new DomainError(L('Informe um valor entre 0 e 1.000.000.000.'))
  const quantity = input.behavior === 'Fixed' ? 1 : Number(input.quantity)
  if (!Number.isFinite(quantity) || quantity <= 0 || quantity > MAX_EXPENSE_QUANTITY) throw new DomainError(L('A quantidade deve ser maior que 0 e no máximo 1.000.000.'))
  if (expenseTotal(unitValue, quantity) > MAX_EXPENSE_VALUE) throw new DomainError(L('O valor total do custo ultrapassa 1.000.000.000.'))
  if (!/^\d{4}-\d{2}-\d{2}$/.test(input.date ?? '')) throw new DomainError(L('Informe a data do custo.'))
  const unit = input.behavior === 'Fixed' ? '' : (input.unit ?? '').trim()
  if (unit.length > 30) throw new DomainError(L('A unidade deve ter no máximo 30 caracteres.'))
  const notes = (input.notes ?? '').trim()
  if (notes.length > 500) throw new DomainError(L('As observações devem ter no máximo 500 caracteres.'))
  const isRecurring = input.behavior === 'Variable' && !!input.isRecurring
  if (isRecurring && !RECURRENCES.includes(input.recurrence as ExpenseRecurrence)) throw new DomainError(L('Informe a recorrência do custo: semanal, mensal, trimestral, semestral ou anual.'))
  return {
    name, nature: input.nature, behavior: input.behavior, unitValue: Math.round(unitValue * 100) / 100, quantity, unit, date: input.date, status: input.status, notes,
    isRecurring, recurrence: isRecurring ? input.recurrence : null,
  }
}

export interface ExpenseFilter {
  search: string
  nature: ExpenseNature | 'all'
  behavior: ExpenseBehavior | 'all'
  status: ExpenseStatus | 'all'
  recurrence: 'all' | 'recurring' | 'once'
}

export const NO_FILTER: ExpenseFilter = { search: '', nature: 'all', behavior: 'all', status: 'all', recurrence: 'all' }

const fold = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()

export function filterExpenses(items: Expense[], f: ExpenseFilter): Expense[] {
  const q = fold(f.search.trim())
  return items.filter((e) =>
    (f.nature === 'all' || e.nature === f.nature) &&
    (f.behavior === 'all' || e.behavior === f.behavior) &&
    (f.status === 'all' || e.status === f.status) &&
    (f.recurrence === 'all' || (f.recurrence === 'recurring') === e.isRecurring) &&
    (!q || fold(`${e.name} ${e.notes} ${e.unit}`).includes(q)))
}

/** Soma dos itens exibidos (para o total do filtro). */
export const sumExpenses = (items: Expense[]) => Math.round(items.reduce((s, e) => s + e.total, 0) * 100) / 100

/** Participação (0–100) de `part` no `whole`. */
export const share = (part: number, whole: number) => (whole > 0 ? (part / whole) * 100 : 0)
