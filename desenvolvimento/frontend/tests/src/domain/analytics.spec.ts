import { describe, expect, it } from 'vitest'
import {
  analyze, actualPercent, buildActualSeries, buildPlannedCurve, plannedPercent, plannedPercentOfTask, THRESHOLDS,
} from '@/domain/insights/ProjectAnalytics'
import type { BoardColumnDef, Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import { addWorkdays, dateRange, workdaysBetween } from '@/domain/schedules/dates'

// Hoje: quarta-feira 21/10/2026.
const TODAY = '2026-10-21'

const COLUMNS: BoardColumnDef[] = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
  { id: 'ca', name: 'Active', color: '#007acc', category: 'Active', wipLimit: null, position: 1 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed', wipLimit: null, position: 2 },
]

let n = 0
const task = (over: Partial<ScheduleTask> & { start: string; finish: string }): ScheduleTask => {
  n++
  return {
    id: `t${n}`, rowNumber: n, wbs: String(n), level: 1, name: `Tarefa ${n}`, durationDays: workdaysBetween(over.start, over.finish),
    percentComplete: 0, resourceNames: '', notes: '', isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], ...over,
  }
}
const summary = (name: string): ScheduleTask => task({ name, level: 0, isSummary: true, start: '2026-10-12', finish: '2026-10-30' })
const schedule = (tasks: ScheduleTask[]): Schedule => ({ projectId: 'p', projectName: 'P', start: null, finish: null, percentComplete: 0, tasks, columns: COLUMNS })

/** Cenário misto: uma fase com tarefas em todas as situações e uma tarefa solta. */
function scenario() {
  n = 0
  const phase = summary('Fase A')                                                                                             // 1
  const done = task({ name: 'Levantar', start: '2026-10-12', finish: '2026-10-16', percentComplete: 100, resourceNames: 'Ana' }) // 2
  const ok = task({ name: 'Modelar', start: '2026-10-19', finish: '2026-10-23', percentComplete: 40, resourceNames: 'Ana' })     // 3
  const notStarted = task({ name: 'API', start: '2026-10-19', finish: '2026-10-21', resourceNames: 'Bruno' })                  // 4
  const late = task({ name: 'Atrasada', start: '2026-10-14', finish: '2026-10-16', percentComplete: 50, resourceNames: 'Bruno' }) // 5
  const blocked = task({ name: 'Bloqueada', start: '2026-10-22', finish: '2026-10-23', predecessors: [{ taskId: late.id, rowNumber: late.rowNumber, type: 'FS', lagDays: 0 }] }) // 6
  const future = task({ name: 'Futura', start: '2026-10-26', finish: '2026-10-30', resourceNames: 'Carla' })                  // 7
  const milestone = task({ name: 'Entrega', start: '2026-10-30', finish: '2026-10-30', durationDays: 0, isMilestone: true })    // 8
  const loose = task({ name: 'Solta', level: 0, start: '2026-10-19', finish: '2026-10-21', percentComplete: 100 })             // 9
  return { phase, done, ok, notStarted, late, blocked, future, milestone, loose, all: [phase, done, ok, notStarted, late, blocked, future, milestone, loose] }
}

describe('datas úteis', () => {
  it('conta e soma dias úteis', () => {
    expect(workdaysBetween('2026-10-19', '2026-10-25')).toBe(5)
    expect(workdaysBetween('2026-10-25', '2026-10-19')).toBe(0)
    expect(addWorkdays('2026-10-23', 1)).toBe('2026-10-26')
    expect(addWorkdays('2026-10-24', 0)).toBe('2026-10-26')
    expect(dateRange('2026-10-30', '2026-11-02')).toEqual(['2026-10-30', '2026-10-31', '2026-11-01', '2026-11-02'])
  })
})

