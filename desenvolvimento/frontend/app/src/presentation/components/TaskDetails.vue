<script setup lang="ts">
import type { Resource } from '@/domain/resources/Resource'
import type { BoardColumnDef } from '@/domain/schedules/Schedule'
import type { TaskDetails } from '../composables/useTaskDetails'
import ConfirmDialog from './ConfirmDialog.vue'
import TaskDialog from './TaskDialog.vue'

/** Diálogo de cadastro da tarefa com tudo ligado (salvar, estado, excluir, diário, impactos, histórico). */
const emit = defineEmits<{ 'manage-resources': [] }>()
defineProps<{ d: TaskDetails; columns: BoardColumnDef[]; saving?: boolean; resourceOptions?: Resource[]; quickCreateResource?: (name: string) => Promise<Resource> }>()
</script>

<template>
  <TaskDialog
    :open="d.id.value !== null" :task="d.task.value" :columns="columns" :parent-name="d.parent.value" :error="d.error.value" :saving="saving"
    :impact-error="d.impacts.error.value" :impact-saving="d.impacts.saving.value"
    :resource-options="resourceOptions" :quick-create-resource="quickCreateResource" :comments="d.comments.comments.value" :comments-loading="d.comments.loading.value" :comments-saving="d.comments.saving.value" :comments-error="d.comments.error.value" :mention-users="d.comments.mentionUsers.value"
    :history="d.history.entries.value" :history-loading="d.history.loading.value" :history-error="d.history.error.value"
    @manage-resources="emit('manage-resources')" @close="d.close()" @save="d.save" @column="d.changeColumn" @delete="d.confirmDelete.value = true"
    @impact-add="d.impacts.add" @impact-update="d.impacts.update" @impact-remove="d.impacts.remove"
    @comment-add="d.comments.add" @comment-update="d.comments.update" @comment-remove="d.comments.remove" @history="d.history.load"
  />
  <ConfirmDialog
    :open="d.confirmDelete.value" :message="`Excluir &quot;${d.task.value?.name}&quot;?`"
    :detail="d.task.value?.isSummary ? 'As subtarefas também serão excluídas.' : 'A tarefa também sai do cronograma.'"
    @cancel="d.confirmDelete.value = false" @confirm="d.remove()"
  />
</template>
