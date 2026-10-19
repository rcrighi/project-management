import { ref } from 'vue'
import type { CommentInput, TaskComment } from '@/domain/comments/Comment'
import type { MentionableUser } from '@/domain/mentions/Mention'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type CommentDeps = Pick<Container, 'listTaskComments' | 'addTaskComment' | 'updateTaskComment' | 'deleteTaskComment' | 'listMentionableUsers'>

/** Diário da tarefa aberta: carrega, registra, edita e exclui comentários. */
export function useTaskComments(deps: CommentDeps, projectId: string) {
  const comments = ref<TaskComment[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  const mentionUsers = ref<MentionableUser[]>([])
  let usersLoaded = false
  let current: string | null = null

  async function load(taskId: string | null) {
    current = taskId
    comments.value = []
    error.value = ''
    if (!taskId) return
    void loadMentionUsers()
    loading.value = true
    try {
      const list = await deps.listTaskComments.execute(projectId, taskId)
      if (current === taskId) comments.value = list
    } catch (e) {
      if (current === taskId) error.value = e instanceof Error ? e.message : tl('Não foi possível carregar os comentários.')
    } finally {
      loading.value = false
    }
  }

  /** Quem pode ser mencionado (@) neste projeto: usuários e signatários dos grupos de notificação. Se falhar, o diário segue funcionando, só sem sugestões. */
  async function loadMentionUsers() {
    if (usersLoaded) return
    try {
      mentionUsers.value = await deps.listMentionableUsers.execute(projectId)
      usersLoaded = true
    } catch {
      mentionUsers.value = []
    }
  }

  async function run(action: () => Promise<TaskComment[]>, fallback: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      comments.value = await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      return false
    } finally {
      saving.value = false
    }
  }

  return {
    comments, mentionUsers, loading, saving, error, load,
    add: (taskId: string, input: CommentInput) => run(() => deps.addTaskComment.execute(projectId, taskId, input), tl('Não foi possível registrar o comentário.')),
    update: (id: string, input: CommentInput) => run(() => deps.updateTaskComment.execute(projectId, id, input), tl('Não foi possível atualizar o comentário.')),
    remove: (id: string) => run(() => deps.deleteTaskComment.execute(projectId, id), tl('Não foi possível excluir o comentário.')),
  }
}
