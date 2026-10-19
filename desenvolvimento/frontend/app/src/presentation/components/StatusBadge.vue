<script setup lang="ts">
import { useI18n } from '../i18n'
const { tl } = useI18n()
defineProps<{ active: boolean }>()
</script>

<template>
  <span class="status-badge" :class="active ? 'status-badge--ativo' : 'status-badge--inativo'">
    <span class="status-badge-dot" />{{ active ? tl('Ativo') : tl('Inativo') }}
  </span>
</template>

<style scoped>
.status-badge { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.25rem 0.6rem 0.25rem 0.5rem; font-size: var(--fs-xs); font-weight: 700; white-space: nowrap; border-radius: var(--radius-pill); }
.status-badge-dot { width: 0.4rem; height: 0.4rem; background-color: currentColor; border-radius: 50%; }
.status-badge--ativo { color: var(--c-success); background-color: var(--c-success-bg); }
.status-badge--ativo .status-badge-dot { background-color: var(--c-success-solid); }
.status-badge--inativo { color: var(--c-danger); background-color: var(--c-danger-bg); }
</style>
