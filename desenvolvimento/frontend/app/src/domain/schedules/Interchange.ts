import { DomainError } from '../shared/DomainError'
import { addDays, formatBR, parseISO, toISO, workdaysBetween } from './dates'
import type { DependencyType, Schedule, ScheduleTask } from './Schedule'
import { MAX_DURATION_DAYS } from './Schedule'
import { formatPredecessors } from './ScheduleRules'
import { buildXlsx, readXlsx, type Cell } from './Xlsx'

/** Importação e exportação do cronograma: MS Project (XML), CSV, Excel (.xlsx) e iCalendar (.ics). */

export type ExportFormat = 'msproject' | 'xlsx' | 'csv' | 'ics'

/** Tarefa lida de um arquivo; `predecessors[].row` é a posição (1, 2, …) na lista importada. */
export interface ImportedTask {
  name: string
  /** 0 = nível mais alto. */
  level: number
  durationDays: number
  start: string | null
  percentComplete: number
  resourceNames: string
  notes: string
  isMilestone: boolean
  predecessors: { row: number; type: DependencyType; lagDays: number }[]
}

export interface ImportResult {
  format: ExportFormat
  tasks: ImportedTask[]
  warnings: string[]
  projectName: string | null
}

export interface ExportFile {
  filename: string
  mime: string
  data: string | Uint8Array
}

export const FORMAT_LABELS: Record<ExportFormat, string> = {
  msproject: 'MS Project (XML)',
  xlsx: 'Excel (.xlsx)',
  csv: 'CSV',
  ics: 'iCalendar (.ics)',
}

const MAX_TASKS = 2000

// ---------------------------------------------------------------- utilidades

const slug = (s: string): string =>
  s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'projeto'

const norm = (s: string): string => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9%]+/g, ' ').trim()

const xmlEscape = (s: string): string =>
  s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;')
    // eslint-disable-next-line no-control-regex
    .replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F]/g, '')

const splitNames = (s: string): string[] => s.split(/[,;]/).map((x) => x.trim()).filter(Boolean)

const clamp = (n: number, min: number, max: number): number => Math.min(max, Math.max(min, n))

const isIso = (s: string): boolean => /^\d{4}-\d{2}-\d{2}$/.test(s) && !Number.isNaN(parseISO(s)) && toISO(parseISO(s)) === s

/** "2026-10-19", "19/10/2026", "19/10/26", "20261019" ou número de série do Excel → AAAA-MM-DD (ou null). */
export function parseDateText(text: string): string | null {
  const t = (text ?? '').trim()
  if (!t) return null
  let m = /^(\d{4})-(\d{2})-(\d{2})/.exec(t) ?? /^(\d{4})(\d{2})(\d{2})(?:T|$)/.exec(t)
  if (m) return isIso(`${m[1]}-${m[2]}-${m[3]}`) ? `${m[1]}-${m[2]}-${m[3]}` : null
  m = /^(\d{1,2})[/.-](\d{1,2})[/.-](\d{4}|\d{2})/.exec(t)
  if (m) {
    const y = m[3].length === 2 ? `20${m[3]}` : m[3]
    const iso = `${y}-${m[2].padStart(2, '0')}-${m[1].padStart(2, '0')}`
    return isIso(iso) ? iso : null
  }
  if (/^\d+(\.\d+)?$/.test(t)) {
    const serial = Math.floor(Number(t))
    if (serial > 20_000 && serial < 80_000) return toISO(Date.UTC(1899, 11, 30) + serial * 86_400_000)
  }
  return null
}

/** "5", "5d", "5 dias", "40h", "2sem" → dias (arredondado). */
export function parseDurationText(text: string): number | null {
  const m = /^\s*(\d+(?:[.,]\d+)?)\s*([a-zç]*)\s*$/i.exec(text ?? '')
  if (!m) return null
  const n = Number(m[1].replace(',', '.'))
  const unit = m[2].toLowerCase()
  const days = /^(h|hr|hrs|hora|horas)$/.test(unit) ? n / 8 : /^(w|sem|semana|semanas|wk)$/.test(unit) ? n * 5 : /^(d|dia|dias|day|days)?$/.test(unit) ? n : null
  return days === null ? null : clamp(Math.round(days), 0, MAX_DURATION_DAYS)
}

