import { describe, expect, it } from 'vitest'
import {
  allAssignees, assigneesOf, buildCards, emptyFilters, filterCards, groupByColumn, initials, lastChildId, parentOptions,
} from '@/domain/boards/Board'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'

const COLS: BoardColumnDef[] = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
  { id: 'ca', name: 'Active', color: '#007acc', category: 'Active', wipLimit: null, position: 1 },
  { id: 'cr', name: 'Resolved', color: '#ff9d00', category: 'Resolved', wipLimit: null, position: 2 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed', wipLimit: null, position: 3 },
]

const t = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], ...over,
})

// 1 Fase A (resumo) ├ 2 Ana ├ 3 Subfase (resumo) └ 4 Bruno, Carla (Active) ; 5 Fase B (resumo) └ 6 marco ; 7 solta
const tasks = [
  t(1, { isSummary: true, name: 'Fase A' }),
  t(2, { level: 1, resourceNames: 'Ana Souza', status: 'Active', columnId: 'ca' }),
  t(3, { level: 1, isSummary: true, name: 'Subfase' }),
  t(4, { level: 2, resourceNames: 'Bruno Lima, Carla Dias', status: 'Closed', columnId: 'cc', percentComplete: 100 }),
  t(5, { isSummary: true, name: 'Fase B' }),
  t(6, { level: 1, isMilestone: true, durationDays: 0, name: 'Entrega' }),
  t(7, { name: 'Solta' }),
]

describe('helpers', () => {
  it('iniciais e responsáveis', () => {
    expect(initials('Ana Souza')).toBe('AS')
    expect(initials('Maria da Silva Santos')).toBe('MS')
    expect(initials('bruno')).toBe('BR')
    expect(initials('  ')).toBe('?')
    expect(assigneesOf('Ana; Bruno ,, Carla ')).toEqual(['Ana', 'Bruno', 'Carla'])
    expect(assigneesOf('')).toEqual([])
  })
})

describe('buildCards', () => {
  const cards = buildCards(tasks)
  it('só tarefas-folha e marcos viram cards', () => {
    expect(cards.map((c) => c.rowNumber)).toEqual([2, 4, 6, 7])
  })
  it('identifica o item pai imediato e todos os ancestrais', () => {
    const c4 = cards.find((c) => c.rowNumber === 4)!
    expect(c4.parentName).toBe('Subfase')
    expect(c4.ancestorIds).toEqual(['t1', 't3'])
    expect(cards.find((c) => c.rowNumber === 7)!.parentId).toBeNull()
    expect(cards.find((c) => c.rowNumber === 6)!.isMilestone).toBe(true)
  })
})

describe('filterCards', () => {
  const cards = buildCards(tasks)
  const ids = (f: Partial<ReturnType<typeof emptyFilters>>) => filterCards(cards, { ...emptyFilters(), ...f }).map((c) => c.rowNumber)

  it('sem filtros devolve tudo', () => expect(ids({})).toEqual([2, 4, 6, 7]))
  it('busca por título, #id, pai e responsável', () => {
    expect(ids({ search: 'solta' })).toEqual([7])
    expect(ids({ search: '#4' })).toEqual([4])
    expect(ids({ search: 'subfase' })).toEqual([4])
    expect(ids({ search: 'carla' })).toEqual([4])
  })
  it('filtra por item pai incluindo descendentes', () => {
    expect(ids({ parentId: 't1' })).toEqual([2, 4])
    expect(ids({ parentId: 't3' })).toEqual([4])
    expect(ids({ parentId: 't5' })).toEqual([6])
  })
  it('filtra por responsável e combina filtros', () => {
    expect(ids({ assignee: 'Ana Souza' })).toEqual([2])
    expect(ids({ parentId: 't1', assignee: 'Bruno Lima' })).toEqual([4])
    expect(ids({ parentId: 't5', assignee: 'Bruno Lima' })).toEqual([])
  })
})

describe('agrupamento e opções', () => {
  it('agrupa por coluna, na ordem do cronograma', () => {
    const g = groupByColumn(buildCards(tasks), COLS)
    expect(g.cn.map((c) => c.rowNumber)).toEqual([6, 7])
    expect(g.ca.map((c) => c.rowNumber)).toEqual([2])
    expect(g.cc.map((c) => c.rowNumber)).toEqual([4])
    expect(g.cr).toEqual([])
  })
  it('card com coluna inexistente ou nula cai na primeira coluna', () => {
    const g = groupByColumn(buildCards([t(1, { columnId: 'sumiu' }), t(2, { columnId: null })]), COLS)
    expect(g.cn.map((c) => c.rowNumber)).toEqual([1, 2])
  })
  it('lista responsáveis únicos em ordem alfabética', () => {
    expect(allAssignees(buildCards(tasks))).toEqual(['Ana Souza', 'Bruno Lima', 'Carla Dias'])
  })
  it('opções de item pai com o caminho completo', () => {
    expect(parentOptions(tasks)).toEqual([
      { id: 't1', label: 'Fase A' }, { id: 't3', label: 'Fase A / Subfase' }, { id: 't5', label: 'Fase B' },
    ])
  })
  it('último filho direto de um resumo', () => {
    expect(lastChildId(tasks, 't1')).toBe('t3')
    expect(lastChildId(tasks, 't5')).toBe('t6')
    expect(lastChildId(tasks, 'nope')).toBeNull()
  })
})
