import { describe, expect, it } from 'vitest'
import {
  buildExport, buildIcs, buildMsProjectXml, buildCsv, detectFormat, parseCsv, parseDateText, parseDurationText, parseIcs, parseImport, parseMsProjectXml, tableToTasks,
} from '@/domain/schedules/Interchange'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import { buildXlsx, readXlsx, unzip, zipStore } from '@/domain/schedules/Xlsx'

const task = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
  baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
})

const schedule = (): Schedule => ({
  projectId: 'p', projectName: 'Portal; do "Cliente"', start: '2026-10-19', finish: '2026-10-30', percentComplete: 10, columns: [], hasBaseline: false,
  tasks: [
    task(1, { name: 'Fase, 1', isSummary: true, durationDays: 7, finish: '2026-10-27', wbs: '1' }),
    task(2, { name: 'Levantar "requisitos"', level: 1, wbs: '1.1', resourceNames: 'Ana, Carlos', notes: 'Linha 1\nLinha 2', percentComplete: 50 }),
    task(3, { name: 'Aprovar', level: 1, wbs: '1.2', isMilestone: true, durationDays: 0, start: '2026-10-21', finish: '2026-10-21', predecessors: [{ taskId: 't2', rowNumber: 2, type: 'SS', lagDays: 1 }] }),
    task(4, { name: 'Entrega', wbs: '2', start: '2026-10-28', finish: '2026-10-30', durationDays: 3, predecessors: [{ taskId: 't3', rowNumber: 3, type: 'FS', lagDays: -2 }] }),
  ],
})

describe('parsers de valores', () => {
  it('lê datas em vários formatos', () => {
    expect(parseDateText('2026-10-19')).toBe('2026-10-19')
    expect(parseDateText('19/10/2026')).toBe('2026-10-19')
    expect(parseDateText('20261019T090000Z')).toBe('2026-10-19')
    expect(parseDateText('46314')).toBe('2026-10-19')
    expect(parseDateText('31/02/2026')).toBeNull()
    expect(parseDateText('')).toBeNull()
  })
  it('lê durações em dias, horas e semanas', () => {
    expect(parseDurationText('5')).toBe(5)
    expect(parseDurationText('5 dias')).toBe(5)
    expect(parseDurationText('40h')).toBe(5)
    expect(parseDurationText('2sem')).toBe(10)
    expect(parseDurationText('abc')).toBeNull()
  })
  it('detecta o formato e recusa .mpp e .xls com orientação', () => {
    expect(detectFormat('a.XML')).toBe('msproject')
    expect(detectFormat('a.ics')).toBe('ics')
    expect(() => detectFormat('plano.mpp')).toThrow(/XML do Project/)
    expect(() => detectFormat('plano.xls')).toThrow(/xlsx/)
    expect(() => detectFormat('plano.pdf')).toThrow(/não reconhecido/)
  })
})