const truthy = (s: string): boolean => /^(1|s|sim|x|true|yes|y|verdadeiro)$/i.test((s ?? '').trim())

/** Garante um outline coerente: o primeiro item é raiz e cada nível desce no máximo um degrau por vez. */
function fixLevels(tasks: ImportedTask[], warnings: string[]): void {
  let fixed = 0
  tasks.forEach((t, i) => {
    const max = i === 0 ? 0 : tasks[i - 1].level + 1
    if (t.level > max) { t.level = max; fixed++ }
    if (t.level > 8) { t.level = 8; fixed++ }
  })
  if (fixed) warnings.push(`${fixed} tarefa(s) tinham a hierarquia inconsistente e foram reposicionadas.`)
}

// ---------------------------------------------------------------- exportação

const CSV_HEADER = ['ID', 'WBS', 'Nome da tarefa', 'Nível', 'Duração (dias)', 'Início', 'Término', '% Concluído', 'Predecessoras', 'Recursos', 'Marco', 'Resumo', 'Notas']

function tableRows(tasks: ScheduleTask[]): Cell[][] {
  return tasks.map((t) => [
    t.rowNumber, t.wbs, t.name, t.level + 1, t.durationDays, t.start, t.finish, t.percentComplete,
    formatPredecessors(t.predecessors), t.resourceNames, t.isMilestone ? 'Sim' : 'Não', t.isSummary ? 'Sim' : 'Não', t.notes,
  ])
}

