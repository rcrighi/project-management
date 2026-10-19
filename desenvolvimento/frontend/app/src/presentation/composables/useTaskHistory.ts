import { ref } from 'vue'
import type { AuditEntry } from '@/domain/audit/Audit'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

/** Histórico de auditoria da tarefa aberta. */
export function useTaskHistory(deps: Pick<Container, 'getTaskHistory'>, projectId: string) {
  const entries = ref<AuditEntry[]>([])
  const loading = ref(false)
  const error = ref('')
  let current: string | null = null

  async function load(taskId: string) {
    current = taskId
    entries.value = []
    error.value = ''
    loading.value = true
    try {
      const list = await deps.getTaskHistory.execute(projectId, taskId)
      if (current === taskId) entries.value = list
    } catch (e) {
      if (current === taskId) error.value = e instanceof Error ? e.message : tl('Não foi possível carregar o histórico.')
    } finally {
      if (current === taskId) loading.value = false
    }
  }

  return { entries, loading, error, load }
}
