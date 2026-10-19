<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, ref, watch } from 'vue'
import { formatBR } from '@/domain/schedules/dates'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'
import type { ImpactInput, ImpactReason } from '@/domain/impacts/Impact'
import { formatDuration, formatPredecessors } from '@/domain/schedules/ScheduleRules'
import type { CommentInput, TaskComment } from '@/domain/comments/Comment'
import type { MentionableUser } from '@/domain/mentions/Mention'
import type { AuditEntry } from '@/domain/audit/Audit'
import type { Resource } from '@/domain/resources/Resource'
import ResourcePicker from './ResourcePicker.vue'
import TaskHistoryDialog from './TaskHistoryDialog.vue'
import TaskCommentsPanel from './TaskCommentsPanel.vue'
import TaskImpactsPanel from './TaskImpactsPanel.vue'
import PhaseTasksPanel from './PhaseTasksPanel.vue'
import TaskAttachmentsPanel from './TaskAttachmentsPanel.vue'
import TaskChecklistPanel from './TaskChecklistPanel.vue'
import { checklistProgress, type ChecklistInput, type ChecklistItem } from '@/domain/checklists/Checklist'
import type { AttachmentInput, AttachmentUpdate, TaskAttachment } from '@/domain/attachments/Attachment'
const { tr, tl } = useI18n()

export interface TaskForm {
  name: string
  duration: string
  start: string
  percent: number
  resources: string
  notes: string
  predecessors: string
}

const props = defineProps<{ open: boolean; task: ScheduleTask | null; columns: BoardColumnDef[]; parentName: string | null; error?: string; saving?: boolean; impactError?: string; impactReasons?: ImpactReason[]; impactSaving?: boolean; comments?: TaskComment[]; commentsLoading?: boolean; commentsSaving?: boolean; commentsError?: string; mentionUsers?: MentionableUser[]; history?: AuditEntry[]; historyLoading?: boolean; historyError?: string; resourceOptions?: Resource[]; quickCreateResource?: (name: string) => Promise<Resource>; phaseTasks?: ScheduleTask[]; checklist?: ChecklistItem[]; checklistLoading?: boolean; checklistSaving?: boolean; checklistError?: string; attachments?: TaskAttachment[]; attachmentsLoading?: boolean; attachmentsSaving?: boolean; attachmentsError?: string }>()
const emit = defineEmits<{
  'manage-resources': []
  close: []
  save: [form: TaskForm]
  column: [columnId: string]
  delete: []
  'impact-add': [taskId: string, input: ImpactInput]
  'impact-update': [id: string, input: ImpactInput, resolved: boolean]
  'impact-remove': [id: string]
  'reason-add': [name: string]
  'reason-update': [id: string, name: string]
  'reason-remove': [id: string]
  'comment-add': [taskId: string, input: CommentInput]
  'comment-update': [id: string, input: CommentInput]
  'comment-remove': [id: string]
  history: [taskId: string]
  'open-task': [taskId: string]
  'checklist-add': [taskId: string, input: ChecklistInput]
  'checklist-update': [id: string, input: ChecklistInput]
  'checklist-remove': [id: string]
  'attachment-add': [taskId: string, input: AttachmentInput]
  'attachment-update': [id: string, input: AttachmentUpdate]
  'attachment-remove': [id: string]
  'attachment-download': [attachment: TaskAttachment]
}>()

const form = reactive<TaskForm>({ name: '', duration: '', start: '', percent: 0, resources: '', notes: '', predecessors: '' })

watch(() => [props.open, props.task?.id] as const, ([open]) => {
  if (!open || !props.task) return
  const t = props.task
  Object.assign(form, {
    name: t.name, duration: formatDuration(t.durationDays), start: t.start, percent: t.percentComplete,
    resources: t.resourceNames, notes: t.notes, predecessors: formatPredecessors(t.predecessors),
  })
}, { immediate: true })

// fases têm uma aba extra com as tarefas que fazem parte delas
const tab = ref<'details' | 'tasks' | 'files' | 'checklist'>('details')
const checkProgress = computed(() => checklistProgress(props.checklist ?? []))
watch(() => [props.open, props.task?.id] as const, () => { tab.value = 'details' })
const taskTotal = computed(() => (props.phaseTasks ?? []).filter((t) => !t.isSummary).length)

const showHistory = ref(false)
watch(() => props.open, (o) => { if (!o) showHistory.value = false })
function openHistory() { showHistory.value = true; emit('history', props.task!.id) }