describe('CSV', () => {
  it('exporta com BOM, ";" e aspas, e reimporta o mesmo cronograma', () => {
    const csv = buildCsv(schedule().tasks)
    expect(csv.startsWith('﻿ID;WBS;Nome da tarefa')).toBe(true)
    const { tasks, warnings } = tableToTasks(parseCsv(csv))
    expect(warnings).toEqual([])
    expect(tasks.map((t) => [t.name, t.level])).toEqual([['Fase, 1', 0], ['Levantar "requisitos"', 1], ['Aprovar', 1], ['Entrega', 0]])
    expect(tasks[1]).toMatchObject({ resourceNames: 'Ana, Carlos', notes: 'Linha 1\nLinha 2', percentComplete: 50, start: '2026-10-19', durationDays: 2 })
    expect(tasks[2]).toMatchObject({ isMilestone: true, durationDays: 0, predecessors: [{ row: 2, type: 'SS', lagDays: 1 }] })
    expect(tasks[3].predecessors).toEqual([{ row: 3, type: 'FS', lagDays: -2 }])
  })
  it('detecta vírgula e tabulação e aceita cabeçalhos em inglês', () => {
    const { tasks } = tableToTasks(parseCsv('Task Name,Duration,Start\nA,3 days,10/11/2026\nB,1,\n'))
    expect(tasks.map((t) => [t.name, t.durationDays, t.start])).toEqual([['A', 3, '2026-11-10'], ['B', 1, null]])
    expect(tableToTasks(parseCsv('Nome\tDuração\nX\t2\n')).tasks[0].durationDays).toBe(2)
  })
  it('deduz a duração por início e término e o nível pela WBS', () => {
    const { tasks } = tableToTasks(parseCsv('WBS;Nome;Início;Término\n1;Fase;;\n1.1;Item;2026-10-19;2026-10-23\n'))
    expect(tasks[1]).toMatchObject({ level: 1, durationDays: 5 })
  })
  it('corrige hierarquia inconsistente e avisa sobre predecessoras inválidas', () => {
    const { tasks, warnings } = tableToTasks(parseCsv('Nome;Nível;Predecessoras\nA;3;\nB;4;9\n'))
    expect(tasks.map((t) => t.level)).toEqual([0, 1])
    expect(warnings.join(' ')).toMatch(/hierarquia/)
    expect(warnings.join(' ')).toMatch(/predecessora "9" ignorada/)
  })
  it('exige a coluna de nome e linhas de dados', () => {
    expect(() => tableToTasks(parseCsv('Foo;Bar\n1;2\n'))).toThrow(/nome da tarefa/)
    expect(() => tableToTasks(parseCsv('Nome\n'))).toThrow(/linhas de tarefas/)
  })
})

describe('Excel (.xlsx)', () => {
  it('gera e lê um .xlsx de volta', async () => {
    const file = buildExport('xlsx', schedule())
    expect(file.filename).toBe('portal-do-cliente-cronograma.xlsx')
    const rows = await readXlsx(file.data as Uint8Array)
    expect(rows[0][2]).toBe('Nome da tarefa')
    expect(rows[2][2]).toBe('Levantar "requisitos"')
    const { tasks } = tableToTasks(rows)
    expect(tasks).toHaveLength(4)
    expect(tasks[2].predecessors).toEqual([{ row: 2, type: 'SS', lagDays: 1 }])
  })
  it('ZIP: guarda e extrai arquivos', async () => {
    const files = await unzip(zipStore([{ name: 'a.txt', content: 'olá' }, { name: 'b/c.txt', content: 'x' }]))
    expect(new TextDecoder().decode(files.get('a.txt'))).toBe('olá')
    expect([...files.keys()]).toEqual(['a.txt', 'b/c.txt'])
  })
  it('lê números e textos compartilhados', async () => {
    const sheet = '<worksheet><sheetData><row r="1"><c r="A1" t="s"><v>0</v></c><c r="C1"><v>5</v></c></row><row r="3"><c r="A3" t="inlineStr"><is><t>z</t></is></c></row></sheetData></worksheet>'
    const bytes = zipStore([{ name: 'xl/sharedStrings.xml', content: '<sst><si><t>Oi</t></si></sst>' }, { name: 'xl/worksheets/sheet1.xml', content: sheet }])
    expect(await readXlsx(bytes)).toEqual([['Oi', '', '5'], [], ['z']])
    await expect(readXlsx(new Uint8Array(40))).rejects.toThrow(/xlsx/)
    void buildXlsx
  })
})

