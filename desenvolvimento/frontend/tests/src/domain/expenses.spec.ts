import { describe, expect, it } from 'vitest'
import { NO_FILTER, expenseTotal, filterExpenses, monthlyEquivalent, share, sumExpenses, validateExpense, type Expense, type ExpenseInput } from '@/domain/expenses/Expense'
import { DomainError } from '@/domain/shared/DomainError'

const input = (over: Partial<ExpenseInput> = {}): ExpenseInput => ({
  name: ' Servidor ', nature: 'Capex', behavior: 'Fixed', unitValue: 1000, quantity: 5, unit: 'un', date: '2026-10-19', status: 'Planned', notes: ' obs ', isRecurring: false, recurrence: null, ...over,
})
const exp = (id: string, over: Partial<Expense> = {}): Expense => ({ ...input(), id, total: 1000, createdAt: '', monthlyEquivalent: 0, name: `Custo ${id}`, ...over } as Expense)

describe('validateExpense', () => {
  it('custo fixo: quantidade 1, sem unidade, textos aparados', () => {
    expect(validateExpense(input())).toEqual({ name: 'Servidor', nature: 'Capex', behavior: 'Fixed', unitValue: 1000, quantity: 1, unit: '', date: '2026-10-19', status: 'Planned', notes: 'obs', isRecurring: false, recurrence: null })
  })
  it('custo variável mantém quantidade e unidade', () => {
    expect(validateExpense(input({ behavior: 'Variable', quantity: 2.5, unit: ' licenças ' }))).toMatchObject({ quantity: 2.5, unit: 'licenças' })
  })
  it.each([
    [{ name: ' ' }, 'A descrição do custo é obrigatória.'],
    [{ unitValue: -1 }, 'Informe um valor entre 0 e 1.000.000.000.'],
    [{ unitValue: NaN }, 'Informe um valor entre 0 e 1.000.000.000.'],
    [{ behavior: 'Variable' as const, quantity: 0 }, 'A quantidade deve ser maior que 0'],
    [{ behavior: 'Variable' as const, unitValue: 900_000_000, quantity: 5 }, 'ultrapassa'],
    [{ date: '' }, 'Informe a data do custo.'],
    [{ nature: 'X' as never }, 'Capex ou Opex'],
    [{ notes: 'x'.repeat(501) }, 'no máximo 500'],
  ])('rejeita %j', (over, msg) => {
    expect(() => validateExpense(input(over))).toThrow(DomainError)
    expect(() => validateExpense(input(over))).toThrow(msg)
  })
})

describe('recorrência', () => {
  const rec = (over: Partial<ExpenseInput> = {}) => input({ behavior: 'Variable', quantity: 2, isRecurring: true, recurrence: 'Monthly', ...over })

  it('custo variável recorrente mantém a frequência', () => {
    expect(validateExpense(rec({ recurrence: 'Quarterly' }))).toMatchObject({ isRecurring: true, recurrence: 'Quarterly' })
  })
  it('recorrente exige a frequência', () => {
    expect(() => validateExpense(rec({ recurrence: null }))).toThrow('Informe a recorrência do custo')
  })
  it('custo fixo nunca é recorrente e desmarcar limpa a frequência', () => {
    expect(validateExpense(input({ behavior: 'Fixed', isRecurring: true, recurrence: 'Monthly' }))).toMatchObject({ isRecurring: false, recurrence: null })
    expect(validateExpense(rec({ isRecurring: false }))).toMatchObject({ isRecurring: false, recurrence: null })
  })
  it('converte cada frequência em custo mensal equivalente', () => {
    expect(monthlyEquivalent(100, 'Weekly')).toBe(433.33)
    expect(monthlyEquivalent(100, 'Monthly')).toBe(100)
    expect(monthlyEquivalent(1200, 'Quarterly')).toBe(400)
    expect(monthlyEquivalent(1200, 'Semiannual')).toBe(200)
    expect(monthlyEquivalent(1200, 'Annual')).toBe(100)
    expect(monthlyEquivalent(1200, null)).toBe(0)
  })
  it('filtra recorrentes e únicos', () => {
    const items = [exp('1', { isRecurring: true, recurrence: 'Monthly' }), exp('2')]
    expect(filterExpenses(items, { ...NO_FILTER, recurrence: 'recurring' }).map((e) => e.id)).toEqual(['1'])
    expect(filterExpenses(items, { ...NO_FILTER, recurrence: 'once' }).map((e) => e.id)).toEqual(['2'])
  })
})

describe('totais e filtros', () => {
  it('total = valor × quantidade (fixo ignora a quantidade)', () => {
    expect(expenseTotal(150.5, 10)).toBe(1505)
    expect(expenseTotal(3000, 7, 'Fixed')).toBe(3000)
  })
  const items = [
    exp('1', { name: 'Hardware', nature: 'Capex', behavior: 'Fixed', status: 'Incurred', total: 5000 }),
    exp('2', { name: 'Licenças do Banco', nature: 'Opex', behavior: 'Variable', status: 'Planned', total: 1500, unit: 'licenças' }),
    exp('3', { name: 'Hospedagem', nature: 'Opex', behavior: 'Fixed', status: 'Planned', total: 300, notes: 'Nuvem mensal' }),
  ]
  it('filtra por tipo, comportamento, situação e busca (sem acento nem maiúsculas)', () => {
    expect(filterExpenses(items, { ...NO_FILTER, nature: 'Opex' }).map((e) => e.id)).toEqual(['2', '3'])
    expect(filterExpenses(items, { ...NO_FILTER, behavior: 'Variable' }).map((e) => e.id)).toEqual(['2'])
    expect(filterExpenses(items, { ...NO_FILTER, status: 'Incurred' }).map((e) => e.id)).toEqual(['1'])
    expect(filterExpenses(items, { ...NO_FILTER, search: 'LICENCAS' }).map((e) => e.id)).toEqual(['2'])
    expect(filterExpenses(items, { ...NO_FILTER, search: 'nuvem' }).map((e) => e.id)).toEqual(['3'])
  })
  it('soma os itens e calcula participação', () => {
    expect(sumExpenses(items)).toBe(6800)
    expect(share(1700, 6800)).toBe(25)
    expect(share(1, 0)).toBe(0)
  })
})
