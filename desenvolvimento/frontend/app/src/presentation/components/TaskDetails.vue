<script setup lang="ts">
import { useI18n } from '../i18n'
import type { Resource } from '@/domain/resources/Resource'
import type { BoardColumnDef } from '@/domain/schedules/Schedule'
import type { TaskDetails } from '../composables/useTaskDetails'
import ConfirmDialog from './ConfirmDialog.vue'
import TaskDialog from './TaskDialog.vue'
const { tr, tl } = useI18n()

/** Diálogo de cadastro da tarefa com tudo ligado (salvar, estado, excluir, diário, impactos, histórico). */
const emit = defineEmits<{ 'manage-resources': [] }>()
defineProps<{ d: TaskDetails; columns: BoardColumnDef[]; saving?: boolean; resourceOptions?: Resource[]; quickCreateResource?: (name: string) => Promise<Resource> }>()
</script>

<template>
  <TaskDialog
    :open="d.id.value !== null" :task="d.task.value" :columns="columns" :parent-name="d.parent.value" :error="d.error.value" :saving="saving"
    :impact-reasons="d.impacts.reasons.value" :impact-error="d.impacts.error.value" :impact-saving="d.impacts.saving.value"
    :resource-options="resourceOptions" :quick-create-resource="quickCreateResource" :comments="d.comments.comments.value" :comments-loading="d.comments.loading.value" :comments-saving="d.comments.saving.value" :comments-error="d.comments.error.value" :mention-users="d.comments.mentionUsers.value"
    :checklist="d.checklist.items.value" :checklist-loading="d.checklist.loading.value" :checklist-saving="d.checklist.saving.value" :checklist-error="d.checklist.error.value" :attachments="d.attachments.attachments.value" :attachments-loading="d.attachments.loading.value" :attachments-saving="d.attachments.saving.value" :attachments-error="d.attachments.error.value" :phase-tasks="d.phaseTasks.value" :history="d.history.entries.value" :history-loading="d.history.loading.value" :history-error="d.history.error.value"
    @manage-resources="emit('manage-resources')" @close="d.close()" @save="d.save" @column="d.changeColumn" @delete="d.confirmDelete.value = true"
    @impact-add="d.impacts.add" @impact-update="d.impacts.update" @impact-remove="d.impacts.remove" @reason-add="d.impacts.addReason" @reason-update="d.impacts.updateReason" @reason-remove="d.impacts.removeReason"
    @comment-add="d.comments.add" @comment-update="d.comments.update" @comment-remove="d.comments.remove" @history="d.history.load" @open-task="d.open"
    @checklist-add="d.checklist.add" @checklist-update="d.checklist.update" @checklist-remove="d.checklist.remove"
    @attachment-add="d.attachments.add" @attachment-update="d.attachments.update" @attachment-remove="d.attachments.remove" @attachment-download="d.attachments.download"
  />
  <ConfirmDialog
    :open="d.confirmDelete.value" :message="tr('taskDetails.excluirQuotNameQuot', { name: d.task.value?.name })"
    :detail="d.task.value?.isSummary ? tl('As subtarefas também serão excluídas.') : tl('A tarefa também sai do cronograma.')"
    @cancel="d.confirmDelete.value = false" @confirm="d.remove()"
  />
</template>
