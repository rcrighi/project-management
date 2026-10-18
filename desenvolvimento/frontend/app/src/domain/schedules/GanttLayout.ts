import type { DependencyType, ScheduleTask } from './Schedule'
import {
  WEEKDAY_INITIALS, MONTHS_SHORT, addDays, dayOfWeek, daysInMonth, diffDays, isWeekend, mondayOf, monthLabel, monthStart,
} from './dates'

/** Regras de dias não trabalhados do projeto; por padrão sábado e domingo. */
export interface DayOffRules { isOff: (iso: string) => boolean; isHoliday?: (iso: string) => boolean }
const WEEKEND_RULES: DayOffRules = { isOff: isWeekend }

export type Zoom = 'day' | 'week' | 'month'

export const PIXELS_PER_DAY: Record<Zoom, number> = { day: 32, week: 11, month: 3 }
export const ROW_HEIGHT = 36
export const BAR_HEIGHT = 18

export interface Segment {
  label: string
  x: number
  width: number
  weekend?: boolean
}

export interface Timeline {
  start: string
  end: string
  pixelsPerDay: number
  width: number
  top: Segment[]
  bottom: Segment[]
  weekends: { x: number; width: number; holiday?: boolean }[]
}

/** Intervalo exibido: um respiro antes do primeiro início e bastante espaço depois do último término. */
export function buildTimeline(tasks: ScheduleTask[], zoom: Zoom, today: string, rules: DayOffRules = WEEKEND_RULES): Timeline {
  const pixelsPerDay = PIXELS_PER_DAY[zoom]
  const starts = tasks.flatMap((t) => (t.baselineStart ? [t.start, t.baselineStart] : [t.start]))
  const finishes = tasks.flatMap((t) => (t.baselineFinish ? [t.finish, t.baselineFinish] : [t.finish]))
  const min = starts.length ? starts.reduce((a, d) => (d < a ? d : a)) : today
  const max = finishes.length ? finishes.reduce((a, d) => (d > a ? d : a)) : today

  let start = addDays(min, zoom === 'month' ? -30 : -7)
  let end = addDays(max, zoom === 'day' ? 21 : zoom === 'week' ? 60 : 180)
  start = zoom === 'month' ? monthStart(start) : mondayOf(start)
  if (zoom === 'month') end = addDays(monthStart(end), daysInMonth(end) - 1)
  const days = diffDays(end, start) + 1
  const x = (iso: string) => diffDays(iso, start) * pixelsPerDay

  const top: Segment[] = []
  const bottom: Segment[] = []
  const weekends: Timeline['weekends'] = []

  if (zoom === 'month') {
    let cursor = start
    while (diffDays(end, cursor) >= 0) {
      const len = daysInMonth(cursor)
      const segX = x(cursor)
      bottom.push({ label: MONTHS_SHORT[Number(cursor.slice(5, 7)) - 1], x: segX, width: len * pixelsPerDay })
      const year = cursor.slice(0, 4)
      const last = top[top.length - 1]
      if (last && last.label === year) last.width += len * pixelsPerDay
      else top.push({ label: year, x: segX, width: len * pixelsPerDay })
      cursor = addDays(cursor, len)
    }
  } else {
    for (let i = 0; i < days; i++) {
      const iso = addDays(start, i)
      const last = top[top.length - 1]
      const label = monthLabel(iso)
      if (last && last.label === label) last.width += pixelsPerDay
      else top.push({ label, x: i * pixelsPerDay, width: pixelsPerDay })

      if (zoom === 'day') {
        bottom.push({ label: `${WEEKDAY_INITIALS[dayOfWeek(iso)]} ${Number(iso.slice(8, 10))}`, x: i * pixelsPerDay, width: pixelsPerDay, weekend: rules.isOff(iso) })
        if (rules.isOff(iso)) weekends.push({ x: i * pixelsPerDay, width: pixelsPerDay, holiday: rules.isHoliday?.(iso) ?? false })
      } else if (dayOfWeek(iso) === 1) {
        bottom.push({ label: `${iso.slice(8, 10)}/${iso.slice(5, 7)}`, x: i * pixelsPerDay, width: 7 * pixelsPerDay })
      }
    }
  }

  return { start, end, pixelsPerDay, width: days * pixelsPerDay, top, bottom, weekends }
}

export interface BarGeometry {
  x: number
  width: number
  y: number
  progressWidth: number
}

export function barGeometry(task: ScheduleTask, rowIndex: number, timeline: Timeline): BarGeometry {
  const ppd = timeline.pixelsPerDay
  const x = diffDays(task.start, timeline.start) * ppd
  const width = (diffDays(task.finish, task.start) + 1) * ppd
  return { x, width, y: rowIndex * ROW_HEIGHT, progressWidth: (width * task.percentComplete) / 100 }
}

/** Posição da barra da baseline (nula se a tarefa não tem baseline). */
export function baselineGeometry(task: ScheduleTask, rowIndex: number, timeline: Timeline): { x: number; width: number; y: number } | null {
  if (!task.baselineStart || !task.baselineFinish) return null
  const ppd = timeline.pixelsPerDay
  return {
    x: diffDays(task.baselineStart, timeline.start) * ppd,
    width: (diffDays(task.baselineFinish, task.baselineStart) + 1) * ppd,
    y: rowIndex * ROW_HEIGHT,
  }
}

export const todayX = (timeline: Timeline, today: string): number => diffDays(today, timeline.start) * timeline.pixelsPerDay + timeline.pixelsPerDay / 2

/** Linha ortogonal entre a predecessora e a sucessora, conforme o tipo de vínculo (FS, SS, FF, SF). */
export function dependencyPath(
  type: DependencyType,
  from: BarGeometry,
  fromMilestone: boolean,
  to: BarGeometry,
  toMilestone: boolean,
): string {
  const fromStart = type === 'SS' || type === 'SF'
  const toStart = type === 'FS' || type === 'SS'
  const edge = (g: BarGeometry, start: boolean, milestone: boolean) => (milestone ? g.x + g.width / 2 : start ? g.x : g.x + g.width)
  const sx = edge(from, fromStart, fromMilestone)
  const tx = edge(to, toStart, toMilestone)
  const sy = from.y + ROW_HEIGHT / 2
  const ty = to.y + ROW_HEIGHT / 2
  const out = fromStart ? sx - 8 : sx + 8
  const into = toStart ? tx - 8 : tx + 8

  if (type === 'FS' && out <= into) return `M${sx},${sy} H${into} V${ty} H${tx}`
  const midY = ty > sy ? sy + ROW_HEIGHT / 2 : sy - ROW_HEIGHT / 2
  return `M${sx},${sy} H${out} V${midY} H${into} V${ty} H${tx}`
}
