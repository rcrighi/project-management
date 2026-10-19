<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref } from 'vue'
import { addDays, diffDays, formatBR } from '@/domain/schedules/dates'
import type { SeriesPoint } from '@/domain/insights/ProjectAnalytics'
const { tr } = useI18n()

const props = defineProps<{
  planned: SeriesPoint[]
  actual: SeriesPoint[]
  today: string
  /** Término previsto no ritmo atual (desenha a projeção até 100%). */
  forecastFinish: string | null
  actualColor: string
}>()

const W = 760
const H = 300
const M = { l: 44, r: 20, t: 18, b: 34 }
const innerW = W - M.l - M.r
const innerH = H - M.t - M.b

const x0 = computed(() => props.planned[0]?.date ?? props.today)
const x1 = computed(() => {
  const ends = [props.planned.at(-1)?.date ?? props.today, props.today, props.forecastFinish ?? props.today]
  return addDays(ends.sort().at(-1)!, 1)
})
const span = computed(() => Math.max(1, diffDays(x1.value, x0.value)))
const x = (date: string) => M.l + (diffDays(date, x0.value) / span.value) * innerW
const y = (value: number) => M.t + (1 - Math.min(100, Math.max(0, value)) / 100) * innerH

const line = (pts: SeriesPoint[]) => pts.map((p, i) => `${i ? 'L' : 'M'}${x(p.date).toFixed(1)},${y(p.value).toFixed(1)}`).join(' ')
const plannedPath = computed(() => line(props.planned))
const actualPath = computed(() => line(props.actual))
const areaPath = computed(() => {
  if (props.actual.length < 2) return ''
  const first = props.actual[0]
  const last = props.actual[props.actual.length - 1]
  return `${line(props.actual)} L${x(last.date)},${y(0)} L${x(first.date)},${y(0)} Z`
})
const last = computed(() => props.actual.at(-1) ?? null)
const forecastPath = computed(() => {
  const l = last.value
  if (!l || !props.forecastFinish || l.value >= 100) return ''
  return `M${x(l.date)},${y(l.value)} L${x(props.forecastFinish)},${y(100)}`
})
const todayX = computed(() => x(props.today))

const yTicks = [0, 25, 50, 75, 100]
const xTicks = computed(() => {
  const count = 6
  return Array.from({ length: count + 1 }, (_, i) => addDays(x0.value, Math.round((span.value / count) * i)))
})

// Tooltip: segue o mouse e mostra planejado × real do dia sob o cursor.
const hover = ref<string | null>(null)
const plannedAt = (date: string) => props.planned.find((p) => p.date === date)?.value ?? (date > (props.planned.at(-1)?.date ?? '') ? 100 : 0)
const actualAt = (date: string) => {
  const exact = props.actual.find((p) => p.date === date)
  if (exact) return exact.value
  const before = [...props.actual].reverse().find((p) => p.date < date)
  return before && date <= props.today ? before.value : null
}
const hoverInfo = computed(() => {
  if (!hover.value) return null
  return { date: hover.value, planned: plannedAt(hover.value), actual: actualAt(hover.value), left: (x(hover.value) / W) * 100 }
})

function onMove(e: MouseEvent) {
  const rect = (e.currentTarget as SVGElement).getBoundingClientRect()
  const px = ((e.clientX - rect.left) / rect.width) * W
  const day = Math.round(((px - M.l) / innerW) * span.value)
  hover.value = day < 0 || day > span.value ? null : addDays(x0.value, day)
}
</script>