describe('% planejado da tarefa (no início do dia)', () => {
  const t = task({ start: '2026-10-19', finish: '2026-10-23' }) // seg–sex, 5 dias

  it('cresce um dia útil por vez', () => {
    expect(plannedPercentOfTask(t, '2026-10-19')).toBe(0)
    expect(plannedPercentOfTask(t, '2026-10-20')).toBe(20)
    expect(plannedPercentOfTask(t, '2026-10-21')).toBe(40)
    expect(plannedPercentOfTask(t, '2026-10-23')).toBe(80)
    expect(plannedPercentOfTask(t, '2026-10-24')).toBe(100)
  })
  it('não conta fins de semana e marcos viram 100 depois do dia', () => {
    const long = task({ start: '2026-10-22', finish: '2026-10-27' }) // qui sex seg ter = 4 dias
    expect(plannedPercentOfTask(long, '2026-10-26')).toBe(50)
    const ms = task({ start: '2026-10-21', finish: '2026-10-21', durationDays: 0, isMilestone: true })
    expect([plannedPercentOfTask(ms, '2026-10-21'), plannedPercentOfTask(ms, '2026-10-22')]).toEqual([0, 100])
  })
})

describe('classificação das tarefas', () => {
  const s = scenario()
  const a = analyze(schedule(s.all), [], TODAY)
  const health = (t: ScheduleTask) => a.insights.find((i) => i.task.id === t.id)!

  it('concluída, no prazo, não iniciada (futura), em risco e atrasada', () => {
    expect(health(s.done).health).toBe('done')
    expect(health(s.ok).health).toBe('onTrack')
    expect(health(s.future).health).toBe('notStarted')
    expect(health(s.milestone).health).toBe('notStarted')
    expect(health(s.late).health).toBe('overdue')
    expect(health(s.notStarted).health).toBe('risk')
    expect(health(s.blocked).health).toBe('risk')
    expect(health(s.loose).health).toBe('done')
  })

  it('explica o motivo e calcula os dias de atraso', () => {
    expect(health(s.late).daysLate).toBe(5)
    expect(health(s.late).reasons[0]).toContain('16/10/2026')
    expect(health(s.notStarted).reasons[0]).toContain('Não iniciada')
    expect(health(s.blocked).reasons[0]).toContain('Depende de #5 "Atrasada"')
  })

  it('identifica fase, responsável e coluna do card', () => {
    expect(health(s.ok).parentName).toBe('Fase A')
    expect(health(s.loose).parentName).toBeNull()
    expect(health(s.done).assignees).toEqual(['Ana'])
    expect(health(s.ok).columnName).toBe('New')
  })

  it('resumos não entram na classificação', () => {
    expect(a.insights).toHaveLength(8)
    expect(a.counts).toMatchObject({ total: 8, done: 2, onTrack: 1, risk: 2, overdue: 1, notStarted: 2, inProgress: 3 })
  })

  it('lista as atrasadas e as em risco', () => {
    expect(a.overdue.map((i) => i.task.name)).toEqual(['Atrasada'])
    expect(a.atRisk.map((i) => i.task.name).sort()).toEqual(['API', 'Bloqueada'])
  })

  it('detecta ritmo abaixo do planejado e prazo próximo', () => {
    n = 0
    const slow = task({ name: 'Lenta', start: '2026-10-19', finish: '2026-10-23', percentComplete: 10 })    // esperado 40%, real 10% (gap 30)
    const near = task({ name: 'Perto', start: '2026-10-19', finish: '2026-10-22', percentComplete: 30 })    // termina amanhã com 30% (esperado 50%)
    const fine = task({ name: 'Ok', start: '2026-10-19', finish: '2026-10-30', percentComplete: 20 })       // esperado 25%, real 20%, longe do prazo
    const r = analyze(schedule([slow, near, fine]), [], TODAY)
    const by = (name: string) => r.insights.find((i) => i.task.name === name)!
    expect(by('Lenta').health).toBe('risk')
    expect(by('Lenta').reasons[0]).toContain('Ritmo abaixo do planejado: 40% esperado, 10% realizado')
    expect(by('Perto').reasons.some((x) => x.includes('Prazo próximo (22/10/2026) com só 30% concluído'))).toBe(true)
    expect(by('Perto').health).toBe('risk')
    expect(by('Ok').health).toBe('onTrack')
    expect(THRESHOLDS.taskBehind).toBe(25)
  })

  it('próximas entregas: só em aberto, dentro de 14 dias, na ordem do prazo', () => {
    expect(a.upcoming.map((i) => i.task.name)).toEqual(['API', 'Modelar', 'Bloqueada', 'Futura', 'Entrega'])
  })
})