const csvField = (v: Cell): string => {
  const s = String(v ?? '')
  return /[";\r\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s
}

/** CSV com ";" e BOM — o formato que o Excel em português abre direto, com acentos corretos. */
export function buildCsv(tasks: ScheduleTask[]): string {
  const lines = [CSV_HEADER, ...tableRows(tasks)].map((r) => r.map(csvField).join(';'))
  return `﻿${lines.join('\r\n')}\r\n`
}

export function csvTemplate(): string {
  const rows: Cell[][] = [
    CSV_HEADER,
    [1, '1', 'Planejamento', 1, 0, '', '', 0, '', '', 'Não', 'Sim', ''],
    [2, '1.1', 'Levantar requisitos', 2, 5, '2026-11-02', '', 0, '', 'Ana', 'Não', 'Não', 'Entrevistas com a área'],
    [3, '1.2', 'Aprovar escopo', 2, 0, '', '', 0, '2', 'Carlos', 'Sim', 'Não', ''],
    [4, '2', 'Execução', 1, 0, '', '', 0, '', '', 'Não', 'Sim', ''],
    [5, '2.1', 'Desenvolver', 2, 10, '', '', 0, '3', 'Equipe', 'Não', 'Não', ''],
  ]
  return `﻿${rows.map((r) => r.map(csvField).join(';')).join('\r\n')}\r\n`
}

const XLSX_WIDTHS = [6, 8, 44, 7, 14, 12, 12, 13, 16, 24, 8, 8, 40]

const MSP_TYPE: Record<DependencyType, number> = { FF: 0, FS: 1, SF: 2, SS: 3 }
const MSP_TYPE_BACK: Record<number, DependencyType> = { 0: 'FF', 1: 'FS', 2: 'SF', 3: 'SS' }
const MIN_PER_DAY = 480

/** XML do MS Project (formato MSPDI), que o Project, o ProjectLibre e outros abrem. */
export function buildMsProjectXml(schedule: Schedule, now = new Date()): string {
  const tasks = schedule.tasks
  const stamp = now.toISOString().slice(0, 19)
  const start = schedule.start ?? todayOf(now)
  const finish = schedule.finish ?? start

  const resourceIds = new Map<string, number>()
  for (const t of tasks) for (const n of splitNames(t.resourceNames)) if (!resourceIds.has(n)) resourceIds.set(n, resourceIds.size + 1)

  const idOf = new Map(tasks.map((t) => [t.id, t.rowNumber]))
  const day = (iso: string, time: string) => `${iso}T${time}`
  const dur = (days: number) => `PT${days * 8}H0M0S`

  const taskXml = tasks.map((t) => {
    const links = t.predecessors
      .filter((p) => idOf.has(p.taskId))
      .map((p) => `<PredecessorLink><PredecessorUID>${idOf.get(p.taskId)}</PredecessorUID><Type>${MSP_TYPE[p.type]}</Type><CrossProject>0</CrossProject><LinkLag>${p.lagDays * MIN_PER_DAY * 10}</LinkLag><LagFormat>7</LagFormat></PredecessorLink>`)
      .join('')
    return `<Task><UID>${t.rowNumber}</UID><ID>${t.rowNumber}</ID><Name>${xmlEscape(t.name)}</Name><Type>0</Type><IsNull>0</IsNull><CreateDate>${stamp}</CreateDate><WBS>${xmlEscape(t.wbs)}</WBS><OutlineNumber>${xmlEscape(t.wbs)}</OutlineNumber><OutlineLevel>${t.level + 1}</OutlineLevel><Priority>500</Priority><Start>${day(t.start, '08:00:00')}</Start><Finish>${day(t.finish, t.isMilestone ? '08:00:00' : '17:00:00')}</Finish><Duration>${dur(t.durationDays)}</Duration><DurationFormat>7</DurationFormat><PercentComplete>${t.percentComplete}</PercentComplete><Summary>${t.isSummary ? 1 : 0}</Summary><Milestone>${t.isMilestone ? 1 : 0}</Milestone>${t.notes ? `<Notes>${xmlEscape(t.notes)}</Notes>` : ''}${links}</Task>`
  }).join('')

  const resourceXml = [...resourceIds].map(([name, uid]) => `<Resource><UID>${uid}</UID><ID>${uid}</ID><Name>${xmlEscape(name)}</Name><Type>1</Type></Resource>`).join('')
  let assignmentUid = 0
  const assignmentXml = tasks.flatMap((t) => splitNames(t.resourceNames).map((n) =>
    `<Assignment><UID>${++assignmentUid}</UID><TaskUID>${t.rowNumber}</TaskUID><ResourceUID>${resourceIds.get(n)}</ResourceUID><Units>1</Units></Assignment>`)).join('')

  const weekDays = [1, 2, 3, 4, 5, 6, 7].map((d) => (d === 1 || d === 7
    ? `<WeekDay><DayType>${d}</DayType><DayWorking>0</DayWorking></WeekDay>`
    : `<WeekDay><DayType>${d}</DayType><DayWorking>1</DayWorking><WorkingTimes><WorkingTime><FromTime>08:00:00</FromTime><ToTime>12:00:00</ToTime></WorkingTime><WorkingTime><FromTime>13:00:00</FromTime><ToTime>17:00:00</ToTime></WorkingTime></WorkingTimes></WeekDay>`)).join('')

  return `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Project xmlns="http://schemas.microsoft.com/project"><SaveVersion>14</SaveVersion><Name>${xmlEscape(slug(schedule.projectName))}.xml</Name><Title>${xmlEscape(schedule.projectName)}</Title><CreationDate>${stamp}</CreationDate><LastSaved>${stamp}</LastSaved><ScheduleFromStart>1</ScheduleFromStart><StartDate>${day(start, '08:00:00')}</StartDate><FinishDate>${day(finish, '17:00:00')}</FinishDate><DefaultStartTime>08:00:00</DefaultStartTime><DefaultFinishTime>17:00:00</DefaultFinishTime><MinutesPerDay>${MIN_PER_DAY}</MinutesPerDay><MinutesPerWeek>2400</MinutesPerWeek><DaysPerMonth>20</DaysPerMonth><CurrencyCode>BRL</CurrencyCode><CalendarUID>1</CalendarUID><Calendars><Calendar><UID>1</UID><Name>Padrão</Name><IsBaseCalendar>1</IsBaseCalendar><WeekDays>${weekDays}</WeekDays></Calendar></Calendars><Tasks><Task><UID>0</UID><ID>0</ID><Name>${xmlEscape(schedule.projectName)}</Name><Type>1</Type><IsNull>0</IsNull><OutlineNumber>0</OutlineNumber><OutlineLevel>0</OutlineLevel><Start>${day(start, '08:00:00')}</Start><Finish>${day(finish, '17:00:00')}</Finish><Duration>${dur(workdaysBetween(start, finish))}</Duration><DurationFormat>7</DurationFormat><PercentComplete>${schedule.percentComplete}</PercentComplete><Summary>1</Summary></Task>${taskXml}</Tasks><Resources>${resourceXml}</Resources><Assignments>${assignmentXml}</Assignments></Project>
`
}

const todayOf = (d: Date): string => toISO(Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate()))

