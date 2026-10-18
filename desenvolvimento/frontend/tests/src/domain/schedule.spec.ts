import { describe, expect, it } from 'vitest'
import { addDays, dayOfWeek, diffDays, formatBR, isWeekend, mondayOf, monthStart, todayISO } from '@/domain/schedules/dates'
import { barGeometry, buildTimeline, dependencyPath, ROW_HEIGHT, todayX } from '@/domain/schedules/GanttLayout'
import type { Dependency, ScheduleTask } from '@/domain/schedules/Schedule'
import { formatDuration, formatPredecessors, parseDuration, parsePredecessors, validatePercent, validateTaskName, visibleTasks } from '@/domain/schedules/ScheduleRules'
import { DomainError } from '@/domain/shared/DomainError'

const task = (over: Partial<ScheduleTask> & { rowNumber: number }): ScheduleTask => ({
  id: `t${over.rowNumber}`, wbs: String(over.rowNumber), level: 0, name: `T${over.rowNumber}`, durationDays: 1,
  start: '2026-10-19', finish: '2026-10-19', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, predecessors: [], ...over,
})

describe('dates', () => {
  it('opera em UTC sem deslocamento de fuso', () => {
    expect(addDays('2026-10-31', 1)).toBe('2026-11-01')
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28')
    expect(diffDays('2026-10-26', '2026-10-19')).toBe(7)
    expect(dayOfWeek('2026-10-19')).toBe(1)
    expect(isWeekend('2026-10-24')).toBe(true)
    expect(mondayOf('2026-10-24')).toBe('2026-10-19')
    expect(monthStart('2026-10-24')).toBe('2026-10-01')
    expect(formatBR('2026-10-19')).toBe('19/10/2026')
    expect(formatBR(null)).toBe('')
    expect(todayISO(new Date(2026, 9, 19, 23, 30))).toBe('2026-10-19')
  })
})

describe('parseDuration / formatDuration', () => {
  it.each([['5', 5], ['5d', 5], [' 12 dias ', 12], ['0', 0], ['1 dia', 1]])('aceita "%s"', (text, n) => {
    expect(parseDuration(text)).toBe(n)
  })
  it.each(['', 'abc', '-1', '1.5', '99999'])('rejeita "%s"', (text) => {
    expect(() => parseDuration(text)).toThrow(DomainError)
  })
  it('formata no singular/plural', () => {
    expect([formatDuration(0), formatDuration(1), formatDuration(8)]).toEqual(['0 dia', '1 dia', '8 dias'])
  })
})

describe('predecessoras', () => {
  const tasks = [task({ rowNumber: 1 }), task({ rowNumber: 2 }), task({ rowNumber: 3 })]

  it('interpreta tipo e defasagem', () => {
    expect(parsePredecessors('1; 2SS+2d, 3ff-1', tasks, 'tX')).toEqual([
      { taskId: 't1', type: 'FS', lagDays: 0 },
      { taskId: 't2', type: 'SS', lagDays: 2 },
      { taskId: 't3', type: 'FF', lagDays: -1 },
    ])
    expect(parsePredecessors('', tasks, 'tX')).toEqual([])
  })
  it('rejeita formato inválido, linha inexistente, a própria tarefa e repetições', () => {
    expect(() => parsePredecessors('abc', tasks, 'tX')).toThrow('Predecessora inválida')
    expect(() => parsePredecessors('9', tasks, 'tX')).toThrow('A tarefa 9 não existe.')
    expect(() => parsePredecessors('2', tasks, 't2')).toThrow('de si mesma')
    expect(() => parsePredecessors('1; 1SS', tasks, 'tX')).toThrow('repetida')
    expect(() => parsePredecessors('1+999d', tasks, 'tX')).toThrow('defasagem')
  })
  it('formata de volta omitindo FS e defasagem zero', () => {
    const deps: Dependency[] = [
      { taskId: 'a', rowNumber: 2, type: 'FS', lagDays: 0 },
      { taskId: 'b', rowNumber: 3, type: 'SS', lagDays: 1 },
      { taskId: 'c', rowNumber: 4, type: 'FF', lagDays: -2 },
      { taskId: 'd', rowNumber: 5, type: 'FS', lagDays: 3 },
    ]
    expect(formatPredecessors(deps)).toBe('2; 3SS+1d; 4FF-2d; 5+3d')
  })
})

