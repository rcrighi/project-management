<script setup lang="ts">
import { locale } from '../i18n'
import { onBeforeUnmount, ref, watch } from 'vue'

const props = withDefaults(defineProps<{ value: number; duration?: number; decimals?: number }>(), { duration: 800, decimals: 0 })

const shown = ref(0)
let frame = 0

function animate(to: number) {
  cancelAnimationFrame(frame)
  const from = shown.value
  const reduced = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  if (reduced || from === to) { shown.value = to; return }
  const t0 = performance.now()
  const step = (now: number) => {
    const p = Math.min(1, (now - t0) / props.duration)
    shown.value = from + (to - from) * (1 - Math.pow(1 - p, 3))
    if (p < 1) frame = requestAnimationFrame(step)
  }
  frame = requestAnimationFrame(step)
}

watch(() => props.value, animate, { immediate: true })
onBeforeUnmount(() => cancelAnimationFrame(frame))
</script>

<template><span>{{ shown.toLocaleString(locale, { minimumFractionDigits: decimals, maximumFractionDigits: decimals }) }}</span></template>
