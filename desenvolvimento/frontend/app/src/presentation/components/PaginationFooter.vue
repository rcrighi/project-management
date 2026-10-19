<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
import { PAGE_SIZES } from '@/domain/projects/Project'
const { tr } = useI18n()

const props = defineProps<{ total: number; page: number; pageSize: number }>()
const emit = defineEmits<{ 'update:page': [page: number]; 'update:pageSize': [size: number] }>()

const pages = computed(() => Math.max(1, Math.ceil(props.total / props.pageSize)))
/** Até 5 botões de página ao redor da atual. */
const visible = computed(() => {
  const start = Math.max(1, Math.min(props.page - 2, pages.value - 4))
  const end = Math.min(pages.value, start + 4)
  return Array.from({ length: end - start + 1 }, (_, i) => start + i)
})
const go = (n: number) => emit('update:page', Math.min(Math.max(1, n), pages.value))
</script>

<template>
  <div class="table-footer">
    <span class="total-registros" data-test="total">{{ tr('paginationFooter.totalDeRegistrosN', { n: String(total).padStart(5, '0') }) }}</span>
    <div class="pagination">
      <button class="page-btn" :disabled="page <= 1" :title="tr('paginationFooter.primeiraPagina')" data-test="page-first" @click="go(1)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M11 17l-5-5 5-5" /><path d="M18 17l-5-5 5-5" /></svg></button>
      <button class="page-btn" :disabled="page <= 1" :title="tr('paginationFooter.paginaAnterior')" data-test="page-prev" @click="go(page - 1)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M15 18l-6-6 6-6" /></svg></button>
      <button v-for="n in visible" :key="n" class="page-btn" :class="{ 'page-btn--active': n === page }" data-test="page-number" @click="go(n)">{{ n }}</button>
      <button class="page-btn" :disabled="page >= pages" :title="tr('paginationFooter.proximaPagina')" data-test="page-next" @click="go(page + 1)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M9 18l6-6-6-6" /></svg></button>
      <button class="page-btn" :disabled="page >= pages" :title="tr('paginationFooter.ultimaPagina')" data-test="page-last" @click="go(pages)"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M13 7l5 5-5 5" /><path d="M6 7l5 5-5 5" /></svg></button>
      <select class="app-field-select page-size-select" :value="pageSize" data-test="page-size" @change="emit('update:pageSize', Number(($event.target as HTMLSelectElement).value))">
        <option v-for="s in PAGE_SIZES" :key="s" :value="s">{{ s }}</option>
      </select>
    </div>
  </div>
</template>

<style scoped>
.table-footer { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; padding-top: 1rem; }
.total-registros { font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.pagination { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.page-btn { display: inline-flex; align-items: center; justify-content: center; min-width: 2.2rem; height: 2.2rem; padding: 0 0.4rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); cursor: pointer; background-color: var(--c-surface-2); border: 1px solid var(--c-border-strong); border-radius: var(--radius-xs); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease); }
.page-btn:not(:disabled):hover { background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.page-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.page-btn:disabled { cursor: not-allowed; opacity: 0.45; }
.page-btn--active, .page-btn--active:not(:disabled):hover { color: var(--c-primary); background-color: var(--c-primary-50); border-color: var(--c-primary); }
.page-size-select { width: auto; height: 2.2rem; padding: 0 1.9rem 0 0.6rem; font-weight: 600; border-radius: var(--radius-xs); }

/* ---- Visual moderno ---- */
.table-footer { margin-top: 0.5rem; padding: 0.75rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); }
.page-btn { border-radius: 50%; background: transparent; border-color: transparent; transition: all var(--dur-1) var(--ease); }
.page-btn--active, .page-btn--active:not(:disabled):hover { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; box-shadow: 0 6px 12px -5px #6e3f75b0; }
.page-size-select { border-radius: var(--radius-pill); }
</style>
