import { describe, expect, it } from 'vitest'
import { MAX_COLUMNS, toDraft, validateColumns, type ColumnDraft } from '@/domain/boards/BoardRules'
import { DomainError } from '@/domain/shared/DomainError'

const col = (name: string, category: ColumnDraft['category'], over: Partial<ColumnDraft> = {}): ColumnDraft => ({ id: null, name, color: '#112233', category, wipLimit: null, ...over })
const ok = () => [col('New', 'New'), col('Active', 'Active'), col('Closed', 'Closed')]

describe('validateColumns', () => {
  it('aceita a configuração mínima e apara nomes', () => {
    const cols = validateColumns([col(' Backlog ', 'New'), ...ok().slice(1)])
    expect(cols[0].name).toBe('Backlog')
  })
  it('exige nome, tamanho máximo e unicidade (sem diferenciar maiúsculas)', () => {
    expect(() => validateColumns([col(' ', 'New'), ...ok().slice(1)])).toThrow('obrigatório')
    expect(() => validateColumns([col('x'.repeat(31), 'New'), ...ok().slice(1)])).toThrow('no máximo 30')
    expect(() => validateColumns([col('A', 'New'), col('a', 'Active'), col('C', 'Closed')])).toThrow('Já existe uma coluna chamada "a"')
  })
  it('valida cor e limite WIP', () => {
    expect(() => validateColumns([col('N', 'New', { color: 'azul' }), ...ok().slice(1).map((c) => ({ ...c, name: c.name + '2' }))])).toThrow('Cor inválida')
    for (const wip of [0, 100, 1.5]) {
      expect(() => validateColumns([col('N', 'New', { wipLimit: wip }), col('A', 'Active'), col('C', 'Closed')])).toThrow('entre 1 e 99')
    }
    expect(validateColumns([col('N', 'New', { wipLimit: 5 }), col('A', 'Active'), col('C', 'Closed')])[0].wipLimit).toBe(5)
  })
  it('exige os estados Proposto, Em andamento e Concluído; Resolvido é opcional', () => {
    expect(() => validateColumns([col('A', 'Active'), col('C', 'Closed')])).toThrow('Proposto')
    expect(() => validateColumns([col('N', 'New'), col('C', 'Closed')])).toThrow('Em andamento')
    expect(() => validateColumns([col('N', 'New'), col('A', 'Active')])).toThrow('Concluído')
    expect(() => validateColumns([...ok(), col('R', 'Resolved')])).not.toThrow()
  })
  it('limita a quantidade de colunas', () => {
    const many = Array.from({ length: MAX_COLUMNS + 1 }, (_, i) => col(`C${i}`, i === 0 ? 'New' : i === 1 ? 'Active' : 'Closed'))
    expect(() => validateColumns(many)).toThrow(DomainError)
  })
  it('toDraft converte a coluna do servidor', () => {
    expect(toDraft({ id: '1', name: 'N', color: '#000000', category: 'New', wipLimit: 2, position: 0 })).toEqual({ id: '1', name: 'N', color: '#000000', category: 'New', wipLimit: 2 })
  })
})
