<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed } from 'vue'
import { assigneesOf, delayRisk, initials } from '@/domain/boards/Board'
import { formatBR, todayISO } from '@/domain/schedules/dates'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'
const { tr, tl } = useI18n()

/** Aba "Tarefas" da fase: todas as tarefas (e subfases) que fazem parte dela, com andamento e atalho para abrir cada uma. */
const props = defineProps<{ phase: ScheduleTask; tasks: ScheduleTask[]; columns: BoardColumnDef[] }>()
const emit = defineEmits<{ open: [taskId: string] }>()

const today = todayISO()
const leaves = computed(() => props.tasks.filter((t) => !t.isSummary))
const stats = computed(() => {
  const done = leaves.value.filter((t) => t.percentComplete >= 100).length
  const doing = leaves.value.filter((t) => t.percentComplete > 0 && t.percentComplete < 100).length
  const late = leaves.value.filter((t) => t.percentComplete < 100 && t.finish < today).length
  const risk = leaves.value.filter((t) => riskOf(t)).length
  return { total: leaves.value.length, done, doing, todo: leaves.value.length - done - doing, late, risk }
})
const column = (id: string | null) => props.columns.find((c) => c.id === id)
const indent = (t: ScheduleTask) => Math.max(0, t.level - props.phase.level - 1)
const riskOf = (t: ScheduleTask) => (isLate(t) ? null : delayRisk({ start: t.start, finish: t.finish, percentComplete: t.percentComplete, isMilestone: t.isMilestone, isPhase: t.isSummary }, today))
const isLate = (t: ScheduleTask) => t.percentComplete < 100 && t.finish < today
</script>

<template>
  <section class="pt" data-test="phase-tasks">
    <div class="pt-stats">
      <div class="pt-stat"><b>{{ stats.total }}</b><span>{{ tr('common.tarefas') }}</span></div>
      <div class="pt-stat pt-stat--done"><b>{{ stats.done }}</b><span>{{ tr('phaseTasksPanel.concluidas') }}</span></div>
      <div class="pt-stat pt-stat--doing"><b>{{ stats.doing }}</b><span>{{ tr('phaseTasksPanel.emAndamento') }}</span></div>
      <div class="pt-stat"><b>{{ stats.todo }}</b><span>{{ tr('phaseTasksPanel.aFazer') }}</span></div>
      <div class="pt-stat" :class="{ 'pt-stat--risk': stats.risk }"><b>{{ stats.risk }}</b><span>{{ tr('phaseTasksPanel.emRisco') }}</span></div>
      <div class="pt-stat" :class="{ 'pt-stat--late': stats.late }"><b>{{ stats.late }}</b><span>{{ tr('phaseTasksPanel.atrasadas') }}</span></div>
    </div>

    <p v-if="!tasks.length" class="pt-empty" data-test="phase-tasks-empty">{{ tr('phaseTasksPanel.estaFaseAindaNaoTem') }}</p>

    <ul v-else class="pt-list">
      <li v-for="t in tasks" :key="t.id" :style="{ '--indent': indent(t) }">
        <button type="button" class="pt-row" :class="{ 'is-summary': t.isSummary, 'is-done': t.percentComplete >= 100, 'is-late': isLate(t), 'is-risk': !!riskOf(t) }" data-test="phase-task" @click="emit('open', t.id)">
          <i class="pt-bar" :style="{ background: column(t.columnId)?.color ?? '#b2b2b2' }" />
          <span class="pt-id">#{{ t.rowNumber }}</span>
          <span class="pt-main">
            <span class="pt-name">
              <svg v-if="t.isSummary" width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 7a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V7z" /></svg>
              <svg v-else-if="t.isMilestone" width="12" height="12" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2l10 10-10 10L2 12z" /></svg>
              <svg v-else width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5 9-10" /></svg>
              <span class="pt-title">{{ t.name }}</span>
              <span v-if="riskOf(t)" class="pt-risk" data-test="task-risk" :title="tr('phaseTasksPanel.riscoDeAtrasoNDo', { n: riskOf(t)!.expectedPercent, percentComplete: t.percentComplete, n2: riskOf(t)!.gap })">
                <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ tr('phaseTasksPanel.risco') }}
              </span>
              <span v-if="isLate(t)" class="pt-late" data-test="task-late" :title="tr('phaseTasksPanel.prazoVencidoEmN', { n: formatBR(t.finish) })">
                <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 2 21h20L12 3z" /><path d="M12 10v5" /><path d="M12 18h.01" /></svg>{{ tr('phaseTasksPanel.atrasada') }}
              </span>
            </span>
            <span class="pt-track" aria-hidden="true"><i :style="{ width: `${t.percentComplete}%` }" /></span>
          </span>
          <span class="pt-state" :style="{ '--accent': column(t.columnId)?.color ?? '#b2b2b2' }"><i />{{ column(t.columnId)?.name ?? '—' }}</span>
          <span class="pt-people" :title="assigneesOf(t.resourceNames).join(', ') || tl('Sem responsável')">
            <span v-for="a in assigneesOf(t.resourceNames).slice(0, 3)" :key="a" class="pt-avatar">{{ initials(a) }}</span>
            <span v-if="!assigneesOf(t.resourceNames).length" class="pt-avatar pt-avatar--none">–</span>
          </span>
          <span class="pt-date" :class="{ 'is-late': isLate(t) }" :title="isLate(t) ? tl('Prazo vencido') : tl('Término')">{{ formatBR(t.finish).slice(0, 5) }}</span>
          <span class="pt-pct">{{ t.percentComplete }}%</span>
        </button>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.pt { display: flex; flex-direction: column; gap: 0.9rem; }