<template>
  <div class="evo" data-test="evolution">
    <ul class="legend">
      <li><i class="sw sw--planned" />{{ tr('common.planejado') }}</li>
      <li><i class="sw" :style="{ background: actualColor }" />{{ tr('evolutionChart.real') }}</li>
      <li v-if="forecastPath"><i class="sw sw--forecast" :style="{ borderColor: actualColor }" />{{ tr('evolutionChart.previsaoNoRitmoAtual') }}</li>
    </ul>

    <div class="wrap">
      <svg :viewBox="`0 0 ${W} ${H}`" class="svg" role="img" :aria-label="tr('evolutionChart.evolucaoDoProjetoPlanejadoVersus')" @mousemove="onMove" @mouseleave="hover = null">
        <defs>
          <linearGradient id="evo-area" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" :stop-color="actualColor" stop-opacity="0.35" />
            <stop offset="100%" :stop-color="actualColor" stop-opacity="0" />
          </linearGradient>
        </defs>

        <g class="grid">
          <line v-for="t in yTicks" :key="`y${t}`" :x1="M.l" :x2="W - M.r" :y1="y(t)" :y2="y(t)" />
          <text v-for="t in yTicks" :key="`yt${t}`" :x="M.l - 8" :y="y(t) + 4" text-anchor="end">{{ t }}%</text>
          <text v-for="d in xTicks" :key="`x${d}`" :x="x(d)" :y="H - 10" text-anchor="middle">{{ formatBR(d).slice(0, 5) }}</text>
        </g>

        <line :x1="todayX" :x2="todayX" :y1="M.t" :y2="M.t + innerH" class="today" data-test="evo-today" />
        <text :x="todayX" :y="M.t - 5" text-anchor="middle" class="today-label">{{ tr('common.hoje') }}</text>

        <path v-if="areaPath" :d="areaPath" fill="url(#evo-area)" />
        <path :d="plannedPath" class="planned" data-test="evo-planned" />
        <path v-if="forecastPath" :d="forecastPath" class="forecast" :stroke="actualColor" data-test="evo-forecast" />
        <path v-if="actual.length > 1" :d="actualPath" class="actual" :stroke="actualColor" data-test="evo-actual" />
        <circle v-if="last" :cx="x(last.date)" :cy="y(last.value)" r="6" class="dot-halo" :fill="actualColor" />
        <circle v-if="last" :cx="x(last.date)" :cy="y(last.value)" r="4" class="dot" :stroke="actualColor" data-test="evo-last" />

        <line v-if="hoverInfo" :x1="x(hoverInfo.date)" :x2="x(hoverInfo.date)" :y1="M.t" :y2="M.t + innerH" class="cross" />
      </svg>

      <div v-if="hoverInfo" class="tip" :style="{ left: `${Math.min(80, Math.max(2, hoverInfo.left))}%` }" data-test="evo-tip">
        <b>{{ formatBR(hoverInfo.date) }}</b>
        <span><i class="sw sw--planned" />{{ tr('common.planejado') }} <strong>{{ Math.round(hoverInfo.planned) }}%</strong></span>
        <span v-if="hoverInfo.actual !== null"><i class="sw" :style="{ background: actualColor }" />{{ tr('evolutionChart.real') }} <strong>{{ Math.round(hoverInfo.actual) }}%</strong></span>
      </div>
    </div>

    <p v-if="actual.length < 2" class="note" data-test="evo-note">
      {{ tr('evolutionChart.oHistoricoRealComecaA') }}
    </p>
  </div>
</template>

<style scoped>
.evo { display: flex; flex-direction: column; gap: 0.6rem; }
.legend { display: flex; flex-wrap: wrap; gap: 0.4rem 1.1rem; margin: 0; padding: 0; list-style: none; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.legend li { display: inline-flex; align-items: center; gap: 0.4rem; }
.sw { display: inline-block; width: 1.1rem; height: 0.28rem; border-radius: 3px; }
.sw--planned { background: repeating-linear-gradient(90deg, #a672b3 0 5px, transparent 5px 8px); height: 0.2rem; }
.sw--forecast { height: 0; border-top: 2px dotted; background: none; border-radius: 0; }
.wrap { position: relative; }
.svg { display: block; width: 100%; height: auto; overflow: visible; }
.grid line { stroke: var(--c-border); stroke-width: 1; }
.grid text { font-size: 11px; fill: var(--c-text-faint); }
.today { stroke: #c9473f; stroke-width: 1.5; stroke-dasharray: 4 3; }
.today-label { font-size: 10px; font-weight: 700; fill: #c9473f; }
.planned { fill: none; stroke: #a672b3; stroke-width: 2.4; stroke-dasharray: 7 5; stroke-linecap: round; stroke-linejoin: round; }
.actual { fill: none; stroke-width: 3.2; stroke-linecap: round; stroke-linejoin: round; }
.forecast { fill: none; stroke-width: 2.4; stroke-dasharray: 2 6; stroke-linecap: round; }
.dot-halo { opacity: 0.22; }
.dot { fill: #fff; stroke-width: 3; }
.cross { stroke: var(--c-text-faint); stroke-width: 1; stroke-dasharray: 3 3; pointer-events: none; }
.tip { position: absolute; top: 0.5rem; display: flex; flex-direction: column; gap: 0.2rem; min-width: 8.5rem; padding: 0.5rem 0.7rem; font-size: var(--fs-xs); color: var(--c-text); pointer-events: none; background: #151515eb; border-radius: var(--radius-md); box-shadow: var(--shadow-md); transform: translateX(-50%); color: #f7f2ea; }
.tip b { font-size: 0.78rem; }
.tip span { display: flex; align-items: center; gap: 0.4rem; }
.tip strong { margin-left: auto; padding-left: 0.6rem; color: #fff; }
.note { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-xs); color: var(--c-text-muted); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: var(--radius-sm); }
</style>