const icsEscape = (s: string): string => s.replace(/\\/g, '\\\\').replace(/;/g, '\\;').replace(/,/g, '\\,').replace(/\r?\n/g, '\\n')

/** Dobra linhas com mais de 75 caracteres, como manda a RFC 5545. */
function fold(line: string): string {
  const parts: string[] = []
  let rest = line
  while (rest.length > 75) { parts.push(rest.slice(0, 75)); rest = ` ${rest.slice(75)}` }
  parts.push(rest)
  return parts.join('\r\n')
}

const icsDate = (iso: string): string => iso.replace(/-/g, '')

/** Um evento de dia inteiro por tarefa (resumos incluídos), para abrir no Google Agenda, Outlook ou Apple Calendar. */
export function buildIcs(schedule: Schedule, now = new Date()): string {
  const stamp = `${now.toISOString().slice(0, 19).replace(/[-:]/g, '')}Z`
  const lines = [
    'BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//Kronyx//Cronograma//PT-BR', 'CALSCALE:GREGORIAN', 'METHOD:PUBLISH',
    `X-WR-CALNAME:${icsEscape(schedule.projectName)}`,
  ]
  for (const t of schedule.tasks) {
    const details = [
      `WBS ${t.wbs}`, `Duração: ${t.durationDays} dia(s) útil(eis)`, `Concluído: ${t.percentComplete}%`,
      t.resourceNames && `Recursos: ${t.resourceNames}`, t.predecessors.length && `Predecessoras: ${formatPredecessors(t.predecessors)}`, t.notes,
    ].filter(Boolean).join('\n')
    lines.push(
      'BEGIN:VEVENT',
      `UID:${t.id}@kronyx`,
      `DTSTAMP:${stamp}`,
      `DTSTART;VALUE=DATE:${icsDate(t.start)}`,
      `DTEND;VALUE=DATE:${icsDate(addDays(t.isMilestone ? t.start : t.finish, 1))}`,
      `SUMMARY:${icsEscape(`${t.isMilestone ? '◆ ' : ''}${t.name}`)}`,
      `DESCRIPTION:${icsEscape(details)}`,
      `CATEGORIES:${icsEscape(t.isSummary ? 'Fase' : t.isMilestone ? 'Marco' : 'Tarefa')}`,
      'TRANSP:TRANSPARENT',
      'END:VEVENT',
    )
  }
  lines.push('END:VCALENDAR')
  return `${lines.map(fold).join('\r\n')}\r\n`
}

export function buildExport(format: ExportFormat, schedule: Schedule, now = new Date()): ExportFile {
  const base = `${slug(schedule.projectName)}-cronograma`
  switch (format) {
    case 'msproject': return { filename: `${base}.xml`, mime: 'application/xml', data: buildMsProjectXml(schedule, now) }
    case 'csv': return { filename: `${base}.csv`, mime: 'text/csv;charset=utf-8', data: buildCsv(schedule.tasks) }
    case 'ics': return { filename: `${base}.ics`, mime: 'text/calendar;charset=utf-8', data: buildIcs(schedule, now) }
    case 'xlsx':
      return {
        filename: `${base}.xlsx`, mime: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
        data: buildXlsx('Cronograma', [CSV_HEADER, ...tableRows(schedule.tasks)], XLSX_WIDTHS),
      }
  }
}

// ---------------------------------------------------------------- importação: tabelas (CSV / Excel)

