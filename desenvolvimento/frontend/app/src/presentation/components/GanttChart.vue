<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
import { formatBR } from '@/domain/schedules/dates'
import {
  BAR_HEIGHT, ROW_HEIGHT, barGeometry, baselineGeometry, dependencyPath, todayX, type Timeline,
} from '@/domain/schedules/GanttLayout'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import { finishVariance, formatVariance } from '@/domain/schedules/Baseline'
import { formatDuration } from '@/domain/schedules/ScheduleRules'
const { tr, trn } = useI18n()

const props = defineProps<{ tasks: ScheduleTask[]; timeline: Timeline; selectedId: string | null; today: string; showBaseline?: boolean; showCritical?: boolean; calendarLabel?: (t: ScheduleTask) => string }>()
const emit = defineEmits<{ select: [id: string]; open: [id: string] }>()

const HEADER_ROW = 24
const height = computed(() => props.tasks.length * ROW_HEIGHT)
const bars = computed(() => new Map(props.tasks.map((t, i) => [t.id, barGeometry(t, i, props.timeline)])))
const todayLine = computed(() => todayX(props.timeline, props.today))
const showToday = computed(() => todayLine.value >= 0 && todayLine.value <= props.timeline.width)

const baselines = computed(() =>
  props.showBaseline ? props.tasks.flatMap((t, i) => { const g = baselineGeometry(t, i, props.timeline); return g ? [{ t, g }] : [] }) : [],
)
const isCrit = (t: ScheduleTask) => !!props.showCritical && !!t.isCritical

const links = computed(() => {
  const byId = new Map(props.tasks.map((t) => [t.id, t]))
  return props.tasks.flatMap((t) =>
    t.predecessors.flatMap((d) => {
      const pred = byId.get(d.taskId)
      const from = bars.value.get(d.taskId)
      const to = bars.value.get(t.id)
      if (!pred || !from || !to) return [] // predecessora oculta (resumo recolhido)
      return [{ key: `${d.taskId}-${t.id}`, critical: isCrit(pred) && isCrit(t), d: dependencyPath(d.type, from, pred.isMilestone, to, t.isMilestone) }]
    }),
  )
})

/** Centro do dia do marco, em pixels. */
const center = (t: ScheduleTask) => bars.value.get(t.id)!.x + props.timeline.pixelsPerDay / 2

const tip = (t: ScheduleTask) => {
  let text = tr('ganttChart.nameNinicioNTerminoN2', { name: t.name, n: formatBR(t.start), n2: formatBR(t.finish), n3: formatDuration(t.durationDays), percentComplete: t.percentComplete })
  if (props.showBaseline && t.baselineStart && t.baselineFinish) {
    text += tr('ganttChart.nbaselineNN2TerminoN3', { n: formatBR(t.baselineStart), n2: formatBR(t.baselineFinish), n3: formatVariance(finishVariance(t)) })
  }
  const calendar = props.calendarLabel?.(t)
  if (calendar) text += `\n${calendar}`
  if (props.showCritical) text += t.isCritical ? `\n${tr('ganttChart.criticalNoSlack')}` : `\n${tr('ganttChart.slack', { days: trn('common.workdays', t.slackDays) })}`
  return text
}
</script>

