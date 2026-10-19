<script setup lang="ts">
import { useI18n } from '../i18n'
const { tr } = useI18n()
defineProps<{
  label: string
  value: number
  hint?: string
  accent?: 'clientes' | 'fluxos' | 'microServicos' | 'integracoes' | 'uis' | 'parametros'
  loading?: boolean
  error?: string | null
}>()
</script>

<template>
  <div class="stat-card" :class="`stat-card--${accent ?? 'clientes'}`" data-test="stat-card">
    <span class="stat-card-icon"><slot name="icon" /></span>
    <span class="stat-card-label">{{ label }}</span>
    <span v-if="loading" class="stat-card-value stat-card-value--skeleton" />
    <span v-else-if="error" class="stat-card-value stat-card-value--muted" :title="error">—</span>
    <span v-else class="stat-card-value" data-test="value">{{ value }}</span>
    <span v-if="error" class="stat-card-hint stat-card-hint--error">{{ tr('statCard.servicoIndisponivel') }}</span>
    <span v-else-if="hint" class="stat-card-hint">{{ hint }}</span>
  </div>
</template>

<style scoped>
.stat-card {
  --accent: var(--c-primary);
  position: relative;
  display: grid;
  grid-template-rows: auto auto auto;
  grid-template-columns: auto 1fr;
  gap: 0.15rem 0.85rem;
  padding: 1.15rem 1.25rem;
  overflow: hidden;
  background-color: var(--c-surface);
  border: 1px solid var(--c-border);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
  transition: border-color var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease), transform var(--dur-2) var(--ease);
}
.stat-card::before { content: ''; position: absolute; inset: 0 auto 0 0; width: 3px; background: var(--accent); opacity: 0.9; }
.stat-card:hover { border-color: var(--accent); box-shadow: var(--shadow-md); transform: translateY(-2px); }
.stat-card--fluxos, .stat-card--parametros { --accent: #d6b98c; }
.stat-card--microServicos { --accent: var(--c-success-solid); }
.stat-card--integracoes { --accent: var(--c-accent-amber); }
.stat-card--uis { --accent: #6e3f75; }
.stat-card-icon {
  grid-row: 1 / span 3;
  display: inline-flex; align-items: center; justify-content: center;
  width: 2.6rem; height: 2.6rem;
  color: var(--accent);
  background: color-mix(in srgb, var(--accent) 12%, transparent);
  border-radius: 50%;
}
.stat-card-icon :deep(svg) { width: 1.3rem; height: 1.3rem; }
.stat-card-label { align-self: end; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); }
.stat-card-value { font-size: 1.9rem; font-weight: 800; letter-spacing: -0.02em; line-height: 1.1; color: var(--c-ink); }
.stat-card-value--muted { color: var(--c-text-faint); }
.stat-card-value--skeleton {
  display: inline-block; width: 3.5rem; height: 1.6rem; margin: 0.25rem 0; border-radius: 6px;
  background: linear-gradient(90deg, var(--c-surface-3) 25%, var(--c-surface-2) 37%, var(--c-surface-3) 63%);
  background-size: 400% 100%;
  animation: shimmer 1.3s ease-in-out infinite;
}
.stat-card-hint { font-size: var(--fs-xs); font-weight: 500; color: var(--c-text-faint); }
.stat-card-hint--error { color: #b3261e; }
@keyframes shimmer { 0% { background-position: 100% 50%; } 100% { background-position: 0 50%; } }
</style>