/** CSV com aspas; descobre o separador (; , ou tabulação) pela primeira linha. */
export function parseCsv(text: string): string[][] {
  const src = text.replace(/^﻿/, '')
  const firstLine = src.split(/\r?\n/, 1)[0] ?? ''
  let inQuotes = false
  const counts: Record<string, number> = { ';': 0, ',': 0, '\t': 0 }
  for (const ch of firstLine) {
    if (ch === '"') inQuotes = !inQuotes
    else if (!inQuotes && ch in counts) counts[ch]++
  }
  const [best, bestCount] = Object.entries(counts).sort((a, b) => b[1] - a[1])[0]
  const delimiter = bestCount ? best : ';'

  const rows: string[][] = []
  let row: string[] = []
  let field = ''
  inQuotes = false
  for (let i = 0; i < src.length; i++) {
    const ch = src[i]
    if (inQuotes) {
      if (ch === '"') {
        if (src[i + 1] === '"') { field += '"'; i++ } else inQuotes = false
      } else field += ch
    } else if (ch === '"') inQuotes = true
    else if (ch === delimiter) { row.push(field); field = '' }
    else if (ch === '\n' || ch === '\r') {
      if (ch === '\r' && src[i + 1] === '\n') i++
      row.push(field); field = ''
      rows.push(row); row = []
    } else field += ch
  }
  if (field !== '' || row.length) { row.push(field); rows.push(row) }
  return rows
}

const ALIASES: Record<string, string[]> = {
  id: ['id', 'n', 'no', 'num', 'numero', 'uid'],
  wbs: ['wbs', 'eap', 'edt'],
  name: ['nome da tarefa', 'nome', 'tarefa', 'atividade', 'name', 'task name', 'task', 'titulo', 'title', 'summary'],
  level: ['nivel', 'nivel da estrutura de topicos', 'outline level', 'level'],
  duration: ['duracao', 'duracao dias', 'duration', 'dias', 'days'],
  start: ['inicio', 'data de inicio', 'data inicio', 'start', 'start date'],
  finish: ['termino', 'fim', 'data de termino', 'data fim', 'finish', 'end', 'end date', 'due date'],
  percent: ['% concluido', '% concl', 'concluido', 'percentual', 'progresso', '% complete', 'percent complete', '% completo'],
  pred: ['predecessoras', 'predecessora', 'predecessors', 'predecessor'],
  res: ['recursos', 'recurso', 'resource names', 'resources', 'responsavel', 'responsaveis'],
  milestone: ['marco', 'milestone'],
  summary: ['resumo', 'fase'],
  notes: ['notas', 'nota', 'notes', 'observacoes', 'descricao', 'description'],
}

/** "2; 3SS+1d; 4FF-2d" → vínculos por posição. Partes inválidas viram aviso. */
function parsePredecessorRefs(text: string, resolve: (ref: string) => number | null, warnings: string[], who: string): ImportedTask['predecessors'] {
  const out: ImportedTask['predecessors'] = []
  for (const part of (text ?? '').split(/[;,]/).map((p) => p.trim()).filter(Boolean)) {
    const m = /^(\w+?)\s*(FS|SS|FF|SF)?\s*(?:([+-])\s*(\d+)\s*d?)?$/i.exec(part)
    const row = m ? resolve(m[1]) : null
    if (!m || row === null) { warnings.push(`"${who}": predecessora "${part}" ignorada.`); continue }
    const lag = m[3] ? (m[3] === '-' ? -1 : 1) * Number(m[4]) : 0
    out.push({ row, type: (m[2] ?? 'FS').toUpperCase() as DependencyType, lagDays: clamp(lag, -365, 365) })
  }
  return out
}

