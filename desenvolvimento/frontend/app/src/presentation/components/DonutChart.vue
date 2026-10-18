<script setup lang="ts">
import { computed } from 'vue'

export interface DonutSegment {
  key: string
  label: string
  value: number
  color: string
}

const props = withDefaults(defineProps<{ segments: DonutSegment[]; centerLabel?: string; size?: number }>(), { centerLabel: 'tarefas', size: 190 })

const stroke = 26
const r = computed(() => (props.size - stroke) / 2)
const circumference = computed(() => 2 * Math.PI * r.value)
const total = computed(() => props.segments.reduce((s, x) => s + x.value, 0))

/** Cada fatia começa onde a anterior termina; um pequeno vão separa as fatias. */
const arcs = computed(() => {
  const gap = props.segments.filter((s) => s.value > 0).length > 1 ? 3 : 0
  let offset = 0
  return props.segments
    .filter((s) => s.value > 0)
    .map((s) => {
      const length = (s.value / total.value) * circumference.value
      const arc = { ...s, dash: `${Math.max(0, length - gap)} ${circumference.value}`, offset: -offset }
      offset += length
      return arc
    })
})
</script>

<template>
  <div class="donut" :style="{ width: `${size}px`, height: `${size}px` }" data-test="donut">
    <svg :width="size" :height="size" :viewBox="`0 0 ${size} ${size}`" role="img" :aria-label="`${total} ${centerLabel}: ${segments.map((s) => `${s.label} ${s.value}`).join(', ')}`">
      <circle :cx="size / 2" :cy="size / 2" :r="r" class="track" :stroke-width="stroke" />
      <g :transform="`rotate(-90 ${size / 2} ${size / 2})`">
        <circle
          v-for="a in arcs" :key="a.key" :cx="size / 2" :cy="size / 2" :r="r" class="arc" :stroke="a.color" :stroke-width="stroke"
          :stroke-dasharray="a.dash" :stroke-dashoffset="a.offset" :data-test="`donut-${a.key}`"
        ><title>{{ a.label }}: {{ a.value }}</title></circle>
      </g>
    </svg>
    <div class="center"><strong data-test="donut-total">{{ total }}</strong><span>{{ centerLabel }}</span></div>
  </div>
</template>

<style scoped>
.donut { position: relative; flex: none; }
.track { fill: none; stroke: var(--c-surface-3); }
.arc { fill: none; stroke-linecap: butt; transition: stroke-dasharray 0.8s var(--ease), opacity var(--dur-1); }
.arc:hover { opacity: 0.8; }
.center { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; }
.center strong { font-size: 2.2rem; font-weight: 800; line-height: 1; letter-spacing: -0.04em; color: var(--c-ink); }
.center span { margin-top: 0.15rem; font-size: 0.72rem; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-muted); }
</style>