<template>
  <div class="gantt" :style="{ width: `${timeline.width}px` }" data-test="gantt">
    <div class="gantt-head" :style="{ height: `${HEADER_ROW * 2}px` }">
      <div class="gantt-head-row" :style="{ height: `${HEADER_ROW}px` }">
        <span v-for="s in timeline.top" :key="`t${s.x}`" class="gantt-cell gantt-cell--top" :style="{ left: `${s.x}px`, width: `${s.width}px` }">{{ s.label }}</span>
      </div>
      <div class="gantt-head-row" :style="{ height: `${HEADER_ROW}px`, top: `${HEADER_ROW}px` }">
        <span v-for="s in timeline.bottom" :key="`b${s.x}`" class="gantt-cell" :class="{ 'is-weekend': s.weekend }" :style="{ left: `${s.x}px`, width: `${s.width}px` }">{{ s.label }}</span>
      </div>
    </div>

    <svg class="gantt-body" :width="timeline.width" :height="height" role="img" :aria-label="tr('ganttChart.graficoDeGantt')">
      <defs>
        <linearGradient id="gantt-bar-g" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#c79ad3" /><stop offset="100%" stop-color="#a672b3" /></linearGradient>
        <linearGradient id="gantt-done-g" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#8a52a3" /><stop offset="100%" stop-color="#5a2f66" /></linearGradient>
        <linearGradient id="gantt-sum-g" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#43234a" /><stop offset="100%" stop-color="#151515" /></linearGradient>
        <filter id="gantt-shadow" x="-5%" y="-30%" width="110%" height="170%"><feDropShadow dx="0" dy="2" stdDeviation="1.6" flood-color="#6e3f75" flood-opacity="0.35" /></filter>
        <linearGradient id="gantt-crit-g" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#ee7b6f" /><stop offset="100%" stop-color="#c9473f" /></linearGradient>
        <linearGradient id="gantt-crit-done-g" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#b53a32" /><stop offset="100%" stop-color="#7c231d" /></linearGradient>
        <marker id="gantt-arrow-crit" viewBox="0 0 8 8" refX="7" refY="4" markerWidth="6" markerHeight="6" orient="auto-start-reverse"><path d="M0,0 L8,4 L0,8 z" fill="#c9473f" /></marker>
        <marker id="gantt-arrow" viewBox="0 0 8 8" refX="7" refY="4" markerWidth="6" markerHeight="6" orient="auto-start-reverse"><path d="M0,0 L8,4 L0,8 z" fill="#5c5650" /></marker>
      </defs>
      <rect v-for="w in timeline.weekends" :key="`w${w.x}`" :x="w.x" y="0" :width="w.width" :height="height" class="gantt-weekend" :class="{ 'gantt-holiday': w.holiday }" />
      <g>
        <line v-for="(_, i) in tasks" :key="`r${i}`" x1="0" :x2="timeline.width" :y1="(i + 1) * ROW_HEIGHT" :y2="(i + 1) * ROW_HEIGHT" class="gantt-grid" />
      </g>
      <rect v-for="(t, i) in tasks" :key="`s${t.id}`" x="0" :y="i * ROW_HEIGHT" :width="timeline.width" :height="ROW_HEIGHT" class="gantt-select" :class="{ 'is-selected': t.id === selectedId }" @click="emit('select', t.id)" @dblclick="emit('open', t.id)" />

      <line v-if="showToday" :x1="todayLine" :x2="todayLine" y1="0" :y2="height" class="gantt-today" data-test="today-line" />

      <g v-if="showBaseline" data-test="baselines">
        <template v-for="b in baselines" :key="`bl${b.t.id}`">
          <path v-if="b.t.isMilestone" :d="`M${b.g.x + timeline.pixelsPerDay / 2},${b.g.y + 27} l5,5 l-5,5 l-5,-5 z`" class="gantt-baseline gantt-baseline--ms" data-test="baseline-bar" />
          <rect v-else :x="b.g.x" :y="b.g.y + 29" :width="b.g.width" height="5" rx="1.5" class="gantt-baseline" data-test="baseline-bar" />
        </template>
      </g>

      <path v-for="l in links" :key="l.key" :d="l.d" class="gantt-link" :class="{ 'is-critical': l.critical }" :marker-end="l.critical ? 'url(#gantt-arrow-crit)' : 'url(#gantt-arrow)'" data-test="gantt-link" />

      <g v-for="(t, i) in tasks" :key="t.id" class="gantt-task" :data-test="`bar-${t.rowNumber}`" @click="emit('select', t.id)" @dblclick="emit('open', t.id)">
        <title>{{ tip(t) }}</title>
        <template v-if="t.isMilestone">
          <rect :x="center(t) - 7" :y="bars.get(t.id)!.y + (ROW_HEIGHT - 14) / 2" width="14" height="14" class="gantt-milestone" :class="{ 'is-critical': isCrit(t) }" :data-critical="isCrit(t) || undefined" :transform="`rotate(45 ${center(t)} ${bars.get(t.id)!.y + ROW_HEIGHT / 2})`" />
        </template>
        <template v-else-if="t.isSummary">
          <rect :x="bars.get(t.id)!.x" :y="bars.get(t.id)!.y + (ROW_HEIGHT - 10) / 2" :width="bars.get(t.id)!.width" height="10" class="gantt-summary" />
          <rect :x="bars.get(t.id)!.x" :y="bars.get(t.id)!.y + (ROW_HEIGHT - 10) / 2" :width="bars.get(t.id)!.progressWidth" height="10" class="gantt-summary-done" />
          <path :d="`M${bars.get(t.id)!.x},${bars.get(t.id)!.y + 18} l0,7 l6,-7 z`" class="gantt-summary-cap" />
          <path :d="`M${bars.get(t.id)!.x + bars.get(t.id)!.width},${bars.get(t.id)!.y + 18} l0,7 l-6,-7 z`" class="gantt-summary-cap" />
        </template>
        <template v-else>
          <rect :x="bars.get(t.id)!.x" :y="bars.get(t.id)!.y + (ROW_HEIGHT - BAR_HEIGHT) / 2" :width="bars.get(t.id)!.width" :height="BAR_HEIGHT" rx="3" class="gantt-bar" :class="{ 'is-critical': isCrit(t) }" :data-critical="isCrit(t) || undefined" />
          <rect v-if="t.percentComplete" :x="bars.get(t.id)!.x" :y="bars.get(t.id)!.y + (ROW_HEIGHT - BAR_HEIGHT) / 2" :width="bars.get(t.id)!.progressWidth" :height="BAR_HEIGHT" rx="3" class="gantt-bar-done" :class="{ 'is-critical': isCrit(t) }" />
        </template>
        <text v-if="t.resourceNames" :x="bars.get(t.id)!.x + bars.get(t.id)!.width + 10" :y="i * ROW_HEIGHT + ROW_HEIGHT / 2 + 4" class="gantt-label">{{ t.resourceNames }}</text>
      </g>
    </svg>
  </div>