.pt-stats { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 0.6rem; }
.pt-stat { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.7rem 0.85rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.pt-stat b { font-size: 1.4rem; font-weight: 800; line-height: 1.1; letter-spacing: -0.02em; font-variant-numeric: tabular-nums; color: var(--c-ink); }
.pt-stat span { font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); }
.pt-stat--done b { color: #2b7a2b; }
.pt-stat--doing b { color: #0a6fb8; }
.pt-stat--risk { background: #fff8e0; border-color: var(--t-warn-bd); }
.pt-stat--risk b { color: #a87400; }
.pt-stat--late { background: var(--c-danger-bg); border-color: var(--c-danger-border); }
.pt-stat--late b { color: var(--c-danger); }
.pt-empty { margin: 0; padding: 2rem 1rem; text-align: center; font-size: var(--fs-sm); color: var(--c-text-muted); background: var(--c-surface); border: 1.5px dashed var(--c-border-strong); border-radius: var(--radius-lg); }
.pt-list { display: flex; flex-direction: column; gap: 0.45rem; margin: 0; padding: 0; list-style: none; }
.pt-list li { padding-left: calc(var(--indent, 0) * 1.4rem); }
.pt-row { position: relative; display: grid; grid-template-columns: auto auto minmax(0, 1fr) auto auto auto 2.6rem; align-items: center; gap: 0.75rem; width: 100%; padding: 0.65rem 0.85rem 0.65rem 1rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); box-shadow: var(--shadow-xs); transition: transform var(--dur-2) var(--ease), box-shadow var(--dur-2) var(--ease), border-color var(--dur-2); }
.pt-row:hover { border-color: color-mix(in srgb, var(--c-primary) 45%, var(--c-border)); box-shadow: 0 10px 22px -12px #6e3f7560; transform: translateY(-1px); }
.pt-row:focus-visible { outline: none; box-shadow: var(--ring); }
.pt-row.is-late { background: color-mix(in srgb, var(--c-danger-solid) 5%, var(--c-surface)); border-color: var(--c-danger-border); }
.pt-row.is-late .pt-bar { background: var(--c-danger-solid) !important; }
.pt-row.is-late .pt-track i { background: var(--c-danger-solid); }
.pt-row.is-risk { background: color-mix(in srgb, #ffc928 9%, var(--c-surface)); border-color: var(--t-warn-bd); }
.pt-row.is-risk .pt-bar { background: #ffc928 !important; }
.pt-row.is-risk .pt-track i { background: #e6a800; }
.pt-risk { display: inline-flex; flex: none; align-items: center; gap: 0.25rem; padding: 0.08rem 0.5rem 0.08rem 0.4rem; font-size: 0.64rem; font-weight: 800; letter-spacing: 0.03em; text-transform: uppercase; color: #5c4200; background: #ffc928; border-radius: var(--radius-pill); }
.pt-late { display: inline-flex; flex: none; align-items: center; gap: 0.25rem; padding: 0.08rem 0.5rem 0.08rem 0.4rem; font-size: 0.64rem; font-weight: 800; letter-spacing: 0.03em; text-transform: uppercase; color: #fff; background: var(--c-danger-solid); border-radius: var(--radius-pill); }
.pt-row.is-summary { background: var(--c-surface-2); }
.pt-row.is-summary .pt-title { font-weight: 800; }
.pt-bar { position: absolute; inset: 0 auto 0 0; width: 4px; }
.pt-id { font-size: var(--fs-xs); font-weight: 700; font-variant-numeric: tabular-nums; color: var(--c-text-faint); }
.pt-main { display: flex; flex-direction: column; gap: 0.35rem; min-width: 0; }
.pt-name { display: flex; align-items: center; gap: 0.4rem; min-width: 0; color: var(--c-text-muted); }
.pt-title { overflow: hidden; font-size: var(--fs-sm); font-weight: 700; text-overflow: ellipsis; white-space: nowrap; color: var(--c-ink); }
.is-done .pt-title { color: var(--c-text-muted); text-decoration: line-through; text-decoration-color: #0003; }
.pt-track { height: 4px; overflow: hidden; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.pt-track i { display: block; height: 100%; background: linear-gradient(90deg, #8a52a3, var(--c-primary)); border-radius: inherit; transition: width 0.3s var(--ease); }
.pt-state { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.15rem 0.6rem; font-size: 0.7rem; font-weight: 700; white-space: nowrap; color: color-mix(in srgb, var(--accent) 70%, #151515); background: color-mix(in srgb, var(--accent) 16%, #fff); border-radius: var(--radius-pill); }
.pt-state i { width: 0.5rem; height: 0.5rem; background: var(--accent); border-radius: 50%; }
.pt-people { display: inline-flex; }
.pt-avatar { display: inline-flex; align-items: center; justify-content: center; width: 1.55rem; height: 1.55rem; font-size: 0.58rem; font-weight: 800; color: #fff; background: linear-gradient(135deg, #6e3f75, #a672b3); border: 2px solid var(--c-surface); border-radius: 50%; }
.pt-avatar + .pt-avatar { margin-left: -0.45rem; }
.pt-avatar:nth-child(2) { background: linear-gradient(135deg, #c65d3b, #e6935f); }
.pt-avatar:nth-child(3) { background: linear-gradient(135deg, #3f7a6e, #6fb3a0); }
.pt-avatar--none { color: var(--c-text-faint); background: var(--c-surface-3) !important; }
.pt-date { font-size: 0.72rem; font-weight: 600; font-variant-numeric: tabular-nums; color: var(--c-text-muted); }
.pt-date.is-late { font-weight: 800; color: var(--c-danger); }
.pt-pct { font-size: var(--fs-xs); font-weight: 800; text-align: right; font-variant-numeric: tabular-nums; color: var(--c-primary); }
@media (max-width: 700px) {
  .pt-stats { grid-template-columns: repeat(3, minmax(0, 1fr)); }
  .pt-row { grid-template-columns: auto minmax(0, 1fr) auto; }
  .pt-state, .pt-people, .pt-date { display: none; }
}
</style>