describe('MS Project XML', () => {
  const NOW = new Date('2026-10-18T12:00:00Z')
  it('exporta a estrutura do MSPDI', () => {
    const xml = buildMsProjectXml(schedule(), NOW)
    expect(xml).toContain('<Project xmlns="http://schemas.microsoft.com/project">')
    expect(xml).toContain('<Name>Levantar &quot;requisitos&quot;</Name>')
    expect(xml).toContain('<OutlineLevel>2</OutlineLevel>')
    expect(xml).toContain('<Duration>PT16H0M0S</Duration>')
    expect(xml).toContain('<PredecessorUID>2</PredecessorUID><Type>3</Type>')
    expect(xml).toContain('<LinkLag>4800</LinkLag>')
    expect(xml).toContain('<Resource><UID>1</UID><ID>1</ID><Name>Ana</Name>')
  })
  it('reimporta o que exportou (hierarquia, vínculos, recursos, marcos, notas)', () => {
    const { tasks, projectName } = parseMsProjectXml(buildMsProjectXml(schedule(), NOW))
    expect(projectName).toBe('Portal; do "Cliente"')
    expect(tasks.map((t) => [t.name, t.level])).toEqual([['Fase, 1', 0], ['Levantar "requisitos"', 1], ['Aprovar', 1], ['Entrega', 0]])
    expect(tasks[1]).toMatchObject({ durationDays: 2, start: '2026-10-19', percentComplete: 50, resourceNames: 'Ana, Carlos', notes: 'Linha 1\nLinha 2' })
    expect(tasks[2]).toMatchObject({ isMilestone: true, durationDays: 0, predecessors: [{ row: 2, type: 'SS', lagDays: 1 }] })
    expect(tasks[3].predecessors).toEqual([{ row: 3, type: 'FS', lagDays: -2 }])
  })
  it('rejeita XML inválido ou de outro tipo', () => {
    expect(() => parseMsProjectXml('<oi>')).toThrow(/MS Project/)
    expect(() => parseMsProjectXml('<Other/>')).toThrow(/MS Project/)
    expect(() => parseMsProjectXml('<Project xmlns="http://schemas.microsoft.com/project"><Tasks/></Project>')).toThrow(/não contém tarefas/)
  })
  it('respeita MinutesPerDay do arquivo', () => {
    const xml = '<Project xmlns="http://schemas.microsoft.com/project"><MinutesPerDay>420</MinutesPerDay><Tasks><Task><UID>1</UID><Name>A</Name><OutlineLevel>1</OutlineLevel><Duration>PT21H0M0S</Duration></Task></Tasks></Project>'
    expect(parseMsProjectXml(xml).tasks[0].durationDays).toBe(3)
  })
})

describe('iCalendar', () => {
  const NOW = new Date('2026-10-18T12:00:00Z')
  it('exporta um evento de dia inteiro por tarefa, com DTEND exclusivo e linhas dobradas', () => {
    const ics = buildIcs(schedule(), NOW)
    expect(ics).toContain('BEGIN:VCALENDAR\r\n')
    expect(ics.match(/BEGIN:VEVENT/g)).toHaveLength(4)
    expect(ics).toContain('DTSTART;VALUE=DATE:20261019\r\nDTEND;VALUE=DATE:20261021')
    expect(ics).toContain('SUMMARY:◆ Aprovar')
    expect(ics.split('\r\n').every((l) => l.length <= 75)).toBe(true)
  })
  it('reimporta eventos e converte o término exclusivo em duração útil', () => {
    const { tasks } = parseIcs(buildIcs(schedule(), NOW))
    expect(tasks).toHaveLength(4)
    expect(tasks[1]).toMatchObject({ name: 'Levantar "requisitos"', start: '2026-10-19', durationDays: 2 })
    expect(tasks[2]).toMatchObject({ name: 'Aprovar', isMilestone: true, durationDays: 0 })
    expect(tasks[1].notes).toContain('Linha 2')
  })
  it('lê eventos de outras agendas (data e hora, sem DTEND)', () => {
    const ics = 'BEGIN:VCALENDAR\nBEGIN:VEVENT\nSUMMARY:Reunião\\, kickoff\nDTSTART:20261020T140000Z\nEND:VEVENT\nEND:VCALENDAR'
    expect(parseIcs(ics).tasks[0]).toMatchObject({ name: 'Reunião, kickoff', start: '2026-10-20', durationDays: 1 })
  })
  it('rejeita arquivos sem calendário ou sem eventos', () => {
    expect(() => parseIcs('oi')).toThrow(/iCalendar/)
    expect(() => parseIcs('BEGIN:VCALENDAR\nEND:VCALENDAR')).toThrow(/eventos/)
  })
})

describe('parseImport', () => {
  it('decodifica CSV em windows-1252 quando não é UTF-8', async () => {
    const bytes = Uint8Array.from([...'Nome;Duração\r\nCoordenação;3'].map((c) => c.charCodeAt(0)))
    const r = await parseImport('x.csv', bytes)
    expect(r.tasks[0]).toMatchObject({ name: 'Coordenação', durationDays: 3 })
  })
})
