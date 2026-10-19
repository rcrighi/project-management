<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref } from 'vue'
import { breakEvenDate, type EvolutionPoint } from '@/domain/resources/CostAnalysis'
import { formatCurrency } from '@/domain/resources/Resource'
import { addDays, diffDays, formatBR } from '@/domain/schedules/dates'
const { tr } = useI18n()

const props = defineProps<{ points: EvolutionPoint[]; today: string; executed: number }>()

const W = 760, H = 210, M = { l: 48, r: 20, t: 14, b: 24 }
const iw = W - M.l - M.r, ih = H - M.t - M.b

const hasPlanned = computed(() => props.points.some((p) => p.planned > 0))
const hasSaving = computed(() => props.points.some((p) => p.saving > 0))
const x0 = computed(() => props.points[0]?.date ?? props.today)
const x1 = computed(() => addDays(props.points.at(-1)?.date ?? props.today, 1))
const span = computed(() => Math.max(1, diffDays(x1.value, x0.value)))
const yMax = computed(() => Math.max(1, ...props.points.flatMap((p) => [p.planned, p.estimated, p.saving]), props.executed) * 1.08)
const sx = (d: string) => M.l + (Math.min(span.value, Math.max(0, diffDays(d, x0.value))) / span.value) * iw
const sy = (v: number) => M.t + (1 - v / yMax.value) * ih

type Key = 'planned' | 'estimated' | 'saving'
const line = (k: Key) => props.points.map((p, i) => `${i ? 'L' : 'M'}${sx(p.date).toFixed(1)},${sy(p[k]).toFixed(1)}`).join(' ')
const estimatedArea = computed(() => `${line('estimated')} L${sx(props.points.at(-1)!.date)},${sy(0)} L${sx(props.points[0].date)},${sy(0)} Z`)

const yTicks = computed(() => [0, 0.5, 1].map((f) => ({ v: (yMax.value / 1.08) * f, y: sy((yMax.value / 1.08) * f) })))
const xTicks = computed(() => [0, 0.5, 1].map((f) => addDays(x0.value, Math.round((span.value - 1) * f))))
const short = (v: number) => (v >= 1_000_000 ? `${(v / 1_000_000).toFixed(1)} mi` : v >= 1000 ? `${(v / 1000).toFixed(v >= 10_000 ? 0 : 1)} mil` : String(Math.round(v)))

const showToday = computed(() => props.today >= x0.value && props.today <= x1.value)
const breakEven = computed(() => breakEvenDate(props.points))
const end = computed(() => props.points.at(-1)!)

// ---- passagem do mouse: ponto mais próximo da data ----
const svg = ref<SVGSVGElement>()
const hover = ref<EvolutionPoint | null>(null)
function onMove(e: MouseEvent) {
  const r = svg.value!.getBoundingClientRect()
  const x = ((e.clientX - r.left) / r.width) * W
  const day = ((x - M.l) / iw) * span.value
  const target = addDays(x0.value, Math.round(day))
  hover.value = props.points.reduce((best, p) => (Math.abs(diffDays(p.date, target)) < Math.abs(diffDays(best.date, target)) ? p : best), props.points[0])
}
const tipLeft = computed(() => (hover.value && sx(hover.value.date) > W * 0.62 ? sx(hover.value.date) - 188 : (hover.value ? sx(hover.value.date) + 12 : 0)))
</script>