/** Converte uma tabela (primeira linha = cabeçalho) em tarefas, reconhecendo as colunas pelo nome. */
export function tableToTasks(rows: string[][]): { tasks: ImportedTask[]; warnings: string[] } {
  const clean = rows.filter((r) => r.some((c) => (c ?? '').toString().trim()))
  if (clean.length < 2) throw new DomainError('O arquivo não tem linhas de tarefas (a primeira linha deve ser o cabeçalho).')
  const header = clean[0].map((h) => norm(String(h ?? '')))
  const col: Record<string, number> = {}
  for (const [key, names] of Object.entries(ALIASES)) {
    const i = header.findIndex((h) => names.includes(h))
    if (i >= 0) col[key] = i
  }
  if (col.name === undefined) throw new DomainError('Não encontrei a coluna com o nome da tarefa. Use um cabeçalho como "Nome da tarefa".')

  const cell = (r: string[], key: string): string => (col[key] === undefined ? '' : String(r[col[key]] ?? '').trim())
  const warnings: string[] = []
  const tasks: ImportedTask[] = []
  const rowOfId = new Map<string, number>()
  const body = clean.slice(1).filter((r) => cell(r, 'name'))
  if (body.length > MAX_TASKS) throw new DomainError(`O arquivo tem ${body.length} tarefas; o limite por importação é ${MAX_TASKS}.`)
  const rawPreds: string[] = []

  body.forEach((r, i) => {
    const name = cell(r, 'name').slice(0, 200)
    const id = cell(r, 'id')
    if (id) rowOfId.set(id, i + 1)
    const wbs = cell(r, 'wbs')
    const levelText = cell(r, 'level')
    const level = levelText && /^\d+$/.test(levelText) ? Math.max(0, Number(levelText) - 1)
      : wbs ? wbs.replace(/\.$/, '').split('.').length - 1 : 0
    const start = parseDateText(cell(r, 'start'))
    const finish = parseDateText(cell(r, 'finish'))
    let duration = cell(r, 'duration') ? parseDurationText(cell(r, 'duration')) : null
    if (duration === null && start && finish) duration = workdaysBetween(start, finish)
    if (cell(r, 'duration') && duration === null) warnings.push(`"${name}": duração "${cell(r, 'duration')}" inválida, usado 1 dia.`)
    const isMilestone = truthy(cell(r, 'milestone')) || duration === 0
    const pct = Number(cell(r, 'percent').replace('%', '').replace(',', '.'))
    rawPreds.push(cell(r, 'pred'))
    tasks.push({
      name, level, start,
      durationDays: isMilestone ? 0 : duration ?? 1,
      percentComplete: Number.isFinite(pct) ? clamp(Math.round(pct <= 1 && cell(r, 'percent').includes('.') ? pct * 100 : pct), 0, 100) : 0,
      resourceNames: cell(r, 'res'),
      notes: cell(r, 'notes'),
      isMilestone, predecessors: [],
    })
  })

  const hasIds = rowOfId.size > 0
  tasks.forEach((t, i) => {
    t.predecessors = parsePredecessorRefs(rawPreds[i], (ref) => {
      const n = hasIds ? rowOfId.get(ref) : /^\d+$/.test(ref) ? Number(ref) : undefined
      return n && n >= 1 && n <= tasks.length && n !== i + 1 ? n : null
    }, warnings, t.name)
  })
  fixLevels(tasks, warnings)
  return { tasks, warnings }
}

// ---------------------------------------------------------------- importação: MS Project XML

const child = (el: Element, name: string): Element | undefined => Array.from(el.children).find((c) => c.localName === name)
const childText = (el: Element, name: string): string => child(el, name)?.textContent?.trim() ?? ''
const childrenOf = (el: Element, name: string): Element[] => Array.from(el.children).filter((c) => c.localName === name)

/** "PT40H0M0S" → dias, segundo os minutos por dia do projeto. */
function mspDuration(text: string, minutesPerDay: number): number {
  const m = /^P(?:(\d+)D)?T?(?:(\d+)H)?(?:(\d+)M)?(?:([\d.]+)S)?$/i.exec(text.trim())
  if (!m) return 1
  const minutes = Number(m[1] ?? 0) * minutesPerDay + Number(m[2] ?? 0) * 60 + Number(m[3] ?? 0)
  return clamp(Math.round(minutes / minutesPerDay), 0, MAX_DURATION_DAYS)
}

