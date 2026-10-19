import { ref } from 'vue'
import type { ChecklistInput, ChecklistItem } from '@/domain/checklists/Checklist'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type ChecklistDeps = Pick<Container, 'listTaskChecklist' | 'addChecklistItem' | 'updateChecklistItem' | 'deleteChecklistItem'>

/** Sub-tarefas (checklist) da tarefa aberta: carrega, adiciona, edita, muda o estado e exclui. */
export function useTaskChecklist(deps: ChecklistDeps, projectId: string) {
  const items = ref<ChecklistItem[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  let current: string | null = null

  async function load(taskId: string | null) {
    current = taskId
    items.value = []
    error.value = ''
    if (!taskId) return
    loading.value = true
    try {
      const list = await deps.listTaskChecklist.execute(projectId, taskId)
      if (current === taskId) items.value = list
    } catch (e) {
      if (current === taskId) error.value = e instanceof Error ? e.message : tl('Não foi possível carregar as sub-tarefas.')
    } finally {
      loading.value = false
    }
  }

  async function run(action: () => Promise<ChecklistItem[]>, fallback: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      items.value = await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      return false
    } finally {
      saving.value = false
    }
  }

  return {
    items, loading, saving, error, load,
    add: (taskId: string, input: ChecklistInput) => run(() => deps.addChecklistItem.execute(projectId, taskId, input), tl('Não foi possível adicionar a sub-tarefa.')),
    update: (id: string, input: ChecklistInput) => run(() => deps.updateChecklistItem.execute(projectId, id, input), tl('Não foi possível atualizar a sub-tarefa.')),
    remove: (id: string) => run(() => deps.deleteChecklistItem.execute(projectId, id), tl('Não foi possível excluir a sub-tarefa.')),
  }
}