<template>
  <div class="ce">
    <svg ref="svg" class="ce-svg" :viewBox="`0 0 ${W} ${H}`" role="img" :aria-label="tr('costEvolutionChart.evolucaoDosCustosPlanejadoEstimado')" @mousemove="onMove" @mouseleave="hover = null">
      <defs>
        <linearGradient id="ce-est" x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stop-color="#8a52a3" stop-opacity="0.14" /><stop offset="100%" stop-color="#8a52a3" stop-opacity="0" /></linearGradient>
      </defs>
      <g v-for="t in yTicks" :key="t.y">
        <line :x1="M.l" :x2="W - M.r" :y1="t.y" :y2="t.y" class="grid" />
        <text :x="M.l - 8" :y="t.y + 4" class="axis" text-anchor="end">{{ short(t.v) }}</text>
      </g>
      <text v-for="d in xTicks" :key="d" :x="sx(d)" :y="H - 6" class="axis" text-anchor="middle">{{ formatBR(d).slice(0, 5) }}</text>

      <path :d="estimatedArea" fill="url(#ce-est)" />
      <path v-if="hasPlanned" :d="line('planned')" class="ln ln--planned" data-test="ev-planned" />
      <path :d="line('estimated')" class="ln ln--estimated" data-test="ev-estimated" />
      <path v-if="hasSaving" :d="line('saving')" class="ln ln--saving" data-test="ev-saving" />

      <g v-if="showToday">
        <line :x1="sx(today)" :x2="sx(today)" :y1="M.t" :y2="H - M.b" class="today" />
        <text :x="sx(today)" :y="M.t - 4" class="axis axis--today" text-anchor="middle">{{ tr('costEvolutionChart.hoje') }}</text>
        <circle :cx="sx(today)" :cy="sy(executed)" r="5" class="dot dot--exec"><title>{{ tr('costEvolutionChart.executadoAteHojeN', { n: formatCurrency(executed) }) }}</title></circle>
      </g>
      <g v-if="breakEven">
        <line :x1="sx(breakEven)" :x2="sx(breakEven)" :y1="M.t" :y2="H - M.b" class="be" />
        <text :x="sx(breakEven)" :y="H - M.b - 6" class="axis axis--be" text-anchor="middle" data-test="ev-breakeven">{{ tr('costEvolutionChart.equilibrioN', { n: formatBR(breakEven).slice(0, 5) }) }}</text>
      </g>

      <!-- rótulos do fim das linhas -->
      <g class="ends">
        <text v-if="hasSaving" :x="W - M.r - 4" :y="sy(end.saving) - 7" class="end end--saving" text-anchor="end">{{ tr('costEvolutionChart.saveN', { n: short(end.saving) }) }}</text>
        <text v-if="hasPlanned" :x="W - M.r - 4" :y="sy(end.planned) - 7" class="end end--planned" text-anchor="end">{{ tr('costEvolutionChart.planejadoN', { n: short(end.planned) }) }}</text>
        <text :x="W - M.r - 4" :y="sy(end.estimated) + 15" class="end end--estimated" text-anchor="end">{{ tr('costEvolutionChart.estimadoN', { n: short(end.estimated) }) }}</text>
      </g>

      <g v-if="hover" class="hov">
        <line :x1="sx(hover.date)" :x2="sx(hover.date)" :y1="M.t" :y2="H - M.b" class="hov-line" />
        <circle :cx="sx(hover.date)" :cy="sy(hover.estimated)" r="4" class="dot dot--estimated" />
        <circle v-if="hasPlanned" :cx="sx(hover.date)" :cy="sy(hover.planned)" r="4" class="dot dot--planned" />
        <circle v-if="hasSaving" :cx="sx(hover.date)" :cy="sy(hover.saving)" r="4" class="dot dot--saving" />
        <g :transform="`translate(${tipLeft}, ${M.t + 2})`" data-test="ev-tip">
          <rect width="176" :height="hasPlanned && hasSaving ? 74 : hasPlanned || hasSaving ? 58 : 42" rx="8" class="tip" />
          <text x="10" y="17" class="tip-date">{{ formatBR(hover.date) }}</text>
          <text x="10" y="33" class="tip-row"><tspan class="k k--estimated">● </tspan>{{ tr('costEvolutionChart.estimadoN2', { n: formatCurrency(hover.estimated) }) }}</text>
          <text v-if="hasPlanned" x="10" y="49" class="tip-row"><tspan class="k k--planned">● </tspan>{{ tr('costEvolutionChart.planejadoN2', { n: formatCurrency(hover.planned) }) }}</text>
          <text v-if="hasSaving" x="10" :y="hasPlanned ? 65 : 49" class="tip-row"><tspan class="k k--saving">● </tspan>{{ tr('costEvolutionChart.saveN2', { n: formatCurrency(hover.saving) }) }}</text>
        </g>
      </g>
    </svg>
    <ul class="ce-legend">
      <li v-if="hasPlanned" :title="tr('costEvolutionChart.orcamentoDistribuidoComOMesmo')"><i class="lg lg--planned" />{{ tr('common.planejado') }}</li>
      <li :title="tr('costEvolutionChart.custoAcumuladoCalculadoPeloCronogram')"><i class="lg lg--estimated" />{{ tr('costEvolutionChart.estimado') }}</li>
      <li v-if="hasSaving" :title="tr('costEvolutionChart.retornoEsperadoCrescendoEmLinha')"><i class="lg lg--saving" />{{ tr('costEvolutionChart.saveEsperado') }}</li>
      <li v-if="showToday"><i class="lg lg--exec" />{{ tr('costEvolutionChart.executadoHoje') }}</li>
    </ul>
  </div>