export function parseMsProjectXml(xml: string): { tasks: ImportedTask[]; warnings: string[]; projectName: string | null } {
  const doc = new DOMParser().parseFromString(xml, 'application/xml')
  const root = doc.documentElement
  if (doc.getElementsByTagName('parsererror').length || root?.localName !== 'Project') {
    throw new DomainError('O arquivo não é um XML do MS Project válido (esperado o formato "XML do Project").')
  }
  const warnings: string[] = []
  const minutesPerDay = Number(childText(root, 'MinutesPerDay')) || MIN_PER_DAY
  const tasksEl = child(root, 'Tasks')
  const taskEls = tasksEl ? childrenOf(tasksEl, 'Task').filter((t) => childText(t, 'UID') !== '0' && childText(t, 'IsNull') !== '1' && childText(t, 'Name')) : []
  if (!taskEls.length) throw new DomainError('O arquivo não contém tarefas.')
  if (taskEls.length > MAX_TASKS) throw new DomainError(`O arquivo tem ${taskEls.length} tarefas; o limite por importação é ${MAX_TASKS}.`)

  const resources = new Map<string, string>()
  const resEl = child(root, 'Resources')
  if (resEl) for (const r of childrenOf(resEl, 'Resource')) if (childText(r, 'Name')) resources.set(childText(r, 'UID'), childText(r, 'Name'))
  const assigned = new Map<string, string[]>()
  const asgEl = child(root, 'Assignments')
  if (asgEl) {
    for (const a of childrenOf(asgEl, 'Assignment')) {
      const name = resources.get(childText(a, 'ResourceUID'))
      if (!name) continue
      const key = childText(a, 'TaskUID')
      assigned.set(key, [...(assigned.get(key) ?? []), name])
    }
  }

  const rowOfUid = new Map(taskEls.map((t, i) => [childText(t, 'UID'), i + 1]))
  const tasks: ImportedTask[] = taskEls.map((t, i) => {
    const uid = childText(t, 'UID')
    const isMilestone = childText(t, 'Milestone') === '1'
    const start = parseDateText(childText(t, 'Start'))
    const links = childrenOf(t, 'PredecessorLink').flatMap((l) => {
      const row = rowOfUid.get(childText(l, 'PredecessorUID'))
      if (!row || row === i + 1) { warnings.push(`"${childText(t, 'Name')}": predecessora ${childText(l, 'PredecessorUID')} não encontrada.`); return [] }
      const type = MSP_TYPE_BACK[Number(childText(l, 'Type') || 1)] ?? 'FS'
      return [{ row, type, lagDays: clamp(Math.round(Number(childText(l, 'LinkLag') || 0) / 10 / minutesPerDay), -365, 365) }]
    })
    return {
      name: childText(t, 'Name').slice(0, 200),
      level: Math.max(0, Number(childText(t, 'OutlineLevel') || 1) - 1),
      durationDays: isMilestone ? 0 : mspDuration(childText(t, 'Duration') || 'PT8H0M0S', minutesPerDay),
      start,
      percentComplete: clamp(Math.round(Number(childText(t, 'PercentComplete')) || 0), 0, 100),
      resourceNames: (assigned.get(uid) ?? []).join(', '),
      notes: childText(t, 'Notes'),
      isMilestone, predecessors: links,
    }
  })
  fixLevels(tasks, warnings)
  return { tasks, warnings, projectName: childText(root, 'Title') || childText(root, 'Name') || null }
}

// ---------------------------------------------------------------- importação: iCalendar

const icsUnescape = (s: string): string => s.replace(/\\n/gi, '\n').replace(/\\([;,\\])/g, '$1')

