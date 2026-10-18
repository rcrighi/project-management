import { describe, expect, it } from 'vitest'
import { EMPTY_COST, financialSummary, formatCurrency, hasFinancialData, parseMoney, validateResource } from '@/domain/resources/Resource'
import { DomainError } from '@/domain/shared/DomainError'

describe('validateResource', () => {
  it('apara textos e arredonda o valor para centavos', () => {
    expect(validateResource({ name: ' Ana ', role: ' Dev ', hourlyRate: 10.456 })).toEqual({ name: 'Ana', role: 'Dev', hourlyRate: 10.46 })
  })
  it.each([
    [{ name: ' ', role: '', hourlyRate: 1 }, 'O nome do recurso é obrigatório.'],
    [{ name: 'A, B', role: '', hourlyRate: 1 }, 'O nome não pode conter vírgula ou ponto e vírgula.'],
    [{ name: 'Ana', role: '', hourlyRate: -1 }, 'Informe um valor por hora entre 0 e 1.000.000.'],
    [{ name: 'Ana', role: '', hourlyRate: NaN }, 'Informe um valor por hora entre 0 e 1.000.000.'],
  ])('rejeita %j', (input, msg) => {
    expect(() => validateResource(input)).toThrow(DomainError)
    expect(() => validateResource(input)).toThrow(msg)
  })
})

describe('dinheiro', () => {
  it.each([['120,50', 120.5], ['1.234,56', 1234.56], ['1234.5', 1234.5], ['R$ 80', 80]])('lê "%s"', (text, n) => {
    expect(parseMoney(text)).toBe(n)
  })
  it('formata em reais', () => {
    expect(formatCurrency(1234.5).replace(/\s/g, ' ')).toBe('R$ 1.234,50')
  })
})

describe('financialSummary', () => {
  const cost = { ...EMPTY_COST, totalCost: 40000, executedCost: 10000, plannedValue: 50000, returnValue: 100000 }

  it('compara planejado × estimado e calcula o ganho sobre o retorno', () => {
    const f = financialSummary(cost)
    expect(f.variance).toBe(10000)
    expect(f.budgetUsedPercent).toBe(80)
    expect(f.gain).toBe(60000)
    expect(f.roiPercent).toBe(150)
  })
  it('estouro do orçamento fica negativo', () => {
    expect(financialSummary({ ...cost, totalCost: 60000 }).variance).toBe(-10000)
  })
  it('sem planejado ou sem retorno os indicadores ficam nulos', () => {
    const f = financialSummary({ ...cost, plannedValue: 0, returnValue: 0 })
    expect(f.budgetUsedPercent).toBeNull()
    expect(f.gain).toBeNull()
    expect(f.roiPercent).toBeNull()
  })
  it('só mostra o financeiro quando há algum valor', () => {
    expect(hasFinancialData(EMPTY_COST)).toBe(false)
    expect(hasFinancialData({ ...EMPTY_COST, plannedValue: 1 })).toBe(true)
  })
})
