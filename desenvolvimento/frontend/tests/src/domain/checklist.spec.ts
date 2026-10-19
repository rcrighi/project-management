import { describe, expect, it } from 'vitest'
import { checklistProgress, elapsedLabel, stampLabel, validateChecklistInput, type ChecklistItem } from '@/domain/checklists/Checklist'

const item = (over: Partial<ChecklistItem> = {}): ChecklistItem => ({
  id: 'i', taskId: 't', title: 'Passo', status: 'Todo', position: 0, createdAt: '2026-10-19T12:00:00Z', createdBy: 'ana', startedAt: null, completedAt: null, ...over,
})

describe('checklist', () => {
  it('calcula o andamento por estado', () => {
    expect(checklistProgress([])).toEqual({ total: 0, done: 0, doing: 0, todo: 0, percent: 0 })
    const p = checklistProgress([item({ status: 'Done' }), item({ status: 'Doing' }), item(), item({ status: 'Done' })])
    expect(p).toEqual({ total: 4, done: 2, doing: 1, todo: 1, percent: 50 })
  })

  it('descreve o tempo entre início e conclusão', () => {
    const at = (start: string, end: string | null) => elapsedLabel({ startedAt: start, completedAt: end })
    expect(at('2026-10-19T10:00:00Z', null)).toBeNull()
    expect(at('2026-10-19T10:00:00Z', '2026-10-19T10:00:20Z')).toBe('menos de 1 min')
    expect(at('2026-10-19T10:00:00Z', '2026-10-19T10:35:00Z')).toBe('35 min')
    expect(at('2026-10-19T10:00:00Z', '2026-10-19T12:10:00Z')).toBe('2 h 10 min')
    expect(at('2026-10-19T10:00:00Z', '2026-10-19T13:00:00Z')).toBe('3 h')
    expect(at('2026-10-19T10:00:00Z', '2026-10-22T14:00:00Z')).toBe('3 d 4 h')
  })

  it('formata a data/hora, com o ano só quando não é o corrente', () => {
    const now = new Date(2026, 9, 19)
    expect(stampLabel(new Date(2026, 9, 5, 9, 7).toISOString(), now)).toBe('05/10 09:07')
    expect(stampLabel(new Date(2025, 11, 31, 23, 59).toISOString(), now)).toBe('31/12/2025 23:59')
  })

  it('valida o título', () => {
    expect(validateChecklistInput({ title: '  Passo  ', status: 'Todo' }).title).toBe('Passo')
    expect(() => validateChecklistInput({ title: '   ', status: 'Todo' })).toThrow('Informe o título')
    expect(() => validateChecklistInput({ title: 'x'.repeat(201), status: 'Todo' })).toThrow('no máximo 200')
  })
})