export function parseIcs(text: string): { tasks: ImportedTask[]; warnings: string[]; projectName: string | null } {
  const unfolded = text.replace(/\r?\n[ \t]/g, '').split(/\r?\n/)
  const warnings: string[] = []
  if (!unfolded.some((l) => l.trim().toUpperCase() === 'BEGIN:VCALENDAR')) throw new DomainError('O arquivo não é um iCalendar (.ics) válido.')
  const projectName = unfolded.map((l) => /^X-WR-CALNAME:(.*)$/i.exec(l)?.[1]).find(Boolean)

  const tasks: ImportedTask[] = []
  let ev: Record<string, { params: string; value: string }> | null = null
  for (const line of unfolded) {
    const upper = line.trim().toUpperCase()
    if (upper === 'BEGIN:VEVENT') { ev = {}; continue }
    if (upper === 'END:VEVENT' && ev) {
      const get = (k: string) => ev![k]?.value ?? ''
      const name = icsUnescape(get('SUMMARY')).replace(/^◆\s*/, '').trim()
      const start = parseDateText(get('DTSTART'))
      if (!name || !start) { warnings.push(`Evento sem título ou data de início ignorado${name ? `: "${name}"` : ''}.`); ev = null; continue }
      const startDateOnly = /VALUE=DATE(?!-)/i.test(ev.DTSTART.params) || get('DTSTART').length === 8
      const endRaw = parseDateText(get('DTEND'))
      let finish = endRaw ?? start
      // DTEND de dia inteiro é exclusivo; de data e hora à meia-noite também.
      if (endRaw && (startDateOnly || /T000000/.test(get('DTEND')))) finish = addDays(endRaw, -1)
      if (finish < start) finish = start
      const isMilestone = /marco|milestone/i.test(get('CATEGORIES'))
      tasks.push({
        name: name.slice(0, 200), level: 0, start,
        durationDays: isMilestone ? 0 : Math.max(1, workdaysBetween(start, finish)),
        percentComplete: 0, resourceNames: '',
        notes: icsUnescape(get('DESCRIPTION')).trim(), isMilestone, predecessors: [],
      })
      ev = null
      continue
    }
    if (ev) {
      const m = /^([A-Za-z-]+)((?:;[^:]*)?):(.*)$/.exec(line)
      if (m) ev[m[1].toUpperCase()] = { params: m[2], value: m[3] }
    }
  }
  if (!tasks.length) throw new DomainError('O arquivo não tem eventos (VEVENT) para importar.')
  if (tasks.length > MAX_TASKS) throw new DomainError(`O arquivo tem ${tasks.length} eventos; o limite por importação é ${MAX_TASKS}.`)
  return { tasks, warnings, projectName: projectName ? icsUnescape(projectName) : null }
}

// ---------------------------------------------------------------- entrada única

export const IMPORT_ACCEPT = '.xml,.csv,.txt,.xlsx,.ics,.mpp'

export function detectFormat(fileName: string): ExportFormat {
  const ext = fileName.toLowerCase().split('.').pop() ?? ''
  if (ext === 'mpp' || ext === 'mpt') {
    throw new DomainError('O formato binário .mpp é proprietário e não pode ser lido aqui. No MS Project, use Arquivo → Salvar como → "XML do Project" e importe o .xml.')
  }
  if (ext === 'xls') throw new DomainError('Planilhas antigas (.xls) não são suportadas. Salve como .xlsx ou CSV e tente novamente.')
  if (ext === 'xml') return 'msproject'
  if (ext === 'xlsx') return 'xlsx'
  if (ext === 'ics') return 'ics'
  if (['csv', 'txt', 'tsv'].includes(ext)) return 'csv'
  throw new DomainError('Formato não reconhecido. Use .xml (MS Project), .xlsx, .csv ou .ics.')
}

function decodeText(bytes: Uint8Array): string {
  try { return new TextDecoder('utf-8', { fatal: true }).decode(bytes) } catch { return new TextDecoder('windows-1252').decode(bytes) }
}

export async function parseImport(fileName: string, bytes: Uint8Array): Promise<ImportResult> {
  const format = detectFormat(fileName)
  switch (format) {
    case 'msproject': return { format, ...parseMsProjectXml(decodeText(bytes)) }
    case 'ics': return { format, ...parseIcs(decodeText(bytes)) }
    case 'csv': return { format, ...tableToTasks(parseCsv(decodeText(bytes))), projectName: null }
    case 'xlsx': return { format, ...tableToTasks(await readXlsx(bytes)), projectName: null }
  }
}

/** Resumo para a pré-visualização. */
export function summarizeImport(tasks: ImportedTask[]) {
  const isSummary = (i: number) => i + 1 < tasks.length && tasks[i + 1].level > tasks[i].level
  const starts = tasks.map((t) => t.start).filter((d): d is string => !!d).sort()
  return {
    total: tasks.length,
    phases: tasks.filter((_, i) => isSummary(i)).length,
    milestones: tasks.filter((t) => t.isMilestone).length,
    withDependencies: tasks.filter((t) => t.predecessors.length).length,
    firstStart: starts[0] ?? null,
    firstStartLabel: starts[0] ? formatBR(starts[0]) : '',
    isSummary,
  }
}