const QUICK = [0, 25, 50, 75, 100]
const colorOf = (columnId: string | null) => props.columns.find((c) => c.id === columnId)?.color ?? '#b2b2b2'
</script>

<template>
  <Teleport to="body">
    <div v-if="open && task" class="wi-backdrop" data-test="task-dialog" @click.self="emit('close')">
      <form class="wi" novalidate @submit.prevent="emit('save', { ...form })">
        <header class="wi-head">
          <div class="wi-head-top">
            <span class="wi-type"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M9 11l3 3 8-8" /><path d="M20 12v7a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2h9" /></svg>{{ task.isMilestone ? tl('Marco') : tl('Tarefa') }} #{{ task.rowNumber }}</span>
            <span v-if="task.isSummary" class="wi-crumb" :title="tr('taskDialog.datasDuracaoESaoCalculados')">{{ tr('taskDialog.faseCalculadoPelasSubtarefas') }}</span>
            <span v-else-if="parentName" class="wi-crumb" :title="parentName">{{ tr('taskDialog.emParentname', { parentName }) }}</span>
            <span class="wi-grow" />
            <span class="wi-badge"><i class="wi-dot-s" :style="{ background: colorOf(task.columnId) }" />{{ columns.find((c) => c.id === task!.columnId)?.name ?? '—' }}</span>
            <button type="button" class="wi-x" :aria-label="tr('common.fechar')" data-test="dialog-close" @click="emit('close')">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
            </button>
          </div>
          <input v-model="form.name" class="wi-title" data-test="dialog-name" :placeholder="tr('taskDialog.tituloDaTarefa')" :aria-label="tr('taskDialog.titulo')" />
          <div class="wi-tabs" role="tablist" :aria-label="tr('taskDialog.secoesDoItem')">
            <button type="button" role="tab" class="wi-tab" :class="{ 'is-active': tab === 'details' }" :aria-selected="tab === 'details'" data-test="tab-details" @click="tab = 'details'">{{ tr('taskDialog.detalhes') }}</button>
            <button type="button" role="tab" class="wi-tab" :class="{ 'is-active': tab === 'checklist' }" :aria-selected="tab === 'checklist'" data-test="tab-checklist" @click="tab = 'checklist'">{{ tr('taskDialog.subTarefas') }}<span class="wi-tab-n">{{ checkProgress.done }}/{{ checkProgress.total }}</span></button>
            <button type="button" role="tab" class="wi-tab" :class="{ 'is-active': tab === 'files' }" :aria-selected="tab === 'files'" data-test="tab-files" @click="tab = 'files'">{{ tr('taskDialog.anexos') }}<span class="wi-tab-n">{{ attachments?.length ?? 0 }}</span></button>
            <button v-if="task.isSummary" type="button" role="tab" class="wi-tab" :class="{ 'is-active': tab === 'tasks' }" :aria-selected="tab === 'tasks'" data-test="tab-tasks" @click="tab = 'tasks'">{{ tr('common.tarefas2') }}<span class="wi-tab-n">{{ taskTotal }}</span></button>
          </div>
          <div class="wi-meter" aria-hidden="true"><i :style="{ width: `${Math.min(100, Math.max(0, form.percent || 0))}%` }" /></div>
        </header>

        <div class="wi-body">
          <div v-if="task.isSummary && tab === 'tasks'" class="wi-tasks">
            <PhaseTasksPanel :phase="task" :tasks="phaseTasks ?? []" :columns="columns" @open="(id) => emit('open-task', id)" />
          </div>
          <div v-if="tab === 'checklist'" class="wi-tasks">
            <TaskChecklistPanel
              :items="checklist ?? []" :loading="checklistLoading" :saving="checklistSaving" :error="checklistError"
              @add="(input) => emit('checklist-add', task!.id, input)" @update="(id, input) => emit('checklist-update', id, input)" @remove="(id) => emit('checklist-remove', id)"
            />
          </div>
          <div v-if="tab === 'files'" class="wi-tasks">
            <TaskAttachmentsPanel
              :attachments="attachments ?? []" :loading="attachmentsLoading" :saving="attachmentsSaving" :error="attachmentsError"
              @add="(input) => emit('attachment-add', task!.id, input)" @update="(id, input) => emit('attachment-update', id, input)" @remove="(id) => emit('attachment-remove', id)" @download="(a) => emit('attachment-download', a)"
            />
          </div>
          <div v-show="tab === 'details'" class="wi-main">
            <section class="wi-card">
              <h3 class="wi-card-title"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 6h16M4 12h16M4 18h10" /></svg>{{ tr('common.descricao') }}</h3>
              <textarea v-model="form.notes" data-test="dialog-notes" class="app-field-input wi-notes" rows="6" :placeholder="tr('taskDialog.descrevaAAtividadeCriteriosDe')" :aria-label="tr('common.descricao')" />
            </section>

            <p v-if="error" class="wi-erro" role="alert" data-test="dialog-error">{{ error }}</p>

            <div class="wi-card">
              <TaskCommentsPanel
                :comments="comments ?? []" :loading="commentsLoading" :saving="commentsSaving" :error="commentsError" :mention-users="mentionUsers ?? []"
                @add="(input) => emit('comment-add', task!.id, input)" @update="(id, input) => emit('comment-update', id, input)" @remove="(id) => emit('comment-remove', id)"
              />
            </div>

            <div class="wi-card"><TaskImpactsPanel
              :impacts="task.impacts ?? []" :reasons="impactReasons ?? []" :saving="impactSaving" :error="impactError"
              @add="(input) => emit('impact-add', task!.id, input)" @update="(id, input, resolved) => emit('impact-update', id, input, resolved)" @remove="(id) => emit('impact-remove', id)"
              @reason-add="(name) => emit('reason-add', name)" @reason-update="(id, name) => emit('reason-update', id, name)" @reason-remove="(id) => emit('reason-remove', id)"
            /></div>
          </div>

          <aside v-show="tab === 'details'" class="wi-side">
            <section class="wi-card">
              <h3 class="wi-card-title"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="4" /><path d="M4 21a8 8 0 0 1 16 0" /></svg>{{ tr('taskDialog.estadoEResponsavel') }}</h3>
              <label class="wi-field">
                <span>{{ tr('taskDialog.estado') }}</span>
                <span class="wi-state">
                  <i class="wi-dot" :style="{ background: colorOf(task.columnId) }" />
                  <select :value="task.columnId" data-test="dialog-status" class="app-field-select" :disabled="task.isSummary" @change="emit('column', ($event.target as HTMLSelectElement).value)">
                    <option v-for="c in columns" :key="c.id" :value="c.id">{{ c.name }}</option>
                  </select>
                </span>
              </label>
              <label class="wi-field"><span>{{ tr('common.responsavel') }}</span><ResourcePicker v-if="resourceOptions" data-test="dialog-resources" class="wi-picker" :model-value="form.resources" :options="resourceOptions" :quick-create="quickCreateResource" @commit="form.resources = $event" @manage="emit('manage-resources')" /><input v-else v-model="form.resources" data-test="dialog-resources" class="app-field-input" :placeholder="tr('taskDialog.nomeSepareVariosComVirgula')" /></label>
              <label class="wi-field"><span>{{ tr('taskDialog.itemPai') }}</span><input class="app-field-input" :value="parentName ?? tl('— (sem item pai)')" disabled /></label>
            </section>

            <section class="wi-card">
              <h3 class="wi-card-title"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4" width="18" height="17" rx="2" /><path d="M3 9h18M8 2v4M16 2v4" /></svg>{{ tr('taskDialog.planejamento') }}</h3>
              <div class="wi-row">
                <label class="wi-field"><span>{{ tr('taskDialog.inicio') }}</span><input v-model="form.start" data-test="dialog-start" class="app-field-input" type="date" :disabled="task.isSummary" /></label>
                <label class="wi-field"><span>{{ tr('common.duracao') }}</span><input v-model="form.duration" data-test="dialog-duration" class="app-field-input" :disabled="task.isSummary" /></label>
              </div>
              <div class="wi-finish"><span>{{ tr('taskDialog.terminoCalculado') }}</span><b>{{ formatBR(task.finish) }}</b></div>
              <label class="wi-field"><span>{{ tr('taskDialog.predecessoras') }}</span><input v-model="form.predecessors" data-test="dialog-pred" class="app-field-input" :placeholder="tr('taskDialog.ex23ss1d')" :disabled="task.isSummary" /></label>
            </section>

            <section class="wi-card">
              <h3 class="wi-card-title"><svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 20V10M10 20V4M16 20v-7M22 20H2" /></svg>{{ tr('taskDialog.progresso') }}</h3>
              <div class="wi-pct">
                <input v-model.number="form.percent" class="wi-range" type="range" min="0" max="100" step="5" :aria-label="tr('taskDialog.progresso')" :disabled="task.isSummary" />
                <span class="wi-pct-num"><input v-model.number="form.percent" data-test="dialog-percent" class="app-field-input" type="number" min="0" max="100" :aria-label="tr('taskDialog.concluido')" :disabled="task.isSummary" />%</span>
              </div>
              <div class="wi-quick">
                <button v-for="q in QUICK" :key="q" type="button" :class="{ on: form.percent === q }" :disabled="task.isSummary" @click="form.percent = q">{{ q }}%</button>
              </div>
            </section>
          </aside>
        </div>

        <footer class="wi-foot">
          <button type="button" class="wi-hist" data-test="dialog-history" @click="openHistory">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 12a9 9 0 1 0 3-6.7L3 8" /><path d="M3 3v5h5" /><path d="M12 7v5l3 2" /></svg>{{ tr('taskDialog.historico') }}
          </button>
          <button type="button" class="wi-del" data-test="dialog-delete" @click="emit('delete')">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>{{ tr('common.excluir') }}
          </button>
          <span class="wi-grow" />
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn wi-save" data-test="dialog-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar e fechar') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
  <TaskHistoryDialog :open="showHistory && !!task" :task-name="task?.name ?? ''" :entries="history ?? []" :loading="historyLoading" :error="historyError" @close="showHistory = false" />
