<script setup lang="ts">
import { useI18n } from '../i18n'
import { ref } from 'vue'
const { tr } = useI18n()

defineProps<{ modelValue: string; placeholder?: string }>()
defineEmits<{ 'update:modelValue': [value: string] }>()
const open = ref(true)
</script>

<template>
  <div class="filter-bar">
    <button class="filter-bar-toggle" type="button" data-test="filter-toggle" :aria-expanded="open" @click="open = !open">
      <span class="filter-bar-title">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="11" cy="11" r="7" /><path d="M20 20l-3.5-3.5" /></svg> {{ tr('filterBar.filtro') }}
      </span>
      <span class="filter-bar-description">{{ tr('filterBar.filtragemDosDadosEmGeral') }}</span>
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" :style="{ transform: open ? 'rotate(0deg)' : 'rotate(180deg)' }"><path d="M18 15l-6-6-6 6" /></svg>
    </button>
    <div v-if="open" class="filter-bar-body" data-test="filter-body">
      <div class="filter-bar-field">
        <input :value="modelValue" class="filter-bar-input" data-test="search" :placeholder="placeholder" @input="$emit('update:modelValue', ($event.target as HTMLInputElement).value)" />
      </div>
      <slot />
    </div>
  </div>
</template>

<style scoped>
.filter-bar { margin-bottom: 1.25rem; padding-bottom: 1rem; border-bottom: 1px solid var(--c-border); }
.filter-bar-toggle { display: flex; align-items: center; gap: 0.75rem; width: 100%; padding: 0.75rem 0.15rem; text-align: left; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-xs); }
.filter-bar-toggle:focus-visible { outline: none; box-shadow: var(--ring); }
.filter-bar-title { display: inline-flex; align-items: center; gap: 0.4rem; font-weight: 700; color: var(--c-ink); }
.filter-bar-description { flex: 1; font-size: var(--fs-sm); color: var(--c-text-faint); }
.filter-bar-body { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.75rem; }
.filter-bar-field { flex: 1 1 14rem; }
.filter-bar-input { box-sizing: border-box; width: 100%; padding: 0.55rem 0.1rem; font: inherit; font-size: var(--fs-body); color: var(--c-text); background: none; border: none; border-bottom: 2px solid var(--c-accent-amber); border-radius: 0; outline: none; transition: border-color var(--dur-2) var(--ease); }
.filter-bar-input::placeholder { color: var(--c-text-faint); }
.filter-bar-input:focus { border-bottom-color: var(--c-primary); }

/* ---- Visual moderno ---- */
.filter-bar { padding: 0.25rem 1rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.filter-bar-field { position: relative; }
.filter-bar-field::before { content: ''; position: absolute; top: 50%; left: 0.9rem; width: 1rem; height: 1rem; transform: translateY(-50%); pointer-events: none; background: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='16' height='16' viewBox='0 0 24 24' fill='none' stroke='%236e3f75' stroke-width='2.2' stroke-linecap='round' stroke-linejoin='round'%3E%3Ccircle cx='11' cy='11' r='7'/%3E%3Cpath d='M20 20l-3.5-3.5'/%3E%3C/svg%3E") center / contain no-repeat; }
.filter-bar-input { padding: 0.65rem 1rem 0.65rem 2.5rem; background: var(--c-surface-2); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease); }
.filter-bar-input:focus { background: var(--c-surface); border-color: var(--c-primary); box-shadow: var(--ring); }
</style>
