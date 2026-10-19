import { LF, localized } from '../shared/Localization'
const DAY = 86_400_000
const MONTHS = localized(['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'])
export const MONTHS_SHORT = localized(['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'])
const WEEKDAY_ABBR = localized(['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'])
/** Inicial do dia da semana (0 = domingo) no idioma ativo. */
export const weekdayInitial = (dayOfWeek: number): string => WEEKDAY_ABBR[dayOfWeek][0]

/** Datas do cronograma são "AAAA-MM-DD" tratadas em UTC, para não sofrerem com fuso/horário de verão. */
export const parseISO = (iso: string): number => {
  const [y, m, d] = iso.split('-').map(Number)
  return Date.UTC(y, m - 1, d)
}
export const toISO = (ms: number): string => new Date(ms).toISOString().slice(0, 10)
export const addDays = (iso: string, n: number): string => toISO(parseISO(iso) + n * DAY)
/** a − b, em dias de calendário. */
export const diffDays = (a: string, b: string): number => Math.round((parseISO(a) - parseISO(b)) / DAY)
export const dayOfWeek = (iso: string): number => new Date(parseISO(iso)).getUTCDay()
export const isWeekend = (iso: string): boolean => [0, 6].includes(dayOfWeek(iso))
export const mondayOf = (iso: string): string => addDays(iso, -((dayOfWeek(iso) + 6) % 7))
export const monthStart = (iso: string): string => `${iso.slice(0, 7)}-01`
export const daysInMonth = (iso: string): number => {
  const [y, m] = iso.split('-').map(Number)
  return new Date(Date.UTC(y, m, 0)).getUTCDate()
}
export const monthLabel = (iso: string): string => {
  const name = MONTHS[Number(iso.slice(5, 7)) - 1]
  return LF('{month} de {year}', { month: `${name[0].toUpperCase()}${name.slice(1)}`, year: iso.slice(0, 4) })
}
export const formatBR = (iso: string | null): string => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}` : '')

export function todayISO(now = new Date()): string {
  return toISO(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()))
}

/** Dias úteis (seg–sex) entre as datas, inclusive. Zero se `to` < `from`. */
export function workdaysBetween(from: string, to: string): number {
  if (to < from) return 0
  let count = 0
  for (let d = from; d <= to; d = addDays(d, 1)) if (!isWeekend(d)) count++
  return count
}

/** Avança n dias úteis a partir de `iso` (que passa antes para o próximo dia útil). */
export function addWorkdays(iso: string, n: number): string {
  let d = iso
  while (isWeekend(d)) d = addDays(d, 1)
  for (let i = 0; i < n; i++) {
    do d = addDays(d, 1)
    while (isWeekend(d))
  }
  return d
}

/** Todas as datas de `from` a `to`, inclusive. */
export function dateRange(from: string, to: string): string[] {
  const days: string[] = []
  for (let d = from; d <= to; d = addDays(d, 1)) days.push(d)
  return days
}
