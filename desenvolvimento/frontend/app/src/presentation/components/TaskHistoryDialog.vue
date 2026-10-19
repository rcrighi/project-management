<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import {
  ADDED_ACTIONS, AUDIT_ACTION_COLORS, AUDIT_ACTION_LABELS, REMOVED_ACTIONS, FIELD_LABELS, auditToCsv, formatAuditValue,
  type AuditAction, type AuditEntry,
} from '@/domain/audit/Audit'
const { tr } = useI18n()

const props = defineProps<{ open: boolean; taskName: string; entries: AuditEntry[]; loading?: boolean; error?: string }>()
const emit = defineEmits<{ close: [] }>()

const filter = ref<AuditAction | 'all'>('all')
const user = ref('')
watch(() => props.open, (o) => { if (o) { filter.value = 'all'; user.value = '' } })

const actions = computed(() => [...new Set(props.entries.map((e) => e.action))])
const users = computed(() => [...new Set(props.entries.map((e) => e.changedBy))].sort())
const visible = computed(() => props.entries.filter((e) => (filter.value === 'all' || e.action === filter.value) && (!user.value || e.changedBy === user.value)))
const changeCount = computed(() => props.entries.reduce((n, e) => n + e.changes.length, 0))

const dateOf = (iso: string) => new Date(iso).toLocaleDateString(locale.value, { day: '2-digit', month: 'short', year: 'numeric' })
const timeOf = (iso: string) => new Date(iso).toLocaleTimeString(locale.value, { hour: '2-digit', minute: '2-digit', second: '2-digit' })
const initials = (name: string) => name.split(/[\s._-]+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('') || '?'
const label = (f: string) => FIELD_LABELS[f] ?? f

function exportCsv() {
  const blob = new Blob(['﻿' + auditToCsv(visible.value)], { type: 'text/csv;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = `historico-${props.taskName.replace(/[^\w-]+/g, '_').slice(0, 40) || 'tarefa'}.csv`
  a.click()
  URL.revokeObjectURL(url)
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="hi-backdrop" data-test="history-dialog" @click.self="emit('close')" @keydown.esc="emit('close')">
      <section class="hi" role="dialog" aria-modal="true" :aria-label="tr('taskHistoryDialog.historicoDeAlteracoes')">
        <header class="hi-head">
          <div>
            <p class="hi-kicker">{{ tr('taskHistoryDialog.auditoria') }}</p>
            <h2>{{ tr('taskHistoryDialog.historicoDeAlteracoes') }}</h2>
            <p class="hi-task" :title="taskName">{{ taskName }}</p>
          </div>
          <div class="hi-head-actions">
            <button type="button" class="hi-btn" :disabled="!visible.length" data-test="history-export" @click="exportCsv">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12" /><path d="M7 10l5 5 5-5" /><path d="M5 21h14" /></svg>CSV
            </button>
            <button type="button" class="hi-x" :aria-label="tr('common.fechar')" data-test="history-close" @click="emit('close')">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
            </button>
          </div>
        </header>

        <div class="hi-stats">
          <span><b>{{ entries.length }}</b> {{ entries.length === 1 ? 'evento' : 'eventos' }}</span>
          <span><b>{{ changeCount }}</b> {{ tr('taskHistoryDialog.camposAlterados') }}</span>
          <span><b>{{ users.length }}</b> {{ users.length === 1 ? 'usuário' : 'usuários' }}</span>
          <span class="hi-grow" />
          <select v-if="users.length > 1" v-model="user" class="app-field-select hi-select" :aria-label="tr('taskHistoryDialog.filtrarPorUsuario')"><option value="">{{ tr('taskHistoryDialog.todosOsUsuarios') }}</option><option v-for="u in users" :key="u" :value="u">{{ u }}</option></select>
        </div>
        <div v-if="actions.length > 1" class="hi-filters" role="group" :aria-label="tr('taskHistoryDialog.filtrarPorAcao')">
          <button type="button" :class="{ on: filter === 'all' }" @click="filter = 'all'">{{ tr('taskHistoryDialog.todas') }}</button>
          <button v-for="a in actions" :key="a" type="button" :class="{ on: filter === a }" :style="{ '--ac': AUDIT_ACTION_COLORS[a] }" @click="filter = filter === a ? 'all' : a">{{ AUDIT_ACTION_LABELS[a] }}</button>
        </div>

        <div class="hi-body">
          <p v-if="loading" class="hi-empty">{{ tr('taskHistoryDialog.carregandoHistorico') }}</p>
          <p v-else-if="error" class="hi-empty hi-empty--err" role="alert" data-test="history-error">{{ error }}</p>
          <p v-else-if="!entries.length" class="hi-empty" data-test="history-empty">{{ tr('taskHistoryDialog.nenhumaAlteracaoRegistradaParaEsta') }}</p>
          <p v-else-if="!visible.length" class="hi-empty">{{ tr('taskHistoryDialog.nenhumEventoParaOsFiltros') }}</p>

          <ol v-else class="hi-list" data-test="history-list">
            <li v-for="e in visible" :key="e.id" class="hi-item" :style="{ '--ac': AUDIT_ACTION_COLORS[e.action] }" data-test="history-item">
              <span class="hi-dot" />
              <article class="hi-card">
                <header class="hi-meta">
                  <span class="hi-action">{{ AUDIT_ACTION_LABELS[e.action] }}</span>
                  <span class="hi-user"><i class="hi-avatar">{{ initials(e.changedBy) }}</i>{{ e.changedBy }}</span>
                  <time :datetime="e.at" class="hi-when">{{ dateOf(e.at) }} · {{ timeOf(e.at) }}</time>
                </header>
                <table v-if="e.changes.length" class="hi-diff">
                  <tbody>
                    <tr v-for="c in e.changes" :key="c.field">
                      <th>{{ label(c.field) }}</th>
                      <td v-if="ADDED_ACTIONS.includes(e.action)" class="hi-new" colspan="2">{{ formatAuditValue(c.field, c.to) }}</td>
                      <td v-else-if="REMOVED_ACTIONS.includes(e.action)" class="hi-old" colspan="2">{{ formatAuditValue(c.field, c.from) }}</td>
                      <template v-else>
                        <td class="hi-old">{{ formatAuditValue(c.field, c.from) }}</td>
                        <td class="hi-new"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12h14" /><path d="M13 6l6 6-6 6" /></svg>{{ formatAuditValue(c.field, c.to) }}</td>
                      </template>
                    </tr>
                  </tbody>
                </table>
              </article>
            </li>
          </ol>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
@keyframes hi-in { from { opacity: 0; transform: translateY(14px) scale(0.98); } to { opacity: 1; transform: none; } }
.hi-backdrop { position: fixed; inset: 0; z-index: 70; display: flex; align-items: center; justify-content: center; padding: 1rem; background: radial-gradient(80% 80% at 50% 0%, #43234a99, #151515d0); backdrop-filter: blur(6px); }
.hi { display: flex; flex-direction: column; width: 48rem; max-width: 100%; max-height: calc(100vh - 2rem); overflow: hidden; background: var(--c-canvas); border: 1px solid #ffffff2e; border-radius: var(--radius-lg); box-shadow: 0 30px 80px -20px #000000a0; animation: hi-in 0.25s var(--ease); }
.hi-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 1rem; padding: 1.1rem 1.5rem; color: #fff; background: radial-gradient(120% 160% at 0% 0%, #8a52a3 0%, transparent 60%), linear-gradient(135deg, #5a2f66, #2b1531); }
.hi-kicker { margin: 0; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.1em; text-transform: uppercase; opacity: 0.75; }
.hi-head h2 { margin: 0; font-size: 1.4rem; font-weight: 800; letter-spacing: -0.02em; }
.hi-task { margin: 0.1rem 0 0; max-width: 32rem; overflow: hidden; font-size: var(--fs-sm); text-overflow: ellipsis; white-space: nowrap; opacity: 0.85; }
.hi-head-actions { display: flex; align-items: center; gap: 0.5rem; }
.hi-btn { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.35rem 0.85rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: #fff; cursor: pointer; background: #ffffff1f; border: 1px solid #ffffff33; border-radius: var(--radius-pill); transition: background-color var(--dur-1) var(--ease); }
.hi-btn:hover:not(:disabled) { background: #ffffff38; }
.hi-btn:disabled { opacity: 0.4; cursor: not-allowed; }
.hi-x { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: #fff; cursor: pointer; background: #ffffff1f; border: 0; border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.hi-x:hover { background: #ffffff40; transform: rotate(90deg); }

.hi-stats { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1.25rem; padding: 0.7rem 1.5rem; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface); border-bottom: 1px solid var(--c-border); }
.hi-stats b { color: var(--c-primary); }
.hi-grow { flex: 1; }
.hi-select { width: auto; padding-top: 0.3rem; padding-bottom: 0.3rem; border-radius: var(--radius-pill); }
.hi-filters { display: flex; flex-wrap: wrap; gap: 0.35rem; padding: 0.6rem 1.5rem 0; }
.hi-filters button { --ac: var(--c-primary); padding: 0.2rem 0.7rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.hi-filters button:hover { color: var(--ac); border-color: var(--ac); }
.hi-filters button.on { color: #fff; background: var(--ac); border-color: var(--ac); }

.hi-body { flex: 1; min-height: 0; padding: 1rem 1.5rem 1.25rem; overflow-y: auto; }
.hi-empty { margin: 0; padding: 2.5rem 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); }
.hi-empty--err { color: var(--c-danger); }
.hi-list { position: relative; display: flex; flex-direction: column; gap: 0.8rem; margin: 0; padding: 0; list-style: none; }
.hi-list::before { content: ''; position: absolute; top: 0.5rem; bottom: 0.5rem; left: 0.45rem; width: 2px; background: linear-gradient(180deg, var(--c-border-strong), transparent); }
.hi-item { position: relative; display: flex; gap: 0.9rem; }
.hi-dot { z-index: 1; flex: none; width: 0.95rem; height: 0.95rem; margin-top: 0.85rem; background: var(--ac); border: 3px solid var(--c-canvas); border-radius: 50%; box-shadow: 0 0 0 2px var(--ac); }
.hi-card { flex: 1; min-width: 0; padding: 0.75rem 0.95rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 3px solid var(--ac); border-radius: var(--radius-md); box-shadow: var(--shadow-xs); }
.hi-meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.3rem 0.8rem; margin-bottom: 0.5rem; font-size: var(--fs-xs); }
.hi-action { padding: 0.1rem 0.6rem; font-weight: 800; color: var(--ac); background: color-mix(in srgb, var(--ac) 13%, transparent); border-radius: var(--radius-pill); }
.hi-user { display: inline-flex; align-items: center; gap: 0.4rem; font-weight: 700; color: var(--c-ink); }
.hi-avatar { display: inline-flex; align-items: center; justify-content: center; width: 1.4rem; height: 1.4rem; font-size: 0.6rem; font-style: normal; font-weight: 800; color: var(--c-primary); background: var(--c-primary-50); border-radius: 50%; }
.hi-when { margin-left: auto; font-variant-numeric: tabular-nums; color: var(--c-text-faint); }
.hi-diff { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
.hi-diff th, .hi-diff td { padding: 0.3rem 0.5rem; vertical-align: top; text-align: left; border-top: 1px solid var(--c-border); }
.hi-diff tr:first-child th, .hi-diff tr:first-child td { border-top: 0; }
.hi-diff th { width: 9.5rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); white-space: nowrap; }
.hi-diff td { white-space: pre-wrap; }
.hi-old { color: var(--c-danger); background: #c9302c0d; text-decoration: line-through; text-decoration-color: #c9302c66; overflow-wrap: anywhere; }
.hi-new { color: var(--t-ok-fg); background: #2e9e6b12; overflow-wrap: anywhere; }
.hi-new svg { margin-right: 0.4rem; vertical-align: -1px; opacity: 0.6; }
.hi-diff td[colspan] { text-decoration: none; }
@media (prefers-reduced-motion: reduce) { .hi { animation: none; } }

/* ---- Responsivo ---- */
@media (max-width: 640px) {
  .hi { width: 100%; height: 100%; max-height: 100%; border-radius: 0; }
  .hi-backdrop { padding: 0; }
}
@media (max-width: 640px) {
  .hi-head, .hi-stats, .hi-body { padding-left: 1rem; padding-right: 1rem; }
  .hi-filters { padding: 0.6rem 1rem 0; }
  .hi-diff th { width: 6rem; white-space: normal; }
  .hi-when { margin-left: 0; }
}
</style>