</template>

<style scoped>
.gantt { position: relative; flex: none; }
.gantt-head { position: sticky; top: 0; z-index: 2; background: var(--c-surface); border-bottom: 1px solid var(--c-border-strong); }
.gantt-head-row { position: absolute; left: 0; right: 0; }
.gantt-cell { position: absolute; top: 0; bottom: 0; box-sizing: border-box; padding: 0 0.35rem; overflow: hidden; font-size: 0.7rem; font-weight: 600; line-height: 24px; white-space: nowrap; color: var(--c-text-muted); border-left: 1px solid var(--c-border); }
.gantt-cell--top { color: var(--c-primary); border-bottom: 1px solid var(--c-border); }
.gantt-cell.is-weekend { background-color: var(--c-surface-3); color: var(--c-text-faint); }
.gantt-body { display: block; }
.gantt-weekend { fill: #f1eadf80; }
.gantt-grid { stroke: var(--c-border); stroke-width: 1; }
.gantt-select { fill: transparent; cursor: pointer; }
.gantt-select.is-selected { fill: #6e3f7514; }
.gantt-today { stroke: #c9473f; stroke-width: 1.5; stroke-dasharray: 4 3; pointer-events: none; }
.gantt-link { fill: none; stroke: #5c5650; stroke-width: 1.2; pointer-events: none; }
.gantt-task { cursor: pointer; }
.gantt-bar { fill: #a672b3; stroke: #6e3f75; stroke-width: 1; }
.gantt-bar-done { fill: #6e3f75; }
.gantt-summary { fill: #8d8782; }
.gantt-summary-done { fill: #151515; }
.gantt-summary-cap { fill: #151515; }
.gantt-milestone { fill: #c65d3b; stroke: #8f3d22; stroke-width: 1; }
.gantt-label { font-size: 11px; fill: var(--c-text-muted); pointer-events: none; }

/* ---- Visual moderno ---- */
.gantt-head { background: linear-gradient(180deg, var(--c-surface), var(--c-surface-2)); box-shadow: 0 6px 14px -12px #15151566; }
.gantt-cell--top { font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; }
.gantt-weekend { fill: #6e3f750a; }
.gantt-weekend.gantt-holiday { fill: #f0a13a24; }
.gantt-grid { stroke: #e6ddcf99; }
.gantt-select.is-selected { fill: #6e3f7518; }
.gantt-today { stroke: #e05a2b; stroke-width: 2; stroke-dasharray: none; filter: drop-shadow(0 0 3px #e05a2b99); }
.gantt-link { stroke: #8d8782; stroke-width: 1.3; }
.gantt-bar { fill: url(#gantt-bar-g); stroke: none; filter: url(#gantt-shadow); }
.gantt-bar-done { fill: url(#gantt-done-g); }
.gantt-task:hover .gantt-bar { filter: url(#gantt-shadow) brightness(1.08); }
.gantt-summary { fill: #d3bfd7; }
.gantt-summary-done { fill: url(#gantt-sum-g); }
.gantt-milestone { fill: #e8845f; stroke: #fff; stroke-width: 1.5; filter: drop-shadow(0 2px 3px #c65d3b88); }
.gantt-label { font-weight: 600; }
.gantt-baseline { fill: #8d8782; opacity: 0.75; pointer-events: none; }
.gantt-baseline--ms { fill: #8d8782; }
.gantt-bar.is-critical { fill: url(#gantt-crit-g); }
.gantt-bar-done.is-critical { fill: url(#gantt-crit-done-g); }
.gantt-milestone.is-critical { fill: #c9473f; filter: drop-shadow(0 2px 3px #c9473f88); }
.gantt-link.is-critical { stroke: #c9473f; stroke-width: 1.8; }
</style>
