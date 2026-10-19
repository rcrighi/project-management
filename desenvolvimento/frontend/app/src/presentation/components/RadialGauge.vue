<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
const { tr } = useI18n()

const props = withDefaults(defineProps<{ value: number; planned?: number | null; color: string; size?: number; label?: string }>(), { size: 168, planned: null })

const stroke = 14
const r = computed(() => (props.size - stroke) / 2)
const c = computed(() => 2 * Math.PI * r.value)
const dash = computed(() => `${(c.value * Math.min(100, Math.max(0, props.value))) / 100} ${c.value}`)

/** Marcador do % planejado: ponto sobre o anel, medido a partir do topo. */
const marker = computed(() => {
  if (props.planned === null) return null
  const angle = (Math.min(100, Math.max(0, props.planned)) / 100) * 2 * Math.PI - Math.PI / 2
  const mid = props.size / 2
  return { x: mid + r.value * Math.cos(angle), y: mid + r.value * Math.sin(angle) }
})
</script>

<template>
  <div class="gauge" :style="{ width: `${size}px`, height: `${size}px` }" data-test="gauge">
    <svg :width="size" :height="size" :viewBox="`0 0 ${size} ${size}`" role="img" :aria-label="`${Math.round(value)}% ${label ?? tr('gauge.done')}${planned !== null ? `, ${tr('gauge.planned', { pct: Math.round(planned) })}` : ''}`">
      <defs>
        <linearGradient id="gauge-grad" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%" :stop-color="color" stop-opacity="0.65" />
          <stop offset="100%" :stop-color="color" />
        </linearGradient>
      </defs>
      <circle :cx="size / 2" :cy="size / 2" :r="r" class="track" :stroke-width="stroke" />
      <circle :cx="size / 2" :cy="size / 2" :r="r" class="fill" :stroke-width="stroke" :stroke-dasharray="dash" :transform="`rotate(-90 ${size / 2} ${size / 2})`" />
      <g v-if="marker" data-test="gauge-planned">
        <circle :cx="marker.x" :cy="marker.y" r="8" class="marker-halo" />
        <circle :cx="marker.x" :cy="marker.y" r="4.5" class="marker" />
      </g>
    </svg>
    <div class="center">
      <strong data-test="gauge-value">{{ Math.round(value) }}<small>%</small></strong>
      <span>{{ label ?? tr('gauge.done') }}</span>
    </div>
  </div>
</template>

<style scoped>
.gauge { position: relative; flex: none; }
.track { fill: none; stroke: #ffffff2e; }
.fill { fill: none; stroke: url(#gauge-grad); stroke-linecap: round; transition: stroke-dasharray 0.9s var(--ease); }
.marker-halo { fill: #ffffffcc; }
.marker { fill: #151515; }
.center { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; color: #fff; }
.center strong { font-size: 2.4rem; font-weight: 800; line-height: 1; letter-spacing: -0.04em; }
.center small { margin-left: 2px; font-size: 1.1rem; font-weight: 700; opacity: 0.8; }
.center span { margin-top: 0.2rem; font-size: 0.72rem; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; opacity: 0.75; }
</style>
