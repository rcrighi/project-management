<script setup lang="ts">
import { useI18n } from '../i18n'
import type { ImpactInput } from '@/domain/impacts/Impact'
import type { ScheduleTask } from '@/domain/schedules/Schedule'
import TaskImpactsPanel from './TaskImpactsPanel.vue'
const { tr } = useI18n()

defineProps<{ open: boolean; task: ScheduleTask | null; saving?: boolean; error?: string }>()
const emit = defineEmits<{
  close: []
  add: [taskId: string, input: ImpactInput]
  update: [id: string, input: ImpactInput, resolved: boolean]
  remove: [id: string]
}>()
</script>

<template>
  <Teleport to="body">
    <div v-if="open && task" class="dlg-backdrop" data-test="impacts-dialog" @click.self="emit('close')">
      <div class="dlg" role="dialog" aria-modal="true" :aria-label="tr('impactsDialog.impactosDaAtividadeName', { name: task.name })">
        <header class="dlg-head">
          <div>
            <p class="dlg-eyebrow">{{ tr('impactsDialog.atividadeRownumber', { rowNumber: task.rowNumber }) }}</p>
            <h2 data-test="impacts-dialog-title">{{ task.name }}</h2>
          </div>
          <button type="button" class="dlg-x" :aria-label="tr('common.fechar')" data-test="impacts-dialog-close" @click="emit('close')">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
        </header>
        <div class="dlg-body">
          <TaskImpactsPanel
            :impacts="task.impacts ?? []" :saving="saving" :error="error"
            @add="(input) => emit('add', task!.id, input)" @update="(id, input, resolved) => emit('update', id, input, resolved)" @remove="(id) => emit('remove', id)"
          />
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.dlg-backdrop { position: fixed; inset: 0; z-index: 65; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.dlg { display: flex; flex-direction: column; width: 40rem; max-width: 100%; max-height: calc(100vh - 2rem); overflow: hidden; background: var(--c-surface); border: 1px solid var(--c-border); border-top: 4px solid #c9302c; border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.dlg-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 1rem; padding: 1rem 1.25rem 0.6rem; }
.dlg-eyebrow { margin: 0; font-size: 0.68rem; font-weight: 700; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-faint); }
.dlg-head h2 { margin: 0; font-size: 1.15rem; font-weight: 800; line-height: 1.3; color: var(--c-ink); }
.dlg-x { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); }
.dlg-x:hover { background: var(--c-surface-3); }
.dlg-body { padding: 0.4rem 1.25rem 1.25rem; overflow-y: auto; }

/* ---- Responsivo ---- */
@media (max-width: 640px) {
  .dlg { width: 100%; height: 100%; max-height: 100%; border-radius: 0; }
}
</style>