describe('validações', () => {
  it('percentual e nome', () => {
    expect(validatePercent(50)).toBe(50)
    expect(() => validatePercent(101)).toThrow()
    expect(() => validatePercent(1.5)).toThrow()
    expect(validateTaskName(' A ')).toBe('A')
    expect(() => validateTaskName(' ')).toThrow('obrigatório')
    expect(() => validateTaskName('x'.repeat(201))).toThrow('200')
  })
})

describe('visibleTasks', () => {
  const list = [
    task({ rowNumber: 1, isSummary: true }),
    task({ rowNumber: 2, level: 1, isSummary: true }),
    task({ rowNumber: 3, level: 2 }),
    task({ rowNumber: 4, level: 1 }),
    task({ rowNumber: 5 }),
  ]
  it('oculta as subtarefas de resumos recolhidos', () => {
    expect(visibleTasks(list, new Set()).map((t) => t.rowNumber)).toEqual([1, 2, 3, 4, 5])
    expect(visibleTasks(list, new Set(['t2'])).map((t) => t.rowNumber)).toEqual([1, 2, 4, 5])
    expect(visibleTasks(list, new Set(['t1'])).map((t) => t.rowNumber)).toEqual([1, 5])
  })
})

describe('GanttLayout', () => {
  const tasks = [task({ rowNumber: 1, start: '2026-10-19', finish: '2026-10-23', percentComplete: 40 })]

  it('timeline por dia: começa numa segunda e marca fins de semana', () => {
    const tl = buildTimeline(tasks, 'day', '2026-10-19')
    expect(tl.start).toBe('2026-10-12')
    expect(tl.pixelsPerDay).toBe(32)
    expect(tl.width).toBe((diffDays(tl.end, tl.start) + 1) * 32)
    expect(tl.weekends.length).toBeGreaterThan(0)
    expect(tl.top[0].label).toBe('Outubro de 2026')
    expect(tl.bottom[0].label).toBe('S 12')
  })
  it('timeline por semana e por mês', () => {
    const week = buildTimeline(tasks, 'week', '2026-10-19')
    expect(week.bottom[0].label).toBe('12/10')
    expect(week.bottom[0].width).toBe(7 * week.pixelsPerDay)
    const month = buildTimeline(tasks, 'month', '2026-10-19')
    expect(month.start).toBe('2026-09-01')
    expect(month.bottom[0].label).toBe('set')
    expect(month.top[0].label).toBe('2026')
  })
  it('sem tarefas usa a data de hoje', () => {
    const tl = buildTimeline([], 'day', '2026-10-19')
    expect(tl.start <= '2026-10-19' && tl.end >= '2026-10-19').toBe(true)
  })
  it('geometria da barra e progresso', () => {
    const tl = buildTimeline(tasks, 'day', '2026-10-19')
    const g = barGeometry(tasks[0], 2, tl)
    expect(g.x).toBe(7 * 32)
    expect(g.width).toBe(5 * 32)
    expect(g.y).toBe(2 * ROW_HEIGHT)
    expect(g.progressWidth).toBe(64)
    expect(todayX(tl, '2026-10-19')).toBe(7 * 32 + 16)
  })
  it('caminho do vínculo FS liga o fim da predecessora ao início da sucessora', () => {
    const from = { x: 100, width: 64, y: 0, progressWidth: 0 }
    const to = { x: 200, width: 64, y: ROW_HEIGHT, progressWidth: 0 }
    expect(dependencyPath('FS', from, false, to, false)).toBe(`M164,18 H192 V${ROW_HEIGHT + 18} H200`)
    // sucessora começa antes do fim da predecessora: contorna pela linha de baixo
    expect(dependencyPath('FS', from, false, { ...to, x: 120 }, false)).toContain(`V${ROW_HEIGHT}`)
    expect(dependencyPath('SS', from, false, to, false).startsWith('M100,18')).toBe(true)
  })
})