describe('saúde do projeto', () => {
  const t = (over: Partial<ScheduleTask>) => task({ start: '2026-10-19', finish: '2026-10-23', ...over })
  const health = (tasks: ScheduleTask[], today = TODAY) => analyze(schedule(tasks), [], today).health

  it('vazio, concluído e saudável', () => {
    expect(health([])).toBe('empty')
    n = 0
    expect(health([t({ percentComplete: 100 })])).toBe('done')
    n = 0
    expect(health([t({ percentComplete: 40 })])).toBe('healthy')       // exatamente no plano
    n = 0
    expect(health([t({ percentComplete: 70 })])).toBe('healthy')       // à frente
  })
  it('atenção: pequeno desvio ou tarefa atrasada/em risco isolada', () => {
    n = 0
    expect(health([t({ percentComplete: 33 })])).toBe('attention')     // 7 pontos atrás
  })
  it('em risco: desvio grande ou várias tarefas atrasadas', () => {
    n = 0
    expect(health([t({ percentComplete: 15 })])).toBe('risk')          // 25 pontos atrás
    n = 0
    const many = [1, 2, 3].map(() => task({ start: '2026-10-12', finish: '2026-10-14', percentComplete: 90 }))
    expect(health([...many, t({ percentComplete: 100 })])).toBe('risk')
  })
  it('atrasado: o prazo final do projeto já passou', () => {
    n = 0
    expect(health([t({ percentComplete: 90 })], '2026-10-26')).toBe('late')
  })
  it('mensagem em português descreve a situação', () => {
    n = 0
    const a = analyze(schedule([t({ percentComplete: 15 })]), [], TODAY)
    expect(a.message).toContain('25 pontos abaixo do planejado')
    expect(analyze(schedule([]), [], TODAY).message).toContain('Ainda não há tarefas')
  })
})

describe('indicadores gerais', () => {
  const s = scenario()
  const a = analyze(schedule(s.all), [], TODAY)

  it('% planejado e real são ponderados pela duração, só com tarefas-folha', () => {
    expect(actualPercent(s.all)).toBeCloseTo(a.actualPercent)
    expect(plannedPercent(s.all, TODAY)).toBeCloseTo(a.plannedPercent)
    expect(a.gap).toBeCloseTo(a.plannedPercent - a.actualPercent)
    expect(a.spi).toBe(Math.round((a.actualPercent / a.plannedPercent) * 100) / 100)
  })
  it('início, término e prazos', () => {
    expect([a.start, a.finish]).toEqual(['2026-10-12', '2026-10-30'])
    expect(a.daysToFinish).toBe(9)
    expect(a.workdaysToFinish).toBe(8) // hoje (qua 21) até sex 30, inclusive
  })
  it('previsão no ritmo atual: com avanço projeta; sem avanço mantém o plano', () => {
    n = 0
    const behind = analyze(schedule([task({ start: '2026-10-12', finish: '2026-10-23', percentComplete: 30 })]), [], TODAY)
    expect(behind.forecast.finish! > '2026-10-23').toBe(true)
    expect(behind.forecast.delayWorkdays).toBeGreaterThan(0)

    n = 0
    const ahead = analyze(schedule([task({ start: '2026-10-12', finish: '2026-10-30', percentComplete: 90 })]), [], TODAY)
    expect(ahead.forecast.finish! < '2026-10-30').toBe(true)
    expect(ahead.forecast.delayWorkdays).toBeLessThan(0)

    n = 0
    const none = analyze(schedule([task({ start: '2026-10-12', finish: '2026-10-30', percentComplete: 0 })]), [], TODAY)
    expect(none.forecast).toEqual({ finish: '2026-10-30', delayWorkdays: 0 })
  })
})