</template>

<style scoped>
.ce { max-width: 46rem; }
.ce-svg { display: block; width: 100%; height: auto; max-height: 13.5rem; }
.grid { stroke: var(--c-border); stroke-width: 1; opacity: 0.6; }
.axis { font-size: 10px; fill: var(--c-text-muted); }
.axis--today { fill: #e05a2b; font-weight: 700; }
.axis--be { fill: #2e7d5b; font-weight: 700; }
.ln { fill: none; stroke-linejoin: round; stroke-linecap: round; }
.ln--planned { stroke: #8d8782; stroke-width: 1.6; stroke-dasharray: 5 4; }
.ln--estimated { stroke: #6e3f75; stroke-width: 2.2; }
.ln--saving { stroke: #2e9e6b; stroke-width: 2; }
.today { stroke: #e05a2b; stroke-width: 1; stroke-dasharray: 3 3; opacity: 0.8; }
.be { stroke: #2e9e6b; stroke-width: 1.2; stroke-dasharray: 2 4; opacity: 0.8; }
.dot { stroke: #fff; stroke-width: 1.5; }
.dot--exec { fill: #2e9e6b; }
.dot--estimated { fill: #6e3f75; }
.dot--planned { fill: #8d8782; }
.dot--saving { fill: #2e9e6b; }
.end { font-size: 10px; font-weight: 700; }
.end--saving { fill: #2e7d5b; }
.end--planned { fill: #6f6a64; }
.end--estimated { fill: #6e3f75; }
.hov-line { stroke: var(--c-text-faint); stroke-width: 1; }
.hov { pointer-events: none; }
.tip { fill: var(--c-surface); stroke: var(--c-border-strong); filter: drop-shadow(0 6px 10px #15151533); }
.tip-date { font-size: 10px; font-weight: 800; fill: var(--c-ink); }
.tip-row { font-size: 10px; fill: var(--c-text); font-variant-numeric: tabular-nums; }
.k--estimated { fill: #6e3f75; }
.k--planned { fill: #8d8782; }
.k--saving { fill: #2e9e6b; }
.ce-legend { display: flex; flex-wrap: wrap; gap: 0.4rem 1.2rem; margin: 0.25rem 0 0; padding: 0; font-size: 0.72rem; color: var(--c-text-muted); list-style: none; }
.lg { display: inline-block; margin-right: 0.35rem; vertical-align: middle; }
.lg--planned { width: 1rem; height: 0; border-top: 2px dashed #8d8782; }
.lg--estimated { width: 1rem; height: 3px; background: #6e3f75; border-radius: 2px; }
.lg--saving { width: 1rem; height: 3px; background: #2e9e6b; border-radius: 2px; }
.lg--exec { width: 0.65rem; height: 0.65rem; background: #2e9e6b; border-radius: 50%; }
</style>