</template>

<style scoped>
@keyframes wi-in { from { opacity: 0; transform: translateY(14px) scale(0.98); } to { opacity: 1; transform: none; } }
.wi-backdrop { position: fixed; inset: 0; z-index: 60; display: flex; align-items: center; justify-content: center; padding: 1rem; background: radial-gradient(80% 80% at 50% 0%, #43234a99, #151515cc); backdrop-filter: blur(6px); }
.wi { display: flex; flex-direction: column; width: 66rem; max-width: 100%; max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-canvas); border: 1px solid #ffffff2e; border-radius: var(--radius-lg); box-shadow: 0 30px 80px -20px #000000a0; animation: wi-in 0.25s var(--ease); }

.wi-head { padding: 0.9rem 1.5rem 0; color: #fff; background: radial-gradient(120% 160% at 0% 0%, #8a52a3 0%, transparent 60%), linear-gradient(135deg, #5a2f66, #2b1531); }
.wi-head-top { display: flex; align-items: center; gap: 0.6rem; }
.wi-type { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.2rem 0.65rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; background: #ffffff26; border-radius: var(--radius-pill); }
.wi-crumb { overflow: hidden; max-width: 18rem; font-size: var(--fs-xs); text-overflow: ellipsis; white-space: nowrap; opacity: 0.75; }
.wi-badge { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.2rem 0.7rem; font-size: var(--fs-xs); font-weight: 700; background: #00000040; border: 1px solid #ffffff2e; border-radius: var(--radius-pill); }
.wi-dot-s { width: 0.55rem; height: 0.55rem; border-radius: 50%; box-shadow: 0 0 8px currentColor; }
.wi-x { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: #fff; cursor: pointer; background: #ffffff1f; border: none; border-radius: 50%; transition: background-color var(--dur-1) var(--ease), transform var(--dur-1) var(--ease); }
.wi-x:hover { background-color: #ffffff40; transform: rotate(90deg); }
.wi-title { box-sizing: border-box; width: 100%; margin-top: 0.6rem; padding: 0.35rem 0.5rem; font: inherit; font-size: 1.55rem; font-weight: 800; letter-spacing: -0.02em; color: #fff; background: transparent; border: 1px solid transparent; border-radius: var(--radius-sm); }
.wi-title::placeholder { color: #ffffff80; }
.wi-title:hover { border-color: #ffffff33; }
.wi-title:focus { background: #ffffff14; border-color: #d6b98c; outline: none; }
.wi-tabs { display: flex; gap: 0.25rem; margin-top: 0.7rem; }
.wi-tab { display: inline-flex; align-items: center; gap: 0.45rem; padding: 0.5rem 1rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: #ffffffb3; cursor: pointer; background: none; border: none; border-radius: var(--radius-md) var(--radius-md) 0 0; transition: background-color var(--dur-1), color var(--dur-1); }
.wi-tab:hover { color: #fff; background: #ffffff1a; }
.wi-tab.is-active { color: var(--c-primary); background: var(--c-canvas); }
.wi-tab:focus-visible { outline: 2px solid #d6b98c; outline-offset: -2px; }
.wi-tab-n { min-width: 1.3rem; padding: 0 0.4rem; font-size: 0.68rem; font-weight: 800; text-align: center; color: inherit; background: #ffffff26; border-radius: var(--radius-pill); }
.wi-tab.is-active .wi-tab-n { color: #fff; background: var(--c-primary); }
.wi-tasks { grid-column: 1 / -1; min-width: 0; }
.wi-meter { height: 4px; margin: 0.75rem -1.5rem 0; background: #ffffff1f; }
.wi-meter i { display: block; height: 100%; background: linear-gradient(90deg, #d6b98c, #f3dfb8); box-shadow: 0 0 12px #d6b98c; transition: width 0.3s var(--ease); }

.wi-body { display: grid; grid-template-columns: minmax(0, 1.6fr) minmax(17rem, 1fr); gap: 1rem; padding: 1.1rem 1.5rem; overflow-y: auto; }
.wi-main, .wi-side { display: flex; flex-direction: column; gap: 1rem; min-width: 0; }
.wi-card { display: flex; flex-direction: column; gap: 0.8rem; padding: 1rem 1.1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-xs); }
.wi-card-title { display: flex; align-items: center; gap: 0.5rem; margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.02em; color: var(--c-primary); }
.wi-card-title svg { padding: 0.3rem; box-sizing: content-box; color: var(--c-primary); background: var(--c-primary-50); border-radius: 8px; }
.wi-row { display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem; }
.wi-field { display: flex; flex-direction: column; gap: 0.3rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.02em; color: var(--c-text-muted); }
.wi-state { position: relative; display: block; }
.wi-state .app-field-select { padding-left: 1.9rem; }
.wi-dot { position: absolute; top: 50%; left: 0.8rem; width: 0.65rem; height: 0.65rem; border-radius: 50%; transform: translateY(-50%); }
.wi-notes { resize: vertical; min-height: 8rem; background: var(--c-surface-2); }
.wi-finish { display: flex; align-items: center; justify-content: space-between; padding: 0.55rem 0.8rem; font-size: var(--fs-sm); background: linear-gradient(135deg, var(--c-primary-50), #d6b98c24); border: 1px dashed var(--c-primary-200); border-radius: var(--radius-md); }
.wi-finish span { font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.wi-finish b { color: var(--c-primary); }
.wi-pct { display: flex; align-items: center; gap: 0.75rem; }
.wi-range { flex: 1; height: 6px; accent-color: var(--c-primary); cursor: pointer; }
.wi-pct-num { display: inline-flex; align-items: center; gap: 0.25rem; font-weight: 800; color: var(--c-text-muted); }
.wi-pct-num .app-field-input { width: 4.2rem; padding: 0.4rem 0.5rem; text-align: right; }
.wi-quick { display: flex; gap: 0.35rem; }
.wi-quick button { flex: 1; padding: 0.3rem 0; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface-2); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.wi-quick button:hover { color: var(--c-primary); border-color: var(--c-primary-200); }
.wi-quick button.on { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border-color: transparent; box-shadow: 0 6px 12px -6px #6e3f75b0; }
.wi-erro { margin: 0; padding: 0.6rem 0.9rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.wi-foot { display: flex; align-items: center; gap: 0.75rem; padding: 0.8rem 1.5rem; background: var(--c-surface); border-top: 1px solid var(--c-border); }
.wi-grow { flex: 1; }
.wi-hist { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.45rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.wi-hist:hover { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.wi-del { display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.45rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger-solid); cursor: pointer; background: none; border: 1px solid var(--c-danger-border); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.wi-del:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.wi-save { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 8px 16px -8px #6e3f75b0; }
.wi-save:hover { filter: brightness(1.08); transform: translateY(-1px); }
@media (max-width: 860px) { .wi-body { grid-template-columns: 1fr; } }
@media (prefers-reduced-motion: reduce) { .wi { animation: none; } }

/* ---- Responsivo ---- */
@media (max-width: 640px) {
  .wi { width: 100%; height: 100%; max-height: 100%; border-radius: 0; }
  .wi-backdrop { padding: 0; }
}
@media (max-width: 640px) {
  .wi-head { padding: 0.75rem 1rem 0; }
  .wi-title { font-size: 1.2rem; }
  .wi-body { padding: 0.8rem 1rem; }
  .wi-foot { flex-wrap: wrap; padding: 0.7rem 1rem; }
  .wi-crumb { display: none; }
}
</style>