describe('distribuições', () => {
  const s = scenario()
  const a = analyze(schedule(s.all), [], TODAY)

  it('por responsável, com "Sem responsável" no fim', () => {
    expect(a.byAssignee.map((r) => r.name)).toEqual(['Ana', 'Bruno', 'Carla', 'Sem responsável'])
    const bruno = a.byAssignee.find((r) => r.name === 'Bruno')!
    expect(bruno).toMatchObject({ total: 2, risk: 1, overdue: 1 })
    expect(a.byAssignee.find((r) => r.name === 'Sem responsável')!.total).toBe(3)
  })
  it('por fase: uma linha por resumo de nível 0 e "Sem fase" para tarefas soltas', () => {
    expect(a.byPhase.map((p) => p.name)).toEqual(['Fase A', 'Sem fase'])
    const fase = a.byPhase[0]
    expect(fase).toMatchObject({ total: 7, overdue: 1, risk: 2 })
    expect(a.byPhase[1]).toMatchObject({ total: 1, actual: 100 })
  })
  it('por coluna do board', () => {
    expect(a.byColumn.map((c) => [c.column.name, c.count])).toEqual([['New', 8], ['Active', 0], ['Closed', 0]])
  })
  it('sem fases, as tarefas aparecem num grupo único', () => {
    n = 0
    const r = analyze(schedule([task({ level: 0, start: '2026-10-19', finish: '2026-10-23' })]), [], TODAY)
    expect(r.byPhase.map((p) => p.name)).toEqual(['Tarefas'])
  })
})

describe('séries de evolução', () => {
  it('curva planejada: de 0% no início a 100% no dia seguinte ao término', () => {
    n = 0
    const tasks = [task({ start: '2026-10-19', finish: '2026-10-23' })]
    const curve = buildPlannedCurve(tasks, '2026-10-19', '2026-10-23')
    expect(curve[0]).toEqual({ date: '2026-10-19', value: 0 })
    expect(curve.find((p) => p.date === '2026-10-21')!.value).toBe(40)
    expect(curve[curve.length - 1]).toEqual({ date: '2026-10-24', value: 100 })
    expect(curve.map((p) => p.value)).toEqual([...curve.map((p) => p.value)].sort((x, y) => x - y)) // nunca decresce
  })
  it('série real: histórico anterior a hoje + valor atual de hoje', () => {
    const history = [
      { date: '2026-10-19', percentComplete: 10, totalTasks: 5, doneTasks: 0 },
      { date: '2026-10-20', percentComplete: 25, totalTasks: 5, doneTasks: 1 },
      { date: '2026-10-21', percentComplete: 30, totalTasks: 5, doneTasks: 1 }, // hoje: substituído pelo valor calculado
    ]
    expect(buildActualSeries(history, TODAY, 32.46)).toEqual([
      { date: '2026-10-19', value: 10 }, { date: '2026-10-20', value: 25 }, { date: '2026-10-21', value: 32.5 },
    ])
    expect(buildActualSeries([], TODAY, 0)).toEqual([{ date: TODAY, value: 0 }])
  })
  it('analyze devolve as séries quando há tarefas e vazias quando não há', () => {
    const s = scenario()
    const a = analyze(schedule(s.all), [], TODAY)
    expect(a.plannedCurve.length).toBeGreaterThan(10)
    expect(a.actualSeries.at(-1)!.date).toBe(TODAY)
    const empty = analyze(schedule([]), [], TODAY)
    expect([empty.plannedCurve, empty.actualSeries]).toEqual([[], []])
  })
})
