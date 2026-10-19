import { ref } from 'vue'
import type { AttachmentInput, AttachmentUpdate, TaskAttachment } from '@/domain/attachments/Attachment'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type AttachmentDeps = Pick<Container, 'listTaskAttachments' | 'addTaskAttachment' | 'updateTaskAttachment' | 'deleteTaskAttachment' | 'downloadTaskAttachment'>

/** Anexos da tarefa aberta: carrega, anexa, altera a classificação/descrição, exclui e baixa. */
export function useTaskAttachments(deps: AttachmentDeps, projectId: string) {
  const attachments = ref<TaskAttachment[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  let current: string | null = null

  async function load(taskId: string | null) {
    current = taskId
    attachments.value = []
    error.value = ''
    if (!taskId) return
    loading.value = true
    try {
      const list = await deps.listTaskAttachments.execute(projectId, taskId)
      if (current === taskId) attachments.value = list
    } catch (e) {
      if (current === taskId) error.value = e instanceof Error ? e.message : tl('Não foi possível carregar os anexos.')
    } finally {
      loading.value = false
    }
  }

  async function run(action: () => Promise<TaskAttachment[]>, fallback: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      attachments.value = await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      return false
    } finally {
      saving.value = false
    }
  }

  async function download(attachment: TaskAttachment) {
    error.value = ''
    try {
      const blob = await deps.downloadTaskAttachment.execute(projectId, attachment.id)
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = attachment.fileName
      link.click()
      setTimeout(() => URL.revokeObjectURL(url), 10_000)
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível baixar o arquivo.')
    }
  }

  return {
    attachments, loading, saving, error, load, download,
    add: (taskId: string, input: AttachmentInput) => run(() => deps.addTaskAttachment.execute(projectId, taskId, input), tl('Não foi possível anexar o arquivo.')),
    update: (id: string, input: AttachmentUpdate) => run(() => deps.updateTaskAttachment.execute(projectId, id, input), tl('Não foi possível atualizar o anexo.')),
    remove: (id: string) => run(() => deps.deleteTaskAttachment.execute(projectId, id), tl('Não foi possível excluir o anexo.')),
  }
}
